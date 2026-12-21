using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Kind = GardenBugMotion.BugKind;

public static class HarvestBugVisualSetup
{
    private const string ScenePath = "Assets/Scenes/Harvest_Garden_Showcase.unity";
    private const string MaterialPath = "Assets/Resources/HarvestBugPattern.mat";

    [InitializeOnLoadMethod]
    private static void Schedule() { EditorApplication.delayCall += ApplyOnce; }

    private static void ApplyOnce()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorApplication.delayCall += ApplyOnce; return; }
        string key = "HarvestBugVisualV2:" + Application.dataPath;
        if (EditorPrefs.GetBool(key, false)) return;
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.isDirty || scene.path != ScenePath) return;
        if (Apply()) EditorPrefs.SetBool(key, true);
    }

    [MenuItem("Harvest/Update Bug Colors and Behavior")]
    public static void ApplyFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        if (Apply()) EditorPrefs.SetBool("HarvestBugVisualV2:" + Application.dataPath, true);
    }

    private static bool Apply()
    {
        Shader shader = Shader.Find("Harvest/BugPattern");
        if (shader == null) { Debug.LogWarning("Garden bug shader is still importing."); return false; }
        if (!AssetDatabase.IsValidFolder("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        Material material = AssetDatabase.LoadAssetAtPath<Material>(MaterialPath);
        if (material == null)
        {
            material = new Material(shader);
            AssetDatabase.CreateAsset(material, MaterialPath);
            AssetDatabase.SaveAssets();
        }
        var scene = SceneManager.GetActiveScene();
        int count = 0, colored = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            Kind kind = GardenBugMotion.Identify(root.name);
            if (kind == Kind.Auto) continue;
            var motion = root.GetComponent<GardenBugMotion>();
            if (motion == null) motion = root.AddComponent<GardenBugMotion>();
            motion.kind = kind;
            if (kind == Kind.Butterfly || kind == Kind.Ladybug || kind == Kind.Ant || kind == Kind.Spider)
            {
                var appearance = root.GetComponent<GardenBugAppearance>();
                if (appearance == null) appearance = root.AddComponent<GardenBugAppearance>();
                appearance.Apply(kind);
                EditorUtility.SetDirty(appearance);
                if (PrefabUtility.IsPartOfPrefabInstance(appearance))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(appearance);
                foreach (var renderer in root.GetComponentsInChildren<Renderer>(true))
                    if (PrefabUtility.IsPartOfPrefabInstance(renderer))
                        PrefabUtility.RecordPrefabInstancePropertyModifications(renderer);
                colored++;
            }
            EditorUtility.SetDirty(motion);
            if (PrefabUtility.IsPartOfPrefabInstance(motion))
                PrefabUtility.RecordPrefabInstancePropertyModifications(motion);
            count++;
        }
        if (count == 0) return false;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Updated movement for {count} bugs and appearance for {colored} bugs.");
        return true;
    }
}
