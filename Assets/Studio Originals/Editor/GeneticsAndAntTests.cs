using System;
using System.Collections.Generic;
using System.Linq;
using NUnit.Framework;
using UnityEngine;
using Random = System.Random;

/// <summary>Checks of the breeding maths and the ant logic. Run them in Window > General > Test Runner > EditMode.</summary>
public sealed class GeneticsAndAntTests
{
    private static byte[] Fill(byte value) => Enumerable.Repeat(value, Genome.GeneCount).ToArray();
    private static readonly BreedingGoal Goal = new BreedingGoal();

    [Test]
    public void AllStrongGenesGiveOneAndAllWeakGiveZero()
    {
        foreach (Trait trait in Enum.GetValues(typeof(Trait)))
        {
            Assert.AreEqual(1f, new Genome(Fill(1), Fill(1)).Value(trait), 0.0001f);
            Assert.AreEqual(0f, new Genome(Fill(0), Fill(0)).Value(trait), 0.0001f);
        }
    }

    [Test]
    public void SameSeedGivesTheSameChild()
    {
        Genome mother = Genome.Founder(new Random(1)), father = Genome.Founder(new Random(2));
        Genome a = Genome.Cross(mother, father, new Random(3)), b = Genome.Cross(mother, father, new Random(3));
        for (int g = 0; g < Genome.GeneCount; g++) Assert.AreEqual(a.StrongCopies(g), b.StrongCopies(g));
    }

    [Test]
    public void CrossoverHappensOncePerChromosomeOnAverage()
    {
        // One copy is all 1 and the other all 0, so every change along a chromosome is a visible swap.
        var plant = new Genome(Fill(1), Fill(0));
        var random = new Random(4);
        int swaps = 0;
        double ones = 0;
        const int runs = 4000;
        for (int r = 0; r < runs; r++)
        {
            byte[] gamete = plant.MakeGamete(random);
            ones += gamete.Average(v => (double)v);
            for (int g = 1; g < Genome.GeneCount; g++)
                if (g % Genome.GenesPerChromosome != 0 && gamete[g] != gamete[g - 1]) swaps++;
        }
        // Haldane: neighbours 1/20 of a chromosome apart differ with chance (1 - e^(-2/20)) / 2, plus mutations.
        double r1 = (1 - Math.Exp(-2.0 / Genome.GenesPerChromosome)) / 2, m = 2 * Genome.MutationRate;
        double expected = Genome.Chromosomes * (Genome.GenesPerChromosome - 1) * (r1 + m * (1 - 2 * r1));
        Assert.AreEqual(expected, swaps / (double)runs, expected * 0.05);
        Assert.AreEqual(0.5, ones / runs, 0.02, "Both copies should be used equally often.");
    }

    [Test]
    public void SelectionBeatsRandomBreedingButUsesUpVariety()
    {
        var random = PlantGeneticAlgorithm.Experiment(ParentChoice.Random, Goal);
        var looks = PlantGeneticAlgorithm.Experiment(ParentChoice.BestLooking, Goal);
        var genes = PlantGeneticAlgorithm.Experiment(ParentChoice.BestGenes, Goal);
        TestContext.WriteLine($"start {random.startScore:0.000} variety {random.startDiversity:0.000}");
        foreach (var r in new[] { random, looks, genes }) TestContext.WriteLine($"end {r.endScore:0.000} variety {r.endDiversity:0.000}");
        Assert.AreEqual(random.startScore, random.endScore, 0.05f, "Random breeding should go nowhere on average.");
        Assert.Greater(looks.endScore, random.endScore + 0.15f);
        Assert.Greater(genes.endScore, looks.endScore);
        Assert.Less(genes.endDiversity, random.endDiversity);
    }

    [Test]
    public void GainMatchesTheBreedersEquation()
    {
        // R = h2 x S: gain of the children = heritability x how much better the parents looked.
        var random = new Random(5);
        var goal = new BreedingGoal { growth = 1f, resistance = 0f, size = 0f };
        var plants = new List<Candidate>();
        for (int i = 0; i < 4000; i++) plants.Add(new Candidate(Genome.Founder(random), random));
        float[] g = plants.Select(p => p.genome.Value(Trait.Growth)).ToArray(), seen = plants.Select(p => p.visible[(int)Trait.Growth]).ToArray();
        double h2 = Covariance(g, seen) / Covariance(seen, seen);

        var fitness = plants.Select(p => PlantGeneticAlgorithm.Fitness(p, goal, ParentChoice.BestLooking)).ToArray();
        double parentsSeen = 0, children = 0;
        const int crosses = 8000;
        for (int i = 0; i < crosses; i++)
        {
            int m = PlantGeneticAlgorithm.PickParent(fitness, ParentChoice.BestLooking, random);
            int f = PlantGeneticAlgorithm.PickParent(fitness, ParentChoice.BestLooking, random, m);
            parentsSeen += (seen[m] + seen[f]) / 2.0 / crosses;
            children += Genome.Cross(plants[m].genome, plants[f].genome, random).Value(Trait.Growth) / (double)crosses;
        }
        double gain = children - g.Average(), predicted = h2 * (parentsSeen - seen.Average());
        TestContext.WriteLine($"heritability {h2:0.00}, predicted gain {predicted:0.0000}, measured gain {gain:0.0000}");
        Assert.AreEqual(predicted, gain, predicted * 0.1);
    }

    private static double Covariance(float[] a, float[] b)
    {
        double ma = a.Average(), mb = b.Average(), sum = 0;
        for (int i = 0; i < a.Length; i++) sum += (a[i] - ma) * (b[i] - mb);
        return sum / a.Length;
    }

