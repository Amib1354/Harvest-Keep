using System;
using System.Collections.Generic;

/// <summary>How the parents of the next generation are chosen.</summary>
public enum ParentChoice { Random, BestLooking, BestGenes }

/// <summary>One plant as the genetic algorithm sees it.</summary>
public sealed class Candidate
{
    /// <summary>Luck of the soil and weather: how far a plant can end up from its genetic value.</summary>
    public const double EnvironmentNoise = 0.07;

    public readonly Genome genome;
    /// <summary>What you can see: the genetic value plus luck.</summary>
    public readonly float[] visible = new float[Genome.TraitCount];
    /// <summary>The genes for its 3D shape. Null in experiments without graphics.</summary>
    public FlowerShape shape;
    /// <summary>1 for the first plants, one more than the older parent for children.</summary>
    public int generation = 1;
    /// <summary>Names of the parents, or null for the first plants.</summary>
    public string mother, father;
    /// <summary>0 = eaten by ants, 1 = untouched.</summary>
    public float health = 1f;

    public Candidate(Genome genome, Random random)
    {
        this.genome = genome;
        for (int t = 0; t < visible.Length; t++)
            visible[t] = (float)Math.Max(0.0, Math.Min(1.0, genome.Value((Trait)t) + EnvironmentNoise * Normal(random)));
    }

    /// <summary>A random number from the bell curve (Box-Muller method).</summary>
    private static double Normal(Random random) =>
        Math.Sqrt(-2.0 * Math.Log(1.0 - random.NextDouble())) * Math.Cos(2.0 * Math.PI * random.NextDouble());
}

/// <summary>What the breeder wants. A bigger number makes a trait more important.</summary>
[Serializable]
public sealed class BreedingGoal
{
    public float growth = 1f, resistance = 1f, size = 0.5f;

    public float Score(Func<Trait, float> value) =>
        (growth * value(Trait.Growth) + resistance * value(Trait.Resistance) + size * value(Trait.Size))
        / Math.Max(0.0001f, growth + resistance + size);
}

/// <summary>
/// The genetic algorithm. One generation is:
///   1. Fitness   - give every plant a score
///   2. Selection - tournament: take 3 random plants, the best one becomes a parent
///   3. Crossover - the child gets a mixed chromosome set from each parent
///   4. Mutation  - a few genes flip by accident
/// No Unity code in here, so it can run thousands of times without graphics.
/// </summary>
public static class PlantGeneticAlgorithm
{
    public const int TournamentSize = 3;

    /// <summary>Step 1. Plants damaged by ants score lower, so the ants also decide who has children.</summary>
    public static float Fitness(Candidate plant, BreedingGoal goal, ParentChoice choice)
    {
        float score = choice == ParentChoice.BestGenes
            ? goal.Score(plant.genome.Value)
            : goal.Score(t => plant.visible[(int)t]);
        return score * (0.4f + 0.6f * plant.health);
    }

    /// <summary>Step 2. Returns the position of the chosen parent. "not" is a plant that may not win.</summary>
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

    /// <summary>Steps 1 to 4 for a whole garden. The new generation has the same number of plants.</summary>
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
            // Steps 3 and 4 happen inside Cross.
            children.Add(Breed(parents[mother], parents[father], random));
        }
        return children;
    }

    /// <summary>One child of two plants. Used by the genetic algorithm and by the breeding menu.</summary>
    public static Candidate Breed(Candidate mother, Candidate father, Random random) =>
        new Candidate(Genome.Cross(mother.genome, father.genome, random), random)
        {
            generation = Math.Max(mother.generation, father.generation) + 1,
            shape = mother.shape != null && father.shape != null ? FlowerShape.Cross(mother.shape, father.shape, random) : null
        };

    /// <summary>Tries many children and reports the lowest, average and highest value of each trait.</summary>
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

    /// <summary>Average true genetic score of a garden, from 0 to 1.</summary>
    public static float AverageScore(IReadOnlyList<Candidate> plants, BreedingGoal goal)
    {
        float sum = 0f;
        foreach (Candidate plant in plants) sum += goal.Score(plant.genome.Value);
        return plants.Count > 0 ? sum / plants.Count : 0f;
    }

    /// <summary>
    /// Genetic variety from 0 (all plants identical) to 0.5: the chance that two random copies of a
    /// gene differ, averaged over all genes (expected heterozygosity, 2pq).
    /// </summary>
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

    /// <summary>
    /// The experiment: breeds many gardens with no graphics and returns the average result.
    /// The same seed gives every way of choosing parents the same starting plants.
    /// </summary>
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
