using System.Collections.Generic;
using UnityEngine;
using UnityEngine.SceneManagement;

public class GardenBugMotion : MonoBehaviour
{
    public enum BugKind { Auto, Bee, Butterfly, Ant, Ladybug, Spider, Caterpillar }
    public BugKind kind;
    public bool flies, crawlOnFlower;
    public float roamRadius = 1f, moveSpeed = 0.2f, turnSpeed = 3.2f;
    public float hoverBob = 0.12f, facingYawOffset, pauseMin = 0.7f, pauseMax = 2.2f;
    public Transform flowerFocus;
    public float hoverClearance = 0.2f;
    public bool IsMoving { get; private set; }
    public float CrawlPhase { get; private set; }
    protected virtual BugKind DefaultKind => BugKind.Auto;

    private static readonly List<GardenBugMotion> Bugs = new List<GardenBugMotion>();
    private static readonly List<Bounds> Flowers = new List<Bounds>();
    private static readonly HashSet<string> FlowerNames = new HashSet<string>
    {
        "Clover", "Cometsprig", "Crownorchid", "Embercup", "Frostfern", "Iris",
        "Lanternflare", "Moonbell", "Poppy", "Spiralcup", "Sunspoke", "Sweetpea"
    };
    private Vector3 home, pos, goal, flightStart, velocity;
    private Quaternion modelBasis, facing, initialRotation;
    private Vector3 initialScale;
    private float phase, timer, elapsed, duration, caughtTime, huntCooldown;
    private bool ready, travelling;
    private float walkBlend, chaseTime;
    private GardenBugAppearance appearanceLink;
    private Animator animator;
    private Renderer[] renderers;
    private bool[] visible;
    private GardenBugMotion prey;
    private BugKind species;
    // An InsectBrain steers the body through these.
    [System.NonSerialized] public bool driven;
    [System.NonSerialized] public Vector3 driveGoal;
    [System.NonSerialized] public float driveSpeed;
    [System.NonSerialized] public Vector3? driveLook;
    public static IReadOnlyList<GardenBugMotion> AllBugs => Bugs;
    public BugKind Species => species;
    public Vector3 Position => ready ? pos : transform.position;
    public bool IsCaught => caughtTime > 0f;
    public float FootOffset { get; private set; }
    public bool AvailableAnt => ready && species == BugKind.Ant && caughtTime <= 0f;

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
    private static void Clear() { Bugs.Clear(); Flowers.Clear(); }

    [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
    private static void PrepareGarden()
    {
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid()) return;
        Flowers.Clear();
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (FlowerNames.Contains(t.name) && (t.parent == null || t.parent.name != t.name))
                {
                    var rs = t.GetComponentsInChildren<Renderer>(true);
                    if (rs.Length == 0) continue;
                    Bounds b = rs[0].bounds;
                    foreach (var r in rs) b.Encapsulate(r.bounds);
                    Flowers.Add(b);
                    if (t.GetComponentInParent<PlantHealth>() == null) t.gameObject.AddComponent<PlantHealth>();
                }
        foreach (var root in scene.GetRootGameObjects())
        {
            BugKind k = Identify(root.name);
            if (k == BugKind.Auto) continue;
            var motion = root.GetComponent<GardenBugMotion>();
            if (motion == null) motion = root.AddComponent<GardenBugMotion>();
            motion.kind = k;
            motion.Initialize();
            if (GardenEcosystem.Instance != null) AddBrain(root, k);
            if (k == BugKind.Butterfly || k == BugKind.Ladybug || k == BugKind.Ant || k == BugKind.Spider)
            {
                var appearance = root.GetComponent<GardenBugAppearance>();
                if (appearance == null) appearance = root.AddComponent<GardenBugAppearance>();
                appearance.Apply(k);
            }
        }
    }

