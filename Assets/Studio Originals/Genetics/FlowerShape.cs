using System;
using System.Collections.Generic;

/// <summary>The genes that decide how a flower looks. All go from 0 to 1.</summary>
public enum Look
{
    Petals, PetalLength, PetalWidth, RoundTip, Cup, Curl, Layers, Ruffle, Pattern, Colour, Pale, Glow,
    CentreSize, CentreColour, Heads, Spike, Nod, Height, Bend, Leaves, LeafLength, LeafWidth, Fern, LeafColour
}

/// <summary>
/// The shape genes of one plant. Like all genes it has two copies, one from the mother and one from the
/// father. A child gets one copy of every gene from each parent. Chance decides how much of each copy
/// shows, and some genes mutate. FlowerModel turns the result into a new 3D model.
/// </summary>
public sealed class FlowerShape
{
    public static readonly int GeneCount = Enum.GetValues(typeof(Look)).Length;
    /// <summary>Chance that a shape gene changes, and how far it can jump. High, so that children look new.</summary>
    public const double MutationRate = 0.25, MutationSize = 0.6;
    /// <summary>A child must differ from both parents by at least this much (average over all genes).</summary>
    public const float SmallestDifference = 0.12f;

    /// <summary>The two halves of the name. A child takes the first half of its mother and the last half of its father.</summary>
    public readonly string firstName, lastName;
    /// <summary>Small random details of the model (leaf angles and so on) always come out the same for one plant.</summary>
    public readonly int detail;

    private readonly float[] fromMother, fromFather, shown;

    private FlowerShape(string firstName, string lastName, float[] fromMother, float[] fromFather, Random random)
    {
        this.firstName = firstName;
        this.lastName = lastName;
        this.fromMother = fromMother;
        this.fromFather = fromFather;
        detail = random.Next();
        shown = new float[GeneCount];
        for (int g = 0; g < GeneCount; g++)
        {
            float share = (float)random.NextDouble();
            shown[g] = fromMother[g] + (fromFather[g] - fromMother[g]) * share;
        }
    }

    /// <summary>What you can see of one gene.</summary>
    public float this[Look gene] => shown[(int)gene];
    /// <summary>The petals show both colour genes: one at the bottom and one at the tip.</summary>
    public float BaseColour => fromMother[(int)Look.Colour];
    public float TipColour => fromFather[(int)Look.Colour];

    /// <summary>Name of this kind of flower, such as "Moonflare" for Moonbell x Lanternflare.</summary>
    public string Kind
    {
        get
        {
            string name = string.Equals(firstName, lastName, StringComparison.OrdinalIgnoreCase) ? firstName : firstName + lastName;
            return Species.ContainsKey(name) ? "New " + name : name;
        }
    }

    public static FlowerShape Cross(FlowerShape mother, FlowerShape father, Random random)
    {
        float[] a = mother.PickCopies(random), b = father.PickCopies(random);
        FlowerShape child;
        // Mutate until the child is clearly different from both parents.
        do
        {
            Mutate(a, random);
            Mutate(b, random);
            child = new FlowerShape(mother.firstName, father.lastName, a, b, random);
        }
        while (child.Difference(mother) < SmallestDifference || child.Difference(father) < SmallestDifference);
        return child;
    }

    private float[] PickCopies(Random random)
    {
        var picked = new float[GeneCount];
        for (int g = 0; g < GeneCount; g++) picked[g] = random.Next(2) == 0 ? fromMother[g] : fromFather[g];
        return picked;
    }

    private static void Mutate(float[] genes, Random random)
    {
        for (int g = 0; g < genes.Length; g++)
            if (random.NextDouble() < MutationRate) genes[g] = Clamp(genes[g] + (float)((random.NextDouble() * 2.0 - 1.0) * MutationSize));
    }

    /// <summary>0 = the same look. The average difference over all genes.</summary>
    public float Difference(FlowerShape other)
    {
        float sum = 0f;
        for (int g = 0; g < GeneCount; g++) sum += Math.Abs(shown[g] - other.shown[g]);
        return sum / GeneCount;
    }

    private static float Clamp(float v) => Math.Max(0f, Math.Min(1f, v));

    // ------------------------------------------------------------------ the twelve hand-made flowers

