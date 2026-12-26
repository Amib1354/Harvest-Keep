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
    /// <summary>Counts up in the garden, so every plant has its own name such as "Poppy 9".</summary>
    public int Number { get; set; }
    public string Label => $"{name} {Number}";
    /// <summary>Food for bees and butterflies, 0 to 1. Refills in daylight.</summary>
    public float Nectar { get; private set; } = 1f;
    /// <summary>The smell a bitten plant gives off, 0 to 1. Ladybugs follow it.</summary>
    public float Distress { get; private set; }
    /// <summary>The top of the flower, where flying insects land.</summary>
    public Vector3 Flower => Base + flowerOffset * CurrentSize;
    public int Feeders { get; set; }
    public int TimesPollinated { get; private set; }
    public float Radius { get; private set; } = 0.3f;
    public Vector3 Base => transform.position;

    private static readonly int WiltId = Shader.PropertyToID("_Wilt"), TintId = Shader.PropertyToID("_Tint");
    /// <summary>The material of the hand-made flowers. New models use it too.</summary>
    public static Material FlowerMaterial { get; private set; }
    private Renderer[] renderers;
    private Mesh ownModel;
    private MaterialPropertyBlock block;
    private float shownWilt = -1f, lastBite = -99f, grown = 1f;
    private Vector3 modelScale, flowerOffset;
    private Color tint = Color.white;

    private void Awake()
    {
        renderers = GetComponentsInChildren<Renderer>(true);
        block = new MaterialPropertyBlock();
        modelScale = transform.localScale;
        if (renderers.Length > 0)
        {
            FlowerMaterial = renderers[0].sharedMaterial;
            Bounds b = VisibleBounds();
            flowerOffset = new Vector3(b.center.x, b.max.y, b.center.z) - Base;
        }
        PlantFounder();
    }

    private void OnEnable() { if (!All.Contains(this)) All.Add(this); }
    private void OnDisable() { All.Remove(this); }
    private void OnDestroy() { if (ownModel != null) Destroy(ownModel); }

    private void PlantFounder()
    {
        int seed = Mathf.RoundToInt(transform.position.x * 100f) * 73856093 ^ Mathf.RoundToInt(transform.position.z * 100f) * 19349663;
        foreach (char c in name) seed = seed * 31 + c;
        var random = new System.Random(seed);
        Show(new Candidate(Genome.Founder(random), random) { shape = FlowerShape.Founder(name, random) });
    }

    /// <summary>Puts a new seedling here. It starts small and grows; fast growers are ready sooner.</summary>
    public void Plant(Candidate seedling)
    {
        Show(seedling);
        health = 1f;
        TimesPollinated = 0;
        grown = 0f;
    }

    /// <summary>The box around the plant as you see it now. Animated flowers bend, so their pose is measured, not guessed.</summary>
    public Bounds VisibleBounds()
    {
        var box = new Bounds();
        bool first = true;
        foreach (Renderer r in renderers)
        {
            if (r == null) continue;
            Bounds b = r.bounds;
            if (r is SkinnedMeshRenderer skin && skin.sharedMesh != null)
            {
                var pose = new Mesh();
                skin.BakeMesh(pose, true);
                b = GeometryUtility.CalculateBounds(pose.vertices, skin.transform.localToWorldMatrix);
                Destroy(pose);
            }
            if (first) box = b; else box.Encapsulate(b);
            first = false;
        }
        return box;
    }

    /// <summary>Takes away the old flower and builds a new 3D model from the plant's own shape genes.</summary>
    private void BuildOwnModel(FlowerShape shape)
    {
        foreach (Renderer old in renderers) if (old != null) old.enabled = false;
        if (ownModel != null) Destroy(ownModel);
        ownModel = FlowerModel.Build(shape);

        Transform flower = transform.Find("New flower");
        if (flower == null)
        {
            flower = new GameObject("New flower", typeof(MeshFilter), typeof(MeshRenderer)).transform;
            flower.SetParent(transform, false);
            // The imported models lie on their side inside Unity; the new ones stand up.
            transform.rotation = Quaternion.identity;
            modelScale = Vector3.one;
        }
        flower.GetComponent<MeshFilter>().sharedMesh = ownModel;
        var look = flower.GetComponent<MeshRenderer>();
        look.sharedMaterial = FlowerMaterial;
        look.enabled = true;
        renderers = new Renderer[] { look };
        name = shape.Kind;
        flowerOffset = new Vector3(ownModel.bounds.center.x, ownModel.bounds.max.y, ownModel.bounds.center.z);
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
        if (genes.generation > 1 && genes.shape != null)
        {
            BuildOwnModel(genes.shape);
            tint = Color.Lerp(Color.white, tint, 0.3f);   // a new model already has its own colours
        }
        ApplyScale();
    }

    private float CurrentSize => Mathf.Lerp(0.65f, 1.3f, Genes.visible[(int)Trait.Size]) * Mathf.Lerp(0.35f, 1f, Mathf.SmoothStep(0f, 1f, grown));
    private void ApplyScale() { transform.localScale = modelScale * CurrentSize; }

    /// <summary>
    /// A pest takes a bite. Returns how much food it really got. Resistant plants give less, and a
    /// plant that is mostly eaten gives less too, because the best leaves are gone first.
    /// </summary>
    public float Bite(float amount)
    {
        float eaten = Mathf.Min(health, amount * (1f - 0.75f * resistance) * Mathf.Lerp(0.1f, 1f, health));
        health -= eaten;
        lastBite = Time.time;
        Distress = Mathf.Min(1f, Distress + eaten * 8f);
        return eaten;
    }

    /// <summary>An insect drinks. Returns how much nectar it really got.</summary>
    public float TakeNectar(float amount)
    {
        float got = Mathf.Min(Nectar, amount);
        Nectar -= got;
        return got;
    }

    /// <summary>Pollen from another flower of the same kind (crossed) helps much more.</summary>
    public void Pollinate(bool crossed)
    {
        TimesPollinated++;
        health = Mathf.Min(1f, health + (crossed ? 0.05f : 0.02f));
    }

    private void Update()
    {
        // Plants recover in daylight once they have been left alone for a few seconds.
        if (Time.time - lastBite > 3f && health < 1f)
            health = Mathf.Min(1f, health + (0.004f + 0.012f * growth) * DayNightCycle.Daylight * Time.deltaTime);

        Nectar = Mathf.Min(1f, Nectar + (0.005f + 0.01f * growth) * health * DayNightCycle.Daylight * Time.deltaTime);
        Distress = Mathf.MoveTowards(Distress, 0f, Distress * 0.07f * Time.deltaTime + 0.001f * Time.deltaTime);

        if (grown < 1f) { grown = Mathf.Min(1f, grown + (0.12f + 0.3f * growth) * Time.deltaTime); ApplyScale(); }

        float wilt = Mathf.SmoothStep(0f, 1f, 1f - health);
        shownWilt = shownWilt < 0f ? wilt : Mathf.MoveTowards(shownWilt, wilt, Time.deltaTime * 0.5f);
        block.SetFloat(WiltId, shownWilt);
        block.SetColor(TintId, tint);
        foreach (Renderer r in renderers) if (r != null) r.SetPropertyBlock(block);
    }
}
