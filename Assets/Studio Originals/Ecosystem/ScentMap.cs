using System;
using UnityEngine;

public sealed class ScentMap
{
    public readonly float halfLife;
    private const float Half = PestGrid.HalfSize, Cell = PestGrid.CellSize;
    private readonly int size = Mathf.CeilToInt(Half * 2f / Cell);
    private readonly float[] scent;

    public ScentMap(float halfLifeSeconds)
    {
        halfLife = halfLifeSeconds;
        scent = new float[size * size];
    }

    public void Add(Vector3 where, float amount)
    {
        int x = Column(where.x), z = Column(where.z);
        if (Inside(x, z)) scent[z * size + x] = Mathf.Min(1f, scent[z * size + x] + amount);
    }

    public float At(Vector3 where)
    {
        int cx = Column(where.x), cz = Column(where.z);
        float best = 0f;
        for (int z = cz - 1; z <= cz + 1; z++)
            for (int x = cx - 1; x <= cx + 1; x++)
                if (Inside(x, z)) best = Mathf.Max(best, scent[z * size + x] * (x == cx && z == cz ? 1f : 0.5f));
        return best;
    }

    public void Fade(float seconds)
    {
        float keep = Mathf.Pow(0.5f, seconds / halfLife);
        for (int i = 0; i < scent.Length; i++) scent[i] = scent[i] < 0.002f ? 0f : scent[i] * keep;
    }

    public void ForEach(float minimum, Action<Vector3, float> visit)
    {
        for (int i = 0; i < scent.Length; i++)
            if (scent[i] > minimum) visit(new Vector3((i % size + 0.5f) * Cell - Half, 0f, (i / size + 0.5f) * Cell - Half), scent[i]);
    }

    private static int Column(float p) => Mathf.FloorToInt((p + Half) / Cell);
    private bool Inside(int x, int z) => x >= 0 && z >= 0 && x < size && z < size;
}
