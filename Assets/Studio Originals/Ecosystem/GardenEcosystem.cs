using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Connects plants, pests, predators and pollinators. Builds the pathfinding grid, adds new pests over
/// time and looks after the ant nest (food trail and alarm smell) and the bee hive (dances and honey).
/// Press G in Play mode to see what each insect is thinking and where the smells are (green food, red alarm).
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class GardenEcosystem : MonoBehaviour
{
    public static GardenEcosystem Instance { get; private set; }

    public int maximumPests = 8;
    [Tooltip("Seconds between new pests arriving in daylight.")] public float newPestEvery = 40f;
    public bool showStatus = true;
    [Tooltip("Ants carry food here. Moved to the closest free ground when the game starts.")] public Vector3 nestPosition = new Vector3(-2.5f, 0f, 6f);

    public Vector3 Nest { get; private set; }
    public ScentMap FoodTrail { get; private set; }
    public ScentMap Alarm { get; private set; }
    public int Deliveries { get; private set; }

    [Tooltip("Bees live here. Moved to the closest free ground when the game starts.")] public Vector3 hivePosition = new Vector3(0.4f, 0f, 9.5f);
    public int maximumButterflies = 6;
    public Vector3 HiveDoor { get; private set; }
    public float Honey { get; private set; }
    private PlantHealth danceAbout;
    private float danceQuality, danceTime;

    public PestGrid Grid { get; private set; }
    public Transform Player { get; private set; }

    private HarvestFirstPersonController player;
    private float spawnTimer, fadeTimer;
    private int spawned;
    private bool showThoughts;
    private GUIStyle label;

    private void Awake()
    {
        Instance = this;
        // Made here, not above, because this project skips the scene reload when you press Play.
        FoodTrail = new ScentMap(45f);
        Alarm = new ScentMap(8f);
        Deliveries = spawned = 0;
        Honey = 0f;
        danceAbout = null;
        if (GetComponent<GardenGenetics>() == null) gameObject.AddComponent<GardenGenetics>();
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        Grid = new PestGrid();
        player = FindAnyObjectByType<HarvestFirstPersonController>(FindObjectsInactive.Include);
        spawnTimer = newPestEvery;
        BuildNest();
        BuildHive();
    }

    private void BuildNest()
    {
        Nest = Grid.ClosestOpen(nestPosition);
        GameObject mound = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        mound.name = "Ant nest";
        Destroy(mound.GetComponent<Collider>());
        mound.transform.position = Nest;
        mound.transform.localScale = new Vector3(0.9f, 0.35f, 0.9f);
        mound.GetComponent<Renderer>().material.color = new Color(0.33f, 0.2f, 0.11f);
    }

    private void BuildHive()
    {
        // An old-fashioned straw hive: four rings, each smaller than the one below.
        Vector3 ground = Grid.ClosestOpen(hivePosition);
        var hive = new GameObject("Bee hive");
        hive.transform.position = ground;
        for (int i = 0; i < 4; i++) HivePart(hive.transform, new Vector3(0f, 0.12f + i * 0.17f, 0f), new Vector3(0.8f - i * 0.16f, 0.26f, 0.8f - i * 0.16f), new Color(0.86f, 0.64f, 0.27f));
        HivePart(hive.transform, new Vector3(0f, 0.17f, -0.36f), new Vector3(0.16f, 0.14f, 0.1f), new Color(0.2f, 0.12f, 0.06f));
        HiveDoor = ground + new Vector3(0f, 0.3f, -0.55f);
    }

    private static void HivePart(Transform hive, Vector3 at, Vector3 size, Color colour)
    {
        GameObject part = GameObject.CreatePrimitive(PrimitiveType.Sphere);
        Destroy(part.GetComponent<Collider>());
        part.transform.SetParent(hive, false);
        part.transform.localPosition = at;
        part.transform.localScale = size;
        part.GetComponent<Renderer>().material.color = colour;
    }

    public void StoreHoney(float nectar) { Honey += nectar; }

    /// <summary>A bee danced about a good plant. Only the best recent dance is kept.</summary>
    public void TellBees(PlantHealth plant, float quality)
    {
        if (danceAbout != null && Time.time - danceTime < 40f && danceQuality > quality) return;
        danceAbout = plant;
        danceQuality = quality;
        danceTime = Time.time;
    }

    /// <summary>A bee leaving the hive follows a fresh dance with a chance that grows with its quality.</summary>
    public PlantHealth HearDance() =>
        danceAbout != null && Time.time - danceTime < 40f && Random.value < Mathf.Clamp01(danceQuality) ? danceAbout : null;

    /// <summary>A cocoon opened.</summary>
    public void AddButterfly(Vector3 where)
    {
        GardenBugMotion template = null;
        int count = 0;
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
            if (bug != null && bug.Species == GardenBugMotion.BugKind.Butterfly) { template = bug; count++; }
        if (template == null || count >= maximumButterflies) return;
        Instantiate(template, where, template.transform.rotation).name = "Butterfly from cocoon " + (count + 1);
    }

    /// <summary>An ant brought food home. Well-fed colonies raise the next worker sooner.</summary>
    public void Deliver(float food)
    {
        Deliveries++;
        spawnTimer -= food * 20f;
    }

    private void Update()
    {
        // The player only scares pests while walking around, not in the overview camera.
        Player = player != null && player.isActiveAndEnabled ? player.transform : null;
        if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame) showThoughts = !showThoughts;

        fadeTimer += Time.deltaTime;
        if (fadeTimer > 0.25f) { FoodTrail.Fade(fadeTimer); Alarm.Fade(fadeTimer); fadeTimer = 0f; }

        spawnTimer -= Time.deltaTime * Mathf.Lerp(0.3f, 1f, DayNightCycle.Daylight);
        if (spawnTimer <= 0f) { spawnTimer = newPestEvery; SpawnPest(); }
    }

    private void SpawnPest()
    {
        GardenBugMotion template = null;
        int count = 0;
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
            if (bug != null && bug.Species == GardenBugMotion.BugKind.Ant) { template = bug; count++; }
        if (template == null || template.IsCaught || count >= maximumPests) return;
        // New workers come out of the nest.
        Vector3 p = Nest + Vector3.up * template.FootOffset;
        GardenBugMotion worker = Instantiate(template, p, template.transform.rotation);
        worker.name = "Ant Worker " + (100 + ++spawned);
    }

    /// <summary>Called when a bee or butterfly reaches a flower.</summary>
    public static void Pollinate(Vector3 where)
    {
        PlantHealth best = null;
        float closest = 0.8f * 0.8f;
        foreach (PlantHealth plant in PlantHealth.All)
        {
            float x = plant.Base.x - where.x, z = plant.Base.z - where.z, d = x * x + z * z;
            if (d < closest) { closest = d; best = plant; }
        }
        if (best != null) best.Pollinate(false);
    }

    private void OnGUI()
    {
        if (!showStatus || BreedingMenu.IsOpen) return;
        if (label == null) label = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
        float scale = Mathf.Max(1f, Screen.height / 900f), width = Screen.width / scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        int healthy = 0, pests = 0;
        foreach (PlantHealth plant in PlantHealth.All) if (plant.health > 0.6f) healthy++;
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
            if (bug != null && bug.Species == GardenBugMotion.BugKind.Ant && !bug.IsCaught) pests++;
        GUI.Box(new Rect(width - 394f, 54f, 380f, 28f), $"Healthy plants {healthy}/{PlantHealth.All.Count}   Ants {pests}   Food trips {Deliveries}   Honey {Honey:0}   G: AI", label);

        Camera cam = Camera.main;
        if (!showThoughts || cam == null) return;
        if (Event.current.type == EventType.Repaint)
        {
            DrawScent(FoodTrail, new Color(0.3f, 1f, 0.35f), cam, scale);
            DrawScent(Alarm, new Color(1f, 0.25f, 0.2f), cam, scale);
            GUI.color = Color.white;
        }
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
        {
            if (bug == null || bug.IsCaught || !bug.TryGetComponent(out InsectBrain brain)) continue;
            Vector3 s = cam.WorldToScreenPoint(bug.Position + Vector3.up * 0.25f);
            if (s.z <= 0f) continue;
            GUI.Box(new Rect(s.x / scale - 66f, (Screen.height - s.y) / scale - 70f, 132f, 66f), bug.Species + ": " + brain.Thought, label);
        }
    }

    // One dot per smelly grid cell, clearer where the smell is stronger.
    private void DrawScent(ScentMap map, Color colour, Camera cam, float scale)
    {
        map.ForEach(0.03f, (p, strength) =>
        {
            p.y = Grid.HeightAt(p) + 0.03f;
            Vector3 s = cam.WorldToScreenPoint(p);
            if (s.z <= 0f) return;
            colour.a = 0.25f + 0.75f * strength;
            GUI.color = colour;
            GUI.DrawTexture(new Rect(s.x / scale - 2.5f, (Screen.height - s.y) / scale - 2.5f, 5f, 5f), Texture2D.whiteTexture);
        });
    }
}
