using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Pest AI: a finite state machine with context-aware target choice.
///   Searching  -> explore, or follow a food trail left by other ants, until a plant is noticed
///   Detecting  -> stop and collect every plant in range
///   Evaluating -> score each plant and pick the best one
///   Moving     -> follow an A* path to it, re-checking the choice on the way
///   Feeding    -> eat until full, or until the plant is no longer worth it
///   Returning  -> carry the food to the nest and leave a scent trail for the others
///   Fleeing    -> run when a spider or the player gets close (can interrupt any state)
/// Each ant also has a memory (AntMemory) of which plants were good or dangerous.
/// GardenBugMotion moves the body; this class only decides where to go.
/// </summary>
[RequireComponent(typeof(GardenBugMotion))]
public sealed class PestBrain : MonoBehaviour
{
    public enum State { Searching, Detecting, Evaluating, Moving, Feeding, Returning, Fleeing }

    [Serializable]
    public sealed class Weights
    {
        [Tooltip("Strong scent attracts pests.")] public float scent = 1.0f;
        [Tooltip("Weak plants are easier to eat.")] public float weakness = 0.8f;
        [Tooltip("Close plants cost less effort.")] public float nearness = 1.1f;
        [Tooltip("Resistant plants are avoided.")] public float resistance = 1.2f;
        [Tooltip("Plants already being eaten are avoided.")] public float crowding = 0.6f;
        [Tooltip("Plants near a spider are avoided.")] public float danger = 1.5f;
        [Tooltip("Plants this ant remembers as good are preferred, bad ones avoided.")] public float memory = 1.0f;
        [Tooltip("Plants at the end of a food trail are preferred.")] public float trail = 0.6f;
    }

    public Weights weights = new Weights();
    public float senseRadius = 3f, walkSpeed = 0.55f, fleeSpeed = 0.95f, bitePerSecond = 0.045f;
    public float spiderFear = 1.3f, playerFear = 1.4f;
    [Range(0f, 1f)] public float hunger = 0.8f;

    public State Current { get; private set; } = State.Searching;
    public PlantHealth Target { get; private set; }
    public float TargetScore { get; private set; }
    public IReadOnlyList<Vector3> Path => path;
    public AntMemory Memory { get; } = new AntMemory();
    /// <summary>Food being carried home.</summary>
    public float Load { get; private set; }

    private GardenBugMotion body;
    private readonly List<Vector3> path = new List<Vector3>();
    private readonly List<PlantHealth> noticed = new List<PlantHealth>();
    private readonly List<PestGrid.Danger> dangers = new List<PestGrid.Danger>();
    private int waypoint;
    private float timer, recheck, stuckTime, scan, eaten, eatingTime, trailStrength;
    private bool wasCaught;
    private Vector3 heading = Vector3.forward;
    private Vector3 lastPosition;

    private void Awake() { body = GetComponent<GardenBugMotion>(); }

    private void OnEnable()
    {
        hunger = UnityEngine.Random.Range(0.55f, 1f);
        body.driven = true;
        Enter(State.Searching);
    }

    private void OnDisable() { LeaveTarget(); if (body != null) body.driven = false; }

    private void Update()
    {
        GardenEcosystem garden = GardenEcosystem.Instance;
        if (garden == null || garden.Grid == null) return;
        if (body.IsCaught)
        {
            // Eaten by a spider: forget everything. The body reappears at home later.
            if (!wasCaught) { RememberDanger(garden); Load = 0f; }
            wasCaught = true;
            LeaveTarget();
            path.Clear();
            Enter(State.Searching);
            return;
        }
        wasCaught = false;

        float dt = Time.deltaTime;
        timer -= dt;
        hunger = Mathf.Min(1f, hunger + dt * 0.012f);
        if (Current != State.Feeding) Memory.TrackIntake(0f, dt);
        if (Current != State.Fleeing && Threat(out Vector3 threat, 1f))
        {
            RememberDanger(garden);
            StartFleeing(garden, threat);
        }

        switch (Current)
        {
            case State.Searching: Search(garden); break;
            case State.Detecting: if (timer <= 0f) Detect(); break;
            case State.Evaluating: Evaluate(garden); break;
            case State.Moving: Move(garden); break;
            case State.Feeding: Feed(dt); break;
            case State.Returning: Return(garden, dt); break;
            case State.Fleeing: Flee(garden); break;
        }
    }

