using System.Collections.Generic;
using UnityEngine;

/// <summary>Takes a small photo of a plant for the breeding menu. Only that plant is visible in the photo.</summary>
public sealed class PlantPortraits : MonoBehaviour
{
    private const int PhotoLayer = 31, Size = 192;
    private readonly Dictionary<PlantHealth, RenderTexture> photos = new Dictionary<PlantHealth, RenderTexture>();
    private readonly Dictionary<Candidate, RenderTexture> seedPhotos = new Dictionary<Candidate, RenderTexture>();
    private Camera photographer;

    public Texture Get(PlantHealth plant)
    {
        if (!photos.TryGetValue(plant, out RenderTexture photo)) photos[plant] = photo = new RenderTexture(Size, Size, 24);
        Renderer[] parts = plant.GetComponentsInChildren<Renderer>();
        if (parts.Length > 0) Take(parts, plant.VisibleBounds(), photo);
        return photo;
    }

    /// <summary>Shows how a seed will look when it is grown. Builds its model for a moment, high above the garden.</summary>
    public Texture Get(Candidate seed)
    {
        if (seedPhotos.TryGetValue(seed, out RenderTexture photo)) return photo;
        seedPhotos[seed] = photo = new RenderTexture(Size, Size, 24);
        Mesh model = FlowerModel.Build(seed.shape);
        var flower = new GameObject("Seed preview", typeof(MeshFilter), typeof(MeshRenderer));
        flower.transform.position = new Vector3(0f, 60f, 0f);
        flower.GetComponent<MeshFilter>().sharedMesh = model;
        var look = flower.GetComponent<MeshRenderer>();
        look.sharedMaterial = PlantHealth.FlowerMaterial;
        Take(new Renderer[] { look }, look.bounds, photo);
        DestroyImmediate(flower);
        DestroyImmediate(model);
        return photo;
    }

    private void Take(Renderer[] parts, Bounds b, RenderTexture photo)
    {
        if (photographer == null)
        {
            photographer = new GameObject("Plant photographer").AddComponent<Camera>();
            photographer.transform.SetParent(transform, false);
            photographer.enabled = false;
            photographer.orthographic = true;
            photographer.cullingMask = 1 << PhotoLayer;
            photographer.clearFlags = CameraClearFlags.SolidColor;
            photographer.backgroundColor = new Color(0.20f, 0.29f, 0.22f);
        }
        var layers = new int[parts.Length];
        for (int i = 0; i < parts.Length; i++) { layers[i] = parts[i].gameObject.layer; parts[i].gameObject.layer = PhotoLayer; }

        Quaternion view = Quaternion.Euler(18f, 0f, 0f);
        photographer.transform.SetPositionAndRotation(b.center - view * Vector3.forward * 5f, view);
        photographer.orthographicSize = Mathf.Max(b.extents.x, b.extents.y, b.extents.z) * 1.12f;
        photographer.nearClipPlane = 0.1f;
        photographer.farClipPlane = 10f;
        photographer.targetTexture = photo;
        photographer.Render();
        photographer.targetTexture = null;

        for (int i = 0; i < parts.Length; i++) parts[i].gameObject.layer = layers[i];
    }

    /// <summary>Throws away photos of plants and seeds that are gone.</summary>
    public void Clean(ICollection<Candidate> seeds)
    {
        foreach (Candidate seed in new List<Candidate>(seedPhotos.Keys))
            if (!seeds.Contains(seed)) { seedPhotos[seed].Release(); Destroy(seedPhotos[seed]); seedPhotos.Remove(seed); }
        var gone = new List<PlantHealth>();
        foreach (KeyValuePair<PlantHealth, RenderTexture> p in photos) if (p.Key == null) { p.Value.Release(); Destroy(p.Value); gone.Add(p.Key); }
        foreach (PlantHealth p in gone) photos.Remove(p);
    }

    private void OnDestroy() { Clean(new Candidate[0]); foreach (RenderTexture photo in photos.Values) { photo.Release(); Destroy(photo); } }
}
