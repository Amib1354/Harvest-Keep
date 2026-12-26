using System;
using System.Collections.Generic;

/// <summary>The five things a plant's genes control.</summary>
public enum Trait { Growth, Resistance, Scent, Size, Colour }

/// <summary>
/// The DNA of one plant: 5 chromosomes with 20 genes each (100 genes), and two copies of everything,
/// one from the mother and one from the father. Each gene is 0 (weak version) or 1 (strong version).
/// Many small genes add up to one trait, which is how height or yield works in real crops.
/// </summary>
public sealed class Genome
{
    public const int Chromosomes = 5, GenesPerChromosome = 20, GeneCount = Chromosomes * GenesPerChromosome;
    public const int TraitCount = 5;
    /// <summary>Average number of crossovers on each chromosome (1 = a chromosome 100 centimorgans long).</summary>
    public const double CrossoversPerChromosome = 1.0;
    /// <summary>Chance that a gene is copied wrongly.</summary>
    public const double MutationRate = 0.002;

    private readonly byte[] fromMother, fromFather;

    // How strongly each gene pushes its trait. The same for every plant.
    private static readonly float[] Effect = new float[GeneCount];
    private static readonly float[] TotalEffect = new float[TraitCount];

    static Genome()
    {
        var random = new Random(2509454);
        for (int gene = 0; gene < GeneCount; gene++)
        {
            Effect[gene] = 0.5f + (float)random.NextDouble();
            TotalEffect[(int)TraitOf(gene)] += Effect[gene];
        }
    }

    public Genome(byte[] fromMother, byte[] fromFather)
    {
        if (fromMother.Length != GeneCount || fromFather.Length != GeneCount) throw new ArgumentException("A genome needs " + GeneCount + " genes.");
        this.fromMother = fromMother;
        this.fromFather = fromFather;
    }

    /// <summary>Genes take turns: growth, resistance, scent, size, colour, growth, ...</summary>
    public static Trait TraitOf(int gene) => (Trait)(gene % TraitCount);

    /// <summary>How many strong copies this plant has of one gene: 0, 1 or 2.</summary>
    public int StrongCopies(int gene) => fromMother[gene] + fromFather[gene];

    /// <summary>
    /// The true genetic value of a trait from 0 to 1: every strong copy adds its effect.
    /// Real breeders have to estimate this number. The game can read it directly.
    /// </summary>
    public float Value(Trait trait)
    {
        float sum = 0f;
        for (int gene = (int)trait; gene < GeneCount; gene += TraitCount) sum += Effect[gene] * StrongCopies(gene);
        return sum / (2f * TotalEffect[(int)trait]);
    }

    /// <summary>A plant for generation 1. Every founder is stronger in some traits and weaker in others.</summary>
    public static Genome Founder(Random random)
    {
        var chance = new double[TraitCount];
        for (int t = 0; t < TraitCount; t++) chance[t] = 0.15 + 0.45 * random.NextDouble();
        chance[(int)Trait.Colour] = 0.1 + 0.8 * random.NextDouble();
        var a = new byte[GeneCount];
        var b = new byte[GeneCount];
        for (int gene = 0; gene < GeneCount; gene++)
        {
            double p = chance[gene % TraitCount];
            a[gene] = (byte)(random.NextDouble() < p ? 1 : 0);
            b[gene] = (byte)(random.NextDouble() < p ? 1 : 0);
        }
        return new Genome(a, b);
    }

    /// <summary>Breeding: one mixed copy from each parent.</summary>
    public static Genome Cross(Genome mother, Genome father, Random random) =>
        new Genome(mother.MakeGamete(random), father.MakeGamete(random));

    /// <summary>
    /// Makes pollen or an egg. On each chromosome we start reading one of the two copies and swap to
    /// the other copy at every crossover point. The number of points is a Poisson random number and
    /// the places are random (Haldane's model, the simple case of the model used in AlphaSimR).
    /// </summary>
    public byte[] MakeGamete(Random random)
    {
        var gamete = new byte[GeneCount];
        var points = new List<double>();
        for (int c = 0; c < Chromosomes; c++)
        {
            points.Clear();
            int crossovers = Poisson(CrossoversPerChromosome, random);
            for (int i = 0; i < crossovers; i++) points.Add(random.NextDouble() * GenesPerChromosome);
            points.Sort();

            bool readMother = random.Next(2) == 0;
            int nextPoint = 0;
            for (int g = 0; g < GenesPerChromosome; g++)
            {
                while (nextPoint < points.Count && points[nextPoint] < g + 0.5) { readMother = !readMother; nextPoint++; }
                int gene = c * GenesPerChromosome + g;
                byte value = readMother ? fromMother[gene] : fromFather[gene];
                if (random.NextDouble() < MutationRate) value = (byte)(1 - value);
                gamete[gene] = value;
            }
        }
        return gamete;
    }

    /// <summary>Knuth's method for a Poisson random number: how many times a random event happens.</summary>
    public static int Poisson(double average, Random random)
    {
        double limit = Math.Exp(-average), product = random.NextDouble();
        int count = 0;
        while (product > limit) { product *= random.NextDouble(); count++; }
        return count;
    }
}
