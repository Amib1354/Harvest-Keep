using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

/// <summary>
/// Builds the 3D model of a flower from its shape genes: stem, leaves, petals and centre.
/// Nothing is copied from the hand-made flowers, so every child plant is a new model.
/// Colours are stored in the corners of the mesh, as the Harvest/Foliage shader expects:
/// RGB = colour, A = how far the wind moves it, UV.x = glow at night.
/// </summary>
public sealed class FlowerModel
{
    private readonly List<Vector3> points = new List<Vector3>();
    private readonly List<Color> colours = new List<Color>();
    private readonly List<Vector2> glow = new List<Vector2>();
    private readonly List<int> triangles = new List<int>();
    private readonly FlowerShape shape;
    private readonly System.Random random;
    private readonly float height;
    private readonly Color green, darkGreen;
    private readonly Vector3 bend;

    /// <summary>A new mesh, standing on the ground at 0,0,0. Destroy it when the plant is gone.</summary>
    public static Mesh Build(FlowerShape shape) => new FlowerModel(shape).Finish();

    private FlowerModel(FlowerShape shape)
    {
        this.shape = shape;
        random = new System.Random(shape.detail);
        height = Mathf.Lerp(0.6f, 1.1f, shape[Look.Height]);
        green = Color.HSVToRGB(Mathf.Lerp(0.23f, 0.45f, shape[Look.LeafColour]), 0.66f, 0.5f);
        darkGreen = green * 0.72f;
        float side = (float)random.NextDouble() * Mathf.PI * 2f;
        bend = new Vector3(Mathf.Cos(side), 0f, Mathf.Sin(side)) * shape[Look.Bend] * 0.3f * height;

        Tube(Stem, 0f, 1f, 0.023f, 0.014f, 10);
        AddLeaves();
        AddHeads();
    }

    // ------------------------------------------------------------------ parts of the plant

    /// <summary>The middle of the stem: t = 0 at the ground, 1 at the top.</summary>
    private Vector3 Stem(float t) => Vector3.up * (height * t) + bend * (t * t);

    private void AddLeaves()
    {
        int count = Mathf.RoundToInt(Mathf.Lerp(2f, 9f, shape[Look.Leaves]));
        float length = Mathf.Lerp(0.18f, 0.5f, shape[Look.LeafLength]), width = Mathf.Lerp(0.025f, 0.13f, shape[Look.LeafWidth]);
        for (int i = 0; i < count; i++)
        {
            // Turning by the golden angle, as real plants do, keeps leaves out of each other's shade.
            Vector3 outwards = Turn(i * 137.5f + Jitter(15f));
            Vector3 start = Stem(0.03f + 0.45f * i / count);
            float size = 1f - 0.4f * i / count;
            float lean = Mathf.Lerp(65f, 25f, shape[Look.LeafLength]) + Jitter(8f);
            if (shape[Look.Fern] < 0.55f)
            {
                Blade(start, outwards, Vector3.up, length * size, width * size, lean, 55f, 0.35f, 0.25f, 0f, 5, 8,
                    (t, s) => Color.Lerp(darkGreen, green, 0.35f + 0.65f * Mathf.Abs(s)), 0f);
                continue;
            }
            // A fern leaf: a thin rib with small leaves on both sides.
            Vector3 tip = start + (outwards + Vector3.up * 0.55f).normalized * (length * size);
            Vector3 Rib(float t) => Vector3.Lerp(start, tip, t) + Vector3.up * (Mathf.Sin(t * Mathf.PI) * length * 0.16f);
            Tube(Rib, 0f, 1f, 0.006f, 0.003f, 5);
            for (int k = 1; k <= 7; k++)
                for (int sideways = -1; sideways <= 1; sideways += 2)
                {
                    float t = k / 7.5f;
                    Vector3 way = (Vector3.Cross(Vector3.up, outwards) * sideways + outwards * 0.5f).normalized;
                    Blade(Rib(t), way, Vector3.up, length * size * 0.34f * Mathf.Sin(Mathf.PI * (0.2f + 0.75f * t)), 0.012f + width * 0.12f, 80f, 25f, 0.2f, 0.2f, 0f, 3, 4,
                        (u, s) => Color.Lerp(darkGreen, green, u), 0f);
                }
        }
    }

