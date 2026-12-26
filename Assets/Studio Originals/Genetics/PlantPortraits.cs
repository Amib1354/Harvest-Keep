using System.Collections.Generic;
using UnityEngine;

/// <summary>Takes a small photo of a plant for the breeding menu. Only that plant is visible in the photo.</summary>
public sealed class PlantPortraits : MonoBehaviour
{
    private const int PhotoLayer = 31, Size = 192;
    private readonly Dictionary<PlantHealth, RenderTexture> photos = new Dictionary<PlantHealth, RenderTexture>();
    private Camera photographer;

    public Texture Get(PlantHealth plant)
    {
        if (!photos.TryGetValue(plant, out RenderTexture photo)) photos[plant] = photo = new RenderTexture(Size, Size, 24);
        Take(plant, photo);
        return photo;
    }

    private void Take(PlantHealth plant, RenderTexture photo)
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
        Renderer[] parts = plant.GetComponentsInChildren<Renderer>();
        if (parts.Length == 0) return;
        Bounds b = plant.VisibleBounds();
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

    /// <summary>Throws away photos of plants that are gone.</summary>
    public void Clean()
    {
        var gone = new List<PlantHealth>();
        foreach (KeyValuePair<PlantHealth, RenderTexture> p in photos) if (p.Key == null) { p.Value.Release(); Destroy(p.Value); gone.Add(p.Key); }
        foreach (PlantHealth p in gone) photos.Remove(p);
    }

    private void OnDestroy() { foreach (RenderTexture photo in photos.Values) { photo.Release(); Destroy(photo); } }
}