    private static void AddBrain(GameObject bug, BugKind k)
    {
        if (bug.GetComponent<InsectBrain>() != null) return;
        switch (k)
        {
            case BugKind.Ant: bug.AddComponent<PestBrain>(); break;
            case BugKind.Bee: bug.AddComponent<BeeBrain>(); break;
            case BugKind.Butterfly: bug.AddComponent<ButterflyBrain>(); break;
            case BugKind.Ladybug: bug.AddComponent<LadybugBrain>(); break;
            case BugKind.Spider: bug.AddComponent<SpiderBrain>(); break;
            case BugKind.Caterpillar: bug.AddComponent<CaterpillarBrain>(); break;
        }
    }

    protected virtual void Start() { if (!ready) Initialize(); }
    private void Initialize()
    {
        species = kind != BugKind.Auto ? kind : DefaultKind;
        if (species == BugKind.Auto) species = Identify(name);
        home = pos = goal = transform.position;
        initialRotation = facing = transform.rotation;
        Quaternion yaw = Quaternion.Euler(0f, transform.eulerAngles.y, 0f);
        modelBasis = Quaternion.Inverse(yaw) * initialRotation;
        if (species == BugKind.Butterfly)
        {
            // The butterfly FBX root is the mesh node itself, and its own -90 degree X turn is what
            // stands the model up (Blender Z-up to Unity Y-up). Scene overrides that reset the root
            // to identity leave the wings upright like a sail and the body pointing up or down.
            // Always rebuild the upright pose here so every butterfly flies level, head forward.
            modelBasis = Quaternion.Euler(-90f, 0f, 0f);
            initialRotation = facing = yaw * modelBasis;
            transform.rotation = facing;
        }
        initialScale = transform.localScale;
        phase = Random.Range(0f, 6.28f);
        timer = 0f;
        travelling = false;
        caughtTime = huntCooldown = 0f;
        animator = GetComponentInChildren<Animator>();
        if (animator != null)
        {
            animator.applyRootMotion = false;
            if (species == BugKind.Butterfly) animator.enabled = false;
        }
        renderers = GetComponentsInChildren<Renderer>(true);
        visible = new bool[renderers.Length];
        for (int i = 0; i < renderers.Length; i++) visible[i] = renderers[i].enabled;
        FootOffset = 0f;
        if (renderers.Length > 0)
        {
            Bounds body = renderers[0].bounds;
            foreach (var r in renderers) body.Encapsulate(r.bounds);
            FootOffset = transform.position.y - body.min.y;
        }
        ready = true;
        if (!Bugs.Contains(this)) Bugs.Add(this);
    }

    private void OnDestroy() { Bugs.Remove(this); }

    protected virtual void LateUpdate()
    {
        if (!Application.isPlaying) return;
        if (!ready) Initialize();
        float dt = Time.deltaTime;
        if (caughtTime > 0f)
        {
            caughtTime -= dt;
            if (caughtTime > 0f) return;
            pos = goal = home + Random.insideUnitSphere * 0.15f;
            pos.y = goal.y = home.y;
            for (int i = 0; i < renderers.Length; i++) renderers[i].enabled = visible[i];
        }
        bool flier = species == BugKind.Butterfly || species == BugKind.Bee;
        if (driven && flier) DriveFlight(dt);
        else if (driven) Drive(dt);
        else if (flier) Fly(dt);
        else if (species == BugKind.Spider) Spider(dt);
        else if (species == BugKind.Caterpillar) Caterpillar(dt);
        else Crawl(dt);
        if (species == BugKind.Ant || species == BugKind.Spider || (driven && !flier)) StickToGround(dt);
        transform.position = pos;
        transform.rotation = facing;
        DriveWalkCycle(dt);
    }

