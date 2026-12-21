using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;
using Kind = GardenBugMotion.BugKind;

/// <summary>
/// Harvest > Build New Garden: swaps the old pond, trees and flat meadow for the Blender-made garden,
/// connects the redesigned flowers, and adds grass, the day and night cycle and the pest ecosystem.
/// It can be run again at any time; it only replaces what it made itself.
/// </summary>
public static class HarvestGardenPolish
{
    private const string ScenePath = "Assets/Scenes/Harvest_Garden_Showcase.unity";
    private const string Env = "Assets/Studio Originals/Environment";
    private const string Models = Env + "/Models";
    private const string FlowerDir = "Assets/Studio Originals/Flowers";
    private const string WorldName = "Garden World";

    private static readonly HashSet<string> FlowerNames = new HashSet<string>
    {
        "Clover", "Cometsprig", "Crownorchid", "Embercup", "Frostfern", "Iris",
        "Lanternflare", "Moonbell", "Poppy", "Spiralcup", "Sunspoke", "Sweetpea"
    };
    private static readonly HashSet<string> OldNames = new HashSet<string>
    {
        "Quiet pond", "Pond edge stone", "Tree trunk", "Leaf crown", "Rolling meadow",
        "Pond (polished)", "Trees (polished)", WorldName
    };

    private readonly struct Item
    {
        public readonly string Model; public readonly float X, Z, Yaw, Scale;
        public Item(string model, float x, float z, float yaw, float scale) { Model = model; X = x; Z = z; Yaw = yaw; Scale = scale; }
    }

