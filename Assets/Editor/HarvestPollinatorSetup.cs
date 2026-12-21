using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HarvestPollinatorSetup
{
    private const string ScenePath = "Assets/Scenes/Harvest_Garden_Showcase.unity";
    private const string Root = "Assets/Studio Originals";

    private static readonly HashSet<string> FlowerNames = new HashSet<string>
    {
        "Clover", "Cometsprig", "Crownorchid", "Embercup", "Frostfern", "Iris",
        "Lanternflare", "Moonbell", "Poppy", "Spiralcup", "Sunspoke", "Sweetpea"
    };

    [MenuItem("Harvest/Populate Pollinators and Crawlers")]
    public static void Populate()
    {
        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            if (root.name.StartsWith("Bee Pollinator ") || root.name.StartsWith("Ant Worker ") ||
                root.name.StartsWith("Ground Ladybug ") || root.name.StartsWith("Garden Spider ") ||
                root.name.StartsWith("Leaf Caterpillar ") || root.name.StartsWith("Ground Caterpillar ") ||
                root.name == "Butterfly Pollinator 03")
                Object.DestroyImmediate(root);
        }

        var flowers = scene.GetRootGameObjects()
            .SelectMany(root => root.GetComponentsInChildren<Transform>(true))
            .Where(t => FlowerNames.Contains(t.name) && HasRenderer(t))
            .Where(t => t.parent == null || t.parent.name != t.name)
            .GroupBy(t => Quantize(t.position))
            .Select(g => g.First())
            .OrderBy(t => t.position.z).ThenBy(t => t.position.x).ToList();

        if (flowers.Count < 8)
        {
            Debug.LogError($"Expected flower instances in {ScenePath}, found {flowers.Count}. No insects were added.");
            return;
        }

        float groundY = FindGroundY(scene);
        var beePrefab = LoadBug("Bee");
        var antPrefab = LoadBug("Ant");
        var ladybugPrefab = LoadBug("Ladybug");
        var spiderPrefab = LoadBug("Spider");
        var caterpillarPrefab = LoadBug("Caterpillar");
        var butterflyPrefab = LoadBug("Butterfly");

        var beeFlowers = PickSpreadFlowers(flowers, 5);
        ConfigureExisting(scene, "Bee", beeFlowers[0], true, false, groundY, 0.38f, 0.72f, 0.3f);
        for (int i = 1; i < beeFlowers.Count; i++)
        {
            var bee = Instantiate(beePrefab, scene, $"Bee Pollinator {i + 1:00}");
            Configure(bee, beeFlowers[i], true, false, groundY, 0.38f, 0.68f + .05f * (i % 2), 0.28f);
        }

        ConfigureExisting(scene, "Caterpillar", null, false, false, groundY, 0.72f, 0.12f, .05f);
        var leafCrawler = Instantiate(caterpillarPrefab, scene, "Leaf Caterpillar 02");
        Configure(leafCrawler, flowers[flowers.Count / 3], false, true, groundY, .12f, .11f, .04f);
        var leafCrawlerTwo = Instantiate(caterpillarPrefab, scene, "Leaf Caterpillar 03");
        Configure(leafCrawlerTwo, flowers[(flowers.Count * 2) / 3], false, true, groundY, .12f, .10f, .04f);

        ConfigureExisting(scene, "Ant", null, false, false, groundY, .85f, .17f, .04f);
        for (int i = 0; i < 2; i++)
        {
            var ant = Instantiate(antPrefab, scene, $"Ant Worker {i + 2:00}");
            ConfigureGround(ant, GroundPoint(flowers[(i + 1) * flowers.Count / 3], groundY, i), .75f, .17f);
        }

        ConfigureExisting(scene, "Ladybug", null, false, false, groundY, .72f, .15f, .04f);
        var ladybug = Instantiate(ladybugPrefab, scene, "Ground Ladybug 02");
        ConfigureGround(ladybug, GroundPoint(flowers[flowers.Count / 2], groundY, 2), .72f, .15f);

        ConfigureExisting(scene, "Spider", null, false, false, groundY, .7f, .13f, .04f);
        var spider = Instantiate(spiderPrefab, scene, "Garden Spider 02");
        ConfigureGround(spider, GroundPoint(flowers[flowers.Count - 2], groundY, 3), .7f, .13f);

        PositionExistingButterfly(scene, beeFlowers[1], 0);
        PositionExistingButterfly(scene, beeFlowers[3], 1);
        var butterfly = Instantiate(butterflyPrefab, scene, "Butterfly Pollinator 03");
        Vector3 butterflyAnchor = FlowerTop(beeFlowers[4]);
        butterfly.transform.position = butterflyAnchor + Vector3.up * 1.0f;

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        AssetDatabase.SaveAssets();
        Debug.Log($"Pollinator garden saved: {flowers.Count} flowers, 5 bees over flowers, 3 caterpillars (2 on leaves, 1 on grass), plus ants, ladybugs, spiders and butterflies.");
    }

    private static List<Transform> PickSpreadFlowers(List<Transform> flowers, int count)
    {
        var result = new List<Transform>();
        for (int i = 0; i < count; i++)
            result.Add(flowers[Mathf.RoundToInt(i * (flowers.Count - 1f) / (count - 1f))]);
        return result;
    }

    private static void ConfigureExisting(Scene scene, string name, Transform flower, bool flies, bool onFlower,
        float groundY, float radius, float speed, float bob, int occurrence = 0)
    {
        var matches = scene.GetRootGameObjects().Where(o => o.name == name).ToList();
        if (occurrence >= matches.Count) return;
        Configure(matches[occurrence], flower, flies, onFlower, groundY, radius, speed, bob);
    }

    private static void PositionExistingButterfly(Scene scene, Transform flower, int occurrence)
    {
        var matches = scene.GetRootGameObjects().Where(o => o.name == "Butterfly").ToList();
        if (occurrence < matches.Count)
            matches[occurrence].transform.position = FlowerTop(flower) + Vector3.up * 1.0f;
    }

    private static void Configure(GameObject bug, Transform flower, bool flies, bool onFlower,
        float groundY, float radius, float speed, float bob)
    {
        var motion = bug.GetComponent<GardenBugMotion>();
        if (motion == null) motion = bug.AddComponent<GardenBugMotion>();
        motion.flies = flies;
        motion.flowerFocus = flower;
        motion.crawlOnFlower = onFlower;
        motion.roamRadius = radius;
        motion.moveSpeed = speed;
        motion.turnSpeed = 3.2f;
        motion.hoverBob = bob;
        motion.hoverClearance = .28f;
        motion.pauseMin = .8f;
        motion.pauseMax = 2.8f;
        if (flower != null)
            bug.transform.position = flies ? FlowerTop(flower) + Vector3.up * .32f : flower.position;
        else
            bug.transform.position = GroundPoint(bug.transform, groundY, bug.name.Length % 3);
    }

    private static void ConfigureGround(GameObject bug, Vector3 position, float radius, float speed)
    {
        var motion = bug.GetComponent<GardenBugMotion>();
        if (motion == null) motion = bug.AddComponent<GardenBugMotion>();
        motion.flies = false;
        motion.flowerFocus = null;
        motion.crawlOnFlower = false;
        motion.roamRadius = radius;
        motion.moveSpeed = speed;
        motion.turnSpeed = 3.2f;
        motion.pauseMin = .9f;
        motion.pauseMax = 3f;
        bug.transform.position = position;
    }

    private static Vector3 GroundPoint(Transform flower, float groundY, int offset)
    {
        Vector3 p = flower.position;
        float x = (offset % 2 == 0 ? -1f : 1f) * 4.4f;
        return new Vector3(p.x + x, groundY + .08f, p.z + .2f * (offset - 1));
    }

    private static Vector3 FlowerTop(Transform flower)
    {
        var renderers = flower.GetComponentsInChildren<Renderer>(true);
        if (renderers.Length == 0) return flower.position + Vector3.up;
        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++) bounds.Encapsulate(renderers[i].bounds);
        return new Vector3(bounds.center.x, bounds.max.y, bounds.center.z);
    }

    private static float FindGroundY(Scene scene)
    {
        foreach (var root in scene.GetRootGameObjects())
            foreach (var t in root.GetComponentsInChildren<Transform>(true))
                if (t.name == "Rolling meadow")
                {
                    var renderer = t.GetComponent<Renderer>();
                    if (renderer != null) return renderer.bounds.max.y;
                    return t.position.y;
                }
        return -.18f;
    }

    private static bool HasRenderer(Transform t) => t.GetComponentInChildren<Renderer>(true) != null;

    private static string Quantize(Vector3 p) => $"{Mathf.RoundToInt(p.x * 100f)}:{Mathf.RoundToInt(p.y * 100f)}:{Mathf.RoundToInt(p.z * 100f)}";

    private static GameObject LoadBug(string name)
    {
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Bugs/Prefabs/{name}.prefab");
        if (prefab == null) throw new System.InvalidOperationException("Missing bug prefab: " + name);
        return prefab;
    }

    private static GameObject Instantiate(GameObject prefab, Scene scene, string name)
    {
        var instance = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        instance.name = name;
        return instance;
    }
}