    // Tells the bug shader how hard the legs/wings should work, and rocks the spider body
    // a little with each step so it no longer glides along like a toy.
    private void DriveWalkCycle(float dt)
    {
        walkBlend = Mathf.MoveTowards(walkBlend, IsMoving ? 1f : 0f, dt * 3f);
        bool usesPattern = species == BugKind.Butterfly || species == BugKind.Ladybug ||
                           species == BugKind.Ant || species == BugKind.Spider;
        if (usesPattern && appearanceLink == null) appearanceLink = GetComponent<GardenBugAppearance>();
        if (appearanceLink != null) appearanceLink.SetWalk(walkBlend);
        if (species == BugKind.Spider && walkBlend > 0.01f)
            transform.rotation = facing * Quaternion.Euler(0f, 0f, Mathf.Sin(CrawlPhase * 2f) * 3.5f * walkBlend);
    }

    private void Face(Vector3 direction, float dt)
    {
        direction.y = 0f;
        if (direction.sqrMagnitude < 0.000001f) return;
        Quaternion target = Quaternion.LookRotation(direction, Vector3.up) *
            Quaternion.Euler(0f, facingYawOffset, 0f) * modelBasis;
        facing = Quaternion.Slerp(facing, target, Mathf.Clamp01(Mathf.Max(3f, turnSpeed) * dt));
    }

    // Walks towards the point chosen by PestBrain.
    private void Drive(float dt)
    {
        Vector3 delta = driveGoal - pos;
        delta.y = 0f;
        IsMoving = driveSpeed > 0.01f && delta.magnitude > 0.02f;
        if (IsMoving)
        {
            Vector3 dir = delta.normalized;
            Vector3 side = Vector3.Cross(Vector3.up, dir);
            Vector3 step = (dir + side * Mathf.Sin(Time.time * 7f + phase) * 0.12f).normalized;
            pos += step * Mathf.Min(driveSpeed * dt, delta.magnitude);
            Face(step, dt);
            CrawlPhase += dt * 9f;
        }
        else if (driveLook.HasValue) Face(driveLook.Value - pos, dt);
        SetAnimator(IsMoving ? 1f : 0.3f);
    }

    // Flies towards the point chosen by the brain. Speed 0 means: land there and sit still.
    private void DriveFlight(float dt)
    {
        IsMoving = driveSpeed > 0.01f;
        Vector3 goalNow = driveGoal, before = pos;
        if (IsMoving)
        {
            float t = Time.time + phase;
            goalNow.y += Mathf.Sin(t * 5f) * 0.05f;
            // Butterflies do not fly straight.
            if (species == BugKind.Butterfly && (driveGoal - pos).sqrMagnitude > 0.5f)
                goalNow += new Vector3(Mathf.Sin(t * 2.7f), Mathf.Sin(t * 4.1f) * 0.8f + 0.5f, Mathf.Cos(t * 2.3f)) * 0.6f;
        }
        pos = Vector3.SmoothDamp(pos, goalNow, ref velocity, 0.2f, IsMoving ? driveSpeed : 0.5f, dt);
        if ((pos - before).magnitude > 0.12f * dt) Face(pos - before, dt);
        CrawlPhase += dt * 6f;
        SetAnimator(IsMoving ? 1f : 0.1f);
    }

    // Follows hills, bed edges and the path instead of floating at one height.
    private void StickToGround(float dt)
    {
        if (!GardenMap.Surface(pos.x, pos.z, out RaycastHit hit)) return;
        pos.y = Mathf.MoveTowards(pos.y, hit.point.y + FootOffset, dt * 1.5f);
    }

