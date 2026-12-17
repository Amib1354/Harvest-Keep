using UnityEngine;

/// <summary>
/// Knows where things are in the garden: the shoreline, the path and the height of the ground.
/// The shore and path formulas are the same ones used to model the terrain in Blender.
/// </summary>
public static class GardenMap
{
    public const float WaterLevel = -0.34f;
    public static readonly Vector2 PondCentre = new Vector2(-9.6f, -6.6f);
    private static readonly Vector2 PondRadius = new Vector2(3.7f, 3.1f);
    private static readonly RaycastHit[] Hits = new RaycastHit[24];

    /// <summary>0 in the middle of the pond, 1 on the shoreline, more than 1 on land.</summary>
    public static float Shore(float x, float z)
    {
        float px = (x - PondCentre.x) / PondRadius.x, pz = (z - PondCentre.y) / PondRadius.y;
        float a = Mathf.Atan2(pz, px);
        float wobble = 1f + 0.10f * Mathf.Sin(2f * a + 0.6f) + 0.07f * Mathf.Sin(3f * a + 2f) + 0.035f * Mathf.Sin(5f * a + 1f);
        return Mathf.Sqrt(px * px + pz * pz) / wobble;
    }

    public static float PathX(float z) => 3.7f * Mathf.Sin(z * 0.105f) + 0.8f * Mathf.Sin(z * 0.29f);

    /// <summary>Finds the highest solid surface at (x, z), ignoring the player and triggers.</summary>
    public static bool Surface(float x, float z, out RaycastHit best, float fromHeight = 30f)
    {
        best = default;
        int n = Physics.RaycastNonAlloc(new Vector3(x, fromHeight, z), Vector3.down, Hits, 80f, ~0, QueryTriggerInteraction.Ignore);
        bool found = false;
        for (int i = 0; i < n; i++)
        {
            if (Hits[i].collider is CharacterController) continue;
            if (!found || Hits[i].point.y > best.point.y) { best = Hits[i]; found = true; }
        }
        return found;
    }
}
