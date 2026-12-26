using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The part all insect brains share: hunger, memory, and moving on the ground or in the air.
/// Each insect has its own brain class with its own states. GardenBugMotion moves the body.
/// </summary>
[RequireComponent(typeof(GardenBugMotion))]
public abstract class InsectBrain : MonoBehaviour
{
    [Range(0f, 1f)] public float hunger = 0.8f;

    /// <summary>What the insect is doing now, shown when you press G.</summary>
    public abstract string Thought { get; }
    public InsectMemory Memory { get; } = new InsectMemory();

    protected GardenBugMotion body;
    protected readonly List<Vector3> path = new List<Vector3>();
    protected readonly List<PestGrid.Danger> dangers = new List<PestGrid.Danger>();
    protected int waypoint;
    /// <summary>Counts down. Every state uses it for its own waiting time.</summary>
    protected float timer;
    private float stuckTime;
    private Vector3 lastPosition;

    protected virtual void Awake() { body = GetComponent<GardenBugMotion>(); }
    protected virtual void OnEnable() { body.driven = true; }
    protected virtual void OnDisable() { if (body != null) body.driven = false; }

    private void Update()
    {
        GardenEcosystem garden = GardenEcosystem.Instance;
        if (garden == null || garden.Grid == null) return;
        timer -= Time.deltaTime;
        if (body.IsCaught) Caught(garden, Time.deltaTime);
        else Think(garden, Time.deltaTime);
    }

    /// <summary>Runs every frame while the insect is alive.</summary>
    protected abstract void Think(GardenEcosystem garden, float dt);
    /// <summary>Runs every frame while the insect is hidden because something ate it.</summary>
    protected virtual void Caught(GardenEcosystem garden, float dt) { }

    // ------------------------------------------------------------------ walking

    /// <summary>Finds an A* path on the ground. Returns false when there is no way.</summary>
    protected bool Plan(GardenEcosystem garden, Vector3 goal)
    {
        waypoint = 0;
        stuckTime = 0f;
        return garden.Grid.FindPath(body.Position, goal, dangers, path);
    }

    /// <summary>Walks along the path. Returns false when it is finished.</summary>
    protected bool Follow(float speed)
    {
        while (waypoint < path.Count && Flat(path[waypoint] - body.Position) < 0.12f) waypoint++;
        if (waypoint >= path.Count) { Stop(); return false; }
        body.driveGoal = path[waypoint];
        body.driveSpeed = speed;
        stuckTime = Flat(body.Position - lastPosition) < 0.02f * Time.deltaTime ? stuckTime + Time.deltaTime : 0f;
        lastPosition = body.Position;
        if (stuckTime > 1.5f) { path.Clear(); return false; }
        return true;
    }

    protected void Stop() { path.Clear(); body.driveSpeed = 0f; }

    /// <summary>A point next to the stem, on the side the insect comes from.</summary>
    protected Vector3 Beside(PlantHealth plant)
    {
        Vector3 side = body.Position - plant.Base;
        side.y = 0f;
        if (side.sqrMagnitude < 0.001f) side = Vector3.right;
        return plant.Base + side.normalized * (plant.Radius * 0.6f);
    }

    // ------------------------------------------------------------------ flying

    /// <summary>Flies towards a point. Returns true when it has arrived.</summary>
    protected bool FlyTo(Vector3 goal, float speed)
    {
        body.driveGoal = goal;
        body.driveSpeed = speed;
        return (body.Position - goal).sqrMagnitude < 0.2f * 0.2f;
    }

    /// <summary>Lands softly on a point and keeps its wings still.</summary>
    protected void SitOn(Vector3 place) { body.driveGoal = place; body.driveSpeed = 0f; }

    // ------------------------------------------------------------------ looking around

    /// <summary>The closest insect of one kind within range, or null.</summary>
    protected GardenBugMotion Closest(GardenBugMotion.BugKind kind, float range)
    {
        GardenBugMotion best = null;
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
        {
            if (bug == null || bug == body || bug.Species != kind || bug.IsCaught) continue;
            float d = Flat(bug.Position - body.Position);
            if (d < range) { range = d; best = bug; }
        }
        return best;
    }

    protected bool PlayerWithin(float range, out Vector3 where)
    {
        Transform player = GardenEcosystem.Instance.Player;
        where = player != null ? player.position : Vector3.zero;
        return player != null && Flat(where - body.Position) < range;
    }

    /// <summary>Distance on the ground, ignoring height.</summary>
    protected static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        for (int i = Mathf.Max(1, waypoint); i < path.Count; i++) Gizmos.DrawLine(path[i - 1] + Vector3.up * 0.1f, path[i] + Vector3.up * 0.1f);
    }
}