    private void Fly(float dt)
    {
        bool butterfly = species == BugKind.Butterfly;
        if (!travelling)
        {
            timer -= dt;
            bool asleep = DayNightCycle.IsNight;
            if (timer <= 0f && !asleep)
            {
                flightStart = pos;
                goal = NextFlower(pos, butterfly ? 8f : 5f);
                if ((goal - pos).sqrMagnitude < 0.3f)
                    goal = home + new Vector3(Mathf.Cos(phase + Time.time) * 1.4f, 0.3f,
                                             Mathf.Sin(phase + Time.time) * 1.4f);
                elapsed = 0f;
                duration = Mathf.Max(0.55f, Vector3.Distance(pos, goal) / (butterfly ? 1.5f : 2f));
                travelling = true;
            }
        }
        Vector3 desired;
        if (travelling)
        {
            elapsed += dt;
            float t = Mathf.Clamp01(elapsed / duration);
            desired = Vector3.Lerp(flightStart, goal, Mathf.SmoothStep(0f, 1f, t));
            desired.y += Mathf.Sin(t * Mathf.PI) * (butterfly ? 0.65f : 0.3f);
            desired += Vector3.right * Mathf.Sin(t * Mathf.PI) * Mathf.Sin(phase) * 0.28f;
            if (t >= 1f) { travelling = false; timer = Random.Range(0.8f, 2.6f); GardenEcosystem.Pollinate(goal); }
        }
        else
        {
            float t = Time.time * 2.5f + phase;
            // Bees and butterflies settle on their flower and sleep at night.
            float drift = DayNightCycle.IsNight ? 0f : 1f;
            desired = goal + new Vector3(Mathf.Sin(t) * 0.22f, Mathf.Sin(t * 1.5f) * 0.12f,
                                         Mathf.Cos(t) * 0.22f) * drift;
            desired.y -= (1f - drift) * Mathf.Max(0.18f, hoverClearance) * 0.8f;
        }
        Vector3 previous = pos;
        pos = Vector3.SmoothDamp(pos, desired, ref velocity, 0.09f, 5f, dt);
        if ((pos - previous).magnitude > 0.05f * dt) Face(pos - previous, dt);
        IsMoving = travelling || !DayNightCycle.IsNight;
        CrawlPhase += dt * 6f;
    }

    private Vector3 NextFlower(Vector3 from, float range)
    {
        Bounds selected = default;
        int count = 0;
        foreach (Bounds b in Flowers)
        {
            float d = Vector3.Distance(from, b.center);
            if (d < 0.7f || d > range) continue;
            if (Random.Range(0, ++count) == 0) selected = b;
        }
        if (count == 0) return home;
        return new Vector3(selected.center.x, selected.max.y + Mathf.Max(0.18f, hoverClearance), selected.center.z);
    }

    private void Crawl(float dt)
    {
        if (species == BugKind.Ant)
        {
            GardenBugMotion hunter = Nearest(BugKind.Spider, 1.05f);
            if (hunter != null && hunter.huntCooldown <= 0f)
            {
                Vector3 away = pos - hunter.pos;
                away.y = 0f;
                if (away.sqrMagnitude < 0.01f) away = Vector3.right;
                goal = pos + away.normalized * 1.2f;
                goal.y = home.y;
            }
        }
        timer -= dt;
        Vector3 delta = goal - pos;
        delta.y = 0f;
        if (delta.magnitude < 0.025f && timer <= 0f)
        {
            float radius = species == BugKind.Ladybug ? 0.05f : Mathf.Max(1.8f, roamRadius);
            Vector2 offset = Random.insideUnitCircle * radius;
            goal = home + new Vector3(offset.x, 0f, offset.y);
            if (GardenMap.Shore(goal.x, goal.z) < 1.1f) goal = pos;
            timer = 0f;
            delta = goal - pos;
            delta.y = 0f;
        }
        if (delta.magnitude < 0.025f)
        {
            IsMoving = false;
            timer = Random.Range(0.08f, 0.3f);
            SetAnimator(0.3f);
            return;
        }
        float speed = species == BugKind.Ant ? 0.55f : 0.14f;
        if (species == BugKind.Ant && Nearest(BugKind.Spider, 1.05f) != null) speed = 0.85f;
        Vector3 dir = delta.normalized;
        Vector3 side = Vector3.Cross(Vector3.up, dir);
        Vector3 step = (dir + side * Mathf.Sin(Time.time * 7f + phase) * 0.16f).normalized;
        pos += step * Mathf.Min(speed * dt, delta.magnitude);
        if (species != BugKind.Spider && species != BugKind.Ant) pos.y = home.y;
        Face(step, dt);
        IsMoving = true;
        CrawlPhase += dt * 9f;
        SetAnimator(1f);
    }

