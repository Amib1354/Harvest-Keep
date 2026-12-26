using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Connects the genetic algorithm to the flowers you can see. GardenEcosystem adds it when the game starts.
/// P: show or hide the panel   N: grow the next generation   M: change how parents are chosen
/// K: compare all three ways over 20 generations without graphics
/// A flower spot keeps its flower model; the genes decide its size, colour tint, growth, scent and resistance.
/// </summary>
public sealed class GardenGenetics : MonoBehaviour
{
    public BreedingGoal goal = new BreedingGoal();
    public ParentChoice choice = ParentChoice.BestLooking;
    [Tooltip("The same seed always gives the same breeding results.")] public int seed = 7;
    public bool showPanel = true;

    public int Generation { get; private set; } = 1;
    public IReadOnlyList<float> History => history;

    private readonly List<float> history = new List<float>();
    private System.Random random;
    private string comparison;
    private GUIStyle text;

    private void Awake() { random = new System.Random(seed); }

    private void Update()
    {
        if (history.Count == 0 && PlantHealth.All.Count > 0) history.Add(Score());
        Keyboard keys = Keyboard.current;
        if (keys == null) return;
        if (keys.pKey.wasPressedThisFrame) showPanel = !showPanel;
        if (keys.nKey.wasPressedThisFrame) BreedNextGeneration();
        if (keys.mKey.wasPressedThisFrame) NextChoice();
        if (keys.kKey.wasPressedThisFrame) Compare();
    }

    /// <summary>Replaces every plant with a child of two plants from the current garden.</summary>
    public void BreedNextGeneration()
    {
        List<Candidate> parents = Garden();
        if (parents.Count < 2) return;
        if (history.Count == 0) history.Add(Score());
        List<Candidate> children = PlantGeneticAlgorithm.NextGeneration(parents, goal, choice, random);
        for (int i = 0; i < children.Count; i++) PlantHealth.All[i].Plant(children[i]);
        // These are new plants, so what the ants learned about the old ones is no longer true.
        foreach (GardenBugMotion bug in GardenBugMotion.AllBugs)
            if (bug != null && bug.TryGetComponent(out PestBrain brain)) brain.Memory.Clear();
        Generation++;
        history.Add(Score());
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
    private void NextChoice() { choice = (ParentChoice)(((int)choice + 1) % 3); }

    private void Compare()
    {
        comparison = "After 20 generations, average of 10 runs:";
        foreach (ParentChoice way in new[] { ParentChoice.Random, ParentChoice.BestLooking, ParentChoice.BestGenes })
        {
            PlantGeneticAlgorithm.Result r = PlantGeneticAlgorithm.Experiment(way, goal);
            comparison += $"\n{Name(way)}: {r.startScore:0.00} to {r.endScore:0.00}, variety {r.endDiversity:0.00}";
        }
    }

    private static string Name(ParentChoice way) =>
        way == ParentChoice.Random ? "Random" : way == ParentChoice.BestLooking ? "Best looking" : "Best genes";

    private void OnGUI()
    {
        if (!showPanel || PlantHealth.All.Count == 0) return;
        if (text == null) text = new GUIStyle(GUI.skin.label) { fontSize = 12, wordWrap = true };
        float scale = Mathf.Max(1f, Screen.height / 900f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        GUILayout.BeginArea(new Rect(14f, 58f, 300f, comparison == null ? 262f : 340f), GUI.skin.box);

        float growth = 0f, resistance = 0f, size = 0f;
        foreach (PlantHealth plant in PlantHealth.All)
        {
            growth += plant.Genes.genome.Value(Trait.Growth);
            resistance += plant.Genes.genome.Value(Trait.Resistance);
            size += plant.Genes.genome.Value(Trait.Size);
        }
        int n = PlantHealth.All.Count;
        GUILayout.Label($"Plant breeding   Generation {Generation}", text);
        GUILayout.Label($"Average genes: growth {growth / n:0.00}  resistance {resistance / n:0.00}  size {size / n:0.00}", text);

        // One bar per generation; the last 24 are shown.
        Rect chart = GUILayoutUtility.GetRect(280f, 64f);
        int first = Mathf.Max(0, history.Count - 24);
        for (int i = first; i < history.Count; i++)
        {
            float h = chart.height * Mathf.Clamp01(history[i]);
            GUI.color = new Color(0.45f, 0.85f, 0.45f);
            GUI.DrawTexture(new Rect(chart.x + (i - first) * 11.5f, chart.yMax - h, 9f, h), Texture2D.whiteTexture);
        }
        GUI.color = Color.white;

        if (GUILayout.Button("N  |  Next generation")) BreedNextGeneration();
        if (GUILayout.Button("M  |  Parents: " + Name(choice))) NextChoice();
        if (GUILayout.Button("K  |  Compare the three ways")) Compare();
        if (comparison != null) GUILayout.Label(comparison, text);
        GUILayout.Label("P  |  Hide this panel", text);
        GUILayout.EndArea();
    }
}