    private void AddHeads()
    {
        int count = 1 + Mathf.RoundToInt(8f * shape[Look.Heads] * shape[Look.Heads]);
        float size = 1f / Mathf.Pow(count, 0.32f), nod = shape[Look.Nod] * 155f;
        if (count == 1) { Head(Stem(1f), Quaternion.AngleAxis(nod * 0.7f, Vector3.Cross(Vector3.up, Forwards())) * Vector3.up, 1f); return; }

        bool spike = shape[Look.Spike] > 0.5f;
        for (int i = 0; i < count; i++)
        {
            float along = i / (count - 1f);
            Vector3 outwards = Turn(i * (spike ? 137.5f : 360f / count) + Jitter(12f));
            Vector3 start = Stem(spike ? Mathf.Lerp(0.5f, 1f, along) : 1f);
            float reach = (spike ? Mathf.Lerp(0.1f, 0.03f, along) : 0.15f + 0.06f * (i % 2)) + 0.07f * size;
            Vector3 end = start + outwards * reach + Vector3.up * (spike ? 0.05f : height * 0.1f + Jitter(0.05f));
            // Hanging flowers sit on an arch.
            Vector3 middle = (start + end) / 2f + Vector3.up * (0.04f + 0.08f * shape[Look.Nod]);
            Vector3 Branch(float t) => Vector3.Lerp(Vector3.Lerp(start, middle, t), Vector3.Lerp(middle, end, t), t);
            Tube(Branch, 0f, 1f, 0.008f, 0.006f, 6);
            Vector3 axis = Quaternion.AngleAxis(Mathf.Max(nod, spike ? 50f : 18f), Vector3.Cross(Vector3.up, outwards)) * Vector3.up;
            Head(end, axis, size * (spike ? Mathf.Lerp(1.1f, 0.65f, along) : 1f));
        }
    }

