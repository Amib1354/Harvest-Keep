using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// The pests' map of the garden and my own A* search over it (no NavMesh).
/// Each cell is open or blocked and has a base cost. Danger near spiders and the player is added
/// while searching, so pests choose a longer but safer way round.
/// </summary>
public sealed class PestGrid
{
    public const float CellSize = 0.4f;
    public const float HalfSize = 20f;
    private readonly int size;
    private readonly bool[] blocked;
    private readonly float[] cost, g, height;
    private readonly int[] parent, stamp;
    private readonly bool[] closed;
    private int search;
    private readonly MinHeap open = new MinHeap();
    private static readonly int[] Dx = { 1, -1, 0, 0, 1, 1, -1, -1 };
    private static readonly int[] Dz = { 0, 0, 1, -1, 1, -1, 1, -1 };

    public struct Danger { public Vector3 position; public float radius, weight; }

    public PestGrid()
    {
        size = Mathf.CeilToInt(HalfSize * 2f / CellSize);
        int n = size * size;
        blocked = new bool[n]; cost = new float[n]; g = new float[n]; height = new float[n];
        parent = new int[n]; stamp = new int[n]; closed = new bool[n];
        Scan();
    }

    /// <summary>Looks straight down at every cell to see what is there.</summary>
    public void Scan()
    {
        Physics.SyncTransforms();
        for (int z = 0; z < size; z++)
            for (int x = 0; x < size; x++)
            {
                int i = z * size + x;
                Vector3 p = Centre(i);
                bool hitSomething = GardenMap.Surface(p.x, p.z, out RaycastHit hit);
                // Water, tree trunks and big rocks are blocked. Bed edges are low, so pests climb them slowly.
                blocked[i] = !hitSomething || GardenMap.Shore(p.x, p.z) < 1.06f || hit.point.y > 0.5f;
                height[i] = hitSomething ? hit.point.y : 0f;
                cost[i] = hitSomething && hit.normal.y < 0.8f ? 2.5f : 1f;
            }
    }

    public bool IsOpen(Vector3 p) { int i = Index(p); return i >= 0 && !blocked[i]; }

    /// <summary>Height of the ground at the nearest cell.</summary>
    public float HeightAt(Vector3 p) { int i = Index(p); return i < 0 ? 0f : height[i]; }

    /// <summary>The middle of the closest cell an ant can stand on.</summary>
    public Vector3 ClosestOpen(Vector3 p)
    {
        int i = NearestOpen(p);
        if (i < 0) return p;
        Vector3 c = Centre(i);
        c.y = height[i];
        return c;
    }

    /// <summary>
    /// A*: always expand the cell with the lowest f = g + h, where g is the cost walked so far and
    /// h is a straight-line guess of what is left. The guess is never too high, so without danger
    /// costs changing the answer the first time the goal is reached it is the cheapest path.
    /// </summary>
    public bool FindPath(Vector3 from, Vector3 to, List<Danger> dangers, List<Vector3> path)
    {
        path.Clear();
        int start = NearestOpen(from), goal = NearestOpen(to);
        if (start < 0 || goal < 0) return false;
        search++;
        open.Clear();
        Touch(start);
        g[start] = 0f;
        parent[start] = -1;
        open.Push(start, Guess(start, goal));
        while (open.Count > 0)
        {
            int current = open.Pop();
            if (closed[current]) continue;
            if (current == goal) { Build(goal, to, path); return true; }
            closed[current] = true;
            int cx = current % size, cz = current / size;
            for (int k = 0; k < 8; k++)
            {
                int nx = cx + Dx[k], nz = cz + Dz[k];
                if (nx < 0 || nz < 0 || nx >= size || nz >= size) continue;
                int next = nz * size + nx;
                if (blocked[next]) continue;
                // Do not squeeze diagonally between two blocked corners.
                if (k >= 4 && (blocked[cz * size + nx] || blocked[nz * size + cx])) continue;
                Touch(next);
                if (closed[next]) continue;
                float step = (k < 4 ? 1f : 1.41421356f) * (cost[next] + DangerAt(Centre(next), dangers));
                float total = g[current] + step;
                if (total >= g[next]) continue;
                g[next] = total;
                parent[next] = current;
                open.Push(next, total + Guess(next, goal));
            }
        }
        return false;
    }

