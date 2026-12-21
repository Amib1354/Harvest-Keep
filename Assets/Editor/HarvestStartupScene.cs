using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class HarvestStartupScene
{
    private const string Garden = "Assets/Scenes/Harvest_Garden_Showcase.unity";
    private const string Starter = "Assets/Scenes/GetStarted_Scene.unity";
    private const string SessionKey = "HarvestStartupSceneCheckedV3";
    private static bool queued;

    static HarvestStartupScene()
    {
        // Unity can restore its previous scene after editor scripts have loaded.
        EditorSceneManager.sceneOpened += OnSceneOpened;
        QueueCheck();
    }

    private static void OnSceneOpened(Scene scene, OpenSceneMode mode)
    {
        if (scene.path == Starter) QueueCheck();
    }

    private static void QueueCheck()
    {
        if (queued) return;
        queued = true;
        EditorApplication.delayCall += Check;
    }

    private static void Check()
    {
        queued = false;
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode)
        {
            EditorApplication.update -= WaitUntilReady;
            EditorApplication.update += WaitUntilReady;
            return;
        }
        var garden = AssetDatabase.LoadAssetAtPath<SceneAsset>(Garden);
        if (garden == null) return;
        EditorSceneManager.playModeStartScene = garden;
        var scenes = EditorBuildSettings.scenes;
        if (scenes.Length == 0 || scenes[0].path != Garden || !scenes[0].enabled)
            EditorBuildSettings.scenes = new[] { new EditorBuildSettingsScene(Garden, true) }
                .Concat(scenes.Where(s => s.path != Garden)).ToArray();

        var current = SceneManager.GetActiveScene();
        if (!current.IsValid() || !current.isLoaded)
        {
            EditorApplication.update -= WaitUntilReady;
            EditorApplication.update += WaitUntilReady;
            return;
        }
        bool firstCheck = !SessionState.GetBool(SessionKey, false);
        SessionState.SetBool(SessionKey, true);
        // Also catch a later restoration of the starter scene.
        if ((firstCheck || current.path == Starter) && current.path != Garden && !current.isDirty)
        {
            EditorSceneManager.OpenScene(Garden, OpenSceneMode.Single);
            EditorApplication.delayCall += HarvestGardenViewSetup.FrameGarden;
            Debug.Log("Opened the Harvest garden game scene automatically.");
        }
        else if (firstCheck && current.path == Garden)
            HarvestGardenViewSetup.FrameGarden();
    }

    private static void WaitUntilReady()
    {
        if (EditorApplication.isCompiling || EditorApplication.isUpdating ||
            EditorApplication.isPlayingOrWillChangePlaymode) return;
        EditorApplication.update -= WaitUntilReady;
        QueueCheck();
    }

    [MenuItem("Harvest/Open Garden Game Scene")]
    public static void OpenGarden()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode) return;
        if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
        EditorSceneManager.OpenScene(Garden, OpenSceneMode.Single);
        EditorApplication.delayCall += HarvestGardenViewSetup.FrameGarden;
    }
}
