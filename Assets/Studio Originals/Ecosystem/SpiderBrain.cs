using UnityEngine;

/// <summary>
/// Spider: waits in a good place and then attacks.
///   Choosing -> compare places nearby; busy ant trails and places where it caught something are best
///   Walking  -> go there
///   Waiting  -> keep perfectly still, because ants only notice a still spider from very close
///   Chasing  -> run at an ant or caterpillar that comes near, and give up after a few seconds
///   Eating   -> finish the meal
/// If nothing comes for a while it learns that the place is bad and moves on.
/// </summary>
public sealed class SpiderBrain : InsectBrain
{
    public enum State { Choosing, Walking, Waiting, Chasing, Eating }
    public float walkSpeed = 0.4f, chaseSpeed = 1.25f, attackRange = 1.3f, territory = 5.5f;

    public State Current { get; private set; } = State.Choosing;
    public int Meals { get; private set; }

    private GardenBugMotion prey;
    private Vector3 home, place;
    private float rest;
    private bool started;

    public override string Thought => Current + (Current == State.Chasing && prey != null ? "\n" + prey.Species : "") + $"\nhunger {hunger:0.0}";

    protected override void Think(GardenEcosystem garden, float dt)
    {
        if (!started) { started = true; home = place = body.Position; Memory.halfLife = 180f; }
        hunger = Mathf.Min(1f, hunger + dt * 0.012f);
        rest -= dt;
        switch (Current)
        {
            case State.Choosing: Choose(garden); break;
            case State.Walking:
                if (Notice()) break;
                if (!Follow(walkSpeed)) { Current = State.Waiting; timer = Random.Range(20f, 35f); }
                break;
            case State.Waiting:
                Stop();
                if (Notice()) break;
                if (timer <= 0f) { Memory.Learn(Cell(place), 0f, Time.time); Current = State.Choosing; }
                break;
            case State.Chasing: Chase(); break;
            case State.Eating: Stop(); if (timer <= 0f) Current = State.Waiting; if (Current == State.Waiting) timer = 25f; break;
        }
    }

    /// <summary>Looks at 16 random places in its territory. score = ant trail + memory - distance.</summary>
    private void Choose(GardenEcosystem garden)
    {
        float bestScore = float.NegativeInfinity;
        for (int i = 0; i < 16; i++)
        {
            Vector2 r = Random.insideUnitCircle * territory;
            Vector3 p = home + new Vector3(r.x, 0f, r.y);
            if (!garden.Grid.IsOpen(p)) continue;
            float score = 1.5f * garden.FoodTrail.At(p) + Memory.Expect(Cell(p), Time.time) - 0.3f * Flat(p - body.Position) / territory;
            if (score > bestScore) { bestScore = score; place = p; }
        }
        if (Plan(garden, place)) Current = State.Walking;
        else { Current = State.Waiting; timer = 5f; }
    }

    private bool Notice()
    {
        if (hunger < 0.3f || rest > 0f) return false;
        prey = Closest(GardenBugMotion.BugKind.Ant, attackRange);
        if (prey == null) prey = Closest(GardenBugMotion.BugKind.Caterpillar, attackRange * 0.6f);
        if (prey == null) return false;
        path.Clear();
        Current = State.Chasing;
        timer = 3.5f;
        return true;
    }

    private void Chase()
    {
        if (prey == null || prey.IsCaught || timer <= 0f || Flat(prey.Position - body.Position) > 3f)
        {
            // Missed. Rest a little, so the ants get some peace too.
            prey = null;
            rest = 8f;
            Current = State.Waiting;
            timer = 15f;
            return;
        }
        body.driveGoal = prey.Position;
        body.driveSpeed = chaseSpeed;
        if (Flat(prey.Position - body.Position) > 0.2f) return;
        prey.Catch(prey.Species == GardenBugMotion.BugKind.Ant ? 6f : 25f);
        prey = null;
        Meals++;
        hunger = 0f;
        Memory.Learn(Cell(body.Position), 1f, Time.time);
        Current = State.Eating;
        timer = 6f;
    }

    /// <summary>Remembers places as squares of 2 x 2 metres.</summary>
    private static Vector2Int Cell(Vector3 p) => new Vector2Int(Mathf.FloorToInt(p.x / 2f), Mathf.FloorToInt(p.z / 2f));
}
