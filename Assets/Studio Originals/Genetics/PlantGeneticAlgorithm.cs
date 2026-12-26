using System;
using System.Collections.Generic;

public enum ParentChoice { Random, BestLooking, BestGenes }

public sealed class Candidate
{
    public const double EnvironmentNoise = 0.07;

    public readonly Genome genome;
    public readonly float[] visible = new float[Genome.TraitCount];
    public FlowerShape shape;
    public int generation = 1;
    public string mother, father;
    public float health = 1f;

    public Candidate(Genome genome, Random random)
    {
        this.genome = genome;
        for (int t = 0; t < visible.Length; t++)
            visible[t] = (float)Math.Max(0.0, Math.Min(1.0, genome.Value((Trait)t) + EnvironmentNoise * Normal(random)));
    }

    private static double Normal(Random random) =>
        Math.Sqrt(-2.0 * Math.Log(1.0 - random.NextDouble())) * Math.Cos(2.0 * Math.PI * random.NextDouble());
}

[Serializable]
public sealed class BreedingGoal
{
    public float growth = 1f, resistance = 1f, size = 0.5f;

    public float Score(Func<Trait, float> value) =>
        (growth * value(Trait.Growth) + resistance * value(Trait.Resistance) + size * value(Trait.Size))
        / Math.Max(0.0001f, growth + resistance + size);
}

public static class PlantGeneticAlgorithm
{
    public const int TournamentSize = 3;

    public static float Fitness(Candidate plant, BreedingGoal goal, ParentChoice choice)
    {
        float score = choice == ParentChoice.BestGenes
            ? goal.Score(plant.genome.Value)
            : goal.Score(t => plant.visible[(int)t]);
        return score * (0.4f + 0.6f * plant.health);
    }

    public static int PickParent(float[] fitness, ParentChoice choice, Random random, int not = -1)
    {
        int rounds = choice == ParentChoice.Random ? 1 : TournamentSize, best = -1;
        for (int i = 0; i < rounds; i++)
        {
            int rival;
            do rival = random.Next(fitness.Length); while (rival == not);
            if (best < 0 || fitness[rival] > fitness[best]) best = rival;
        }
        return best;
    }

    public static List<Candidate> NextGeneration(IReadOnlyList<Candidate> parents, BreedingGoal goal, ParentChoice choice, Random random)
    {
        if (parents.Count < 2) throw new ArgumentException("Breeding needs at least two plants.");
        var fitness = new float[parents.Count];
        for (int i = 0; i < fitness.Length; i++) fitness[i] = Fitness(parents[i], goal, choice);

        var children = new List<Candidate>(parents.Count);
        while (children.Count < parents.Count)
        {
            int mother = PickParent(fitness, choice, random);
            int father = PickParent(fitness, choice, random, mother);
            children.Add(Breed(parents[mother], parents[father], random));
        }
        return children;
    }

    public static Candidate Breed(Candidate mother, Candidate father, Random random) =>
        new Candidate(Genome.Cross(mother.genome, father.genome, random), random)
        {
            generation = Math.Max(mother.generation, father.generation) + 1,
            shape = mother.shape != null && father.shape != null ? FlowerShape.Cross(mother.shape, father.shape, random) : null
        };

    public static Spread[] Predict(Candidate mother, Candidate father, Random random, int tries = 200)
    {
        var result = new Spread[Genome.TraitCount];
        for (int t = 0; t < result.Length; t++) result[t].low = 1f;
        for (int i = 0; i < tries; i++)
        {
            var child = new Candidate(Genome.Cross(mother.genome, father.genome, random), random);
            for (int t = 0; t < result.Length; t++)
            {
                result[t].low = Math.Min(result[t].low, child.visible[t]);
                result[t].high = Math.Max(result[t].high, child.visible[t]);
                result[t].average += child.visible[t] / tries;
            }
        }
        return result;
    }

    public static float AverageScore(IReadOnlyList<Candidate> plants, BreedingGoal goal)
    {
        float sum = 0f;
        foreach (Candidate plant in plants) sum += goal.Score(plant.genome.Value);
        return plants.Count > 0 ? sum / plants.Count : 0f;
    }

    public static float Diversity(IReadOnlyList<Candidate> plants)
    {
        if (plants.Count == 0) return 0f;
        float sum = 0f;
        for (int gene = 0; gene < Genome.GeneCount; gene++)
        {
            float p = 0f;
            foreach (Candidate plant in plants) p += plant.genome.StrongCopies(gene);
            p /= 2f * plants.Count;
            sum += 2f * p * (1f - p);
        }
        return sum / Genome.GeneCount;
    }

    public struct Spread { public float low, average, high; }
    public struct Result { public float startScore, endScore, startDiversity, endDiversity; }

    public static Result Experiment(ParentChoice choice, BreedingGoal goal, int plants = 48, int generations = 20, int repeats = 10, int seed = 1)
    {
        var total = new Result();
        for (int r = 0; r < repeats; r++)
        {
            var random = new Random(seed + r * 1000);
            var garden = new List<Candidate>(plants);
            for (int i = 0; i < plants; i++) garden.Add(new Candidate(Genome.Founder(random), random));
            total.startScore += AverageScore(garden, goal) / repeats;
            total.startDiversity += Diversity(garden) / repeats;
            for (int g = 0; g < generations; g++) garden = NextGeneration(garden, goal, choice, random);
            total.endScore += AverageScore(garden, goal) / repeats;
            total.endDiversity += Diversity(garden) / repeats;
        }
        return total;
    }
}
