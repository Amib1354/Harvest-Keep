using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Connects plants, pests, predators and pollinators. Builds the pathfinding grid, adds new pests over
/// time and shows a small status line. Press G in Play mode to see what each pest is thinking.
/// </summary>
[DefaultExecutionOrder(-50)]
public sealed class GardenEcosystem : MonoBehaviour
{
    public static GardenEcosystem Instance { get; private set; }

    public int maximumPests = 8;
    [Tooltip("Seconds between new pests arriving in daylight.")] public float newPestEvery = 40f;
    public bool showStatus = true;

    public PestGrid Grid { get; private set; }
    public Transform Player { get; private set; }

    private HarvestFirstPersonController player;
    private float spawnTimer;
    private int spawned;
    private bool showThoughts;
    private GUIStyle label;

    private void Awake() { Instance = this; }
    private void OnDestroy() { if (Instance == this) Instance = null; }

    private void Start()
    {
        Grid = new PestGrid();
        player = FindAnyObjectByType<HarvestFirstPersonController>(FindObjectsInactive.Include);
        spawnTimer = newPestEvery;
    }

    private void Update()
    {
        // The player only scares pests while walking around, not in the overview camera.
        Player = player != null && player.isActiveAndEnabled ? player.transform : null;
        if (Keyboard.current != null && Keyboard.current.gKey.wasPressedThisFrame) showThoughts = !showThoughts;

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
        for (int tries = 0; tries < 12; tries++)
        {
            float a = Random.value * Mathf.PI * 2f;
            Vector3 p = new Vector3(Mathf.Cos(a) * 15f, 0f, Mathf.Sin(a) * 15f);
            if (!Grid.IsOpen(p) || !GardenMap.Surface(p.x, p.z, out RaycastHit hit)) continue;
            p.y = hit.point.y + template.FootOffset;
            GardenBugMotion bug = Instantiate(template, p, template.transform.rotation);
            bug.name = "Ant Worker " + (100 + ++spawned);
            return;
        }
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
        GUI.Box(new Rect(width - 264f, 54f, 250f, 28f), $"Healthy plants {healthy}/{PlantHealth.All.Count}   Pests {pests}   G: AI", label);

        Camera cam = Camera.main;
        if (!showThoughts || cam == null) return;
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
        {
            if (bug == null || bug.IsCaught || !bug.TryGetComponent(out PestBrain brain)) continue;
            Vector3 s = cam.WorldToScreenPoint(bug.Position + Vector3.up * 0.25f);
            if (s.z <= 0f) continue;
            string text = brain.Current + (brain.Target != null ? $"\n{brain.Target.name} ({brain.TargetScore:0.0})" : "") + $"\nhunger {brain.hunger:0.0}";
            GUI.Box(new Rect(s.x / scale - 60f, (Screen.height - s.y) / scale - 56f, 120f, 52f), text, label);
        }
    }
}
