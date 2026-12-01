using UnityEngine;
using UnityEngine.UI;

/// <summary>
/// Pulso rojo en los bordes de la pantalla cuando Roach tiene poca vida: late como un corazón (tun-tun... tun-tun...)
/// y mientras menos vida tiene, más rápido late y más fuerte se ve.
///
/// Ponlo en ROACH (el mismo objeto que tiene Health). No necesita nada más: crea su propio Canvas por código.
/// </summary>
[RequireComponent(typeof(Health))]
public class LowHealthPulse : MonoBehaviour
{
    [Header("Cuándo late")]
    [Tooltip("Empieza a latir cuando la vida baja de este porcentaje (0.3 = 30%).")]
    [SerializeField, Range(0.05f, 0.9f)] private float startBelowPercent = 0.3f;

    [Header("Velocidad (latidos por minuto)")]
    [Tooltip("Latidos por minuto justo al cruzar el porcentaje de arriba.")]
    [SerializeField] private float slowBpm = 45f;
    [Tooltip("Latidos por minuto con la vida casi en cero.")]
    [SerializeField] private float fastBpm = 105f;
    [Tooltip("Qué tan suave es cada latido. 1 = normal, 2 = el doble de suave y redondeado, 0.5 = más seco.")]
    [SerializeField, Range(0.5f, 3f)] private float softness = 1.8f;
    private float shown;

    [Header("Aspecto")]
    [SerializeField] private Color color = new Color(0.8f, 0.02f, 0.02f, 1f);
    [Tooltip("Qué tan opaco es el rojo en el pico del latido, cuando queda poca vida (0 a 1).")]
    [SerializeField, Range(0f, 1f)] private float maxAlpha = 0.85f;
    [Tooltip("Qué tan opaco es justo al empezar (con 30% de vida, por ejemplo).")]
    [SerializeField, Range(0f, 1f)] private float minAlpha = 0.35f;
    [Tooltip("Rojo suave que se queda entre latido y latido, para que no desaparezca del todo (0 = nada).")]
    [SerializeField, Range(0f, 0.5f)] private float baseGlow = 0.12f;
    [Tooltip("Qué tan hacia el centro llega el rojo. 0 = solo la orilla, 1 = casi toda la pantalla.")]
    [SerializeField, Range(0.2f, 1f)] private float coverage = 0.6f;
    [Tooltip("Segundos que tarda en aparecer y en irse el efecto.")]
    [SerializeField] private float fadeTime = 0.4f;
    [SerializeField] private int sortingOrder = 40;

    [Header("Prueba")]
    [Tooltip("-1 = normal. Pon por ejemplo 0.1 para ver el efecto sin tener poca vida (finge ese porcentaje). Vuelve a -1 después.")]
    [SerializeField, Range(-1f, 1f)] private float testPercent = -1f;
    private bool wasLow;

    private Health health;
    private Image image;
    private Canvas canvas;
    private float strength;   // 0 a 1: qué tan fuerte es el efecto ahora
    private float phase;      // 0 a 1 dentro de un latido

    private void Awake()
    {
        health = GetComponent<Health>();
        BuildOverlay();
    }

    private void OnDestroy()
    {
        if (canvas != null) Destroy(canvas.gameObject);
    }

    private void BuildOverlay()
    {
        var go = new GameObject("LowHealthPulseCanvas");
        go.transform.SetParent(transform, false);
        canvas = go.AddComponent<Canvas>();
        canvas.renderMode = RenderMode.ScreenSpaceOverlay;
        canvas.sortingOrder = sortingOrder;

        var imgGo = new GameObject("Vignette");
        imgGo.transform.SetParent(go.transform, false);
        image = imgGo.AddComponent<Image>();
        image.raycastTarget = false;
        image.sprite = MakeVignetteSprite();
        image.color = new Color(color.r, color.g, color.b, 0f);

        var rt = image.rectTransform;
        rt.anchorMin = Vector2.zero;
        rt.anchorMax = Vector2.one;
        rt.offsetMin = Vector2.zero;
        rt.offsetMax = Vector2.zero;
        image.enabled = false;
    }

