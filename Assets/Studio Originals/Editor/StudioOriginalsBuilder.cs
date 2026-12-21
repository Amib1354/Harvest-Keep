using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEditor;
using UnityEditor.Animations;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

[InitializeOnLoad]
public static class StudioOriginalsBuilder
{
    private const string Root = "Assets/Studio Originals";
    private const string AutoBuildKey = "HarvestKeep.StudioOriginals.AutoBuilt.v1";
    private static readonly Dictionary<string, string> StoreReplacement = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
    {
        ["Daisy 1 Pink"] = "Embercup", ["Daisy 1 White"] = "Sunspoke",
        ["Daisy Pink Fallen Petals 3"] = "Lanternflare", ["Daisy White & Pink Fallen Petals 3"] = "Frostfern",
        ["Daisy White Fallen Petals 3"] = "Moonbell", ["Pansy Purple & Yellow 1"] = "Crownorchid",
        ["Pothos 4"] = "Frostfern", ["Red Roses 2"] = "Spiralcup", ["Roses Red Fallen Petals 3"] = "Spiralcup",
        ["Sunflower 2"] = "Sunspoke", ["Ant"] = "Ant", ["Bee"] = "Bee", ["Spider"] = "Spider",
        ["SM_Daisy_Single"] = "Embercup", ["SM_Dandelion_Small"] = "Cometsprig",
        ["SM_Daisy_Single_1"] = "Sunspoke",
        ["SM_Hyacinth_PastellBlue_Big"] = "Moonbell", ["SM_Rose_Black_Open"] = "Crownorchid",
        ["SM_Rose_Red_Open"] = "Spiralcup",
        ["Caterpillar"] = "Caterpillar", ["Caterpillar 1"] = "Caterpillar", ["Caterpillar 2"] = "Caterpillar",
        ["Ladybug Pink"] = "Ladybug", ["Ladybug Red"] = "Ladybug", ["Ladybug Yellow"] = "Ladybug"
    };

    static StudioOriginalsBuilder()
    {
        EditorApplication.delayCall += BuildOnceWhenAssetsAreReady;
    }

    private static void BuildOnceWhenAssetsAreReady()
    {
        if (SessionState.GetBool(AutoBuildKey, false))
        {
            return;
        }

        if (AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Flowers/Embercup.fbx") == null)
        {
            return;
        }

        try
        {
            Build();
            SessionState.SetBool(AutoBuildKey, true);
        }
        catch (Exception exception)
        {
            Debug.LogException(exception);
        }
    }

    [MenuItem("Tools/Studio Originals/Build Prefabs and Controllers")]
    public static void Build()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);

        foreach (string flower in new[]
                 {
                     "Embercup", "Moonbell", "Cometsprig", "Sunspoke",
                     "Crownorchid", "Frostfern", "Spiralcup", "Lanternflare",
                     "Poppy", "Clover", "Sweetpea", "Iris"
                 })
        {
            string modelPath = $"{Root}/Flowers/{flower}.fbx";
            BuildFlowerPrefab(flower, modelPath);
        }

        BuildAnimatedBug("Ant_Walk", "Ant", 10f);
        BuildAnimatedBug("Bee_Fly", "Bee", 10f);
        BuildAnimatedBug("Spider_Walk", "Spider", 10f);
        BuildAnimatedBug("Caterpillar_Walk", "Caterpillar", 10f);
        BuildAnimatedBug("Ladybug_Walk", "Ladybug", 1f);
        BuildAnimatedBug("Butterfly_Fly", "Butterfly", 10f);