    private void Enter(State next)
    {
        Current = next;
        timer = next == State.Detecting ? 0.45f : 0f;
        if (next == State.Detecting || next == State.Feeding || next == State.Evaluating) body.driveSpeed = 0f;
    }

    // ------------------------------------------------------------------ states

    private void Search(GardenEcosystem garden)
    {
        if (!Follow(walkSpeed * 0.8f) && timer <= 0f)
        {
            Vector3 goal = NextStep(garden, out float smell);
            Plan(garden, goal);
            // Stop to look around now and then, but keep going on a trail.
            timer = smell > 0.05f ? 0f : UnityEngine.Random.Range(0f, 0.6f);
        }
        scan -= Time.deltaTime;
        if (scan > 0f || hunger < 0.35f) return;
        scan = 0.4f;
        foreach (PlantHealth plant in PlantHealth.All)
            if (plant.health > 0.15f && Flat(plant.Base - body.Position) < senseRadius) { Enter(State.Detecting); return; }
    }

    /// <summary>
    /// Looks at nine directions ahead and picks one by chance. A direction that smells of food gets a
    /// bigger chance: chance = (k + smell)^2 / sum of all (Deneubourg et al., 1990). With no smell all
    /// directions are equal, so the ant simply explores.
    /// </summary>
    private Vector3 NextStep(GardenEcosystem garden, out float smell)
    {
        const int directions = 9;
        const float stepLength = 1.4f, k = 0.15f;
        Vector3 from = body.Position;
        float home = Flat(from - garden.Nest), total = 0f, chosen = 0f;
        Vector3 result = from - heading * stepLength;   // a dead end: turn around
        smell = 0f;
        for (int i = 0; i < directions; i++)
        {
            Vector3 p = from + Quaternion.Euler(0f, (i - directions / 2) * 22.5f, 0f) * heading * stepLength;
            if (!garden.Grid.IsOpen(p)) continue;
            float here = garden.FoodTrail.At(p), away = Flat(p - garden.Nest);
            float chance = (k + here) * (k + here) * (1.05f - garden.Alarm.At(p));
            // A trail has two ends. The food is at the end away from the nest.
            if (here > 0.05f && away < home) chance *= 0.15f;
            if (away > 14f && away > home) chance *= 0.1f;
            total += chance;
            // Roulette wheel: each direction replaces the choice with probability chance / total.
            if (UnityEngine.Random.value * total < chance) { result = p; chosen = here; }
        }
        smell = chosen;
        Vector3 turn = result - from;
        turn.y = 0f;
        heading = turn.normalized;
        return result;
    }

    private void Detect()
    {
        noticed.Clear();
        foreach (PlantHealth plant in PlantHealth.All)
            if (plant.health > 0.15f && Flat(plant.Base - body.Position) < senseRadius) noticed.Add(plant);
        Enter(noticed.Count > 0 ? State.Evaluating : State.Searching);
    }

    private void Evaluate(GardenEcosystem garden)
    {
        CollectDangers();
        PlantHealth best = null;
        float bestScore = float.NegativeInfinity;
        foreach (PlantHealth plant in noticed)
        {
            if (plant == null) continue;
            float score = Score(plant);
            if (score > bestScore) { bestScore = score; best = plant; }
        }
        // A very hungry pest accepts a worse plant.
        if (best == null || bestScore < 0.6f - hunger || !Plan(garden, Beside(best)))
        {
            Enter(State.Searching);
            scan = 1.5f;
            return;
        }
        GoTo(best, bestScore);
    }

    private void GoTo(PlantHealth plant, float score)
    {
        Target = plant;
        TargetScore = score;
        Target.Feeders++;
        recheck = 2.5f;
        eaten = eatingTime = 0f;
        Enter(State.Moving);
    }

