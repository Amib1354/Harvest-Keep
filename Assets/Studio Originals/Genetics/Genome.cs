using System;
using System.Collections.Generic;

public enum Trait { Growth, Resistance, Scent, Size, Colour }

public sealed class Genome
{
    public const int Chromosomes = 5, GenesPerChromosome = 20, GeneCount = Chromosomes * GenesPerChromosome;
    public const int TraitCount = 5;
    public const double CrossoversPerChromosome = 1.0;
    public const double MutationRate = 0.002;

    private readonly byte[] fromMother, fromFather;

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

    public static Trait TraitOf(int gene) => (Trait)(gene % TraitCount);

    public int StrongCopies(int gene) => fromMother[gene] + fromFather[gene];

    public float Value(Trait trait)
    {
        float sum = 0f;
        for (int gene = (int)trait; gene < GeneCount; gene += TraitCount) sum += Effect[gene] * StrongCopies(gene);
        return sum / (2f * TotalEffect[(int)trait]);
    }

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

    public static Genome Cross(Genome mother, Genome father, Random random) =>
        new Genome(mother.MakeGamete(random), father.MakeGamete(random));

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

    public static int Poisson(double average, Random random)
    {
        double limit = Math.Exp(-average), product = random.NextDouble();
        int count = 0;
        while (product > limit) { product *= random.NextDouble(); count++; }
        return count;
    }
}
