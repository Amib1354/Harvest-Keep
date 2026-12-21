using System;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HarvestGardenBugSetup
{
    private const string BugFolder = "Assets/Studio Originals/Bugs/Prefabs/";
    private const string ScenePath = "Assets/Scenes/Harvest_Garden_Showcase.unity";

    [MenuItem("Harvest/Apply Garden Bug Motion")]
    public static void Apply()
    {
        ConfigurePrefab("Ant", false, 0.52f, 0.20f, 0.08f);
        ConfigurePrefab("Caterpillar", false, 0.34f, 0.11f, 0.05f);
        ConfigurePrefab("Ladybug", false, 0.62f, 0.18f, 0.06f);
        ConfigurePrefab("Spider", false, 0.58f, 0.16f, 0.05f);
        ConfigurePrefab("Bee", true, 0.82f, 0.52f, 0.16f);
        ConfigureButterfly();
        AssetDatabase.SaveAssets();

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        Place(scene, "Ant", new Vector3(-1.7f, 0.08f, 0.65f));
        Place(scene, "Caterpillar", new Vector3(1.55f, 0.08f, 0.68f));
        Place(scene, "Ladybug", new Vector3(-2.05f, 0.16f, -0.5f));
        Place(scene, "Spider", new Vector3(2.05f, 0.08f, -0.55f));
        Place(scene, "Bee", new Vector3(0.2f, 1.0f, 0.25f));
        var butterflies = scene.GetRootGameObjects()
            .Where(go => go.name.StartsWith("Butterfly", StringComparison.Ordinal))
            .OrderBy(go => go.transform.position.x).ToArray();
        if (butterflies.Length > 0) butterflies[0].transform.position = new Vector3(-1.05f, 1.35f, 0.15f);
        if (butterflies.Length > 1) butterflies[1].transform.position = new Vector3(1.35f, 1.55f, -0.15f);

        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log("Applied ground wandering and flower-height flight to the garden bugs.");
    }

    private static void ConfigurePrefab(string name, bool flies, float radius, float speed, float bob)
    {
        string path = BugFolder + name + ".prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var motion = root.GetComponent<GardenBugMotion>();
            if (motion == null) motion = root.AddComponent<GardenBugMotion>();
            motion.flies = flies;
            motion.roamRadius = radius;
            motion.moveSpeed = speed;
            motion.hoverBob = bob;
            motion.facingYawOffset = 0f;
            motion.pauseMin = 0.7f;
            motion.pauseMax = 2.2f;
            var animator = root.GetComponentInChildren<Animator>();
            if (animator != null) animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void ConfigureButterfly()
    {
        const string path = BugFolder + "Butterfly.prefab";
        GameObject root = PrefabUtility.LoadPrefabContents(path);
        try
        {
            var flight = root.GetComponent<MonarchFlight>();
            if (flight != null)
            {
                var so = new SerializedObject(flight);
                so.FindProperty("radius").floatValue = 1.05f;
                so.FindProperty("orbitSpeed").floatValue = 0.32f;
                so.FindProperty("bobHeight").floatValue = 0.2f;
                so.ApplyModifiedPropertiesWithoutUndo();
            }
            var animator = root.GetComponentInChildren<Animator>();
            if (animator != null) animator.applyRootMotion = false;
            PrefabUtility.SaveAsPrefabAsset(root, path);
        }
        finally { PrefabUtility.UnloadPrefabContents(root); }
    }

    private static void Place(Scene scene, string name, Vector3 position)
    {
        var root = scene.GetRootGameObjects().FirstOrDefault(go => go.name == name);
        if (root != null) root.transform.position = position;
        else Debug.LogWarning("Bug instance was not found in garden scene: " + name);
    }
}