    /// <summary>
    /// score = scent + weakness + nearness + memory + trail - resistance - crowding - danger,
    /// each one multiplied by its weight. All go from 0 to 1, except memory, which goes from
    /// -1 (was awful or dangerous) to 1 (was great).
    /// </summary>
    public float Score(PlantHealth plant)
    {
        float distance = Flat(plant.Base - body.Position);
        float danger = 0f;
        foreach (PestGrid.Danger d in dangers) danger = Mathf.Max(danger, 1f - Flat(plant.Base - d.position) / (d.radius * 1.5f));
        GardenEcosystem garden = GardenEcosystem.Instance;
        float trail = 0f;
        if (garden != null)
        {
            trail = garden.FoodTrail.At(plant.Base);
            danger = Mathf.Max(danger, garden.Alarm.At(plant.Base));
        }
        float remembered = (Memory.Expect(plant, Time.time) - AntMemory.Unknown) * 2f;
        int others = plant.Feeders - (plant == Target ? 1 : 0);
        return weights.scent * plant.scent
             + weights.weakness * (1f - plant.health)
             + weights.nearness * (1f - Mathf.Clamp01(distance / senseRadius))
             + weights.memory * remembered
             + weights.trail * trail
             - weights.resistance * plant.resistance
             - weights.crowding * Mathf.Clamp01(others / 3f)
             - weights.danger * Mathf.Clamp01(danger);
    }

    private void Move(GardenEcosystem garden)
    {
        if (Target == null || Target.health <= 0.05f) { LeaveTarget(); Enter(State.Searching); return; }
        recheck -= Time.deltaTime;
        if (recheck <= 0f)
        {
            // Conditions change (a spider moved in, another pest got there first), so think again.
            recheck = 2.5f;
            CollectDangers();
            if (Score(Target) < TargetScore - 0.6f) { LeaveTarget(); Enter(State.Detecting); return; }
            if (!Plan(garden, Beside(Target))) { LeaveTarget(); Enter(State.Searching); return; }
        }
        if (!Follow(walkSpeed)) Enter(Flat(Target.Base - body.Position) < Target.Radius + 0.35f ? State.Feeding : State.Detecting);
        if (Current == State.Detecting) LeaveTarget();
    }

    private void Feed(float dt)
    {
        if (Target == null) { Enter(State.Searching); return; }
        body.driveLook = Target.Base;
        // Pests eat slower at night.
        float bite = bitePerSecond * Mathf.Lerp(0.5f, 1f, DayNightCycle.Daylight) * dt;
        if (bite <= 0f) return;
        float food = Target.Bite(bite);
        hunger = Mathf.Max(0f, hunger - food * 2.2f - dt * 0.004f);
        Load += food;
        eaten += food / bite * dt;
        eatingTime += dt;
        // 1 = the best possible plant. Resistance and damage make it lower.
        float rate = food / bite;
        Memory.TrackIntake(rate, dt);

        bool finished = Target.health <= 0.02f || hunger <= 0.05f;
        if (!finished && (eatingTime < 2f || !Memory.ShouldLeave(rate))) return;
        trailStrength = eaten / eatingTime;
        Memory.Learn(Target, trailStrength, Time.time);
        LeaveTarget();
        if (Load > 0.03f && Plan(GardenEcosystem.Instance, GardenEcosystem.Instance.Nest)) Enter(State.Returning);
        else Enter(State.Searching);
    }

    /// <summary>
    /// Walks home and marks the way. Better food gives a stronger trail, so more ants follow it, and
    /// they make it stronger again. When the food is gone nobody marks it and it fades.
    /// </summary>
    private void Return(GardenEcosystem garden, float dt)
    {
        garden.FoodTrail.Add(body.Position, trailStrength * 1.2f * dt);
        if (Follow(walkSpeed)) return;
        if (Flat(body.Position - garden.Nest) > 0.6f)
        {
            // Pushed off the path: plan again, or give up if there is no way home.
            if (timer <= 0f) { timer = 1f; if (!Plan(garden, garden.Nest)) { Load = 0f; Enter(State.Searching); } }
            return;
        }
        garden.Deliver(Load);
        Load = 0f;
        hunger = Mathf.Max(hunger, 0.6f);   // ready for another trip
        LeaveNest(garden);
    }

    /// <summary>Goes straight back to the best plant it remembers, or starts exploring.</summary>
    private void LeaveNest(GardenEcosystem garden)
    {
        PlantHealth best = null;
        float bestValue = 0.55f;
        foreach (PlantHealth plant in PlantHealth.All)
        {
            float value = Memory.Expect(plant, Time.time);
            if (plant.health > 0.4f && value > bestValue) { bestValue = value; best = plant; }
        }
        CollectDangers();
        if (best != null && Plan(garden, Beside(best))) { GoTo(best, Score(best)); return; }
        Vector2 any = UnityEngine.Random.insideUnitCircle.normalized;
        heading = new Vector3(any.x, 0f, any.y);
        if (heading.sqrMagnitude < 0.5f) heading = Vector3.forward;
        Enter(State.Searching);
    }

