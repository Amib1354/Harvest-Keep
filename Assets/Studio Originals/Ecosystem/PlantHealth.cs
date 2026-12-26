using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The living state of one flower. Pests lower its health, daylight and pollination bring it back.
/// Its traits come from its genes (see Genome). GardenGenetics replaces the genes when a new generation is bred.
/// </summary>
public sealed class PlantHealth : MonoBehaviour
{
    public static readonly List<PlantHealth> All = new List<PlantHealth>();

    [Header("Traits (0 to 1)")]
    [Range(0f, 1f)] public float growth = 0.5f;
    [Range(0f, 1f)] public float resistance = 0.3f;
    [Range(0f, 1f)] public float scent = 0.5f;
    [Tooltip("Off = traits come from the plant's genes. Founder genes depend on the flower's name and place, so every run starts the same.")]
    public bool useInspectorTraits;

    [Header("State")]
    [Range(0f, 1f)] public float health = 1f;

    /// <summary>The genes of this plant and what they look like.</summary>
    public Candidate Genes { get; private set; }
    public int Feeders { get; set; }
    public int TimesPollinated { get; private set; }
    public float Radius { get; private set; } = 0.3f;
    public Vector3 Base => transform.position;

    private static readonly int WiltId = Shader.PropertyToID("_Wilt"), TintId = Shader.PropertyToID("_Tint");
    private Renderer[] renderers;
    private MaterialPropertyBlock block;
    private float shownWilt = -1f, lastBite = -99f, grown = 1f;
    private Vector3 modelScale;
    private Color tint = Color.white;

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
        block = new MaterialPropertyBlock();
        modelScale = transform.localScale;
        PlantFounder();
    }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); }

    private void PlantFounder()
    {
        int seed = Mathf.RoundToInt(transform.position.x * 100f) * 73856093 ^ Mathf.RoundToInt(transform.position.z * 100f) * 19349663;
        foreach (char c in name) seed = seed * 31 + c;
        var random = new System.Random(seed);
        Show(new Candidate(Genome.Founder(random), random));
    }

    /// <summary>Puts a new seedling here. It starts small and grows; fast growers are ready sooner.</summary>
    public void Plant(Candidate seedling)
    {
        Show(seedling);
        health = 1f;
        TimesPollinated = 0;
        grown = 0f;
    }

    /// <summary>Turns genes into something you can see and something the ants can taste.</summary>
    private void Show(Candidate genes)
    {
        Genes = genes;
        if (!useInspectorTraits)
        {
            growth = genes.visible[(int)Trait.Growth];
            resistance = genes.visible[(int)Trait.Resistance];
            scent = genes.visible[(int)Trait.Scent];
        }
        // Colour genes move the flower from a cool to a warm tint.
        tint = Color.Lerp(new Color(0.72f, 0.88f, 1.2f), new Color(1.25f, 0.9f, 0.68f), genes.visible[(int)Trait.Colour]);
        ApplyScale();
    }

    private void ApplyScale() =>
        transform.localScale = modelScale * (Mathf.Lerp(0.65f, 1.3f, Genes.visible[(int)Trait.Size]) * Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, grown)));

    /// <summary>
    /// A pest takes a bite. Returns how much food it really got. Resistant plants give less, and a
    /// plant that is mostly eaten gives less too, because the best leaves are gone first.
    /// </summary>
    public float Bite(float amount)
    {
        float eaten = Mathf.Min(health, amount * (1f - 0.75f * resistance) * Mathf.Lerp(0.1f, 1f, health));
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

        if (grown < 1f) { grown = Mathf.Min(1f, grown + (0.12f + 0.3f * growth) * Time.deltaTime); ApplyScale(); }

        float wilt = Mathf.SmoothStep(0f, 1f, 1f - health);
        shownWilt = shownWilt < 0f ? wilt : Mathf.MoveTowards(shownWilt, wilt, Time.deltaTime * 0.5f);
        block.SetFloat(WiltId, shownWilt);
        block.SetColor(TintId, tint);
        foreach (Renderer r in renderers) if (r != null) r.SetPropertyBlock(block);
    }
}