    [Test]
    public void EatenPlantsHaveLowerFitness()
    {
        var plant = new Candidate(Genome.Founder(new Random(6)), new Random(7));
        float healthy = PlantGeneticAlgorithm.Fitness(plant, Goal, ParentChoice.BestLooking);
        plant.health = 0.2f;
        Assert.Less(PlantGeneticAlgorithm.Fitness(plant, Goal, ParentChoice.BestLooking), healthy);
    }

    [Test]
    public void ScentFadesToHalfAfterOneHalfLife()
    {
        var map = new ScentMap(45f);
        var spot = new Vector3(3f, 0f, -2f);
        map.Add(spot, 0.8f);
        for (int i = 0; i < 180; i++) map.Fade(0.25f);
        Assert.AreEqual(0.4f, map.At(spot), 0.01f);
        Assert.AreEqual(0f, map.At(new Vector3(-10f, 0f, 10f)));
        map.Add(new Vector3(500f, 0f, 0f), 1f);   // outside the garden: ignored, no error
    }

    [Test]
    public void AntsLearnGoodAndBadPlantsAndSlowlyForget()
    {
        var memory = new InsectMemory();
        object good = new object(), bad = new object();
        Assert.AreEqual(InsectMemory.Unknown, memory.Expect(good, 0f));
        for (int i = 0; i < 4; i++) { memory.Learn(good, 1f, 0f); memory.Learn(bad, 0f, 0f); }
        Assert.Greater(memory.Expect(good, 0f), 0.9f);
        Assert.Less(memory.Expect(bad, 0f), 0.1f);
        Assert.AreEqual(InsectMemory.Unknown, memory.Expect(bad, 2000f), 0.01f);
    }

    [Test]
    public void AntsLeaveWhenAPlantFeedsThemSlowerThanTheirAverage()
    {
        var memory = new InsectMemory();
        for (int i = 0; i < 600; i++) memory.TrackIntake(0.5f, 0.1f);
        Assert.IsFalse(memory.ShouldLeave(0.8f));
        Assert.IsTrue(memory.ShouldLeave(0.1f));
    }

    [Test]
    public void ChildrenOfTwoPlantsAreBetweenThemOnAverageButAllDifferent()
    {
        var random = new Random(8);
        var mother = new Candidate(Genome.Founder(random), random) { generation = 2 };
        var father = new Candidate(Genome.Founder(random), random);
        double sum = 0;
        var seen = new HashSet<float>();
        for (int i = 0; i < 2000; i++)
        {
            Candidate child = PlantGeneticAlgorithm.Breed(mother, father, random);
            Assert.AreEqual(3, child.generation);
            sum += child.genome.Value(Trait.Growth) / 2000.0;
            seen.Add(child.genome.Value(Trait.Growth));
        }
        Assert.AreEqual((mother.genome.Value(Trait.Growth) + father.genome.Value(Trait.Growth)) / 2, sum, 0.01);
        Assert.Greater(seen.Count, 100);
    }

    [Test]
    public void PredictionContainsItsAverage()
    {
        var random = new Random(9);
        Candidate a = new Candidate(Genome.Founder(random), random), b = new Candidate(Genome.Founder(random), random);
        foreach (PlantGeneticAlgorithm.Spread s in PlantGeneticAlgorithm.Predict(a, b, random))
        {
            Assert.LessOrEqual(s.low, s.average);
            Assert.GreaterOrEqual(s.high, s.average);
        }
    }

    [Test]
    public void EveryChildLooksDifferentFromBothParentsAndFromItsSiblings()
    {
        var random = new Random(10);
        string[] kinds = { "Embercup", "Moonbell", "Cometsprig", "Sunspoke", "Crownorchid", "Frostfern", "Spiralcup", "Lanternflare", "Poppy", "Clover", "Sweetpea", "Iris" };
        foreach (string a in kinds)
            foreach (string b in kinds)
            {
                FlowerShape mother = FlowerShape.Founder(a, random), father = FlowerShape.Founder(b, random);
                Assert.AreEqual(a, mother.firstName + (mother.firstName == a ? "" : mother.lastName));
                FlowerShape one = FlowerShape.Cross(mother, father, random), two = FlowerShape.Cross(mother, father, random);
                foreach (FlowerShape child in new[] { one, two })
                {
                    Assert.GreaterOrEqual(child.Difference(mother), FlowerShape.SmallestDifference);
                    Assert.GreaterOrEqual(child.Difference(father), FlowerShape.SmallestDifference);
                    CollectionAssert.DoesNotContain(kinds, child.Kind);
                }
                Assert.Greater(one.Difference(two), 0.03f);
            }
    }

    [Test]
    public void NewFlowerModelsAreHealthyMeshes()
    {
        var random = new Random(11);
        FlowerShape a = FlowerShape.Founder("Poppy", random), b = FlowerShape.Founder("Iris", random);
        for (int i = 0; i < 60; i++)
        {
            FlowerShape child = FlowerShape.Cross(a, b, random);
            UnityEngine.Mesh mesh = FlowerModel.Build(child), again = FlowerModel.Build(child);
            CollectionAssert.AreEqual(mesh.vertices, again.vertices, "The same genes must give the same model.");
            foreach (UnityEngine.Vector3 v in mesh.vertices) Assert.IsTrue(float.IsFinite(v.x + v.y + v.z));
            Assert.Less(mesh.vertexCount, 40000);
            Assert.Greater(mesh.bounds.max.y, 0.4f);
            Assert.Less(mesh.bounds.size.magnitude, 3f);
            UnityEngine.Object.DestroyImmediate(mesh);
            UnityEngine.Object.DestroyImmediate(again);
            b = a;
            a = child;
        }
    }
}