    /// <summary>Warns the others with an alarm smell and remembers that this plant was a bad idea.</summary>
    private void RememberDanger(GardenEcosystem garden)
    {
        garden.Alarm.Add(body.Position, 1f);
        if (Target != null) Memory.Learn(Target, 0f, Time.time);
    }

    private void StartFleeing(GardenEcosystem garden, Vector3 threat)
    {
        LeaveTarget();
        CollectDangers();
        // Try a fan of escape directions and keep the one that ends furthest from the threat.
        Vector3 away = body.Position - threat;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = Vector3.right;
        Vector3 best = body.Position;
        float bestDistance = -1f;
        for (int i = -3; i <= 3; i++)
        {
            Vector3 p = body.Position + Quaternion.Euler(0f, i * 30f, 0f) * away.normalized * 3f;
            float d = Flat(p - threat) - Mathf.Abs(i) * 0.05f;
            if (garden.Grid.IsOpen(p) && d > bestDistance) { bestDistance = d; best = p; }
        }
        Enter(State.Fleeing);
        timer = 4f;
        Plan(garden, best);
    }

    private void Flee(GardenEcosystem garden)
    {
        bool running = Follow(fleeSpeed);
        if (!Threat(out Vector3 threat, 1.8f)) 
        {
            path.Clear();
            scan = 1f;
            Enter(Load > 0.03f && Plan(garden, garden.Nest) ? State.Returning : State.Searching);
        }
        else if (!running || timer <= 0f) StartFleeing(garden, threat);
    }

    // ------------------------------------------------------------------ helpers

    private bool Plan(GardenEcosystem garden, Vector3 goal)
    {
        waypoint = 0;
        stuckTime = 0f;
        return garden.Grid.FindPath(body.Position, goal, dangers, path);
    }

    /// <summary>Walks along the path. Returns false when it is finished.</summary>
    private bool Follow(float speed)
    {
        while (waypoint < path.Count && Flat(path[waypoint] - body.Position) < 0.12f) waypoint++;
        if (waypoint >= path.Count) { path.Clear(); body.driveSpeed = 0f; return false; }
        body.driveGoal = path[waypoint];
        body.driveSpeed = speed;
        stuckTime = Flat(body.Position - lastPosition) < 0.02f * Time.deltaTime ? stuckTime + Time.deltaTime : 0f;
        lastPosition = body.Position;
        if (stuckTime > 1.5f) { path.Clear(); return false; }
        return true;
    }

    private Vector3 Beside(PlantHealth plant)
    {
        Vector3 side = body.Position - plant.Base;
        side.y = 0f;
        if (side.sqrMagnitude < 0.001f) side = Vector3.right;
        return plant.Base + side.normalized * (plant.Radius * 0.6f);
    }

    private bool Threat(out Vector3 where, float caution)
    {
        where = default;
        float closest = 1f;
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
        {
            if (bug == null || bug.Species != GardenBugMotion.BugKind.Spider) continue;
            float d = Flat(bug.Position - body.Position) / (spiderFear * caution);
            if (d < closest) { closest = d; where = bug.Position; }
        }
        Transform player = GardenEcosystem.Instance.Player;
        if (player != null)
        {
            float d = Flat(player.position - body.Position) / (playerFear * caution);
            if (d < closest) { closest = d; where = player.position; }
        }
        return closest < 1f;
    }

    private void CollectDangers()
    {
        dangers.Clear();
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
            if (bug != null && bug.Species == GardenBugMotion.BugKind.Spider)
                dangers.Add(new PestGrid.Danger { position = bug.Position, radius = 2.4f, weight = 8f });
        Transform player = GardenEcosystem.Instance.Player;
        if (player != null) dangers.Add(new PestGrid.Danger { position = player.position, radius = 2f, weight = 6f });
    }

    private void LeaveTarget()
    {
        if (Target != null) Target.Feeders = Mathf.Max(0, Target.Feeders - 1);
        Target = null;
        if (body != null) body.driveLook = null;
    }

    private static float Flat(Vector3 v) => Mathf.Sqrt(v.x * v.x + v.z * v.z);

    private void OnDrawGizmosSelected()
    {
        Gizmos.color = Color.yellow;
        for (int i = Mathf.Max(1, waypoint); i < path.Count; i++) Gizmos.DrawLine(path[i - 1] + Vector3.up * 0.1f, path[i] + Vector3.up * 0.1f);
    }
}
