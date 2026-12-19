using UnityEngine;
using Kind = GardenBugMotion.BugKind;

[ExecuteAlways]
public sealed class GardenBugAppearance : MonoBehaviour
{
    public Kind kind;
    private static Material pattern;
    private static readonly int KindId = Shader.PropertyToID("_Kind");
    private static readonly int TintId = Shader.PropertyToID("_Tint");
    private static readonly int CenterId = Shader.PropertyToID("_Center");
    private static readonly int ExtentsId = Shader.PropertyToID("_Extents");
    private static readonly int UId = Shader.PropertyToID("_AxisU");
    private static readonly int VId = Shader.PropertyToID("_AxisV");
    private static readonly int UpId = Shader.PropertyToID("_AxisUp");
    private static readonly int PhaseId = Shader.PropertyToID("_Phase");

    private static readonly int WalkId = Shader.PropertyToID("_Walk");
    private Renderer[] walkRenderers;
    private MaterialPropertyBlock walkBlock;
    private float lastWalk = -1f;

    private void OnEnable() { if (kind != Kind.Auto) Apply(kind); }

    /// <summary>0 = standing still, 1 = full stride. Drives the leg cycle in the bug shader.</summary>
    public void SetWalk(float value)
    {
        if (Mathf.Abs(value - lastWalk) < 0.002f) return;
        lastWalk = value;
        if (walkRenderers == null) walkRenderers = GetComponentsInChildren<Renderer>(true);
        if (walkBlock == null) walkBlock = new MaterialPropertyBlock();
        foreach (Renderer r in walkRenderers)
        {
            if (r == null) continue;
            r.GetPropertyBlock(walkBlock);
            walkBlock.SetFloat(WalkId, value);
            r.SetPropertyBlock(walkBlock);
        }
    }

    public void Apply(Kind value)
    {
        kind = value;
        if (kind != Kind.Butterfly && kind != Kind.Ladybug && kind != Kind.Ant && kind != Kind.Spider) return;
        if (pattern == null) pattern = Resources.Load<Material>("HarvestBugPattern");
        if (pattern == null) return;
        int seed = Mathf.Abs(Mathf.RoundToInt(transform.position.x * 13f + transform.position.z * 7f));
        Color tint = kind == Kind.Ant ? new Color(0.19f, 0.075f, 0.035f) :
            kind == Kind.Spider ? new Color(0.32f, 0.16f, 0.07f) :
            kind == Kind.Butterfly ?
            (seed % 3 == 0 ? new Color(1f, 0.38f, 0.055f) :
             seed % 3 == 1 ? new Color(0.08f, 0.62f, 1f) : new Color(0.72f, 0.24f, 0.92f)) :
            (seed % 2 == 0 ? new Color(0.92f, 0.09f, 0.035f) : new Color(1f, 0.32f, 0.025f));
        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
        {
            Mesh mesh = r is SkinnedMeshRenderer sk ? sk.sharedMesh :
                r.GetComponent<MeshFilter>()?.sharedMesh;
            if (mesh == null) continue;
            Bounds b = mesh.bounds;
            Vector3[] axes = { Vector3.right, Vector3.up, Vector3.forward };
            float[] vertical = new float[3], size = new float[3];
            for (int i = 0; i < 3; i++)
            {
                Vector3 world = r.transform.TransformVector(axes[i]);
                vertical[i] = Mathf.Abs(Vector3.Dot(world.normalized, Vector3.up));
                size[i] = world.magnitude * Vector3.Dot(b.extents, axes[i]);
            }
            int up = vertical[1] > vertical[0] ? 1 : 0;
            if (vertical[2] > vertical[up]) up = 2;
            int a = (up + 1) % 3, c = (up + 2) % 3;
            int u = kind == Kind.Butterfly ? (size[a] >= size[c] ? a : c) :
                                             (size[a] <= size[c] ? a : c);
            int v = u == a ? c : a;
            Material[] mats = r.sharedMaterials;
            if (mats.Length == 0) mats = new Material[1];
            for (int i = 0; i < mats.Length; i++) mats[i] = pattern;
            r.sharedMaterials = mats;
            var block = new MaterialPropertyBlock();
            r.GetPropertyBlock(block);
            block.SetFloat(KindId, (float)kind);
            block.SetColor(TintId, tint);
            block.SetVector(CenterId, b.center);
            block.SetVector(ExtentsId, new Vector3(Mathf.Max(b.extents.x, 0.0001f),
                Mathf.Max(b.extents.y, 0.0001f), Mathf.Max(b.extents.z, 0.0001f)));
            block.SetVector(UId, axes[u]);
            block.SetVector(VId, axes[v]);
            Vector3 localUp = axes[up] * Mathf.Sign(Vector3.Dot(r.transform.TransformVector(axes[up]), Vector3.up));
            block.SetVector(UpId, localUp);
            block.SetFloat(PhaseId, seed * 0.73f);
            r.SetPropertyBlock(block);
        }
    }
}
