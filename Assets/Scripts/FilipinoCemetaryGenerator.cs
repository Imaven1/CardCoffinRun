using UnityEngine;
using UnityEngine.Splines;

/// <summary>
/// Spawns dense, colorful above-ground tombs inside a spline-defined plot.
/// Use: add to an empty object placed at (or just outside) one corner of the plot,
/// assign prefabs + fence spline, then right-click the component header -> Spawn.
/// Edit-mode tool: nothing runs when the game starts.
/// </summary>
public class FilipinoCemeterySpawner : MonoBehaviour
{
    [Header("Prefabs (box must be 1x1x1)")]
    public GameObject tombPrefab;
    public GameObject crossPrefab;      // optional
    public GameObject plaquePrefab;     // optional, thin, facing -Z
    public bool boxPivotAtBase = true;  // false = pivot at center

    [Header("Layout")]
    public int tombsPerRow = 30;        // make the grid bigger than the plot; anything outside is skipped
    public int rows = 20;
    public int rowsPerBlock = 2;        // rows touching before a walkway
    public float tombGap = 0.15f;       // gap inside a block
    public float walkway = 0.9f;        // gap between blocks
    public Vector2 widthRange = new Vector2(0.9f, 1.3f);
    public Vector2 lengthRange = new Vector2(2.0f, 2.4f);
    [Range(0f, 0.3f)] public float lengthJitterPerTomb = 0.1f;
    [Tooltip("Scales tomb width, length, height and cross size. Gaps and walkways are not scaled.")]
    public float sizeMultiplier = 1.5f;

    [Header("Height")]
    public Vector2 lowHeight = new Vector2(0.3f, 0.6f);
    public Vector2 highHeight = new Vector2(0.8f, 1.2f);
    [Range(0, 1)] public float tallChance = 0.4f;
    [Range(0, 1)] public float secondTierChance = 0.35f;
    public Vector2 tierHeight = new Vector2(0.4f, 0.7f);
    [Range(0, 1)] public float crossChance = 0.5f;
    public Vector2 crossScale = new Vector2(0.3f, 0.5f);

    [Header("Boundary (fence spline)")]
    public SplineContainer fenceSpline;     // the spline your fence uses (should be Closed)
    public int fenceSplineIndex = 0;
    public int boundarySamples = 200;
    public float fenceMargin = 1.0f;        // keep tombs this far inside the fence

    [Header("Clear lane (optional, e.g. gate to church)")]
    public SplineContainer pathSpline;
    public int pathSplineIndex = 0;
    public float pathHalfWidth = 1.5f;      // half the width of the lane kept clear
    public int pathSamples = 100;

    [Header("Terrain & Color")]
    public float maxSlopeStep = 1.5f;       // skip spots where terrain varies more than this under one tomb
    public Color[] palette;

    [Header("Randomness")]
    public bool useFixedSeed = true;
    public int seed = 1234;

    static readonly int BaseColorId = Shader.PropertyToID("_BaseColor"); // URP Lit
    static readonly int ColorId = Shader.PropertyToID("_Color");         // Built-in

    Vector3[] boundary;
    Vector3[] path;

    // ------------------------------------------------------------------
    [ContextMenu("Spawn")]
    void Spawn()
    {
        Clear();

        var terrain = Terrain.activeTerrain;
        if (terrain == null || tombPrefab == null)
        {
            Debug.LogWarning("FilipinoCemeterySpawner: needs an active Terrain and a Tomb Prefab.");
            return;
        }

        if (useFixedSeed) Random.InitState(seed);

        boundary = SampleSpline(fenceSpline, fenceSplineIndex, boundarySamples);
        path = SampleSpline(pathSpline, pathSplineIndex, pathSamples);

        float z = 0f;
        for (int r = 0; r < rows; r++)
        {
            float rowLen = Random.Range(lengthRange.x, lengthRange.y) * sizeMultiplier;
            float x = 0f;

            for (int c = 0; c < tombsPerRow; c++)
            {
                float w = Random.Range(widthRange.x, widthRange.y) * sizeMultiplier;
                float l = rowLen + Random.Range(-lengthJitterPerTomb, lengthJitterPerTomb) * sizeMultiplier;
                PlaceTomb(terrain, new Vector3(x + w * 0.5f, 0, z + l * 0.5f), w, l);
                x += w + tombGap;
            }

            bool endOfBlock = (r + 1) % rowsPerBlock == 0;
            z += rowLen + (endOfBlock ? walkway : tombGap);
        }
    }

