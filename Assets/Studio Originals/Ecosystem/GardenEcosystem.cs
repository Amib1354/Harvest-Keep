using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Connects plants, pests, predators and pollinators. Builds the pathfinding grid, adds new pests over
/// time and looks after the ant colony: its nest, its food trail and its alarm smell.
/// Press G in Play mode to see what each ant is thinking and where the smells are (green food, red alarm).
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
        if (GetComponent<GardenGenetics>() == null) gameObject.AddComponent<GardenGenetics>();
    }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        Grid = new PestGrid();
        player = FindAnyObjectByType<HarvestFirstPersonController>(FindObjectsInactive.Include);
        spawnTimer = newPestEvery;
        BuildNest();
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
        if (best != null) best.Pollinate();
    }

    private void OnGUI()
    {
        if (!showStatus) return;
        if (label == null) label = new GUIStyle(GUI.skin.box) { alignment = TextAnchor.MiddleCenter, fontSize = 12 };
        float scale = Mathf.Max(1f, Screen.height / 900f), width = Screen.width / scale;
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        int healthy = 0, pests = 0;
        foreach (PlantHealth plant in PlantHealth.All) if (plant.health > 0.6f) healthy++;
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
            if (bug != null && bug.Species == GardenBugMotion.BugKind.Ant && !bug.IsCaught) pests++;
        GUI.Box(new Rect(width - 344f, 54f, 330f, 28f), $"Healthy plants {healthy}/{PlantHealth.All.Count}   Ants {pests}   Food trips {Deliveries}   G: AI", label);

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
            if (bug == null || bug.IsCaught || !bug.TryGetComponent(out PestBrain brain)) continue;
            Vector3 s = cam.WorldToScreenPoint(bug.Position + Vector3.up * 0.25f);
            if (s.z <= 0f) continue;
            string text = brain.Current + (brain.Target != null ? $"\n{brain.Target.name} ({brain.TargetScore:0.0})" : "") + $"\nhunger {brain.hunger:0.0}";
            GUI.Box(new Rect(s.x / scale - 60f, (Screen.height - s.y) / scale - 56f, 120f, 52f), text, label);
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
