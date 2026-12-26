using UnityEngine;

/// <summary>
/// Caterpillar: eats leaves until it can turn into a butterfly.
///   Eating    -> chew on one plant and grow
///   Hiding    -> keep still while a ladybug or the player is near
///   Crawling  -> walk to a better plant when this one is no longer worth it
///   Chrysalis -> sleep in a cocoon; a butterfly comes out
/// If a ladybug eats it, a new small caterpillar hatches on the first plant.
/// </summary>
public sealed class CaterpillarBrain : InsectBrain
{
    public enum State { Eating, Hiding, Crawling, Chrysalis }
    public float crawlSpeed = 0.13f, bitePerSecond = 0.014f;
    [Tooltip("Food needed before it makes a cocoon.")] public float foodToGrowUp = 0.6f;

    public State Current { get; private set; } = State.Eating;
    public PlantHealth Target { get; private set; }
    /// <summary>0 = just hatched, 1 = ready to make a cocoon.</summary>
    public float Grown => Mathf.Clamp01(eaten / foodToGrowUp);
    public bool Hidden => Current == State.Hiding;

    private float eaten, eatingTime;
    private Vector3 fullSize;
    private GameObject cocoon;

    public override string Thought => Current + (Target != null ? "\n" + Target.Label : "") + $"\ngrown {Grown * 100f:0}%";

    protected override void Awake() { base.Awake(); fullSize = transform.localScale; }

    protected override void Think(GardenEcosystem garden, float dt)
    {
        transform.localScale = fullSize * Mathf.Lerp(0.7f, 1.25f, Grown);
        if (Current == State.Chrysalis) { Current = State.Eating; Target = null; }   // hatched again
        if (Current != State.Hiding && Danger()) { Stop(); Current = State.Hiding; timer = 3f; }
        switch (Current)
        {
            case State.Eating: Eat(garden, dt); break;
            case State.Hiding:
                if (Danger()) timer = 3f;
                if (timer <= 0f) Current = path.Count > 0 ? State.Crawling : State.Eating;
                break;
            case State.Crawling:
                if (Target == null) { Current = State.Eating; break; }
                if (!Follow(crawlSpeed)) { Current = State.Eating; eatingTime = 0f; }
                break;
        }
    }

    private void Eat(GardenEcosystem garden, float dt)
    {
        body.driveSpeed = 0f;
        if (Target == null) Target = BestPlant(1.5f, null);
        if (Target == null) { MoveOn(garden); return; }
        // A new plant after breeding, or it was pushed away: walk back first.
        if (Flat(Target.Base - body.Position) > 1f) { MoveOn(garden); return; }
        float bite = bitePerSecond * dt;
        if (bite <= 0f) return;
        float food = Target.Bite(bite);
        eaten += food;
        eatingTime += dt;
        Memory.TrackIntake(food / bite, dt);
        if (eaten >= foodToGrowUp) { MakeCocoon(); return; }
        if (eatingTime > 10f && (Target.health < 0.2f || Memory.ShouldLeave(food / bite * 1.05f))) MoveOn(garden);
    }

    private void MoveOn(GardenEcosystem garden)
    {
        eatingTime = 0f;
        PlantHealth next = BestPlant(5f, Target);
        if (next == null || !Plan(garden, Beside(next))) return;
        Target = next;
        Current = State.Crawling;
    }

    /// <summary>Healthy, soft (not resistant) and close plants are best.</summary>
    private PlantHealth BestPlant(float range, PlantHealth not)
    {
        PlantHealth best = null;
        float bestScore = float.NegativeInfinity;
        foreach (PlantHealth plant in PlantHealth.All)
        {
            float distance = Flat(plant.Base - body.Position);
            if (plant == not || distance > range || plant.health < 0.3f) continue;
            float score = plant.health - plant.resistance - distance / range;
            if (score > bestScore) { bestScore = score; best = plant; }
        }
        return best;
    }

    private bool Danger()
    {
        GardenBugMotion ladybug = Closest(GardenBugMotion.BugKind.Ladybug, 1.2f);
        return (ladybug != null && ladybug.IsMoving) || PlayerWithin(1f, out _);
    }

    private void MakeCocoon()
    {
        Current = State.Chrysalis;
        cocoon = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        cocoon.name = "Cocoon";
        Destroy(cocoon.GetComponent<Collider>());
        cocoon.transform.position = body.Position + Vector3.up * 0.1f;
        cocoon.transform.localScale = new Vector3(0.09f, 0.11f, 0.09f);
        cocoon.GetComponent<Renderer>().material.color = new Color(0.62f, 0.72f, 0.32f);
        timer = 20f;
        body.Catch(45f);   // hides the caterpillar while it is in the cocoon
    }

    protected override void Caught(GardenEcosystem garden, float dt)
    {
        if (Current == State.Chrysalis)
        {
            if (cocoon == null || timer > 0f) return;
            garden.AddButterfly(cocoon.transform.position);
            Destroy(cocoon);
            cocoon = null;
        }
        else Current = State.Eating;
        // The next caterpillar starts small on the first plant.
        eaten = eatingTime = 0f;
        Target = null;
        path.Clear();
    }
}
