using UnityEngine;

/// <summary>
/// Places candle prefabs on top of tombs. Only every Nth candle keeps its real-time light,
/// flicker script and smoke particles, so the scene stays cheap. All other candles are
/// just emissive meshes that still glow (and pick up bloom).
/// Use: add to an empty object, drag the tomb generator objects into Tomb Parents,
/// assign the candle prefab, then right-click the header -> Scatter.
/// </summary>
public class CandleScatter : MonoBehaviour
{
    [Header("Sources")]
    public Transform[] tombParents;          // e.g. CemetaryGenerator, CemetaryGenerator_crosses
    public GameObject candlePrefab;          // wax + emissive flame + Light + CandleFlicker (+ smoke)
    public string tombNamePrefix = "Tomb";   // only children whose name starts with this get candles

    [Header("Amount")]
    [Range(0f, 1f)] public float candleChance = 0.25f;
    public int maxCandles = 150;
    public int realtimeLightEvery = 10;      // every Nth candle keeps light + flicker + smoke

    [Header("Placement")]
    public float edgeInset = 0.2f;           // keep candles this far from the tomb edge
    public Vector2 scaleRange = new Vector2(0.8f, 1.3f);

    [Header("Randomness")]
    public int seed = 42;

    [ContextMenu("Scatter")]
    void Scatter()
    {
        Clear();
        if (candlePrefab == null || tombParents == null) return;

        Random.InitState(seed);
        int placed = 0;

        foreach (var parent in tombParents)
        {
            if (parent == null) continue;

            foreach (Transform tomb in parent)
            {
                if (placed >= maxCandles) return;
                if (!tomb.name.StartsWith(tombNamePrefix)) continue;
                if (Random.value > candleChance) continue;

                var rend = tomb.GetComponentInChildren<Renderer>();
                if (rend == null) continue;

                Bounds b = rend.bounds;
                Vector3 point = new Vector3(
                    Random.Range(b.min.x + edgeInset, b.max.x - edgeInset),
                    b.max.y,
                    Random.Range(b.min.z + edgeInset, b.max.z - edgeInset));

                // Find the real surface so rotated or tiered tombs still work
                var col = tomb.GetComponentInChildren<Collider>();
                if (col != null)
                {
                    Ray ray = new Ray(new Vector3(point.x, b.max.y + 1f, point.z), Vector3.down);
                    if (!col.Raycast(ray, out RaycastHit hit, 3f)) continue; // missed the tomb, skip
                    point = hit.point;
                }

                var candle = Instantiate(candlePrefab, point, Quaternion.Euler(0, Random.Range(0f, 360f), 0), transform);
                candle.transform.localScale *= Random.Range(scaleRange.x, scaleRange.y);

                bool realtime = realtimeLightEvery > 0 && placed % realtimeLightEvery == 0;
                if (!realtime) MakeCheap(candle);

                placed++;
            }
        }
    }

    // Keep the glowing mesh, switch off the expensive parts
    static void MakeCheap(GameObject candle)
    {
        foreach (var l in candle.GetComponentsInChildren<Light>(true)) l.enabled = false;
        foreach (var f in candle.GetComponentsInChildren<CandleFlicker>(true)) f.enabled = false;
        foreach (var ps in candle.GetComponentsInChildren<ParticleSystem>(true)) ps.gameObject.SetActive(false);
    }

    [ContextMenu("Clear")]
    void Clear()
    {
        for (int i = transform.childCount - 1; i >= 0; i--)
            DestroyImmediate(transform.GetChild(i).gameObject);
    }
}