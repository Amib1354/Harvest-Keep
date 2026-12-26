using System.Collections.Generic;
using TMPro;
using UnityEngine;
using UnityEngine.EventSystems;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.UI;

/// <summary>
/// The big breeding menu (key P). Left: every plant in the garden. Right: the two chosen parents,
/// the Breed button and three seeds to choose from. Bottom: tools for the whole garden.
/// The menu is built by this script, so nothing has to be set up in the scene.
/// It only shows things and passes clicks on; the breeding itself is in GardenGenetics.
/// </summary>
public sealed class BreedingMenu : MonoBehaviour
{
    public static bool IsOpen { get; private set; }

    public PlantHealth Mother { get; private set; }
    public PlantHealth Father { get; private set; }
    public IReadOnlyList<Candidate> Seeds => seeds;

    private static readonly Color Panel = new Color(0.09f, 0.13f, 0.11f, 0.98f), Box = new Color(0.15f, 0.21f, 0.17f),
        Pale = new Color(0.72f, 0.80f, 0.73f), Pink = new Color(0.96f, 0.48f, 0.66f), Blue = new Color(0.38f, 0.68f, 1f),
        Go = new Color(0.27f, 0.58f, 0.30f), Quiet = new Color(0.24f, 0.33f, 0.27f);
    private static readonly Trait[] Shown = { Trait.Growth, Trait.Resistance, Trait.Size, Trait.Scent };
    private static readonly Color[] TraitColours = { new Color(0.45f, 0.85f, 0.42f), new Color(1f, 0.68f, 0.28f), new Color(0.45f, 0.72f, 1f), new Color(0.93f, 0.55f, 0.82f) };
    private static readonly string[] Sorts = { "Garden order", "Growth", "Resistance", "Size", "Newest" };

    private GardenGenetics genetics;
    private PlantPortraits portraits;
    private HarvestFirstPersonController walker;
    private readonly List<Candidate> seeds = new List<Candidate>();
    private readonly System.Random dice = new System.Random(3);
    private GameObject root;
    private RectTransform panel, header, grid, right, bottom;
    private string message, comparison;
    private int sort, seedsFrom;
    private bool walking;

    private void Awake()
    {
        IsOpen = false;
        genetics = GetComponent<GardenGenetics>();
        portraits = gameObject.AddComponent<PlantPortraits>();
        genetics.Changed += Refresh;
    }

    private void OnDestroy() { IsOpen = false; if (genetics != null) genetics.Changed -= Refresh; }

    private void Update()
    {
        Keyboard keys = Keyboard.current;
        if (keys == null) return;
        if (keys.pKey.wasPressedThisFrame) { if (IsOpen) Close(); else Open(); }
        else if (IsOpen && (keys.escapeKey.wasPressedThisFrame || keys.fKey.wasPressedThisFrame)) Close();
        if (keys.kKey.wasPressedThisFrame) { if (!IsOpen) Open(); Compare(); }
    }

    // ------------------------------------------------------------------ what the buttons do

    public void Open()
    {
        if (IsOpen || PlantHealth.All.Count == 0) return;
        if (root == null) Build();
        IsOpen = true;
        root.SetActive(true);
        // Stop walking and free the mouse.
        if (walker == null) walker = FindAnyObjectByType<HarvestFirstPersonController>(FindObjectsInactive.Include);
        walking = walker != null && walker.enabled;
        if (walking) walker.enabled = false;
        message = "Click a plant to make it the mother, then click another one to make it the father.";
        Refresh();
    }

    public void Close()
    {
        IsOpen = false;
        root.SetActive(false);
        if (walking) walker.enabled = true;
    }

    /// <summary>First click: mother. Second click: father. Clicking a chosen plant takes it away again.</summary>
    public void Pick(PlantHealth plant)
    {
        if (plant == Mother) Mother = null;
        else if (plant == Father) Father = null;
        else if (Mother == null) Mother = plant;
        else Father = plant;
        seeds.Clear();
        message = Mother != null && Father != null ? "Press Breed to get three seeds." : "Choose one more plant.";
        Refresh();
    }

    public void Breed()
    {
        if (Mother == null || Father == null) return;
        seeds.Clear();
        seeds.AddRange(genetics.MakeSeeds(Mother, Father, 3));
        seedsFrom = genetics.Generation;
        message = "Same parents, but every seed is different. Plant the one you like, or breed again.";
        Refresh();
    }

    public void PlantSeed(int index)
    {
        // The flower shape comes from one of the parents by chance.
        PlantHealth looksLike = dice.Next(2) == 0 ? Mother : Father;
        Candidate seed = seeds[index];
        seeds.RemoveAt(index);
        PlantHealth child = genetics.PlantSeed(seed, looksLike);
        if (child == null) return;
        message = $"{child.Label} is growing in the new bed at the front right. You can use it as a parent too.";
        Refresh();
    }

