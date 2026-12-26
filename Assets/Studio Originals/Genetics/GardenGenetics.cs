using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Connects the genetics to the flowers you can see. GardenEcosystem adds it when the game starts.
/// It can cross two chosen plants and put the child in the new plant bed, or replace the whole garden
/// with its next generation. BreedingMenu shows all of this on screen (key P).
/// </summary>
public sealed class GardenGenetics : MonoBehaviour
{
    public BreedingGoal goal = new BreedingGoal();
    public ParentChoice choice = ParentChoice.BestLooking;
    [Tooltip("The same seed always gives the same breeding results.")] public int seed = 7;
    [Tooltip("Middle of the empty bed for the player's own plants.")] public Vector3 newBedPosition = new Vector3(8f, 0f, -4.6f);

    public int Generation { get; private set; } = 1;
    public IReadOnlyList<float> History => history;
    /// <summary>Something in the garden changed, so the menu should redraw.</summary>
    public event Action Changed;

    public const int NewSpots = 12;
    private readonly PlantHealth[] newPlants = new PlantHealth[NewSpots];
    private readonly List<float> history = new List<float>();
    private Transform newBed;
    private int nextSpot, lastNumber;
    private System.Random random;

    private void Awake()
    {
        random = new System.Random(seed);
        BuildNewBed();
        gameObject.AddComponent<BreedingMenu>();
    }

    private void Update()
    {
        if (history.Count == 0 && PlantHealth.All.Count > 0) { NumberPlants(); history.Add(Score()); }
        Keyboard keys = Keyboard.current;
        if (keys == null) return;
        if (keys.nKey.wasPressedThisFrame) BreedNextGeneration();
        if (keys.mKey.wasPressedThisFrame) NextChoice();
    }

    private void NumberPlants()
    {
        foreach (PlantHealth plant in PlantHealth.All) if (plant.Number == 0) plant.Number = ++lastNumber;
    }

    // ------------------------------------------------------------------ the player's own breeding

    /// <summary>Crosses two plants. Every seed is different, because crossover is different every time.</summary>
    public List<Candidate> MakeSeeds(PlantHealth mother, PlantHealth father, int count)
    {
        var seeds = new List<Candidate>();
        for (int i = 0; i < count; i++)
        {
            Candidate seedling = PlantGeneticAlgorithm.Breed(mother.Genes, father.Genes, random);
            seedling.mother = mother.Label;
            seedling.father = father.Label;
            seeds.Add(seedling);
        }
        return seeds;
    }

    /// <summary>Plants a seed in the new bed. It grows its own new flower model. When the bed is full the oldest plant is replaced.</summary>
    public PlantHealth PlantSeed(Candidate seedling)
    {
        if (newBed == null) return null;
        int spot = nextSpot++ % NewSpots;
        PlantHealth plant = new GameObject(seedling.shape.Kind).AddComponent<PlantHealth>(), old = newPlants[spot];
        if (old != null) { old.gameObject.SetActive(false); Destroy(old.gameObject); }
        plant.transform.SetParent(newBed, false);
        plant.transform.localPosition = new Vector3(-2.45f + spot % 4 * 1.63f, 0.065f, 1.2f - spot / 4 * 1.2f);
        plant.Number = ++lastNumber;
        plant.Plant(seedling);
        newPlants[spot] = plant;
        Changed?.Invoke();
        return plant;
    }

    /// <summary>Copies an existing flower bed without its flowers and puts it on free ground.</summary>
    private void BuildNewBed()
    {
        GameObject original = GameObject.Find("Cultivated flower plot 02");
        if (original == null) return;
        GameObject bed = Instantiate(original, original.transform.parent);
        bed.name = "New plant bed";
        for (int i = bed.transform.childCount - 1; i >= 0; i--)
        {
            string part = bed.transform.GetChild(i).name;
            if (!part.StartsWith("Rich") && !part.StartsWith("Timber") && !part.StartsWith("Cultivation")) DestroyImmediate(bed.transform.GetChild(i).gameObject);
        }
        // Clear bushes that stand in the way.
        foreach (Transform t in FindObjectsByType<Transform>())
            if (t.name.StartsWith("Bush_") && Mathf.Abs(t.position.x - newBedPosition.x) < 4.4f && Mathf.Abs(t.position.z - newBedPosition.z) < 2.9f) t.gameObject.SetActive(false);
        // Rest it on the highest ground under it.
        bed.SetActive(false);
        Physics.SyncTransforms();
        float top = float.NegativeInfinity;
        for (int x = -2; x <= 2; x++)
            for (int z = -2; z <= 2; z++)
                if (GardenMap.Surface(newBedPosition.x + x * 1.8f, newBedPosition.z + z * 1.1f, out RaycastHit hit)) top = Mathf.Max(top, hit.point.y);
        bed.transform.position = new Vector3(newBedPosition.x, float.IsNegativeInfinity(top) ? 0f : top, newBedPosition.z);
        bed.SetActive(true);
        newBed = bed.transform;
    }

    // ------------------------------------------------------------------ the whole garden

    /// <summary>Replaces every plant with a child of two plants from the current garden.</summary>
    public void BreedNextGeneration()
    {
        List<Candidate> parents = Garden();
        if (parents.Count < 2) return;
        if (history.Count == 0) history.Add(Score());
        List<Candidate> children = PlantGeneticAlgorithm.NextGeneration(parents, goal, choice, random);
        for (int i = 0; i < children.Count; i++) PlantHealth.All[i].Plant(children[i]);
        // These are new plants, so what the insects learned about the old ones is no longer true.
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
            if (bug != null && bug.TryGetComponent(out InsectBrain brain)) brain.Memory.Clear();
        Generation++;
        history.Add(Score());
        Changed?.Invoke();
    }

    private static List<Candidate> Garden()
    {
        var plants = new List<Candidate>(PlantHealth.All.Count);
        foreach (PlantHealth plant in PlantHealth.All)
        {
            plant.Genes.health = plant.health;
            plants.Add(plant.Genes);
        }
        return plants;
    }

    private float Score() => PlantGeneticAlgorithm.AverageScore(Garden(), goal);

    public void NextChoice()
    {
        choice = (ParentChoice)(((int)choice + 1) % 3);
        Changed?.Invoke();
    }

    /// <summary>Compares the three ways to choose parents over 20 generations, without graphics.</summary>
    public string Compare()
    {
        string text = "After 20 generations, average of 10 gardens:";
        foreach (ParentChoice way in new[] { ParentChoice.Random, ParentChoice.BestLooking, ParentChoice.BestGenes })
        {
            PlantGeneticAlgorithm.Result r = PlantGeneticAlgorithm.Experiment(way, goal);
            text += $"\n{Name(way)}: score {r.startScore:0.00} to {r.endScore:0.00}, variety {r.endDiversity:0.00}";
        }
        return text;
    }

    public static string Name(ParentChoice way) =>
        way == ParentChoice.Random ? "Random" : way == ParentChoice.BestLooking ? "Best looking" : "Best genes";
}