        AssetDatabase.SaveAssets();
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        Debug.Log("Studio Originals: finished building flower prefabs and animated bug prefabs.");
    }

    [MenuItem("Tools/Studio Originals/Replace Store Models in GetStarted Scene")]
    public static void ReplaceStoreModelsInGetStartedScene()
    {
        string scenePath = "Assets/Scenes/GetStarted_Scene.unity";
        Scene scene = EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Additive);
        int replaced = 0;
        HashSet<string> existingNames = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            foreach (Transform candidate in rootObject.GetComponentsInChildren<Transform>(true))
            {
                if (!TryGetStoreReplacement(candidate.gameObject, out _))
                {
                    existingNames.Add(candidate.gameObject.name);
                }
            }
        }
        foreach (GameObject rootObject in scene.GetRootGameObjects())
        {
            foreach (Transform candidate in rootObject.GetComponentsInChildren<Transform>(true).ToArray())
            {
                if (candidate == null)
                {
                    continue;
                }

                GameObject oldObject = candidate.gameObject;
                if (!TryGetStoreReplacement(oldObject, out string replacementName))
                {
                    continue;
                }

                GameObject prefab = AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/" +
                    (replacementName is "Ant" or "Bee" or "Spider" or "Caterpillar" or "Ladybug"
                        ? $"Bugs/Prefabs/{replacementName}.prefab"
                        : $"Flowers/Prefabs/{replacementName}.prefab"));
                if (prefab == null)
                {
                    Debug.LogError($"Studio Originals: replacement prefab missing: {replacementName}");
                    continue;
                }

                Transform parent = oldObject.transform.parent;
                Vector3 localPosition = oldObject.transform.localPosition;
                Quaternion localRotation = oldObject.transform.localRotation;
                Vector3 localScale = oldObject.transform.localScale;
                int siblingIndex = oldObject.transform.GetSiblingIndex();
                int layer = oldObject.layer;
                bool isStatic = oldObject.isStatic;
                string instanceName = replacementName;
                int instanceNumber = 2;
                while (existingNames.Contains(instanceName))
                {
                    instanceName = $"{replacementName} {instanceNumber++}";
                }
                existingNames.Add(instanceName);

                GameObject newObject = PrefabUtility.InstantiatePrefab(prefab, scene) as GameObject;
                if (newObject == null)
                {
                    Debug.LogError($"Studio Originals: could not instantiate {replacementName}");
                    continue;
                }

                newObject.name = instanceName;
                newObject.layer = layer;
                newObject.isStatic = isStatic;
                newObject.transform.SetParent(parent, false);
                newObject.transform.localPosition = localPosition;
                newObject.transform.localRotation = localRotation;
                newObject.transform.localScale = localScale;
                int siblingCount = parent != null ? parent.childCount : scene.rootCount;
                newObject.transform.SetSiblingIndex(Mathf.Clamp(siblingIndex, 0, Math.Max(0, siblingCount - 1)));
                UnityEngine.Object.DestroyImmediate(oldObject);
                replaced++;
            }
        }

        EditorSceneManager.SaveScene(scene);
        EditorSceneManager.CloseScene(scene, true);
        Debug.Log($"Studio Originals: replaced {replaced} Store model instances in {scenePath}.");
    }

    private static bool TryGetStoreReplacement(GameObject instance, out string replacementName)
    {
        string candidateName = instance.name.Replace(" (Clone)", string.Empty);
        if (StoreReplacement.TryGetValue(candidateName, out replacementName))
        {
            return true;
        }

        int suffix = candidateName.LastIndexOf('_');
        if (suffix > 0 && int.TryParse(candidateName.Substring(suffix + 1), out _))
        {
            candidateName = candidateName.Substring(0, suffix);
            if (StoreReplacement.TryGetValue(candidateName, out replacementName))
            {
                return true;
            }
        }

        GameObject source = PrefabUtility.GetCorrespondingObjectFromSource(instance) as GameObject;
        candidateName = source != null ? source.name : candidateName;
        suffix = candidateName.LastIndexOf('_');
        if (suffix > 0 && int.TryParse(candidateName.Substring(suffix + 1), out _))
        {
            candidateName = candidateName.Substring(0, suffix);
        }
        return StoreReplacement.TryGetValue(candidateName, out replacementName);
    }

    [MenuItem("Tools/Studio Originals/Reload GetStarted Scene")]
    public static void ReloadGetStartedScene()
    {
        const string scenePath = "Assets/Scenes/GetStarted_Scene.unity";
        EditorSceneManager.OpenScene(scenePath, OpenSceneMode.Single);
    }

    private static void BuildFlowerPrefab(string name, string modelPath)
    {
        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        if (model == null)
        {
            throw new InvalidOperationException($"Could not load flower model: {modelPath}");
        }

        string prefabDirectory = $"{Root}/Flowers/Prefabs";
        Directory.CreateDirectory(Path.GetFullPath(prefabDirectory));
        string prefabPath = $"{prefabDirectory}/{name}.prefab";
        SavePrefab(model, prefabPath, name, null, 100f, null);
        Debug.Log($"Created flower prefab: {prefabPath}");
    }

    private static void BuildAnimatedBug(string modelName, string displayName, float scale)
    {
        string modelPath = $"{Root}/Bugs/{modelName}.fbx";
        ModelImporter importer = AssetImporter.GetAtPath(modelPath) as ModelImporter;
        if (importer == null)
        {
            throw new InvalidOperationException($"Could not find FBX importer: {modelPath}");
        }

        importer.animationType = ModelImporterAnimationType.Generic;
        importer.avatarSetup = ModelImporterAvatarSetup.CreateFromThisModel;
        importer.importAnimation = true;
        ModelImporterClipAnimation[] clips = importer.defaultClipAnimations;
        if (clips.Length == 0)
        {
            throw new InvalidOperationException($"No animation clips were imported from {modelPath}");
        }

        foreach (ModelImporterClipAnimation clip in clips)
        {
            clip.name = modelName;
            clip.loopTime = true;
            clip.loopPose = true;
        }

        importer.clipAnimations = clips;
        importer.SaveAndReimport();

        GameObject model = AssetDatabase.LoadAssetAtPath<GameObject>(modelPath);
        AnimationClip animation = AssetDatabase.LoadAllAssetsAtPath(modelPath)
            .OfType<AnimationClip>()
            .FirstOrDefault(clip => !clip.name.StartsWith("__", StringComparison.Ordinal));
        Avatar avatar = AssetDatabase.LoadAllAssetsAtPath(modelPath)
            .OfType<Avatar>()
            .FirstOrDefault(candidate => candidate.isValid && candidate.isHuman == false);

        if (model == null || animation == null)
        {
            throw new InvalidOperationException($"The model or animation clip could not be loaded from {modelPath}");
        }

        string controllerDirectory = $"{Root}/Bugs/Controllers";
        string prefabDirectory = $"{Root}/Bugs/Prefabs";
        Directory.CreateDirectory(Path.GetFullPath(controllerDirectory));
        Directory.CreateDirectory(Path.GetFullPath(prefabDirectory));

        string controllerPath = $"{controllerDirectory}/{modelName}.controller";
        if (AssetDatabase.LoadAssetAtPath<AnimatorController>(controllerPath) != null)
        {
            AssetDatabase.DeleteAsset(controllerPath);
        }

        AnimatorController controller = AnimatorController.CreateAnimatorControllerAtPath(controllerPath);
        AnimatorState state = controller.layers[0].stateMachine.AddState(modelName);
        state.motion = animation;
        controller.layers[0].stateMachine.defaultState = state;
        EditorUtility.SetDirty(controller);

        string prefabPath = $"{prefabDirectory}/{displayName}.prefab";
        SavePrefab(model, prefabPath, displayName, controller, scale, avatar);
        Debug.Log($"Created animated bug prefab: {prefabPath} using clip {animation.name}");
    }

    private static void SavePrefab(
        GameObject model,
        string prefabPath,
        string name,
        RuntimeAnimatorController controller,
        float scale,
        Avatar avatar)
    {
        GameObject instance = PrefabUtility.InstantiatePrefab(model) as GameObject;
        if (instance == null)
        {
            throw new InvalidOperationException($"Could not instantiate model for {prefabPath}");
        }

        instance.name = name;
        instance.transform.localScale = Vector3.one * scale;
        if (name == "Caterpillar")
        {
            // The source FBX's body chain imports along Unity's up axis. Lay
            // the whole rig onto the ground so its segments and prolegs read
            // as a crawling caterpillar in the garden.
            instance.transform.localRotation = Quaternion.Euler(0f, 0f, 90f);
            BuildCaterpillarLegVisuals(instance);
        }
        if (controller != null)
        {
            Animator animator = instance.GetComponent<Animator>() ?? instance.AddComponent<Animator>();
            animator.runtimeAnimatorController = controller;
            animator.avatar = avatar;
            animator.applyRootMotion = false;
            animator.cullingMode = AnimatorCullingMode.AlwaysAnimate;
            if (name == "Caterpillar") animator.enabled = false;
        }

        if (name == "Butterfly")
        {
            instance.AddComponent<MonarchFlight>();
        }

        PrefabUtility.SaveAsPrefabAsset(instance, prefabPath);
        UnityEngine.Object.DestroyImmediate(instance);
    }

    private static void BuildCaterpillarLegVisuals(GameObject caterpillar)
    {
        foreach (Transform child in caterpillar.GetComponentsInChildren<Transform>(true))
        {
            if (child.name.Contains("Caterpillar Prolegs"))
            {
                Renderer detached = child.GetComponent<Renderer>();
                if (detached != null) detached.enabled = false;
            }
        }

        Renderer body = caterpillar.GetComponentsInChildren<SkinnedMeshRenderer>(true)
            .FirstOrDefault(renderer => !renderer.name.Contains("Prolegs"));
        if (body == null) return;
        Bounds bounds = body.bounds;
        Vector3 bodyAxis = bounds.size.x >= bounds.size.z ? Vector3.right : Vector3.forward;
        float bodyLength = Mathf.Max(bounds.size.x, bounds.size.z);
        float legLength = Mathf.Clamp(bodyLength / 8f * .48f, .025f, .07f);
        float legDiameter = Mathf.Clamp(bounds.size.y * .24f, .007f, .015f);
        Material legMaterial = body.sharedMaterial;
        CaterpillarProlegCycle cycle = caterpillar.GetComponent<CaterpillarProlegCycle>() ?? caterpillar.AddComponent<CaterpillarProlegCycle>();
        cycle.legs = new Transform[16];

        for (int segment = 1; segment <= 8; segment++)
        for (int sideIndex = 0; sideIndex < 2; sideIndex++)
        {
            int index = (segment - 1) * 2 + sideIndex;
            GameObject leg = GameObject.CreatePrimitive(PrimitiveType.Capsule);
            leg.name = $"Crawl Proleg {segment:00} {(sideIndex == 0 ? "L" : "R")}";
            Collider collider = leg.GetComponent<Collider>();
            if (collider != null) UnityEngine.Object.DestroyImmediate(collider);
            Renderer renderer = leg.GetComponent<Renderer>();
            if (legMaterial != null) renderer.sharedMaterial = legMaterial;
            Vector3 sideAxis = Vector3.Cross(Vector3.up, bodyAxis).normalized;
            float along = Mathf.Lerp(-bodyLength * .39f, bodyLength * .39f, (segment - .5f) / 8f);
            float sideOffset = (bodyAxis == Vector3.right ? bounds.extents.z : bounds.extents.x) * .35f;
            Vector3 basePoint = bounds.center + bodyAxis * along - Vector3.up * bounds.extents.y
                + sideAxis * (sideIndex == 0 ? -1f : 1f) * sideOffset;
            leg.transform.position = basePoint - Vector3.up * (legLength * .5f);
            leg.transform.rotation = Quaternion.identity;
            leg.transform.SetParent(caterpillar.transform, true);
            leg.transform.localScale = new Vector3(
                legDiameter / Mathf.Max(.0001f, caterpillar.transform.lossyScale.x),
                legLength * .5f / Mathf.Max(.0001f, caterpillar.transform.lossyScale.y),
                legDiameter / Mathf.Max(.0001f, caterpillar.transform.lossyScale.z));
            cycle.legs[index] = leg.transform;
        }
    }
}