    private void Touch(int i)
    {
        if (stamp[i] == search) return;
        stamp[i] = search; g[i] = float.PositiveInfinity; closed[i] = false; parent[i] = -1;
    }

    private float Guess(int a, int b)
    {
        int dx = Mathf.Abs(a % size - b % size), dz = Mathf.Abs(a / size - b / size);
        return Mathf.Max(dx, dz) + 0.41421356f * Mathf.Min(dx, dz);
    }

    private static float DangerAt(Vector3 p, List<Danger> dangers)
    {
        if (dangers == null) return 0f;
        float sum = 0f;
        foreach (Danger d in dangers)
        {
            float x = p.x - d.position.x, z = p.z - d.position.z;
            float distance = Mathf.Sqrt(x * x + z * z);
            if (distance < d.radius) sum += d.weight * (1f - distance / d.radius);
        }
        return sum;
    }

    private void Build(int goal, Vector3 exact, List<Vector3> path)
    {
        for (int i = goal; i >= 0; i = parent[i]) path.Add(Centre(i));
        path.Reverse();
        if (path.Count > 0) path[path.Count - 1] = exact;
        // Drop points that lie on a straight line so pests do not stutter from cell to cell.
        for (int i = path.Count - 2; i > 0; i--)
        {
            Vector3 a = path[i] - path[i - 1], b = path[i + 1] - path[i];
            if (Mathf.Abs(a.x * b.z - a.z * b.x) < 0.0001f) path.RemoveAt(i);
        }
        if (path.Count > 1) path.RemoveAt(0);
    }

    private int Index(Vector3 p)
    {
        int x = Mathf.FloorToInt((p.x + HalfSize) / CellSize), z = Mathf.FloorToInt((p.z + HalfSize) / CellSize);
        return x < 0 || z < 0 || x >= size || z >= size ? -1 : z * size + x;
    }

    private Vector3 Centre(int i) => new Vector3((i % size + 0.5f) * CellSize - HalfSize, 0f, (i / size + 0.5f) * CellSize - HalfSize);

    private int NearestOpen(Vector3 p)
    {
        p.x = Mathf.Clamp(p.x, -HalfSize + 0.01f, HalfSize - 0.01f);
        p.z = Mathf.Clamp(p.z, -HalfSize + 0.01f, HalfSize - 0.01f);
        int i = Index(p);
        if (!blocked[i]) return i;
        int cx = i % size, cz = i / size;
        for (int r = 1; r < 12; r++)
        {
            int best = -1;
            float bestDistance = float.PositiveInfinity;
            for (int z = Mathf.Max(0, cz - r); z <= Mathf.Min(size - 1, cz + r); z++)
                for (int x = Mathf.Max(0, cx - r); x <= Mathf.Min(size - 1, cx + r); x++)
                {
                    int k = z * size + x;
                    if (blocked[k]) continue;
                    float d = (Centre(k) - new Vector3(p.x, 0f, p.z)).sqrMagnitude;
                    if (d < bestDistance) { bestDistance = d; best = k; }
                }
            if (best >= 0) return best;
        }
        return -1;
    }

    /// <summary>A small binary heap: the cheapest cell is always on top.</summary>
    private sealed class MinHeap
    {
        private readonly List<int> items = new List<int>();
        private readonly List<float> keys = new List<float>();
        public int Count => items.Count;
        public void Clear() { items.Clear(); keys.Clear(); }

        public void Push(int item, float key)
        {
            items.Add(item); keys.Add(key);
            int i = items.Count - 1;
            while (i > 0)
            {
                int up = (i - 1) / 2;
                if (keys[up] <= keys[i]) break;
                Swap(i, up);
                i = up;
            }
        }

        public int Pop()
        {
            int top = items[0], last = items.Count - 1;
            items[0] = items[last]; keys[0] = keys[last];
            items.RemoveAt(last); keys.RemoveAt(last);
            int i = 0;
            while (true)
            {
                int left = i * 2 + 1, right = left + 1, small = i;
                if (left < items.Count && keys[left] < keys[small]) small = left;
                if (right < items.Count && keys[right] < keys[small]) small = right;
                if (small == i) break;
                Swap(i, small);
                i = small;
            }
            return top;
        }

        private void Swap(int a, int b)
        {
            (items[a], items[b]) = (items[b], items[a]);
            (keys[a], keys[b]) = (keys[b], keys[a]);
        }
    }
}
