using System;
using System.IO;
using System.Linq;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.SceneManagement;

public static class GardenShowcaseBuilder
{
    private const string Root = "Assets/Studio Originals";
    private const string ScenePath = "Assets/Scenes/Harvest_Garden_Showcase.unity";
    private static readonly string[] Flowers = { "Embercup", "Moonbell", "Cometsprig", "Sunspoke", "Crownorchid", "Frostfern", "Spiralcup", "Lanternflare", "Poppy", "Clover", "Sweetpea", "Iris" };

    [MenuItem("Tools/Studio Originals/Build Garden Showcase")]
    public static void Build()
    {
        AssetDatabase.Refresh(ImportAssetOptions.ForceSynchronousImport);
        foreach (string name in Flowers)
            if (AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Flowers/Prefabs/{name}.prefab") == null)
                throw new InvalidOperationException($"Build the flower prefabs first: {name}");

        Scene scene = EditorSceneManager.NewScene(NewSceneSetup.EmptyScene, NewSceneMode.Single);
        GameObject garden = new GameObject("Harvest Garden Showcase");
        GameObject ground = new GameObject("Meadow"); ground.transform.SetParent(garden.transform);
        Material grass = Mat("Meadow Green", new Color(.22f, .43f, .19f));
        Material path = Mat("Warm Garden Path", new Color(.57f, .39f, .23f));
        Material water = Mat("Pond Water", new Color(.12f, .44f, .57f));
        Material bark = Mat("Tree Bark", new Color(.31f, .19f, .11f));
        Material canopy = Mat("Canopy", new Color(.18f, .38f, .2f));
        Material rock = Mat("Pond Stones", new Color(.39f, .43f, .37f));
        Material soil = Mat("Cultivated Soil", new Color(.31f, .18f, .105f));
        Material furrow = Mat("Fresh Furrows", new Color(.42f, .27f, .16f));
        Material timber = Mat("Raised Bed Timber", new Color(.38f, .25f, .14f));
        MakePrimitive(PrimitiveType.Plane, "Rolling meadow", ground.transform, new Vector3(0,-.18f,0), new Vector3(8,1,8), grass);
        BuildPath(garden.transform, path);
        BuildPond(garden.transform, water, rock);
        BuildTrees(garden.transform, bark, canopy);
        BuildCultivatedPlots(garden.transform, soil, furrow, timber);
        BuildBugs(garden.transform);
        LightAndCamera(garden.transform);
        EditorSceneManager.MarkSceneDirty(scene);
        Directory.CreateDirectory("Assets/Scenes");
        EditorSceneManager.SaveScene(scene, ScenePath);
        AssetDatabase.SaveAssets();
        Debug.Log($"Garden showcase saved: {ScenePath}");
    }

    private static Material Mat(string name, Color color)
    {
        string dir = $"{Root}/Environment/Materials";
        Directory.CreateDirectory(dir);
        string file = $"{dir}/{name.Replace(' ', '_')}.mat";
        Material material = AssetDatabase.LoadAssetAtPath<Material>(file);
        if (material == null)
        {
            Shader shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Standard");
            material = new Material(shader) { name = name, color = color };
            AssetDatabase.CreateAsset(material, file);
        }
        else material.color = color;
        return material;
    }

    private static GameObject MakePrimitive(PrimitiveType type, string name, Transform parent, Vector3 pos, Vector3 scale, Material material)
    {
        GameObject obj = GameObject.CreatePrimitive(type); obj.name = name; obj.transform.SetParent(parent, false);
        obj.transform.localPosition = pos; obj.transform.localScale = scale;
        Renderer r = obj.GetComponent<Renderer>(); if (r != null) r.sharedMaterial = material;
        return obj;
    }

    private static void BuildPath(Transform parent, Material material)
    {
        Vector3 prev = PathPoint(-18f);
        for (float z = -17.5f; z <= 18f; z += .65f)
        {
            Vector3 next = PathPoint(z); Vector3 delta = next - prev;
            GameObject tile = MakePrimitive(PrimitiveType.Cube, "Curving footpath", parent, (prev + next) * .5f + Vector3.up * -.045f,
                new Vector3(2.35f, .09f, delta.magnitude + .12f), material);
            tile.transform.rotation = Quaternion.LookRotation(delta.normalized, Vector3.up); prev = next;
        }
    }
    private static Vector3 PathPoint(float z) => new Vector3(3.7f * Mathf.Sin(z * .105f) + .8f * Mathf.Sin(z * .29f), 0, z);

    private static void BuildPond(Transform parent, Material water, Material rock)
    {
        MakePrimitive(PrimitiveType.Cylinder, "Quiet pond", parent, new Vector3(-8,-.06f,-4), new Vector3(4.8f,.12f,3.45f), water);
        for (int i=0;i<34;i++)
        {
            float a = i * Mathf.PI * 2f / 34f;
            Vector3 p = new Vector3(-8 + Mathf.Cos(a)*2.55f, .02f, -4 + Mathf.Sin(a)*1.9f);
            GameObject pebble=MakePrimitive(PrimitiveType.Sphere,"Pond edge stone",parent,p,new Vector3(.35f,.2f,.28f),rock);
            pebble.transform.rotation=Quaternion.Euler(i*13f,i*27f,i*7f);
        }
    }

    private static void BuildTrees(Transform parent, Material bark, Material canopy)
    {
        System.Random random = new System.Random(27);
        int placed=0, attempts=0;
        while(placed<9 && attempts++<100)
        {
            float x=(float)(random.NextDouble()*40-20), z=(float)(random.NextDouble()*40-20);
            Vector3 path=PathPoint(z);
            if(Mathf.Abs(path.x-x)<4.0f || new Vector2(x+8,z+4).magnitude<5.4f || NearAnyBed(x,z)) continue;
            float h=3.2f+(float)random.NextDouble()*2.7f; Vector3 at=new Vector3(x,0,z);
            MakePrimitive(PrimitiveType.Cylinder,"Tree trunk",parent,at+Vector3.up*h*.5f,new Vector3(.42f,h*.5f,.42f),bark);
            for(int crown=0;crown<3;crown++) MakePrimitive(PrimitiveType.Sphere,"Leaf crown",parent,
                at+Vector3.up*(h+.5f+crown*.62f)+new Vector3((crown-1)*.48f,0,0),new Vector3(2.1f,1.8f,2.0f),canopy);
            placed++;
        }
    }

    private static readonly Vector2[] BedCenters =
    {
        new Vector2(-8f,2f), new Vector2(8f,1f), new Vector2(-8f,9f), new Vector2(8f,9f)
    };

    private static bool NearAnyBed(float x,float z)
    {
        foreach(Vector2 center in BedCenters)
            if(Mathf.Abs(x-center.x)<4.2f && Mathf.Abs(z-center.y)<2.8f) return true;
        return false;
    }

    private static void BuildCultivatedPlots(Transform parent, Material soil, Material furrow, Material timber)
    {
        GameObject[] prefabs=Flowers.Select(n=>AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Flowers/Prefabs/{n}.prefab")).ToArray();
        System.Random random=new System.Random(93); int plantIndex=0;
        for(int bedIndex=0;bedIndex<BedCenters.Length;bedIndex++)
        {
            Vector2 center=BedCenters[bedIndex];
            GameObject bed=new GameObject($"Cultivated flower plot {bedIndex+1:00}"); bed.transform.SetParent(parent,false);
            bed.transform.position=new Vector3(center.x,0,center.y);
            MakePrimitive(PrimitiveType.Cube,"Rich tilled soil",bed.transform,new Vector3(0,-.03f,0),new Vector3(7.4f,.16f,4.5f),soil);
            MakePrimitive(PrimitiveType.Cube,"Timber border",bed.transform,new Vector3(0,.045f,-2.25f),new Vector3(7.65f,.25f,.16f),timber);
            MakePrimitive(PrimitiveType.Cube,"Timber border",bed.transform,new Vector3(0,.045f,2.25f),new Vector3(7.65f,.25f,.16f),timber);
            MakePrimitive(PrimitiveType.Cube,"Timber border",bed.transform,new Vector3(-3.72f,.045f,0),new Vector3(.16f,.25f,4.5f),timber);
            MakePrimitive(PrimitiveType.Cube,"Timber border",bed.transform,new Vector3(3.72f,.045f,0),new Vector3(.16f,.25f,4.5f),timber);
            for(int furrowIndex=0;furrowIndex<4;furrowIndex++)
                MakePrimitive(PrimitiveType.Cube,"Cultivation furrow",bed.transform,new Vector3(0,.055f,-1.8f+furrowIndex*1.2f),new Vector3(6.8f,.018f,.09f),furrow);

            for(int row=0;row<3;row++)
            for(int column=0;column<4;column++)
            {
                GameObject prefab=prefabs[plantIndex%prefabs.Length];
                GameObject plant=(GameObject)PrefabUtility.InstantiatePrefab(prefab);
                Quaternion importedUp=plant.transform.localRotation;
                plant.name=prefab.name; plant.transform.SetParent(bed.transform,false);
                plant.transform.localPosition=new Vector3(-2.45f+column*1.63f,.065f,-1.2f+row*1.2f);
                plant.transform.localRotation=Quaternion.Euler(0,random.Next(0,360),0)*importedUp;
                plant.transform.localScale*=.78f+(float)random.NextDouble()*.2f;
                plantIndex++;
            }
        }
    }

    private static void BuildBugs(Transform parent)
    {
        PlaceBug("Caterpillar",new Vector3(-1.6f,.08f,-3.2f));
        PlaceBug("Ant",new Vector3(2.0f,.08f,1.0f));
        PlaceBug("Bee",new Vector3(-4.1f,1.4f,3.2f));
        PlaceBug("Spider",new Vector3(4.2f,.08f,-1.4f));
        PlaceBug("Ladybug",new Vector3(-2.7f,.16f,4.0f));
        PlaceBug("Butterfly",new Vector3(1.3f,1.7f,5.0f));
        PlaceBug("Butterfly",new Vector3(5.0f,2.1f,-5.2f));
    }
    private static void PlaceBug(string name,Vector3 pos)
    {
        GameObject p=AssetDatabase.LoadAssetAtPath<GameObject>($"{Root}/Bugs/Prefabs/{name}.prefab");
        if(p==null) { Debug.LogWarning($"Bug prefab missing: {name}"); return; }
        GameObject instance=(GameObject)PrefabUtility.InstantiatePrefab(p); instance.name=name; instance.transform.position=pos;
    }

    private static void LightAndCamera(Transform parent)
    {
        RenderSettings.ambientLight=new Color(.54f,.61f,.47f); RenderSettings.fog=true; RenderSettings.fogColor=new Color(.72f,.82f,.79f); RenderSettings.fogDensity=.003f;
        GameObject light=new GameObject("Late afternoon sun"); light.transform.SetParent(parent); light.transform.rotation=Quaternion.Euler(48,-32,0);
        Light sun=light.AddComponent<Light>(); sun.type=LightType.Directional; sun.intensity=1.25f; sun.color=new Color(1f,.84f,.65f);
        GameObject camera=new GameObject("Garden overview camera"); camera.transform.SetParent(parent);
        camera.transform.position=new Vector3(0,18,-29); camera.transform.rotation=Quaternion.LookRotation(new Vector3(0,-18,31));
        Camera cam=camera.AddComponent<Camera>(); cam.fieldOfView=54; cam.farClipPlane=180; cam.tag="MainCamera";
        camera.AddComponent<AudioListener>();
    }
}
