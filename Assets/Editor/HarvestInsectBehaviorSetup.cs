using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Kind = GardenBugMotion.BugKind;

public static class HarvestInsectBehaviorSetup
{
    private const string ScenePath = "Assets/Scenes/Harvest_Garden_Showcase.unity";
    private static readonly HashSet<string> FlowerNames = new HashSet<string>
    {
        "Clover", "Cometsprig", "Crownorchid", "Embercup", "Frostfern", "Iris",
        "Lanternflare", "Moonbell", "Poppy", "Spiralcup", "Sunspoke", "Sweetpea"
    };

    [InitializeOnLoadMethod]
    private static void Schedule()
    {
        EditorApplication.delayCall += ApplyWhenReady;
    }

    private static void ApplyWhenReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.delayCall += ApplyWhenReady;
            return;
        }
        string key = "HarvestInsectBehaviorV3:" + Application.dataPath;
        if (EditorPrefs.GetBool(key, false)) return;
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.isDirty) return;
        if (scene.path != ScenePath && scene.name != "GetStarted_Scene") return;
        if (Apply()) EditorPrefs.SetBool(key, true);
    }

    [MenuItem("Harvest/Apply Natural Bug Behavior")]
    public static void ApplyFromMenu()
    {
        if (Apply()) EditorPrefs.SetBool("HarvestInsectBehaviorV3:" + Application.dataPath, true);
    }

    private static bool Apply()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return false;
        var scene = SceneManager.GetActiveScene();
        if (scene.path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return false;
            scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        var flowers = scene.GetRootGameObjects()
            .SelectMany(o => o.GetComponentsInChildren<Transform>(true))
            .Where(t => FlowerNames.Contains(t.name) && (t.parent == null || t.parent.name != t.name))
            .Where(t => t.GetComponentInChildren<Renderer>(true) != null).ToList();
        var bugs = scene.GetRootGameObjects()
            .Select(o => (objectRef: o, kind: Identify(o.name)))
            .Where(x => x.kind != Kind.Auto).ToList();
        if (bugs.Count == 0 || flowers.Count == 0)
        {
            Debug.LogWarning("Garden bugs or flowers were not found.");
            return false;
        }

        int caterpillars = 0;
        foreach (var item in bugs)
        {
            GameObject bug = item.objectRef;
            Kind kind = item.kind;
            var motion = bug.GetComponent<GardenBugMotion>();
            if (motion == null) motion = bug.AddComponent<GardenBugMotion>();
            motion.kind = kind;
            motion.flies = kind == Kind.Bee || kind == Kind.Butterfly;
            motion.crawlOnFlower = kind == Kind.Caterpillar || kind == Kind.Ladybug;
            motion.facingYawOffset = kind == Kind.Butterfly ? 180f : 0f;
            motion.roamRadius = kind == Kind.Caterpillar ? 0.025f :
                kind == Kind.Ladybug ? 0.04f : kind == Kind.Ant ? 1.1f : 0.7f;
            motion.moveSpeed = kind == Kind.Caterpillar ? 0.018f :
                kind == Kind.Ant ? 0.28f : kind == Kind.Spider ? 0.20f : 0.11f;
            motion.hoverClearance = kind == Kind.Butterfly ? 0.24f : 0.13f;

            if (kind == Kind.Caterpillar || kind == Kind.Ladybug)
            {
                Bounds before = BoundsFor(bug);
                float length = Mathf.Max(before.size.x, Mathf.Max(before.size.y, before.size.z));
                float desired = kind == Kind.Caterpillar ? 0.18f + 0.015f * caterpillars++ : 0.13f;
                if (length > desired)
                    bug.transform.localScale *= desired / length;
                Bounds after = BoundsFor(bug);
                bug.transform.position += new Vector3(before.center.x - after.center.x,
                    before.min.y - after.min.y, before.center.z - after.center.z);

                if (kind == Kind.Ladybug)
                {
                    Transform flower = flowers.OrderBy(t => (t.position - bug.transform.position).sqrMagnitude).First();
                    Vector3 leaf = HarvestGardenViewSetup.FindLeafSurface(flower);
                    after = BoundsFor(bug);
                    bug.transform.position += leaf + Vector3.up * 0.002f -
                        new Vector3(after.center.x, after.min.y, after.center.z);
                    motion.flowerFocus = flower;
                }
            }
            if (PrefabUtility.IsPartOfPrefabInstance(bug.transform))
                PrefabUtility.RecordPrefabInstancePropertyModifications(bug.transform);
            if (PrefabUtility.IsPartOfPrefabInstance(motion))
                PrefabUtility.RecordPrefabInstancePropertyModifications(motion);
            EditorUtility.SetDirty(motion);
        }
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Saved natural behavior for {bugs.Count} garden bugs and resized {caterpillars} caterpillars.");
        return true;
    }

    private static Bounds BoundsFor(GameObject bug)
    {
        var renderers = bug.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
        if (renderers.Length == 0) return new Bounds(bug.transform.position, Vector3.zero);
        Bounds bounds = renderers[0].bounds;
        foreach (var renderer in renderers.Skip(1)) bounds.Encapsulate(renderer.bounds);
        return bounds;
    }

    private static Kind Identify(string name)
    {
        name = name.ToLowerInvariant();
        if (name == "caterpillar" || name.StartsWith("leaf caterpillar") || name.StartsWith("ground caterpillar")) return Kind.Caterpillar;
        if (name.StartsWith("butterfly")) return Kind.Butterfly;
        if (name == "ladybug" || name.StartsWith("ground ladybug")) return Kind.Ladybug;
        if (name == "spider" || name.StartsWith("garden spider")) return Kind.Spider;
        if (name == "bee" || name.StartsWith("bee pollinator")) return Kind.Bee;
        if (name == "ant" || name.StartsWith("ant worker")) return Kind.Ant;
        return Kind.Auto;
    }
}