    private void Spider(float dt)
    {
        huntCooldown -= dt;
        if (prey == null || !prey.AvailableAnt || Vector3.Distance(pos, prey.pos) > 3.2f)
        {
            prey = huntCooldown <= 0f ? Nearest(BugKind.Ant, 2.6f) : null;
            chaseTime = 0f;
        }
        // Give up after a short chase and rest, so ants get time to eat between hunts.
        chaseTime += dt;
        if (prey != null && chaseTime > 5f) { prey = null; huntCooldown = 9f; }
        if (prey == null || huntCooldown > 0f) { Crawl(dt); return; }
        Vector3 delta = prey.pos - pos;
        delta.y = 0f;
        float distance = delta.magnitude;
        if (distance < 0.18f)
        {
            prey.Catch();
            prey = null;
            huntCooldown = 14f;
            IsMoving = false;
            return;
        }
        Vector3 dir = delta.normalized;
        float speed = distance < 0.9f ? 0.98f : 0.38f;
        pos += dir * Mathf.Min(speed * dt, distance);
        Face(dir, dt);
        IsMoving = true;
        CrawlPhase += dt * 8f;
        SetAnimator(1.1f);
    }

    private GardenBugMotion Nearest(BugKind k, float range)
    {
        GardenBugMotion best = null;
        float distance = range * range;
        foreach (var b in Bugs)
        {
            if (b == null || b == this || !b.ready || b.species != k || b.caughtTime > 0f) continue;
            float d = (b.pos - pos).sqrMagnitude;
            if (d < distance) { distance = d; best = b; }
        }
        return best;
    }

    /// <summary>Hides the insect. It comes back at its home after some seconds.</summary>
    public void Catch(float seconds = 6f)
    {
        caughtTime = seconds;
        IsMoving = false;
        foreach (var r in renderers) r.enabled = false;
    }

    private void Caterpillar(float dt)
    {
        timer -= dt;
        if (timer <= 0f && !IsMoving)
        {
            float sign = Vector3.Dot(goal - home, initialRotation * Vector3.forward) > 0f ? -1f : 1f;
            goal = home + initialRotation * Vector3.forward * (sign * 0.025f);
            IsMoving = true;
        }
        if (IsMoving)
        {
            pos = Vector3.MoveTowards(pos, goal, Mathf.Max(0.01f, moveSpeed) * dt);
            CrawlPhase += dt * 5f;
            if ((pos - goal).sqrMagnitude < 0.000001f)
            { IsMoving = false; timer = Random.Range(0.8f, 2f); }
        }
        float stretch = IsMoving ? Mathf.Sin(CrawlPhase) * 0.015f : 0f;
        transform.localScale = Vector3.Scale(initialScale, new Vector3(1f, 1f, 1f + stretch));
        SetAnimator(IsMoving ? 0.7f : 0f);
    }

    private void SetAnimator(float speed) { if (animator != null) animator.speed = speed; }

    public static BugKind Identify(string name)
    {
        string n = name.ToLowerInvariant();
        if (n.Contains("caterpillar")) return BugKind.Caterpillar;
        if (n.Contains("butterfly")) return BugKind.Butterfly;
        if (n.Contains("ladybug")) return BugKind.Ladybug;
        if (n.Contains("spider")) return BugKind.Spider;
        if (n == "bee" || n.StartsWith("bee pollinator")) return BugKind.Bee;
        if (n == "ant" || n.StartsWith("ant worker")) return BugKind.Ant;
        return BugKind.Auto;
    }
}
