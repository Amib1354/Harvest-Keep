using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Plants thousands of grass tufts on the meadow. Tufts are merged into square patches when the scene
/// loads, so the grass costs few draw calls and is never saved into the scene file.
/// </summary>
[ExecuteAlways]
public sealed class GrassField : MonoBehaviour
{
    [Serializable]
    public sealed class Tuft
    {
        public GameObject model;
        [Tooltip("How common this tuft is in open meadow.")] public float weight = 1f;
        [Tooltip("Extra chance near the water.")] public float shoreWeight;
    }

    public Tuft[] tufts;
    public Material material;
    public Collider ground;
    [Range(0f, 1.5f)] public float density = 1f;
    public int maximumTufts = 15000;
    public float halfSize = 20.5f;
    public float patchSize = 6f;
    public int seed = 12;

    private readonly List<GameObject> patches = new List<GameObject>();
    private readonly List<Mesh> meshes = new List<Mesh>();
    private bool dirty;

    private void OnEnable() { dirty = true; }
    private void OnValidate() { dirty = true; }
    private void OnDisable() { Clear(); }
    private void Update() { if (dirty) { dirty = false; Rebuild(); } }

    [ContextMenu("Rebuild grass")]
    public void Rebuild()
    {
        Clear();
        if (tufts == null || tufts.Length == 0 || material == null || ground == null) return;
        Physics.SyncTransforms();
        var random = new System.Random(seed);
        float Next(float a, float b) => a + (float)random.NextDouble() * (b - a);

        var sources = new List<Mesh>();
        var modelMatrices = new List<Matrix4x4>();
        foreach (Tuft t in tufts)
        {
            MeshFilter filter = t.model != null ? t.model.GetComponentInChildren<MeshFilter>(true) : null;
            sources.Add(filter != null ? filter.sharedMesh : null);
            // Keeps the FBX rotation and scale but drops any position.
            Matrix4x4 m = filter != null ? filter.transform.localToWorldMatrix : Matrix4x4.identity;
            m.SetColumn(3, new Vector4(0f, 0f, 0f, 1f));
            modelMatrices.Add(m);
        }

        var groups = new Dictionary<Vector2Int, List<CombineInstance>>();
        int target = Mathf.RoundToInt(maximumTufts * density), attempts = target * 3, placed = 0;
        for (int i = 0; i < attempts && placed < target; i++)
        {
            float x = Next(-halfSize, halfSize), z = Next(-halfSize, halfSize);
            float shore = GardenMap.Shore(x, z);
            if (shore < 1.17f) continue;
            // Soft clumps: thick in some places, open in others.
            float clump = Mathf.PerlinNoise(x * 0.28f + 40f, z * 0.28f + 40f);
            if (Next(0f, 1f) > Mathf.Lerp(0.35f, 1.1f, clump)) continue;
            // Only grow where the meadow itself is on top (not on the path, beds, rocks or tree roots).
            if (!GardenMap.Surface(x, z, out RaycastHit hit) || hit.collider != ground) continue;
            if (Mathf.Abs(z) < 19f && Mathf.Abs(x - GardenMap.PathX(z)) < 1.5f) continue;

            int kind = Pick(random, shore < 1.6f);
            if (kind < 0 || sources[kind] == null) continue;
            Quaternion tilt = Quaternion.Slerp(Quaternion.identity, Quaternion.FromToRotation(Vector3.up, hit.normal), 0.6f);
            Matrix4x4 place = Matrix4x4.TRS(hit.point - Vector3.up * 0.015f, tilt * Quaternion.Euler(0f, Next(0f, 360f), 0f),
                Vector3.one * Next(0.65f, 1.15f)) * modelMatrices[kind];
            var key = new Vector2Int(Mathf.FloorToInt(x / patchSize), Mathf.FloorToInt(z / patchSize));
            if (!groups.TryGetValue(key, out List<CombineInstance> list)) groups[key] = list = new List<CombineInstance>();
            list.Add(new CombineInstance { mesh = sources[kind], transform = place });
            placed++;
        }

        foreach (KeyValuePair<Vector2Int, List<CombineInstance>> group in groups)
        {
            var mesh = new Mesh { name = "Grass patch", indexFormat = IndexFormat.UInt32, hideFlags = HideFlags.HideAndDontSave };
            mesh.CombineMeshes(group.Value.ToArray(), true, true, false);
            var patch = new GameObject("Grass patch") { hideFlags = HideFlags.HideAndDontSave };
            patch.transform.SetParent(transform, false);
            patch.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = patch.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            meshes.Add(mesh);
            patches.Add(patch);
        }
    }

    private int Pick(System.Random random, bool nearWater)
    {
        float total = 0f;
        foreach (Tuft t in tufts) total += t.weight + (nearWater ? t.shoreWeight : 0f);
        float roll = (float)random.NextDouble() * total;
        for (int i = 0; i < tufts.Length; i++)
        {
            roll -= tufts[i].weight + (nearWater ? tufts[i].shoreWeight : 0f);
            if (roll <= 0f) return i;
        }
        return tufts.Length - 1;
    }

    private void Clear()
    {
        foreach (GameObject patch in patches) Remove(patch);
        foreach (Mesh mesh in meshes) Remove(mesh);
        patches.Clear();
        meshes.Clear();
    }

    private static void Remove(UnityEngine.Object thing)
    {
        if (thing == null) return;
        if (Application.isPlaying) Destroy(thing); else DestroyImmediate(thing);
    }
}