    /// <summary>
    /// Shape genes for a first-generation flower. The numbers describe the hand-made models.
    /// Every plant differs a little, also between its two copies.
    /// </summary>
    public static FlowerShape Founder(string species, Random random)
    {
        string first = species, last = species.ToLowerInvariant();
        if (Species.TryGetValue(species, out (int split, float[] genes) known) && known.split > 0)
        {
            first = species.Substring(0, known.split);
            last = species.Substring(known.split);
        }
        float[] a = new float[GeneCount], b = new float[GeneCount];
        for (int g = 0; g < GeneCount; g++)
        {
            float typical = known.genes != null ? known.genes[g] : (float)random.NextDouble();
            a[g] = Clamp(typical + (float)(random.NextDouble() - 0.5) * 0.12f);
            b[g] = Clamp(typical + (float)(random.NextDouble() - 0.5) * 0.12f);
        }
        return new FlowerShape(first, last, a, b, random);
    }

    // The order is the same as in the Look list above. "split" is where the name is cut in two.
    private static readonly Dictionary<string, (int split, float[] genes)> Species = new Dictionary<string, (int, float[])>
    {
        //                          Petal Len  Wide Round Cup  Curl Layer Ruff Patt Col  Pale Glow Cent CCol Head Spike Nod High Bend Leaf LLen LWid Fern LCol
        ["Embercup"]     = (5, new[] { .70f, .55f, .40f, .60f, .15f, .40f, .70f, .20f, .30f, .02f, .10f, .20f, .45f, .55f, .00f, .10f, .05f, .70f, .20f, .30f, .45f, .40f, .00f, .40f }),
        ["Moonbell"]     = (4, new[] { .20f, .45f, .65f, .30f, .90f, .75f, .00f, .15f, .30f, .70f, .30f, .60f, .20f, .60f, .60f, .30f, .95f, .75f, .55f, .30f, .45f, .35f, .00f, .45f }),
        ["Cometsprig"]   = (5, new[] { .20f, .40f, .45f, .20f, .10f, .45f, .00f, .05f, .40f, .58f, .30f, .50f, .25f, .60f, .90f, .45f, .15f, .65f, .30f, .40f, .35f, .25f, .10f, .35f }),
        ["Sunspoke"]     = (3, new[] { .80f, .65f, .30f, .10f, .10f, .45f, .40f, .05f, .30f, .13f, .05f, .10f, .95f, .10f, .00f, .10f, .10f, .85f, .25f, .40f, .55f, .60f, .00f, .30f }),
        ["Crownorchid"]  = (5, new[] { .20f, .60f, .85f, .70f, .15f, .50f, .15f, .30f, .75f, .91f, .35f, .20f, .30f, .35f, .35f, .90f, .45f, .80f, .50f, .25f, .70f, .55f, .00f, .50f }),
        ["Frostfern"]    = (5, new[] { .20f, .25f, .50f, .40f, .35f, .55f, .00f, .10f, .20f, .57f, .60f, .80f, .15f, .90f, 1.0f, 1.0f, .30f, .75f, .15f, .90f, .75f, .25f, 1.0f, .80f }),
        ["Spiralcup"]    = (6, new[] { .45f, .50f, .75f, .75f, .55f, .55f, 1.0f, .30f, .25f, .96f, .25f, .10f, .15f, .50f, .00f, .10f, .10f, .65f, .20f, .35f, .45f, .55f, .00f, .45f }),
        ["Lanternflare"] = (7, new[] { .25f, .40f, .70f, .30f, 1.0f, .10f, .00f, .05f, .50f, .06f, .05f, .90f, .20f, .50f, .70f, .30f, 1.0f, .65f, .45f, .45f, .45f, .40f, .00f, .35f }),
        ["Poppy"]        = (0, new[] { .15f, .70f, 1.0f, .80f, .45f, .50f, .10f, .75f, .40f, .00f, .05f, .05f, .45f, .05f, .00f, .10f, .15f, .65f, .40f, .55f, .50f, .25f, .80f, .35f }),
        ["Clover"]       = (0, new[] { .80f, .30f, .35f, .50f, .50f, .40f, 1.0f, .10f, .20f, .85f, .25f, .15f, .10f, .70f, .40f, .20f, .05f, .45f, .25f, .80f, .30f, 1.0f, .00f, .40f }),
        ["Sweetpea"]     = (5, new[] { .15f, .45f, .95f, .85f, .50f, .70f, .20f, .60f, .35f, .89f, .55f, .20f, .10f, .70f, .75f, 1.0f, .45f, .80f, .55f, .50f, .35f, .45f, .10f, .55f }),
        ["Iris"]         = (0, new[] { .10f, .85f, .65f, .45f, .45f, 1.0f, .35f, .40f, .80f, .74f, .10f, .20f, .10f, .50f, .00f, .20f, .05f, .70f, .10f, .55f, 1.0f, .10f, .00f, .60f }),
    };
}