    private static readonly Item[] Planting =
    {
        new Item("Tree_Oak", -17.2f, 17.3f, 40f, 1.1f), new Item("Tree_Blossom", 3.4f, -13.8f, 10f, 1.15f), new Item("Tree_Birch", -13.4f, 3.2f, 80f, 0.95f),
        new Item("Tree_Birch", -2.9f, 12.6f, 200f, 0.9f), new Item("Tree_Oak", 16.2f, -10.6f, 120f, 1.05f), new Item("Tree_Pine", -13.8f, -19.4f, 0f, 1.2f),
        new Item("Tree_Maple", 19f, -16.5f, 300f, 1.1f), new Item("Tree_Maple", 14.6f, 7.2f, 60f, 0.95f), new Item("Tree_Pine", -20f, 12f, 50f, 1.1f),
        new Item("Tree_Blossom", -15.3f, -4.3f, 250f, 1.1f), new Item("Tree_Oak", -15.2f, -12.2f, 190f, 0.95f), new Item("Tree_Birch", -6.4f, -12.6f, 30f, 1f),
        new Item("Tree_Blossom", 15.8f, -1.6f, 140f, 1.05f), new Item("Tree_Maple", 9.6f, -8.6f, 20f, 0.85f), new Item("Tree_Pine", 19.5f, 14.5f, 20f, 1.25f),
        new Item("Tree_Oak", 10.5f, 17.5f, 70f, 1f), new Item("Tree_Pine", -9.5f, 18.8f, 10f, 1.05f), new Item("Tree_Birch", 20f, 3.5f, 100f, 1.05f),
        new Item("Tree_FarPine", -35.07f, 5.65f, 51f, 0.96f), new Item("Tree_FarPine", -20.74f, 20.81f, 249f, 1.34f), new Item("Tree_FarOak", -33.23f, -12.72f, 158f, 1.06f),
        new Item("Tree_FarPine", 21.54f, -14.45f, 27f, 1.4f), new Item("Tree_FarPine", -16.36f, 26.89f, 7f, 0.99f), new Item("Tree_FarOak", 28.53f, -16.87f, 355f, 1.57f),
        new Item("Tree_FarOak", 24.16f, 20.64f, 113f, 1.35f), new Item("Tree_FarOak", 18.69f, 30.94f, 62f, 1.48f), new Item("Tree_FarPine", -25.71f, 18.55f, 172f, 1.2f),
        new Item("Tree_FarPine", 35.95f, 6.97f, 351f, 1.38f), new Item("Tree_FarPine", -19.09f, 24.19f, 243f, 1.02f), new Item("Tree_FarPine", 2.91f, 30.68f, 292f, 1.28f),
        new Item("Tree_FarOak", -30.15f, 14.15f, 154f, 1.2f), new Item("Tree_FarPine", -26.49f, -8.6f, 13f, 1.13f), new Item("Tree_FarOak", -19.63f, 29.21f, 165f, 1.09f),
        new Item("Tree_FarPine", -6.49f, 31.97f, 173f, 1.57f), new Item("Tree_FarOak", 19.7f, 34.57f, 68f, 1.44f), new Item("Tree_FarOak", -4.27f, 37.09f, 87f, 0.96f),
        new Item("Tree_FarPine", 40.76f, -4.17f, 9f, 1.16f), new Item("Tree_FarPine", 8.92f, -37.26f, 83f, 1.29f), new Item("Tree_FarPine", -3.19f, 40.02f, 58f, 1.14f),
        new Item("Tree_FarPine", 20.58f, -21.07f, 185f, 1.4f), new Item("Tree_FarPine", -6.35f, 28.38f, 250f, 1.04f), new Item("Tree_FarOak", 23.98f, -20.77f, 157f, 1.59f),
        new Item("Tree_FarPine", 35.38f, -19.48f, 150f, 1.33f), new Item("Tree_FarPine", 30.57f, -21.94f, 125f, 1.19f), new Item("Tree_FarOak", -3.03f, -33.88f, 256f, 1.54f),
        new Item("Tree_FarOak", 24.99f, 17.75f, 336f, 1.4f), new Item("Tree_FarOak", -33.77f, -9.03f, 192f, 1.41f), new Item("Tree_FarOak", -22.77f, 17.86f, 116f, 1.4f),
        new Item("Tree_FarOak", 16.63f, 20.57f, 250f, 1.44f), new Item("Tree_FarOak", -21.54f, -33.65f, 11f, 1.27f), new Item("Tree_FarPine", -26.14f, 9.66f, 123f, 1.1f),
        new Item("Tree_FarOak", -18.75f, 35.45f, 130f, 1.13f), new Item("Tree_FarOak", 9.61f, 30.44f, 331f, 1.28f), new Item("Tree_FarPine", 15.97f, -24.2f, 308f, 1.49f),
        new Item("Tree_FarPine", 4.74f, 33.27f, 142f, 1.39f), new Item("Tree_FarOak", -14.47f, 29.66f, 111f, 1.04f), new Item("Tree_FarPine", -0.3f, 25.73f, 103f, 1.56f),
        new Item("Tree_FarPine", -25.4f, -18.16f, 323f, 1.16f), new Item("Tree_FarPine", 24.8f, 25.06f, 219f, 1.46f), new Item("Tree_FarOak", -29.73f, 18.24f, 146f, 1.2f),
        new Item("Tree_FarOak", 9.74f, -25.95f, 92f, 1.58f), new Item("Tree_FarPine", -25.58f, -3.68f, 314f, 1.48f), new Item("Tree_FarOak", -23.21f, 28.5f, 49f, 1.51f),
        new Item("Tree_FarOak", -9.04f, 23.53f, 59f, 1.42f), new Item("Bush_Flower", -12.7f, 0.1f, 106f, 0.89f), new Item("Bush_Green", -3.4f, 3.3f, 66f, 0.94f),
        new Item("Bush_Flower", -3.2f, -1.2f, 310f, 1.07f), new Item("Bush_Green", 12.9f, 3f, 36f, 1.11f), new Item("Bush_Flower", 12.7f, -0.8f, 193f, 1f),
        new Item("Bush_Green", -12.8f, 11.3f, 189f, 1.09f), new Item("Bush_Flower", 12.8f, 11.8f, 288f, 1.03f), new Item("Bush_Flower", -13.9f, -9.6f, 228f, 1.01f),
        new Item("Bush_Green", -14.4f, -1.6f, 228f, 0.97f), new Item("Bush_Flower", 2.9f, -9.6f, 149f, 1.03f), new Item("Bush_Green", 4.2f, -14.9f, 257f, 0.93f),
        new Item("Bush_Green", 8.2f, -9.9f, 332f, 1.02f), new Item("Bush_Flower", 11f, -7.6f, 307f, 1.11f), new Item("Bush_Flower", -1.6f, 11.7f, 344f, 1.11f),
        new Item("Bush_Green", 16.9f, -12f, 153f, 0.98f), new Item("Bush_Green", -16.6f, -12.9f, 218f, 1.14f), new Item("Bush_Flower", -6.6f, -10.4f, 302f, 0.86f),
        new Item("Bush_Flower", 5.2f, -3.6f, 22f, 0.85f), new Item("Bush_Flower", -12.4f, 17.4f, 30f, 0.83f), new Item("Bush_Green", 17f, 6.4f, 3f, 0.91f)
    };