    private void Compare() { comparison = genetics.Compare(); Refresh(); }

    // ------------------------------------------------------------------ drawing the menu

    private void Build()
    {
        if (FindAnyObjectByType<EventSystem>() == null) new GameObject("Event system", typeof(EventSystem), typeof(InputSystemUIInputModule));
        root = new GameObject("Breeding menu", typeof(Canvas), typeof(UnityEngine.UI.CanvasScaler), typeof(UnityEngine.UI.GraphicRaycaster));
        root.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
        root.GetComponent<Canvas>().sortingOrder = 50;
        var scaler = root.GetComponent<UnityEngine.UI.CanvasScaler>();
        scaler.uiScaleMode = UnityEngine.UI.CanvasScaler.ScaleMode.ScaleWithScreenSize;
        scaler.referenceResolution = new Vector2(1920f, 1080f);
        scaler.screenMatchMode = UnityEngine.UI.CanvasScaler.ScreenMatchMode.Expand;

        RectTransform shade = Block(root.transform, "Shade", new Color(0f, 0f, 0f, 0.55f), 0f, 0f, 0f, 0f);
        shade.anchorMin = Vector2.zero; shade.anchorMax = Vector2.one; shade.offsetMin = shade.offsetMax = Vector2.zero;
        panel = Block(root.transform, "Panel", Panel, 0f, 0f, 1820f, 1000f);
        panel.anchorMin = panel.anchorMax = panel.pivot = new Vector2(0.5f, 0.5f);
        panel.anchoredPosition = Vector2.zero;

        Label(panel, "Plant breeding", 30f, 16f, 600f, 50f, 38f, Color.white);
        Press(panel, "Close  (P)", Quiet, 1630f, 20f, 160f, 44f, Close);

        header = Block(panel, "List header", Color.clear, 30f, 76f, 1020f, 44f);

        // The list of plants scrolls inside a window.
        RectTransform window = Block(panel, "Plant list", new Color(0.06f, 0.09f, 0.075f), 30f, 124f, 1020f, 640f);
        window.gameObject.AddComponent<UnityEngine.UI.RectMask2D>();
        grid = Block(window, "Content", Color.clear, 0f, 0f, 1020f, 0f);
        var layout = grid.gameObject.AddComponent<UnityEngine.UI.GridLayoutGroup>();
        layout.cellSize = new Vector2(190f, 236f);
        layout.spacing = new Vector2(10f, 10f);
        layout.padding = new RectOffset(14, 14, 14, 14);
        grid.gameObject.AddComponent<UnityEngine.UI.ContentSizeFitter>().verticalFit = UnityEngine.UI.ContentSizeFitter.FitMode.PreferredSize;
        var scroll = window.gameObject.AddComponent<UnityEngine.UI.ScrollRect>();
        scroll.content = grid;
        scroll.viewport = window;
        scroll.horizontal = false;
        scroll.scrollSensitivity = 40f;
        scroll.movementType = UnityEngine.UI.ScrollRect.MovementType.Clamped;

        right = Block(panel, "Parents and seeds", Color.clear, 1070f, 76f, 720f, 688f);
        bottom = Block(panel, "Whole garden", Box, 30f, 784f, 1760f, 190f);
    }

    private void Refresh()
    {
        if (!IsOpen) return;
        portraits.Clean();
        // The whole garden was replaced, so the parents of these seeds are gone.
        if (seeds.Count > 0 && seedsFrom != genetics.Generation) { seeds.Clear(); message = "The garden has new plants now. Breed again to get new seeds."; }
        // A plant that was replaced in the new bed cannot be a parent any more.
        if (Mother == null || !Mother.isActiveAndEnabled) { Mother = null; seeds.Clear(); }
        if (Father == null || !Father.isActiveAndEnabled) { Father = null; seeds.Clear(); }
        DrawPlants();
        DrawParents();
        DrawGarden();
    }