    // ------------------------------------------------------------------
    void PlaceTomb(Terrain t, Vector3 local, float w, float l)
    {
        // Footprint check: all four corners and the center must be inside the fence and off the path
        for (int i = 0; i < 5; i++)
        {
            Vector3 offset = Vector3.zero;
            if (i < 4)
                offset = new Vector3((i % 2 == 0 ? -1 : 1) * w * 0.5f, 0,
                                     (i < 2 ? -1 : 1) * l * 0.5f);

            Vector3 world = transform.TransformPoint(local + offset);
            if (!InsideBoundary(world)) return;
            if (OnPath(world)) return;
        }

        // Sample terrain under the four corners
        float minY = float.MaxValue, maxY = float.MinValue;
        for (int i = 0; i < 4; i++)
        {
            Vector3 corner = local + new Vector3((i % 2 == 0 ? -1 : 1) * w * 0.5f, 0,
                                                 (i < 2 ? -1 : 1) * l * 0.5f);
            float y = SampleY(t, transform.TransformPoint(corner));
            minY = Mathf.Min(minY, y);
            maxY = Mathf.Max(maxY, y);
        }
        if (maxY - minY > maxSlopeStep) return;

        bool tall = Random.value < tallChance;
        float height = (tall ? Random.Range(highHeight.x, highHeight.y)
                             : Random.Range(lowHeight.x, lowHeight.y)) * sizeMultiplier;

        float baseY = minY - 0.05f;                 // sink slightly so it never floats
        float totalH = (maxY - baseY) + height;     // from lowest corner up to the top surface

        Vector3 centerWorld = transform.TransformPoint(local);
        Color col = (palette != null && palette.Length > 0)
                    ? palette[Random.Range(0, palette.Length)]
                    : Color.white;

        SpawnBox(tombPrefab, centerWorld, baseY, w, totalH, l, col);
        float topY = baseY + totalH;

        // Optional upper tier
        if (Random.value < secondTierChance)
        {
            float h2 = Random.Range(tierHeight.x, tierHeight.y) * sizeMultiplier;
            float w2 = w * Random.Range(0.6f, 0.85f);
            float l2 = l * Random.Range(0.4f, 0.7f);
            Vector3 off = transform.TransformDirection(new Vector3(0, 0, -l * 0.15f));
            SpawnBox(tombPrefab, centerWorld + off, topY, w2, h2, l2, col * 0.95f);
            topY += h2;
        }

        // Cross at the head end
        if (crossPrefab != null && Random.value < crossChance)
        {
            Vector3 p = centerWorld + transform.TransformDirection(new Vector3(0, 0, l * 0.3f));
            p.y = topY;
            var cross = Instantiate(crossPrefab, p, transform.rotation, transform);
            cross.transform.localScale *= Random.Range(crossScale.x, crossScale.y) * sizeMultiplier;
        }

        // Plaque on the front face
        if (plaquePrefab != null)
        {
            Vector3 p = centerWorld + transform.TransformDirection(new Vector3(0, 0, -l * 0.5f));
            p.y = baseY + totalH * 0.6f;
            Instantiate(plaquePrefab, p, transform.rotation, transform);
        }
    }