    /// <summary>One flower: green cup, petals in layers, and the centre.</summary>
    private void Head(Vector3 at, Vector3 axis, float size)
    {
        float cup = shape[Look.Cup], round = shape[Look.RoundTip], pattern = shape[Look.Pattern], ruffle = shape[Look.Ruffle];
        float length = Mathf.Lerp(0.14f, 0.3f, shape[Look.PetalLength]) * size;
        float centre = Mathf.Lerp(0.018f, 0.085f, shape[Look.CentreSize]) * size * Mathf.Lerp(1f, 0.5f, cup);
        int petals = Mathf.RoundToInt(3f + 18f * Mathf.Pow(shape[Look.Petals], 1.6f));
        int layers = 1 + Mathf.RoundToInt(3f * shape[Look.Layers]);
        // Petals may overlap a little, but not cover each other completely.
        float width = Mathf.Min(length * Mathf.Lerp(0.16f, 0.62f, shape[Look.PetalWidth]), Mathf.PI * (centre + length * 0.6f) / petals * 1.5f);
        float open = Mathf.Lerp(88f, 22f, cup), curl = Mathf.Lerp(-55f, 75f, shape[Look.Curl]);
        int across = size > 0.7f ? 7 : 5, along = size > 0.7f ? 9 : 6;

        Color bottom = Petal(shape.BaseColour, 0.82f), top = Petal(shape.TipColour, 0.95f);
        Color Paint(float t, float s)
        {
            Color c = Color.Lerp(bottom, top, Mathf.SmoothStep(0.15f, 0.85f, t));
            float line = pattern * 0.55f * (1f - t) * (Mathf.Abs(s) < 0.2f || Mathf.Abs(Mathf.Abs(s) - 0.66f) < 0.05f ? 1f : 0f);
            float edge = pattern > 0.6f && Mathf.Abs(s) > 0.9f ? 0.35f : 0f;
            return Color.Lerp(Color.Lerp(c, bottom * 0.45f, line), Color.white, edge);
        }

        Quaternion facing = Quaternion.FromToRotation(Vector3.up, axis);
        for (int layer = 0; layer < layers; layer++)
        {
            float inner = layer / (float)layers, layerOpen = Mathf.Max(8f, open * (1f - 0.62f * inner));
            for (int p = 0; p < petals; p++)
            {
                Vector3 outwards = facing * Turn((p + layer * 0.5f) * 360f / petals + Jitter(3f));
                Blade(at + outwards * (centre * (0.75f - 0.35f * inner)) + axis * (centre * 0.5f * inner), outwards, axis,
                    length * (1f - 0.38f * inner) * (1f + Jitter(0.05f)), width * (1f - 0.2f * inner), layerOpen + Jitter(4f), curl,
                    round, 0.35f + 0.5f * cup, ruffle, across, along, Paint, shape[Look.Glow] * 0.35f);
            }
        }

        // Green cup under the petals.
        for (int i = 0; i < 5; i++)
            Blade(at - axis * (0.01f * size), facing * Turn(i * 72f), axis, centre + length * 0.24f, length * 0.09f, Mathf.Min(96f, open + 12f), 0f, 0.1f, 0.3f, 0f, 3, 4, (t, s) => Color.Lerp(darkGreen, green, t), 0f);

        Color middle = shape[Look.CentreColour] < 0.4f
            ? Color.Lerp(new Color(0.16f, 0.09f, 0.08f), new Color(0.55f, 0.28f, 0.08f), shape[Look.CentreColour] / 0.4f)
            : Color.Lerp(new Color(0.98f, 0.76f, 0.16f), new Color(0.82f, 0.92f, 0.5f), (shape[Look.CentreColour] - 0.4f) / 0.6f);
        Dome(at, facing, centre * 1.1f, middle);
        if (layers > 2) return;
        // Thin stamens with a dot of pollen on top.
        for (int i = 0; i < 6; i++)
        {
            Vector3 way = (axis + facing * Turn(i * 60f + 20f) * 0.35f).normalized;
            Vector3 from = at + way * (centre * 0.6f), to = at + way * (centre + length * 0.38f);
            Tube(t => Vector3.Lerp(from, to, t), 0f, 1f, 0.0035f * size, 0.003f * size, 2, middle);
            Dome(to, facing, 0.011f * size, Color.Lerp(middle, new Color(1f, 0.85f, 0.3f), 0.6f), 5, 3);
        }
    }

    /// <summary>A strong petal colour for a colour gene. Pale flowers get more white.</summary>
    private Color Petal(float hue, float brightness) =>
        Color.HSVToRGB(Mathf.Repeat(hue, 1f), Mathf.Lerp(0.9f, 0.3f, shape[Look.Pale]), Mathf.Lerp(brightness, 1f, shape[Look.Pale]));

    // ------------------------------------------------------------------ simple shapes

    /// <summary>
    /// A petal or leaf: a bent sheet. "lean" is its angle from the axis at the start (90 = flat) and
    /// "curl" is how much that angle has changed at the tip.
    /// </summary>
    private void Blade(Vector3 start, Vector3 outwards, Vector3 axis, float length, float width, float lean, float curl, float round,
        float hollow, float ruffle, int across, int along, Func<float, float, Color> paint, float nightGlow)
    {
        int first = points.Count;
        Vector3 sideways = Vector3.Cross(axis, outwards).normalized, middle = start;
        float wave = Jitter(3f);
        for (int j = 0; j < along; j++)
        {
            float t = j / (along - 1f), angle = (lean + curl * t * t) * Mathf.Deg2Rad;
            Vector3 forwards = axis * Mathf.Cos(angle) + outwards * Mathf.Sin(angle), up = axis * Mathf.Sin(angle) - outwards * Mathf.Cos(angle);
            if (j > 0) middle += forwards * (length / (along - 1f));
            // Pointed petals are widest near the middle, round ones near the tip.
            float pointed = Mathf.Pow(Mathf.Max(0f, Mathf.Sin(Mathf.PI * Mathf.Pow(Mathf.Lerp(0.06f, 1f, t), 0.8f))), 1.1f);
            float blunt = Mathf.Pow(Mathf.Lerp(0.07f, 1f, t), 0.75f) * Mathf.Sqrt(Mathf.Max(0f, 1f - Mathf.Pow(t, 5f))) * 1.15f;
            float half = width * Mathf.Max(0.02f, Mathf.Lerp(pointed, blunt, round));
            for (int i = 0; i < across; i++)
            {
                float s = i / (across - 1f) * 2f - 1f;
                float lift = hollow * s * s * half + ruffle * Mathf.Sin(s * 5f + t * 9f + wave) * Mathf.Abs(s) * t * half * 0.45f;
                Add(middle + sideways * (s * half) + up * lift, paint(t, s), nightGlow * t);
            }
        }
        Join(first, across, along);
    }