    private void DrawPlants()
    {
        Clear(grid);
        Clear(header);
        Label(header, $"1. Choose two parents  ({PlantHealth.All.Count} plants)", 0f, 4f, 640f, 36f, 24f, Pale);
        Press(header, "Sort: " + Sorts[sort], Quiet, 760f, 0f, 260f, 38f, () => { sort = (sort + 1) % Sorts.Length; Refresh(); });

        var plants = new List<PlantHealth>(PlantHealth.All);
        if (sort == 4) plants.Sort((a, b) => b.Number.CompareTo(a.Number));
        else if (sort > 0)
        {
            int t = (int)Shown[sort - 1];
            plants.Sort((a, b) => b.Genes.visible[t].CompareTo(a.Genes.visible[t]));
        }
        foreach (PlantHealth plant in plants)
        {
            Color edge = plant == Mother ? Pink : plant == Father ? Blue : Box;
            RectTransform card = Press(grid, "", edge, 0f, 0f, 190f, 236f, () => Pick(plant));
            card.name = plant.Label;
            Block(card, "Inside", Box, 4f, 4f, 182f, 228f);
            Photo(card, plant, 35f, 8f, 120f);
            string tag = plant == Mother ? "  Mother" : plant == Father ? "  Father" : "";
            Label(card, plant.Label + tag, 10f, 130f, 176f, 24f, 17f, tag != "" ? edge : Color.white);
            Bars(card, plant.Genes, 10f, 156f, 170f, 18f, 13f);
        }
    }

    private void DrawParents()
    {
        Clear(right);
        Parent(Mother, "Mother", Pink, 0f);
        Label(right, "x", 340f, 80f, 40f, 50f, 38f, Pale, TextAlignmentOptions.Center);
        Parent(Father, "Father", Blue, 380f);

        bool ready = Mother != null && Father != null;
        if (ready)
        {
            PlantGeneticAlgorithm.Spread[] s = PlantGeneticAlgorithm.Predict(Mother.Genes, Father.Genes, dice);
            string text = "Children will probably get:  ";
            for (int i = 0; i < 3; i++) text += $"{Shown[i]} {s[(int)Shown[i]].low * 100f:0}-{s[(int)Shown[i]].high * 100f:0}{(i < 2 ? ",  " : "")}";
            Label(right, text, 0f, 222f, 720f, 28f, 19f, Pale);
        }
        RectTransform breed = Press(right, seeds.Count > 0 ? "2. Breed again" : "2. Breed", ready ? Go : Quiet, 0f, 256f, 720f, 56f, Breed, 26f);
        breed.GetComponent<UnityEngine.UI.Button>().interactable = ready;
        Label(right, message, 0f, 320f, 720f, 54f, 19f, Color.white);

        for (int i = 0; i < seeds.Count; i++)
        {
            int index = i;
            RectTransform card = Block(right, "Seed", Box, i * 245f, 382f, 230f, 300f);
            Label(card, "Seed " + (char)('A' + i), 14f, 8f, 200f, 32f, 23f, Color.white);
            Label(card, $"generation {seeds[i].generation}", 14f, 38f, 200f, 24f, 16f, Pale);
            Bars(card, seeds[i], 14f, 70f, 202f, 34f, 17f, Mother.Genes, Father.Genes);
            Press(card, "3. Plant this one", Go, 14f, 246f, 202f, 42f, () => PlantSeed(index), 19f);
        }
    }

    private void Parent(PlantHealth plant, string role, Color colour, float x)
    {
        RectTransform card = Block(right, role, colour, x, 0f, 340f, 212f);
        Block(card, "Inside", Box, 4f, 4f, 332f, 204f);
        if (plant == null) { Label(card, role + "\n<size=18>not chosen yet</size>", 0f, 60f, 340f, 90f, 28f, Pale, TextAlignmentOptions.Center); return; }
        Photo(card, plant, 12f, 40f, 130f);
        Label(card, role + ": " + plant.Label, 14f, 8f, 316f, 30f, 21f, colour);
        Bars(card, plant.Genes, 154f, 44f, 172f, 32f, 15f);
        string family = plant.Genes.mother != null ? $"child of {plant.Genes.mother} and {plant.Genes.father}" : $"generation {plant.Genes.generation}, health {plant.health * 100f:0}%";
        Label(card, family, 14f, 176f, 316f, 26f, 15f, Pale);
    }

    private void DrawGarden()
    {
        Clear(bottom);
        Label(bottom, $"Whole garden   generation {genetics.Generation}", 20f, 10f, 560f, 32f, 23f, Color.white);
        Label(bottom, "Let the genetic algorithm choose parents for every plant.", 20f, 42f, 560f, 28f, 17f, Pale);
        Press(bottom, "Next generation  (N)", Go, 20f, 80f, 260f, 44f, genetics.BreedNextGeneration);
        Press(bottom, "Parents: " + GardenGenetics.Name(genetics.choice) + "  (M)", Quiet, 295f, 80f, 290f, 44f, genetics.NextChoice);
        Press(bottom, "Compare the three ways  (K)", Quiet, 20f, 134f, 565f, 42f, Compare);

        // One bar per generation: the average genetic score of the garden.
        Label(bottom, "Garden score per generation", 640f, 10f, 420f, 28f, 17f, Pale);
        int first = Mathf.Max(0, genetics.History.Count - 24);
        for (int i = first; i < genetics.History.Count; i++)
        {
            float h = 120f * Mathf.Clamp01(genetics.History[i]);
            Block(bottom, "Bar", TraitColours[0], 640f + (i - first) * 18f, 172f - h, 14f, h);
        }
        Label(bottom, comparison ?? "Press Compare to test random parents, best looking parents and best genes.", 1120f, 10f, 620f, 170f, 18f, comparison == null ? Pale : Color.white);
    }