    [MenuItem("Harvest/Build New Garden")]
    public static void Build()
    {
        if (EditorApplication.isPlayingOrWillChangePlaymode)
        {
            Debug.LogWarning("Stop Play mode first, then run Harvest > Build New Garden again.");
            return;
        }
        if (SceneManager.GetActiveScene().path != ScenePath)
        {
            if (!EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
        }
        Scene scene = SceneManager.GetActiveScene();
        try
        {
            EditorUtility.DisplayProgressBar("Harvest Keep", "Preparing materials and models", 0.1f);
            Material flower = Foliage("HK_Flowers", 1f, 1f, 0.40f, 1.8f);
            Material tree = Foliage("HK_Trees", 1f, 0f, 0.35f, 0f);
            Material grass = Foliage("HK_Grass", 1f, 0f, 0.45f, 0f);
            Material solid = Foliage("HK_Ground", 0f, 0f, 0f, 0f);
            Material plants = Foliage("HK_Pond_Plants", 1f, 1f, 0.35f, 1.2f);
            Material water = Asset("HK_Water", "Harvest/PondWater");
            Material sky = Asset("HK_Sky", "Harvest/DaySky");
            if (flower == null || water == null || sky == null) return;

            foreach (string name in FlowerNames) Prepare($"{FlowerDir}/{name}.fbx", flower, false);
            foreach (string name in Planting.Select(i => i.Model).Distinct()) Prepare($"{Models}/{name}.fbx", tree, false);
            foreach (string name in new[] { "Grass_Lush", "Grass_Tall", "Grass_Daisy", "Grass_Violet" }) Prepare($"{Models}/{name}.fbx", grass, true);
            foreach (string name in new[] { "Garden_Ground", "Pond_Rocks", "Pond_Jetty" }) Prepare($"{Models}/{name}.fbx", solid, true);
            Prepare($"{Models}/Pond_Plants.fbx", plants, false);
            Prepare($"{Models}/Pond_Water.fbx", water, false);

            EditorUtility.DisplayProgressBar("Harvest Keep", "Building pond, meadow and trees", 0.6f);
            RemoveOld(scene);
            Transform world = new GameObject(WorldName).transform;

            GameObject ground = Place("Garden_Ground", world, Vector3.zero, 0f, 1f);
            MeshCollider groundCollider = ground.AddComponent<MeshCollider>();
            // The terrain is modelled at its real place. Make sure the pond hollow really is where the map says.
            Physics.SyncTransforms();
            float turn = 0f;
            if (!DipAt(groundCollider, GardenMap.PondCentre))
            {
                turn = 180f;
                ground.transform.rotation = Quaternion.Euler(0f, 180f, 0f) * ground.transform.rotation;
                Physics.SyncTransforms();
                if (!DipAt(groundCollider, GardenMap.PondCentre)) Debug.LogWarning("The pond hollow was not found where it should be. Please send a screenshot.");
            }
            GameObject rocks = Place("Pond_Rocks", world, Vector3.zero, turn, 1f);
            GameObject jetty = Place("Pond_Jetty", world, Vector3.zero, turn, 1f);
            Place("Pond_Plants", world, Vector3.zero, turn, 1f);
            GameObject surface = Place("Pond_Water", world, Vector3.zero, turn, 1f);
            foreach (MeshRenderer r in surface.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            Physics.SyncTransforms();

            Transform planting = new GameObject("Trees and bushes").transform;
            planting.SetParent(world, false);
            foreach (Item item in Planting)
            {
                float y = groundCollider.Raycast(new Ray(new Vector3(item.X, 60f, item.Z), Vector3.down), out RaycastHit hit, 200f) ? hit.point.y : -0.18f;
                GameObject plant = Place(item.Model, planting, new Vector3(item.X, y - 0.03f, item.Z), item.Yaw, item.Scale);
                bool far = item.Model.StartsWith("Tree_Far");
                if (item.Model.StartsWith("Tree_") && !far)
                {
                    GameObject trunk = new GameObject("Trunk collider");
                    trunk.transform.SetParent(planting, false);
                    trunk.transform.position = new Vector3(item.X, y + 1.2f, item.Z);
                    CapsuleCollider capsule = trunk.AddComponent<CapsuleCollider>();
                    capsule.radius = 0.32f * item.Scale;
                    capsule.height = 2.6f;
                }
                if (far) foreach (MeshRenderer r in plant.GetComponentsInChildren<MeshRenderer>()) r.shadowCastingMode = ShadowCastingMode.Off;
            }
            rocks.AddComponent<MeshCollider>();
            jetty.AddComponent<MeshCollider>();

            EditorUtility.DisplayProgressBar("Harvest Keep", "Grass, light and bugs", 0.85f);
            AddGrass(world, grass, groundCollider);
            AddDayAndNight(scene, world, sky);
            new GameObject("Ecosystem").AddComponent<GardenEcosystem>().transform.SetParent(world, false);
            Physics.SyncTransforms();
            FixBugs(scene);
            LiftPlayer(scene);

            AssetDatabase.SaveAssets();
            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            Debug.Log("Harvest Keep: new garden built. Press Play. F = walk, B = watch bugs, G = pest AI, hold T = fast-forward time.");
        }
        finally { EditorUtility.ClearProgressBar(); }
    }

    // ------------------------------------------------------------------ assets

    private static Material Foliage(string name, float wind, float flipBack, float translucency, float glow)
    {
        Material m = Asset(name, "Harvest/Foliage");
        if (m == null) return null;
        m.SetFloat("_Wind", wind);
        m.SetFloat("_FlipBack", flipBack);
        m.SetFloat("_Translucency", translucency);
        m.SetFloat("_Glow", glow);
        m.enableInstancing = true;
        EditorUtility.SetDirty(m);
        return m;
    }

    private static Material Asset(string name, string shaderName)
    {
        Shader shader = Shader.Find(shaderName);
        if (shader == null)
        {
            Debug.LogError($"Shader '{shaderName}' was not found. Wait for Unity to finish importing, then try again.");
            return null;
        }
        string file = $"{Env}/Materials/{name}.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(file);
        if (m == null) { m = new Material(shader); AssetDatabase.CreateAsset(m, file); }
        else m.shader = shader;
        return m;
    }

    /// <summary>Points the model at our material and keeps its hand-made normals and vertex colours.</summary>
    private static void Prepare(string path, Material material, bool readable)
    {
        ModelImporter importer = AssetImporter.GetAtPath(path) as ModelImporter;
        if (importer == null) { Debug.LogError("Model is missing: " + path); return; }
        var slot = new AssetImporter.SourceAssetIdentifier(typeof(Material), "HK_Foliage");
        bool mapped = importer.GetExternalObjectMap().TryGetValue(slot, out Object current) && current == material;
        if (mapped && importer.isReadable == readable && !importer.importAnimation) return;
        importer.materialImportMode = ModelImporterMaterialImportMode.ImportViaMaterialDescription;
        importer.AddRemap(slot, material);
        importer.importNormals = ModelImporterNormals.Import;
        importer.importAnimation = false;
        importer.animationType = ModelImporterAnimationType.None;
        importer.isReadable = readable;
        importer.SaveAndReimport();
    }

    private static GameObject Place(string model, Transform parent, Vector3 position, float yaw, float scale)
    {
        GameObject asset = AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{model}.fbx");
        if (asset == null) throw new System.InvalidOperationException("Model is missing: " + model);
        GameObject go = (GameObject)PrefabUtility.InstantiatePrefab(asset, parent);
        // Keep the turn and scale that come with the FBX and add ours on top.
        go.transform.SetPositionAndRotation(position, Quaternion.Euler(0f, yaw, 0f) * asset.transform.rotation);
        go.transform.localScale = asset.transform.localScale * scale;
        return go;
    }

    private static bool DipAt(Collider ground, Vector2 p)
    {
        return ground.Raycast(new Ray(new Vector3(p.x, 60f, p.y), Vector3.down), out RaycastHit hit, 200f) && hit.point.y < GardenMap.WaterLevel - 0.3f;
    }

    // ------------------------------------------------------------------ scene

    private static void RemoveOld(Scene scene)
    {
        List<GameObject> old = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => OldNames.Contains(t.name)).Select(t => t.gameObject).ToList();
        foreach (GameObject go in old) if (go != null) Object.DestroyImmediate(go);
    }

    private static void AddGrass(Transform world, Material material, Collider ground)
    {
        GrassField field = new GameObject("Grass").AddComponent<GrassField>();
        field.transform.SetParent(world, false);
        GameObject Load(string n) => AssetDatabase.LoadAssetAtPath<GameObject>($"{Models}/{n}.fbx");
        field.material = material;
        field.ground = ground;
        field.tufts = new[]
        {
            new GrassField.Tuft { model = Load("Grass_Lush"), weight = 1f },
            new GrassField.Tuft { model = Load("Grass_Tall"), weight = 0.14f, shoreWeight = 0.9f },
            new GrassField.Tuft { model = Load("Grass_Daisy"), weight = 0.035f },
            new GrassField.Tuft { model = Load("Grass_Violet"), weight = 0.03f }
        };
        field.Rebuild();
    }

    private static void AddDayAndNight(Scene scene, Transform world, Material sky)
    {
        List<Light> suns = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Light>(true))
            .Where(l => l.type == LightType.Directional).ToList();
        Light sun = suns.FirstOrDefault();
        if (sun == null)
        {
            sun = new GameObject("Sun and moon").AddComponent<Light>();
            sun.type = LightType.Directional;
        }
        foreach (Light extra in suns.Skip(1)) extra.enabled = false;
        sun.shadowStrength = 0.85f;

        DayNightCycle cycle = new GameObject("Day and night").AddComponent<DayNightCycle>();
        cycle.transform.SetParent(world, false);
        cycle.sun = sun;
        cycle.fireflies = AddFireflies(world);
        RenderSettings.skybox = sky;
        cycle.Apply();
        foreach (Camera cam in scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Camera>(true)))
        {
            cam.clearFlags = CameraClearFlags.Skybox;
            EditorUtility.SetDirty(cam);
        }
    }

    private static ParticleSystem AddFireflies(Transform world)
    {
        GameObject go = new GameObject("Fireflies");
        go.transform.SetParent(world, false);
        go.transform.position = new Vector3(-4f, 0.8f, 0f);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ParticleSystem.MainModule main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(5f, 9f);
        main.startSpeed = 0.12f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.035f, 0.07f);
        main.startColor = new Color(1f, 0.93f, 0.45f, 1f);
        main.maxParticles = 120;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        ParticleSystem.EmissionModule emission = ps.emission;
        emission.rateOverTime = 0f;
        ParticleSystem.ShapeModule shape = ps.shape;
        shape.shapeType = ParticleSystemShapeType.Box;
        shape.scale = new Vector3(26f, 1.6f, 24f);
        ParticleSystem.NoiseModule noise = ps.noise;
        noise.enabled = true;
        noise.strength = 0.35f;
        noise.frequency = 0.35f;
        ParticleSystem.ColorOverLifetimeModule colour = ps.colorOverLifetime;
        colour.enabled = true;
        Gradient blink = new Gradient();
        blink.SetKeys(new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0.15f, 0.35f), new GradientAlphaKey(1f, 0.55f), new GradientAlphaKey(0.2f, 0.75f), new GradientAlphaKey(0f, 1f) });
        colour.color = blink;

        string file = $"{Env}/Materials/HK_Firefly.mat";
        Material m = AssetDatabase.LoadAssetAtPath<Material>(file);
        Shader shader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
        if (m == null && shader != null)
        {
            m = new Material(shader);
            m.SetFloat("_Surface", 1f);
            m.SetFloat("_Blend", 2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha);
            m.SetFloat("_DstBlend", (float)BlendMode.One);
            m.SetFloat("_ZWrite", 0f);
            m.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
            m.SetOverrideTag("RenderType", "Transparent");
            m.renderQueue = (int)RenderQueue.Transparent;
            Texture2D dot = AssetDatabase.GetBuiltinExtraResource<Texture2D>("Default-Particle.psd");
            if (dot != null) m.SetTexture("_BaseMap", dot);
            m.SetColor("_BaseColor", new Color(1.6f, 1.5f, 0.8f, 1f));
            AssetDatabase.CreateAsset(m, file);
        }
        ParticleSystemRenderer renderer = go.GetComponent<ParticleSystemRenderer>();
        if (m != null) renderer.sharedMaterial = m;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        return ps;
    }

    private static void FixBugs(Scene scene)
    {
        List<Transform> flowers = scene.GetRootGameObjects().SelectMany(r => r.GetComponentsInChildren<Transform>(true))
            .Where(t => FlowerNames.Contains(t.name) && (t.parent == null || t.parent.name != t.name)).ToList();
        var taken = new HashSet<Transform>();
        foreach (GameObject root in scene.GetRootGameObjects())
        {
            Kind kind = GardenBugMotion.Identify(root.name);
            if (kind == Kind.Auto) continue;
            Transform bug = root.transform;
            if (kind == Kind.Butterfly)
            {
                bug.rotation = Quaternion.Euler(-90f, 0f, 0f);
                GardenBugAppearance look = root.GetComponent<GardenBugAppearance>();
                if (look != null) look.Apply(Kind.Butterfly);
            }
            else if ((kind == Kind.Caterpillar || kind == Kind.Ladybug) && flowers.Count > 0)
            {
                // The flowers changed shape, so put leaf bugs back onto a real leaf.
                Transform flower = flowers.Where(f => !taken.Contains(f)).OrderBy(f => (f.position - bug.position).sqrMagnitude).First();
                taken.Add(flower);
                Vector3 leaf = HarvestGardenViewSetup.FindLeafSurface(flower);
                Bounds b = BoundsOf(root);
                bug.position += leaf + Vector3.up * 0.003f - new Vector3(b.center.x, b.min.y, b.center.z);
                GardenBugMotion motion = root.GetComponent<GardenBugMotion>();
                if (motion != null) { motion.flowerFocus = flower; EditorUtility.SetDirty(motion); }
            }
            else if (kind == Kind.Ant || kind == Kind.Spider)
            {
                Vector3 p = bug.position;
                // Move anything that would now stand in the water back onto the bank.
                Vector3 fromPond = new Vector3(p.x - GardenMap.PondCentre.x, 0f, p.z - GardenMap.PondCentre.y);
                if (fromPond.sqrMagnitude < 0.01f) fromPond = Vector3.forward;
                for (int i = 0; i < 40 && GardenMap.Shore(p.x, p.z) < 1.3f; i++) p += fromPond.normalized * 0.2f;
                Bounds b = BoundsOf(root);
                if (GardenMap.Surface(p.x, p.z, out RaycastHit hit)) p.y = hit.point.y + (bug.position.y - b.min.y);
                bug.position = p;
            }
            if (PrefabUtility.IsPartOfPrefabInstance(bug)) PrefabUtility.RecordPrefabInstancePropertyModifications(bug);
        }
    }

    private static void LiftPlayer(Scene scene)
    {
        HarvestFirstPersonController player = scene.GetRootGameObjects()
            .SelectMany(r => r.GetComponentsInChildren<HarvestFirstPersonController>(true)).FirstOrDefault();
        if (player == null) return;
        Vector3 p = player.transform.position;
        if (!GardenMap.Surface(p.x, p.z, out RaycastHit hit)) return;
        p.y = Mathf.Max(p.y, hit.point.y + 0.12f);
        player.transform.position = p;
        if (PrefabUtility.IsPartOfPrefabInstance(player.transform)) PrefabUtility.RecordPrefabInstancePropertyModifications(player.transform);
    }

    private static Bounds BoundsOf(GameObject go)
    {
        Renderer[] all = go.GetComponentsInChildren<Renderer>(true).Where(r => r.enabled).ToArray();
        if (all.Length == 0) return new Bounds(go.transform.position, Vector3.zero);
        Bounds b = all[0].bounds;
        foreach (Renderer r in all) b.Encapsulate(r.bounds);
        return b;
    }
}
