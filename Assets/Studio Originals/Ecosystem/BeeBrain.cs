using UnityEngine;

public sealed class BeeBrain : InsectBrain
{
    public enum State { Choosing, Flying, Drinking, Returning, Dancing, Sleeping }
    public float flySpeed = 1.9f, range = 9f;

    public State Current { get; private set; } = State.Choosing;
    public PlantHealth Target { get; private set; }
    public float Load { get; private set; }

    private PlantHealth pollenFrom, bestPlant;
    private string favourite;
    private float drunk, bestReward;
    private bool told;

    public override string Thought => Current + (Current == State.Flying || Current == State.Drinking
        ? (Target != null ? "\n" + Target.Label + (told ? " (told by a dance)" : "") : "") : "") + $"\nnectar {Load:0.0}";

    protected override void Think(GardenEcosystem garden, float dt)
    {
        if (DayNightCycle.IsNight && Current != State.Sleeping && Current != State.Returning) Current = State.Returning;
        switch (Current)
        {
            case State.Choosing: Choose(garden); break;
            case State.Flying:
                if (Target == null) Current = State.Choosing;
                else if (FlyTo(Target.Flower + Vector3.up * 0.12f, flySpeed)) { Current = State.Drinking; drunk = 0f; timer = 3f; }
                break;
            case State.Drinking: Drink(dt); break;
            case State.Returning: Return(garden); break;
            case State.Dancing: Dance(garden); break;
            case State.Sleeping:
                SitOn(garden.HiveDoor);
                if (DayNightCycle.Daylight > 0.4f) Current = State.Choosing;
                break;
        }
    }

    private void Choose(GardenEcosystem garden)
    {
        PlantHealth best = null;
        float bestScore = float.NegativeInfinity;
        foreach (PlantHealth plant in PlantHealth.All)
        {
            if (plant == Target) continue;
            float distance = Flat(plant.Base - body.Position);
            if (distance > range) continue;
            float score = 1.2f * Memory.Expect(plant, Time.time) + 0.4f * plant.scent - 0.8f * distance / range
                        + (plant.name == favourite ? 0.5f : 0f) + Random.value * 0.3f;
            if (score > bestScore) { bestScore = score; best = plant; }
        }
        told = false;
        Target = best;
        Current = best != null ? State.Flying : State.Returning;
    }

    private void Drink(float dt)
    {
        if (Target == null) { Current = State.Choosing; return; }
        SitOn(Target.Flower);
        float sip = Target.TakeNectar(0.3f * dt);
        drunk += sip;
        Load += sip;
        if (timer > 0f && (sip > 0f || timer > 2.2f)) return;

        Memory.Learn(Target, Mathf.Clamp01(drunk * 1.5f), Time.time);
        favourite = drunk > 0.25f ? Target.name : null;
        if (drunk > bestReward) { bestReward = drunk; bestPlant = Target; }
        bool crossed = pollenFrom != null && pollenFrom != Target && pollenFrom.name == Target.name;
        Target.Pollinate(crossed);
        pollenFrom = Target;
        Current = Load >= 1f ? State.Returning : State.Choosing;
    }

    private void Return(GardenEcosystem garden)
    {
        if (!FlyTo(garden.HiveDoor, flySpeed)) return;
        garden.StoreHoney(Load);
        Load = 0f;
        hunger = 0f;
        if (DayNightCycle.IsNight) { Current = State.Sleeping; return; }
        Current = State.Dancing;
        timer = bestReward > 0.3f ? 3f : 0f;
    }

    private void Dance(GardenEcosystem garden)
    {
        if (timer > 0f)
        {
            float t = Time.time * 5f;
            FlyTo(garden.HiveDoor + new Vector3(Mathf.Sin(t) * 0.2f, 0.05f, Mathf.Sin(t * 2f) * 0.1f), 1f);
            return;
        }
        if (bestReward > 0.3f && bestPlant != null) garden.TellBees(bestPlant, bestReward);
        bestReward = 0f;
        bestPlant = null;
        PlantHealth tip = garden.HearDance();
        if (tip != null) { Target = tip; told = true; Current = State.Flying; }
        else { Target = null; Current = State.Choosing; }
    }
}
