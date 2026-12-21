using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;
using Kind = GardenBugMotion.BugKind;

public static class HarvestBugScaleSetup
{
    private const string ScenePath = "Assets/Scenes/Harvest_Garden_Showcase.unity";
    [InitializeOnLoadMethod]
    private static void Schedule() { EditorApplication.delayCall += ApplyOnce; }
    private static void ApplyOnce()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode)
        { EditorApplication.delayCall += ApplyOnce; return; }
        string key = "HarvestBugScaleV1:" + Application.dataPath;
        if (EditorPrefs.GetBool(key, false)) return;
        var scene = SceneManager.GetActiveScene();
        if (!scene.IsValid() || !scene.isLoaded || scene.isDirty || scene.path != ScenePath) return;
        if (Resize()) EditorPrefs.SetBool(key, true);
    }
    [MenuItem("Harvest/Resize Garden Bugs")]
    public static void ResizeFromMenu()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        if (Resize()) EditorPrefs.SetBool("HarvestBugScaleV1:" + Application.dataPath, true);
    }
    private static Bounds GetBounds(GameObject root)
    {
        var rs = root.GetComponentsInChildren<Renderer>(true);
        Bounds b = new Bounds(root.transform.position, Vector3.zero);
        if (rs.Length == 0) return b;
        b = rs[0].bounds;
        foreach (var r in rs) b.Encapsulate(r.bounds);
        return b;
    }
    private static float Size(Bounds b) => Mathf.Max(b.size.x, Mathf.Max(b.size.y, b.size.z));
    private static bool Resize()
    {
        var scene = SceneManager.GetActiveScene();
        var ants = new List<GameObject>();
        var spiders = new List<GameObject>();
        int count = 0;
        foreach (var root in scene.GetRootGameObjects())
        {
            Kind kind = GardenBugMotion.Identify(root.name);
            float target;
            switch (kind)
            {
                case Kind.Butterfly: target = 0.42f; break;
                case Kind.Bee: target = 0.20f; break;
                case Kind.Ant: target = 0.15f; ants.Add(root); break;
                case Kind.Spider: target = 0.32f; spiders.Add(root); break;
                case Kind.Ladybug: target = 0.16f; break;
                default: continue;
            }
            Bounds before = GetBounds(root);
            float size = Size(before);
            if (size < 0.000001f) continue;
            root.transform.localScale *= target / size;
            Bounds after = GetBounds(root);
            bool flying = kind == Kind.Butterfly || kind == Kind.Bee;
            Vector3 oldPoint = flying ? before.center : new Vector3(before.center.x, before.min.y, before.center.z);
            Vector3 newPoint = flying ? after.center : new Vector3(after.center.x, after.min.y, after.center.z);
            root.transform.position += oldPoint - newPoint;
            if (PrefabUtility.IsPartOfPrefabInstance(root.transform))
                PrefabUtility.RecordPrefabInstancePropertyModifications(root.transform);
            root.GetComponent<GardenBugAppearance>()?.Apply(kind);
            count++;
        }
        if (ants.Count > 0)
        {
            for (int i = 0; i < spiders.Count; i++)
            {
                var spider = spiders[i];
                Bounds ant = GetBounds(ants[i % ants.Count]);
                Bounds old = GetBounds(spider);
                Vector3 desired = new Vector3(ant.center.x + 1.4f, ant.min.y, ant.center.z + 0.7f);
                spider.transform.position += desired - new Vector3(old.center.x, old.min.y, old.center.z);
                if (PrefabUtility.IsPartOfPrefabInstance(spider.transform))
                    PrefabUtility.RecordPrefabInstancePropertyModifications(spider.transform);
            }
        }
        if (count == 0) return false;
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Debug.Log($"Resized {count} visible garden bugs and placed spiders near ants.");
        return true;
    }
}
