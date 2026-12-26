using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// What one insect has learned. For each plant (or kind of flower) it remembers how good the meal was (0 = awful, 1 = great).
/// An unknown plant counts as 0.5. Old memories slowly fade back to 0.5.
/// </summary>
public sealed class InsectMemory
{
    public const float Unknown = 0.5f;
    public float learningRate = 0.5f, halfLife = 90f;

    private struct Entry { public float value, time; }
    private readonly Dictionary<object, Entry> plants = new Dictionary<object, Entry>();

    /// <summary>The insect's average food per second over about the last 45 seconds, walking time included.</summary>
    public float AverageIntake { get; private set; }

    /// <summary>
    /// Learning from surprise (Rescorla-Wagner rule):
    /// new value = old value + learning rate x (what happened - what was expected).
    /// </summary>
    public void Learn(object plant, float reward, float now)
    {
        float expected = Expect(plant, now);
        plants[plant] = new Entry { value = expected + learningRate * (reward - expected), time = now };
    }

    public float Expect(object plant, float now)
    {
        if (plant == null || !plants.TryGetValue(plant, out Entry e)) return Unknown;
        return Unknown + (e.value - Unknown) * Mathf.Pow(0.5f, (now - e.time) / halfLife);
    }

    public void TrackIntake(float foodPerSecond, float dt) =>
        AverageIntake += (foodPerSecond - AverageIntake) * (1f - Mathf.Exp(-dt / 45f));

    /// <summary>
    /// The marginal value theorem (Charnov, 1976): leave a plant when it now feeds you slower than
    /// your average over the whole trip, because looking elsewhere is then the better deal.
    /// </summary>
    public bool ShouldLeave(float foodPerSecondNow) => foodPerSecondNow < AverageIntake;

    public void Clear() { plants.Clear(); }
}
