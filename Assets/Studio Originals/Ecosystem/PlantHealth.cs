using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The living state of one flower. Pests lower its health, daylight and pollination bring it back.
/// growth, resistance and scent are the visible traits; later they can be filled from the plant's Genome.
/// </summary>
public sealed class PlantHealth : MonoBehaviour
{
    public static readonly List<PlantHealth> All = new List<PlantHealth>();

    [Header("Traits (0 to 1)")]
    [Range(0f, 1f)] public float growth = 0.5f;
    [Range(0f, 1f)] public float resistance = 0.3f;
    [Range(0f, 1f)] public float scent = 0.5f;
    [Tooltip("Off = traits are rolled once from the flower's name and place, so every run is the same.")]
    public bool useInspectorTraits;

    [Header("State")]
    [Range(0f, 1f)] public float health = 1f;

    public int Feeders { get; set; }
    public int TimesPollinated { get; private set; }
    public float Radius { get; private set; } = 0.3f;
    public Vector3 Base => transform.position;

    private static readonly int WiltId = Shader.PropertyToID("_Wilt");
    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private float shownWilt = -1f, lastBite = -99f;

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
        block = new MaterialPropertyBlock();
        if (!useInspectorTraits) RollTraits();
    }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    private void RollTraits()
    {
        int seed = Mathf.RoundToInt(transform.position.x * 100f) * 73856093 ^ Mathf.RoundToInt(transform.position.z * 100f) * 19349663;
        foreach (char c in name) seed = seed * 31 + c;
        var random = new System.Random(seed);
        growth = 0.25f + 0.7f * (float)random.NextDouble();
        resistance = 0.05f + 0.75f * (float)random.NextDouble();
        scent = 0.2f + 0.8f * (float)random.NextDouble();
    }

    /// <summary>A pest takes a bite. Returns how much food it really got.</summary>
    public float Bite(float amount)
    {
        float eaten = Mathf.Min(health, amount * (1f - 0.75f * resistance));
        health -= eaten;
        lastBite = Time.time;
        return eaten;
    }

    public void Pollinate()
    {
        TimesPollinated++;
        health = Mathf.Min(1f, health + 0.03f);
    }

    private void Update()
    {
        // Plants recover in daylight once they have been left alone for a few seconds.
        if (Time.time - lastBite > 3f && health < 1f)
            health = Mathf.Min(1f, health + (0.004f + 0.012f * growth) * DayNightCycle.Daylight * Time.deltaTime);

        float wilt = Mathf.SmoothStep(0f, 1f, 1f - health);
        shownWilt = shownWilt < 0f ? wilt : Mathf.MoveTowards(shownWilt, wilt, Time.deltaTime * 0.5f);
        block.SetFloat(WiltId, shownWilt);
        foreach (Renderer r in renderers) if (r != null) r.SetPropertyBlock(shownWilt > 0.002f ? block : null);
    }
}
