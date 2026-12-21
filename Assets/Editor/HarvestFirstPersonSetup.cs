using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class HarvestFirstPersonSetup
{
    private const string ScenePath = "Assets/Scenes/Harvest_Garden_Showcase.unity";
    private const string PlayerFolder = "Assets/Studio Originals/Player";
    private const string PrefabPath = PlayerFolder + "/HarvestPlayer.prefab";

    [MenuItem("Harvest/Create First-Person Player")]
    public static void CreatePlayer()
    {
        if (!AssetDatabase.IsValidFolder(PlayerFolder))
            AssetDatabase.CreateFolder("Assets/Studio Originals", "Player");

        var root = new GameObject("Harvest Player");
        root.transform.position = new Vector3(0f, 0.08f, -4f);
        var controller = root.AddComponent<CharacterController>();
        controller.height = 1.8f;
        controller.radius = 0.32f;
        controller.center = new Vector3(0f, 0.9f, 0f);
        controller.stepOffset = 0.32f;
        controller.slopeLimit = 48f;
        controller.skinWidth = 0.06f;

        var body = GameObject.CreatePrimitive(PrimitiveType.Capsule);
        body.name = "Player body (first-person view)";
        body.transform.SetParent(root.transform, false);
        body.transform.localPosition = new Vector3(0f, 0.9f, 0f);
        body.transform.localScale = new Vector3(0.55f, 0.88f, 0.55f);
        Object.DestroyImmediate(body.GetComponent<Collider>());
        body.GetComponent<Renderer>().enabled = false;

        var cameraPivot = new GameObject("View Pivot").transform;
        cameraPivot.SetParent(root.transform, false);
        cameraPivot.localPosition = new Vector3(0f, 1.62f, 0f);
        var cameraObject = new GameObject("First Person Camera");
        cameraObject.tag = "MainCamera";
        cameraObject.transform.SetParent(cameraPivot, false);
        var camera = cameraObject.AddComponent<Camera>();
        camera.fieldOfView = 72f;
        camera.nearClipPlane = 0.05f;
        cameraObject.AddComponent<AudioListener>();

        var firstPerson = root.AddComponent<HarvestFirstPersonController>();
        var serialized = new SerializedObject(firstPerson);
        serialized.FindProperty("cameraPivot").objectReferenceValue = cameraPivot;
        serialized.ApplyModifiedPropertiesWithoutUndo();

        PrefabUtility.SaveAsPrefabAsset(root, PrefabPath);
        Object.DestroyImmediate(root);
        AssetDatabase.SaveAssets();

        Scene scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        foreach (var existingCamera in Object.FindObjectsByType<Camera>(FindObjectsSortMode.None))
        {
            if (existingCamera.CompareTag("MainCamera")) existingCamera.tag = "Untagged";
            existingCamera.enabled = false;
            var listener = existingCamera.GetComponent<AudioListener>();
            if (listener != null) listener.enabled = false;
        }

        var oldPlayer = GameObject.Find("Harvest Player");
        if (oldPlayer != null) Object.DestroyImmediate(oldPlayer);
        var prefab = AssetDatabase.LoadAssetAtPath<GameObject>(PrefabPath);
        var player = (GameObject)PrefabUtility.InstantiatePrefab(prefab, scene);
        player.transform.position = new Vector3(0f, 0.08f, -4f);
        EditorSceneManager.MarkSceneDirty(scene);
        EditorSceneManager.SaveScene(scene);
        Selection.activeGameObject = player;
        Debug.Log("First-person player added. Use WASD, mouse, Space, Shift, and Esc.");
    }
}