    // Measures the prefab's real bounds, scales it to exactly w x h x l, and sits its
    // bottom at baseY, so the prefab's pivot and original size don't matter.
    void SpawnBox(GameObject prefab, Vector3 pos, float baseY, float w, float h, float l, Color col)
    {
        var go = Instantiate(prefab, Vector3.zero, Quaternion.identity);
        go.transform.localScale = Vector3.one;

        Bounds b = GetBounds(go);
        go.transform.localScale = new Vector3(w / b.size.x, h / b.size.y, l / b.size.z);

        b = GetBounds(go);
        // Vector from the mesh's base-center to the object's pivot
        Vector3 pivotOffset = go.transform.position - new Vector3(b.center.x, b.min.y, b.center.z);

        Vector3 basePoint = new Vector3(pos.x, baseY, pos.z);
        go.transform.SetPositionAndRotation(basePoint + transform.rotation * pivotOffset, transform.rotation);
        go.transform.SetParent(transform, true);

        var mpb = new MaterialPropertyBlock();
        foreach (var rend in go.GetComponentsInChildren<Renderer>())
        {
            rend.GetPropertyBlock(mpb);
            mpb.SetColor(BaseColorId, col);
            mpb.SetColor(ColorId, col);
            rend.SetPropertyBlock(mpb);
        }
    }

    static Bounds GetBounds(GameObject go)
    {
        var rends = go.GetComponentsInChildren<Renderer>();
        Bounds b = rends[0].bounds;
        for (int i = 1; i < rends.Length; i++) b.Encapsulate(rends[i].bounds);
        return b;
    }

    // ------------------------------------------------------------------
    // Spline sampling and 2D (XZ) geometry tests
    // ------------------------------------------------------------------
    Vector3[] SampleSpline(SplineContainer container, int index, int samples)
    {
        if (container == null || index < 0 || index >= container.Splines.Count) return null;

        var spline = container.Splines[index];
        int n = Mathf.Max(8, samples);
        var pts = new Vector3[n];
        for (int i = 0; i < n; i++)
        {
            // Stops short of t = 1 so a closed loop doesn't repeat its first point
            float tt = i / (float)n;
            Unity.Mathematics.float3 p = SplineUtility.EvaluatePosition(spline, tt);
            pts[i] = container.transform.TransformPoint((Vector3)p);
        }
        return pts;
    }

    bool InsideBoundary(Vector3 world)
    {
        if (boundary == null || boundary.Length < 3) return true; // no boundary assigned

        bool inside = false;
        int n = boundary.Length;
        for (int i = 0, j = n - 1; i < n; j = i++)
        {
            Vector3 a = boundary[i], b = boundary[j];
            if ((a.z > world.z) != (b.z > world.z) &&
                world.x < (b.x - a.x) * (world.z - a.z) / (b.z - a.z) + a.x)
                inside = !inside;
        }
        if (!inside) return false;

        for (int i = 0; i < n; i++)
            if (DistToSegment(world, boundary[i], boundary[(i + 1) % n]) < fenceMargin)
                return false;

        return true;
    }

    bool OnPath(Vector3 world)
    {
        if (path == null || path.Length < 2) return false;

        // Path is an open line: do not connect last point back to first
        for (int i = 0; i < path.Length - 1; i++)
            if (DistToSegment(world, path[i], path[i + 1]) < pathHalfWidth)
                return true;
        return false;
    }

    static float DistToSegment(Vector3 p, Vector3 a, Vector3 b)
    {
        Vector2 P = new Vector2(p.x, p.z), A = new Vector2(a.x, a.z), B = new Vector2(b.x, b.z);
        Vector2 ab = B - A;
        float len2 = ab.sqrMagnitude;
        float t = len2 > 0f ? Mathf.Clamp01(Vector2.Dot(P - A, ab) / len2) : 0f;
        return Vector2.Distance(P, A + ab * t);
    }

    static float SampleY(Terrain t, Vector3 p) => t.SampleHeight(p) + t.transform.position.y;

    // ------------------------------------------------------------------
    [ContextMenu("Clear")]
    void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            DestroyImmediate(transform.GetChild(i).gameObject);
    }

    void OnDrawGizmosSelected()
    {
        // Draw the sampled boundary (yellow) and clear lane (cyan) after a Spawn
        if (boundary != null)
        {
            Gizmos.color = Color.yellow;
            for (int i = 0; i < boundary.Length; i++)
                Gizmos.DrawLine(boundary[i], boundary[(i + 1) % boundary.Length]);
        }
        if (path != null)
        {
            Gizmos.color = Color.cyan;
            for (int i = 0; i < path.Length - 1; i++)
                Gizmos.DrawLine(path[i], path[i + 1]);
        }
    }
}