    // ------------------------------------------------------------------ small building blocks

    /// <summary>One bar per trait. With two parents given, a white line marks the average of the parents.</summary>
    private static void Bars(RectTransform on, Candidate genes, float x, float y, float width, float step, float size, Candidate mother = null, Candidate father = null)
    {
        float name = width * 0.52f, bar = width - name - 26f;
        for (int i = 0; i < Shown.Length; i++)
        {
            float value = genes.visible[(int)Shown[i]], top = y + i * step;
            Label(on, Shown[i].ToString(), x, top, name, size + 6f, size, Pale);
            Block(on, "Bar back", new Color(0f, 0f, 0f, 0.4f), x + name, top + 4f, bar, size - 3f);
            Block(on, "Bar", TraitColours[i], x + name, top + 4f, Mathf.Max(1f, bar * value), size - 3f);
            if (mother != null && father != null)
            {
                float middle = (mother.visible[(int)Shown[i]] + father.visible[(int)Shown[i]]) / 2f;
                Block(on, "Parents", Color.white, x + name + bar * middle - 1f, top + 1f, 2f, size + 3f);
            }
            Label(on, (value * 100f).ToString("0"), x + width - 24f, top, 26f, size + 6f, size, Color.white, TextAlignmentOptions.TopRight);
        }
    }

    private void Photo(RectTransform on, PlantHealth plant, float x, float y, float size)
    {
        RectTransform r = Rect(on, "Photo", x, y, size, size);
        var image = r.gameObject.AddComponent<UnityEngine.UI.RawImage>();
        image.texture = portraits.Get(plant);
        image.raycastTarget = false;
    }

    private static RectTransform Rect(Transform on, string name, float x, float y, float width, float height)
    {
        var r = new GameObject(name, typeof(RectTransform)).GetComponent<RectTransform>();
        r.SetParent(on, false);
        r.anchorMin = r.anchorMax = r.pivot = new Vector2(0f, 1f);
        r.anchoredPosition = new Vector2(x, -y);
        r.sizeDelta = new Vector2(width, height);
        return r;
    }

    private static RectTransform Block(Transform on, string name, Color colour, float x, float y, float width, float height)
    {
        RectTransform r = Rect(on, name, x, y, width, height);
        var image = r.gameObject.AddComponent<UnityEngine.UI.Image>();
        image.color = colour;
        // Only big surfaces catch the mouse, so that clicks on a card reach the card's button.
        image.raycastTarget = name == "Shade" || name == "Panel" || name == "Plant list" || name == "Content";
        return r;
    }

    private static TMP_Text Label(Transform on, string text, float x, float y, float width, float height, float size, Color colour, TextAlignmentOptions align = TextAlignmentOptions.TopLeft)
    {
        var t = Rect(on, "Text", x, y, width, height).gameObject.AddComponent<TextMeshProUGUI>();
        t.text = text;
        t.fontSize = size;
        t.color = colour;
        t.alignment = align;
        t.raycastTarget = false;
        return t;
    }

    private static RectTransform Press(Transform on, string text, Color colour, float x, float y, float width, float height, UnityEngine.Events.UnityAction click, float size = 20f)
    {
        RectTransform r = Block(on, text == "" ? "Card" : text, colour, x, y, width, height);
        r.GetComponent<UnityEngine.UI.Image>().raycastTarget = true;
        r.gameObject.AddComponent<UnityEngine.UI.Button>().onClick.AddListener(click);
        if (text != "") Label(r, text, 0f, 0f, width, height, size, Color.white, TextAlignmentOptions.Center);
        return r;
    }

    private static void Clear(Transform parent)
    {
        for (int i = parent.childCount - 1; i >= 0; i--) { GameObject child = parent.GetChild(i).gameObject; child.SetActive(false); Destroy(child); }
    }

    private void OnGUI()
    {
        if (IsOpen || PlantHealth.All.Count == 0) return;
        float scale = Mathf.Max(1f, Screen.height / 900f);
        GUI.matrix = Matrix4x4.Scale(new Vector3(scale, scale, 1f));
        if (GUI.Button(new Rect(14f, 58f, 210f, 34f), "P  |  Plant breeding menu")) Open();
    }
}
