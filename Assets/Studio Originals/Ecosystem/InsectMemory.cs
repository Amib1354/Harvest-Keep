using System.Collections.Generic;
using UnityEngine;

public sealed class InsectMemory
{
    public const float Unknown = 0.5f;
    public float learningRate = 0.5f, halfLife = 90f;

    private struct Entry { public float value, time; }
    private readonly Dictionary<object, Entry> plants = new Dictionary<object, Entry>();

    public float AverageIntake { get; private set; }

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

    public bool ShouldLeave(float foodPerSecondNow) => foodPerSecondNow < AverageIntake;

    public void Clear() { plants.Clear(); }
}