    private void Tube(Func<float, Vector3> line, float from, float to, float thickStart, float thickEnd, int rings, Color? colour = null)
    {
        const int Sides = 6;
        int first = points.Count;
        for (int j = 0; j < rings; j++)
        {
            float t = Mathf.Lerp(from, to, j / (rings - 1f));
            Vector3 way = (line(Mathf.Min(1f, t + 0.02f)) - line(Mathf.Max(0f, t - 0.02f))).normalized;
            Quaternion turn = Quaternion.FromToRotation(Vector3.up, way);
            for (int i = 0; i <= Sides; i++)
                Add(line(t) + turn * Turn(i * 360f / Sides) * Mathf.Lerp(thickStart, thickEnd, t), colour ?? Color.Lerp(darkGreen, green, t), 0f);
        }
        Join(first, Sides + 1, rings);
    }

    /// <summary>A round, slightly bumpy button.</summary>
    private void Dome(Vector3 at, Quaternion facing, float radius, Color colour, int sides = 12, int rings = 6)
    {
        int first = points.Count;
        for (int j = 0; j < rings; j++)
        {
            float down = Mathf.PI * 0.62f * j / (rings - 1f);
            for (int i = 0; i <= sides; i++)
            {
                bool bump = (i % sides + j) % 2 == 0;
                Vector3 p = Turn(i * 360f / sides) * Mathf.Sin(down) + Vector3.up * (Mathf.Cos(down) * 0.75f);
                Add(at + facing * p * (radius * (bump ? 1.06f : 0.96f)), colour * (bump ? 1f : 0.72f), 0f);
            }
        }
        Join(first, sides + 1, rings);
    }

    private void Add(Vector3 point, Color colour, float nightGlow)
    {
        // The higher a part is, the more the wind moves it.
        colour.a = 0.6f * Mathf.Pow(Mathf.Clamp01(point.y / (height * 1.25f)), 1.5f);
        points.Add(point);
        colours.Add(colour);
        glow.Add(new Vector2(nightGlow, 0f));
    }

    /// <summary>Connects a grid of points with triangles.</summary>
    private void Join(int first, int across, int along)
    {
        for (int j = 0; j < along - 1; j++)
            for (int i = 0; i < across - 1; i++)
            {
                int a = first + j * across + i, b = a + 1, c = a + across, d = c + 1;
                triangles.Add(a); triangles.Add(c); triangles.Add(b);
                triangles.Add(b); triangles.Add(c); triangles.Add(d);
            }
    }

    private Mesh Finish()
    {
        var mesh = new Mesh { name = shape.Kind, indexFormat = points.Count > 65000 ? IndexFormat.UInt32 : IndexFormat.UInt16 };
        mesh.SetVertices(points);
        mesh.SetColors(colours);
        mesh.SetUVs(0, glow);
        mesh.SetTriangles(triangles, 0);
        mesh.RecalculateNormals();
        mesh.RecalculateBounds();
        return mesh;
    }

    private static Vector3 Turn(float degrees) => new Vector3(Mathf.Cos(degrees * Mathf.Deg2Rad), 0f, Mathf.Sin(degrees * Mathf.Deg2Rad));
    /// <summary>Towards the side the stem bends to, or a fixed side for a straight stem.</summary>
    private Vector3 Forwards() => bend.sqrMagnitude > 0.0001f ? bend.normalized : Vector3.back;
    private float Jitter(float amount) => ((float)random.NextDouble() * 2f - 1f) * amount;
}
