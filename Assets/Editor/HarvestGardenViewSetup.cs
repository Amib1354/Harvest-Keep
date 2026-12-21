using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HarvestGardenViewSetup
{
    private const string ScenePath = "Assets/Scenes/Harvest_Garden_Showcase.unity";
    private static readonly HashSet<string> Flowers = new HashSet<string>
    {
        "Clover", "Cometsprig", "Crownorchid", "Embercup", "Frostfern", "Iris",
        "Lanternflare", "Moonbell", "Poppy", "Spiralcup", "Sunspoke", "Sweetpea"
    };

    [MenuItem("Harvest/Show Garden and Size Caterpillars")]
    public static void Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop Play Mode before updating the garden.");
            return;
        }
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var flowers = scene.GetRootGameObjects()
            .SelectMany(o => o.GetComponentsInChildren<Transform>(true))
            .Where(t => Flowers.Contains(t.name) && (t.parent == null || t.parent.name != t.name))
            .Where(t => t.GetComponentInChildren<Renderer>(true) != null)
            .OrderBy(t => t.position.z).ThenBy(t => t.position.x).ToList();
        if (flowers.Count == 0)
        {
            Debug.LogError("No garden flowers found.");
            return;
        }

        var caterpillars = scene.GetRootGameObjects()
            .Where(o => o.name == "Caterpillar" || o.name.StartsWith("Leaf Caterpillar") ||
                        o.name.StartsWith("Ground Caterpillar")).OrderBy(o => o.name).ToList();
        for (int i = 0; i < caterpillars.Count; i++)
        {
            var bug = caterpillars[i];
            var motion = bug.GetComponent<GardenBugMotion>();
            if (motion != null) motion.enabled = false;
            Bounds bounds = RenderBounds(bug.transform);
            float length = Mathf.Max(bounds.size.x, bounds.size.z);
            if (length > 0.00001f)
                bug.transform.localScale *= Mathf.Min(1f, (0.45f + i * 0.04f) / length);

            Transform flower = flowers[Mathf.RoundToInt((i + 1f) * (flowers.Count - 1) / (caterpillars.Count + 1))];
            Vector3 surface = FindLeafSurface(flower);
            bounds = RenderBounds(bug.transform);
            bug.transform.position += surface + Vector3.up * 0.005f -
                                      new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
            if (motion != null)
            {
                motion.flies = false;
                motion.crawlOnFlower = true;
                motion.flowerFocus = flower;
                motion.roamRadius = 0.035f;
                motion.moveSpeed = 0.035f;
                motion.enabled = true;
            }
        }

        Bounds garden = RenderBounds(flowers[0]);
        foreach (var flower in flowers.Skip(1)) garden.Encapsulate(RenderBounds(flower));
        var overview = scene.GetRootGameObjects().FirstOrDefault(o => o.name == "Garden Overview");
        if (overview == null) overview = new GameObject("Garden Overview");
        var camera = overview.GetComponent<Camera>() ?? overview.AddComponent<Camera>();
        var view = overview.GetComponent<GardenOverviewView>() ?? overview.AddComponent<GardenOverviewView>();
        var player = scene.GetRootGameObjects()
            .SelectMany(o => o.GetComponentsInChildren<HarvestFirstPersonController>(true)).FirstOrDefault();
        view.overviewCamera = camera;
        view.playerController = player;
        view.playerCamera = player != null ? player.GetComponentInChildren<Camera>(true) : null;
        if (player != null)
        {
            player.enabled = false;
            player.transform.position = new Vector3(garden.center.x, -0.08f, garden.min.z - 3f);
            Vector3 forward = garden.center - player.transform.position;
            forward.y = 0f;
            player.transform.rotation = Quaternion.LookRotation(forward);
            if (view.playerCamera != null)
            {
                view.playerCamera.enabled = false;
                view.playerCamera.tag = "Untagged";
            }
        }
        float distance = Mathf.Max(26f, Mathf.Max(garden.size.x, garden.size.z) * 1.55f);
        Vector3 look = garden.center;
        look.y = Mathf.Max(0f, garden.min.y);
        overview.transform.position = look + new Vector3(0f, distance * 0.72f, -distance * 0.70f);
        overview.transform.rotation = Quaternion.LookRotation(look - overview.transform.position);
        camera.fieldOfView = 52f;
        camera.nearClipPlane = 0.05f;
        camera.farClipPlane = 250f;
        camera.tag = "MainCamera";
        camera.enabled = true;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        FrameGarden();
        Debug.Log($"Garden saved with {caterpillars.Count} small caterpillars on leaves and an overview camera.");
    }

    private static Bounds RenderBounds(Transform root)
    {
        var renderers = root.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
        if (renderers.Length == 0) return new Bounds(root.position, Vector3.zero);
        Bounds b = renderers[0].bounds;
        foreach (var r in renderers.Skip(1)) b.Encapsulate(r.bounds);
        return b;
    }

    public static Vector3 FindLeafSurface(Transform flower)
    {
        Bounds b = RenderBounds(flower);
        var temporary = new List<GameObject>();
        var colliders = new List<MeshCollider>();
        Vector3 best = b.center;
        best.y = Mathf.Lerp(b.min.y, b.max.y, 0.4f);
        best.x += b.extents.x * 0.55f;
        float bestScore = float.PositiveInfinity;
        try
        {
            foreach (var filter in flower.GetComponentsInChildren<MeshFilter>(true))
            {
                if (filter.sharedMesh == null) continue;
                var go = new GameObject("Temporary leaf surface");
                go.hideFlags = HideFlags.HideAndDontSave;
                temporary.Add(go);
                go.transform.SetPositionAndRotation(filter.transform.position, filter.transform.rotation);
                go.transform.localScale = filter.transform.lossyScale;
                var collider = go.AddComponent<MeshCollider>();
                try { collider.sharedMesh = filter.sharedMesh; }
                catch (System.Exception) { continue; }
                colliders.Add(collider);
            }
            Physics.SyncTransforms();
            for (int i = 0; i < 16; i++)
            {
                float a = i * Mathf.PI * 2f / 16f;
                foreach (float radius in new[] { 0.38f, 0.65f, 0.85f })
                {
                    Vector3 origin = new Vector3(b.center.x + Mathf.Cos(a) * b.extents.x * radius,
                        Mathf.Lerp(b.min.y, b.max.y, 0.65f),
                        b.center.z + Mathf.Sin(a) * b.extents.z * radius);
                    var ray = new Ray(origin, Vector3.down);
                    foreach (var collider in colliders)
                    {
                        if (!collider.Raycast(ray, out RaycastHit hit, b.size.y * 0.55f) || hit.normal.y < 0.4f)
                            continue;
                        float fraction = (hit.point.y - b.min.y) / Mathf.Max(b.size.y, 0.001f);
                        float score = Mathf.Abs(fraction - 0.42f) - radius * 0.04f;
                        if (score < bestScore)
                        {
                            bestScore = score;
                            best = hit.point;
                        }
                    }
                }
            }
        }
        finally
        {
            foreach (var go in temporary) Object.DestroyImmediate(go);
        }
        return best;
    }

    public static void FrameGarden()
    {
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath) return;
        var flower = scene.GetRootGameObjects().SelectMany(o => o.GetComponentsInChildren<Transform>(true))
            .Where(t => Flowers.Contains(t.name)).ToList();
        if (flower.Count == 0) return;
        Bounds bounds = RenderBounds(flower[0]);
        foreach (var f in flower.Skip(1)) bounds.Encapsulate(RenderBounds(f));
        var view = SceneView.lastActiveSceneView;
        if (view == null) view = EditorWindow.GetWindow<SceneView>();
        view.LookAt(bounds.center, Quaternion.Euler(42f, 0f, 0f),
            Mathf.Max(bounds.size.x, bounds.size.z) * 0.85f);
        view.Repaint();
    }
}
