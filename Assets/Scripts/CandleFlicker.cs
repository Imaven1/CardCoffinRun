using UnityEngine;

public class CandleFlicker : MonoBehaviour
{
    public Light candleLight;
    public Renderer flameRenderer;          // emissive flame mesh (optional)
    public float baseIntensity = 1.5f;
    public float flickerAmount = 0.4f;
    public float speed = 6f;
    public Color emissionColor = new Color(1f, 0.55f, 0.15f);

    float seed;
    MaterialPropertyBlock mpb;
    static readonly int EmissionId = Shader.PropertyToID("_EmissionColor");

    void Start()
    {
        seed = Random.value * 100f;
        mpb = new MaterialPropertyBlock();
    }

    void Update()
    {
        float n = Mathf.PerlinNoise(seed, Time.time * speed);
        float k = 1f + (n - 0.5f) * 2f * flickerAmount;

        if (candleLight != null) candleLight.intensity = baseIntensity * k;

        if (flameRenderer != null)
        {
            flameRenderer.GetPropertyBlock(mpb);
            mpb.SetColor(EmissionId, emissionColor * (2f * k));
            flameRenderer.SetPropertyBlock(mpb);
        }
    }
}