    // Textura: transparente en el centro y roja hacia los bordes.
    private Sprite MakeVignetteSprite()
    {
        const int size = 128;
        var tex = new Texture2D(size, size, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[size * size];
        float inner = Mathf.Lerp(0.95f, 0.15f, coverage); // desde dónde empieza el rojo (distancia al centro)
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float nx = (x + 0.5f) / size * 2f - 1f;
                float ny = (y + 0.5f) / size * 2f - 1f;
                // Cuadrada-redondeada: el rojo sigue la forma de la pantalla.
                float d = Mathf.Pow(Mathf.Pow(Mathf.Abs(nx), 3f) + Mathf.Pow(Mathf.Abs(ny), 3f), 1f / 3f);
                float a = Mathf.InverseLerp(inner, 1.15f, d);
                a = a * a * (3f - 2f * a); // suave
                px[y * size + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(a));
            }
        tex.SetPixels(px);
        tex.Apply();
        tex.hideFlags = HideFlags.HideAndDontSave;
        return Sprite.Create(tex, new Rect(0, 0, size, size), new Vector2(0.5f, 0.5f), 100f);
    }

    private void Update()
    {
        if (health == null || image == null) return;

        float dt = Time.unscaledDeltaTime;
        float pct = health.Max > 0f ? health.Current / health.Max : 1f;
        if (testPercent >= 0f) pct = Mathf.Max(0.01f, testPercent); // prueba: finge que tienes ese porcentaje de vida
        bool low = !health.IsDead && pct > 0f && pct < startBelowPercent;

        if (low != wasLow)
        {
            wasLow = low;
            Debug.Log("[LowHealthPulse] " + (low ? "ACTIVO" : "apagado") + ": vida " + (pct * 100f).ToString("F0") + "% (late por debajo de " + (startBelowPercent * 100f).ToString("F0") + "%)", this);
        }

        // Qué tan grave es: 0 = recién cruzó el porcentaje, 1 = casi muerto.
        float severity = low ? 1f - Mathf.Clamp01(pct / startBelowPercent) : 0f;

        float target = low ? 1f : 0f;
        strength = Mathf.MoveTowards(strength, target, dt / Mathf.Max(0.05f, fadeTime));

        if (strength <= 0.001f)
        {
            if (image.enabled) image.enabled = false;
            return;
        }
        if (!image.enabled) image.enabled = true;

        // Cada vez más rápido y más fuerte mientras baja la vida.
        float bpm = Mathf.Lerp(slowBpm, fastBpm, severity);
        phase = (phase + dt * bpm / 60f) % 1f;

        // Latido doble: "tun-tun" y una pausa.
        // Los picos son anchos y redondeados (suben y bajan despacio), no golpes secos.
        float w = Mathf.Max(0.5f, softness);
        float beat = Mathf.Max(Pulse(phase, 0.16f, 0.10f * w, 1f), Pulse(phase, 0.42f, 0.11f * w, 0.7f));

        float peak = Mathf.Lerp(minAlpha, maxAlpha, severity);
        float target01 = baseGlow * Mathf.Lerp(0.6f, 1f, severity) + beat * (peak - baseGlow);

        // Suavizado extra: el brillo nunca salta de golpe.
        shown = Mathf.Lerp(shown, target01, 1f - Mathf.Exp(-dt * 9f / w));
        image.color = new Color(color.r, color.g, color.b, Mathf.Clamp01(shown * strength));
    }

    // Pico suave (campana) centrado en "center" dentro del ciclo.
    private static float Pulse(float p, float center, float width, float height)
    {
        float d = (p - center) / width;
        return Mathf.Exp(-d * d) * height;
    }
}