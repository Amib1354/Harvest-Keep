using UnityEngine;

/// <summary>
/// Butterfly: drinks nectar only for itself and has no home.
///   Basking    -> warm up in the morning sun before it can fly
///   Fluttering -> fly to the next flower
///   Drinking   -> sip nectar and learn which kind of flower is good
///   Fleeing    -> fly up and away from the player or a spider
///   Sleeping   -> sit still on a flower at night
/// It is born liking one kind of flower. Experience can change that taste.
/// </summary>
public sealed class ButterflyBrain : InsectBrain
{
    public enum State { Basking, Fluttering, Drinking, Fleeing, Sleeping }
    public float flySpeed = 1.3f, range = 8f;

    public State Current { get; private set; } = State.Fluttering;
    public PlantHealth Target { get; private set; }

    private float drunk;
    private bool hasTaste;
    private Vector3 escape;

    public override string Thought => Current + (Target != null && Current != State.Fleeing ? "\n" + Target.Label : "") + $"\nhunger {hunger:0.0}";

    protected override void Think(GardenEcosystem garden, float dt)
    {
        hunger = Mathf.Min(1f, hunger + dt * 0.01f);
        if (!hasTaste && PlantHealth.All.Count > 0)
        {
            hasTaste = true;
            Memory.halfLife = 240f;
            Memory.Learn(PlantHealth.All[Random.Range(0, PlantHealth.All.Count)].name, 1f, Time.time);
        }
        if (Current != State.Fleeing && Scared(out Vector3 threat))
        {
            Vector3 away = body.Position - threat;
            away.y = 0f;
            escape = body.Position + (away.sqrMagnitude < 0.01f ? Vector3.right : away.normalized) * 3f;
            escape.x = Mathf.Clamp(escape.x, -14f, 14f);
            escape.z = Mathf.Clamp(escape.z, -14f, 14f);
            escape.y = 2.8f;
            // This kind of flower was a bad experience.
            if (Target != null) Memory.Learn(Target.name, 0.2f, Time.time);
            Target = null;
            Current = State.Fleeing;
            timer = 4f;
        }
        switch (Current)
        {
            case State.Fluttering: Flutter(); break;
            case State.Drinking: Drink(dt); break;
            case State.Fleeing: if (FlyTo(escape, flySpeed * 1.8f) || timer <= 0f) Current = State.Fluttering; break;
            case State.Sleeping:
                if (Target != null) SitOn(Target.Flower);
                // Cold in the morning: it needs some sun first.
                if (DayNightCycle.Daylight > 0.25f) { Current = State.Basking; timer = 8f; }
                break;
            case State.Basking: if (timer <= 0f) Current = State.Fluttering; break;
        }
    }

    private void Flutter()
    {
        if (Target == null) Target = Choose();
        if (Target == null) { FlyTo(new Vector3(0f, 1.8f, 4f), flySpeed); return; }
        if (!FlyTo(Target.Flower + Vector3.up * 0.1f, flySpeed)) return;
        drunk = 0f;
        timer = Random.Range(2.5f, 5f);
        Current = DayNightCycle.IsNight ? State.Sleeping : State.Drinking;
    }

    private void Drink(float dt)
    {
        if (Target == null) { Current = State.Fluttering; return; }
        SitOn(Target.Flower);
        float sip = Target.TakeNectar(0.12f * dt);
        drunk += sip;
        hunger = Mathf.Max(0f, hunger - sip);
        if (timer > 0f) return;
        Memory.Learn(Target.name, Mathf.Clamp01(drunk * 3f), Time.time);
        Target.Pollinate(false);
        // At night it stays where it is.
        if (DayNightCycle.IsNight) { Current = State.Sleeping; return; }
        Target = Choose();
        Current = State.Fluttering;
    }

    private PlantHealth Choose()
    {
        PlantHealth best = null;
        float bestScore = float.NegativeInfinity;
        foreach (PlantHealth plant in PlantHealth.All)
        {
            float distance = Flat(plant.Base - body.Position);
            if (plant == Target || distance > range) continue;
            float score = 1.5f * Memory.Expect(plant.name, Time.time) + 0.3f * plant.scent - 0.7f * distance / range + Random.value * 0.6f;
            if (score > bestScore) { bestScore = score; best = plant; }
        }
        return best;
    }

    private bool Scared(out Vector3 threat)
    {
        if (PlayerWithin(1.5f, out threat)) return true;
        GardenBugMotion spider = Closest(GardenBugMotion.BugKind.Spider, 0.8f);
        if (spider == null || !spider.IsMoving) return false;
        threat = spider.Position;
        return true;
    }
}
