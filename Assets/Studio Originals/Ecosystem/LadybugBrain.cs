using UnityEngine;

/// <summary>
/// Ladybug: the plants' bodyguard. It hunts caterpillars.
///   Patrolling -> walk from plant to plant
///   Tracking   -> a bitten plant gives off a distress smell; walk to the strongest one
///   Looking    -> search around the plant for a caterpillar
///   Hunting    -> chase it
///   Eating     -> finish the meal
///   Sleeping   -> rest at night
/// It remembers plants where the smell led to nothing (for example, only ants) and trusts them less.
/// </summary>
public sealed class LadybugBrain : InsectBrain
{
    public enum State { Patrolling, Tracking, Looking, Hunting, Eating, Sleeping }
    public float walkSpeed = 0.38f, smellRange = 10f;

    public State Current { get; private set; } = State.Patrolling;
    public PlantHealth Target { get; private set; }
    public int Meals { get; private set; }

    private GardenBugMotion prey;
    private float scan;

    public override string Thought => Current + (Target != null && Current != State.Eating ? "\n" + Target.Label : "") + $"\nhunger {hunger:0.0}";

    protected override void Think(GardenEcosystem garden, float dt)
    {
        hunger = Mathf.Min(1f, hunger + dt * 0.008f);
        if (DayNightCycle.IsNight && Current != State.Eating) { Stop(); prey = null; Current = State.Sleeping; }
        switch (Current)
        {
            case State.Patrolling: Patrol(garden, dt); break;
            case State.Tracking:
                if (Target == null) Current = State.Patrolling;
                else if (!Follow(walkSpeed)) { Current = State.Looking; timer = 2.5f; }
                else if (See()) Current = State.Hunting;
                break;
            case State.Looking: Look(); break;
            case State.Hunting: Hunt(garden); break;
            case State.Eating: Stop(); if (timer <= 0f) Current = State.Patrolling; break;
            case State.Sleeping: if (DayNightCycle.Daylight > 0.3f) Current = State.Patrolling; break;
        }
    }

    private void Patrol(GardenEcosystem garden, float dt)
    {
        if (See()) { Current = State.Hunting; return; }
        scan -= dt;
        if (scan <= 0f)
        {
            scan = 1f;
            PlantHealth smell = StrongestSmell();
            if (smell != null && Plan(garden, Beside(smell))) { Target = smell; Current = State.Tracking; return; }
        }
        if (Follow(walkSpeed * 0.7f) || timer > 0f) return;
        timer = Random.Range(1f, 3f);
        Target = null;
        PlantHealth next = PlantHealth.All.Count > 0 ? PlantHealth.All[Random.Range(0, PlantHealth.All.Count)] : null;
        if (next != null && Flat(next.Base - body.Position) < 5f) Plan(garden, Beside(next));
    }

    /// <summary>smell = how much the plant was bitten x how close it is x how often this plant told the truth.</summary>
    private PlantHealth StrongestSmell()
    {
        PlantHealth best = null;
        float strongest = 0.05f;
        foreach (PlantHealth plant in PlantHealth.All)
        {
            float near = 1f - Flat(plant.Base - body.Position) / smellRange;
            float smell = plant.Distress * near * Memory.Expect(plant, Time.time);
            if (near > 0f && smell > strongest) { strongest = smell; best = plant; }
        }
        return best;
    }

    private void Look()
    {
        if (See()) { Current = State.Hunting; return; }
        if (timer > 0f) return;
        if (Target != null) Memory.Learn(Target, 0f, Time.time);
        Target = null;
        Current = State.Patrolling;
    }

    /// <summary>A caterpillar that keeps still is only seen from very close.</summary>
    private bool See()
    {
        prey = Closest(GardenBugMotion.BugKind.Caterpillar, 1.4f);
        if (prey != null && prey.TryGetComponent(out CaterpillarBrain c) && c.Hidden && Flat(prey.Position - body.Position) > 0.45f) prey = null;
        return prey != null && hunger > 0.15f;
    }

    private void Hunt(GardenEcosystem garden)
    {
        if (prey == null || prey.IsCaught || Flat(prey.Position - body.Position) > 1.8f) { prey = null; Current = State.Looking; timer = 1.5f; return; }
        body.driveGoal = prey.Position;
        body.driveSpeed = walkSpeed * 1.3f;
        if (Flat(prey.Position - body.Position) > 0.22f) return;
        prey.Catch(25f);   // a new caterpillar hatches later
        prey = null;
        Meals++;
        hunger = 0f;
        if (Target != null) Memory.Learn(Target, 1f, Time.time);
        Current = State.Eating;
        timer = 5f;
    }
}
