using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

/// <summary>
/// Pantalla de muerte estilo soulslike: cámara lenta, texto "HAS MUERTO" que aparece poco a poco,
/// fundido a negro y reinicio de la escena (el boss, los frascos y todo vuelven a empezar).
/// Ponlo en un objeto vacío (por ejemplo "GameManager") y arrastra a ROACH en Player Health.
/// </summary>
public class DeathScreen : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Health playerHealth; // el Health de ROACH

    [Header("Texto")]
    [SerializeField] private string deathText = "HAS MUERTO";
    [SerializeField] private Color textColor = new Color(0.72f, 0.09f, 0.08f);
    [SerializeField] private int fontSize = 96;
    [Tooltip("Fuente .ttf del texto (la misma que pongas en el HUD). Vacío = fuente normal.")]
    [SerializeField] private Font font;
    [Tooltip("Banda oscura suave detrás del texto, como en los juegos soulslike.")]
    [SerializeField, Range(0f, 1f)] private float bandOpacity = 0.75f;
    [Tooltip("El texto empieza un poco más grande y se encoge mientras aparece.")]
    [SerializeField, Range(1f, 1.5f)] private float introScale = 1.15f;

    [Header("Tiempos (segundos reales)")]
    [SerializeField] private float textFadeIn = 1.5f;   // cuánto tarda en aparecer el texto
    [SerializeField] private float holdTime = 2.5f;     // cuánto se queda el texto
    [SerializeField] private float fadeToBlack = 1f;    // fundido final antes de reiniciar

    [Header("Cámara lenta")]
    [SerializeField] private bool slowMotion = true;
    [SerializeField, Range(0.05f, 1f)] private float slowMotionScale = 0.3f;
    [SerializeField] private float slowMotionTime = 1.2f;

    [Header("Fondo oscuro mientras sale el texto")]
    [SerializeField, Range(0f, 1f)] private float dimAmount = 0.5f;

    private float textAlpha;
    private float dimAlpha;
    private float blackAlpha;
    private bool dead;
    private GUIStyle style;
    private Texture2D bandTex;

    private void Start()
    {
#pragma warning disable CS0618 // en versiones nuevas de Unity este método está marcado como viejo, pero funciona
        if (playerHealth == null)
        {
            PlayerController player = FindObjectOfType<PlayerController>();
            if (player != null) playerHealth = player.GetComponent<Health>();
        }
#pragma warning restore CS0618

        if (playerHealth == null)
        {
            Debug.LogError("DeathScreen: arrastra a ROACH al campo Player Health.", this);
            enabled = false;
            return;
        }

        Time.timeScale = 1f; // por si alguna vez se quedó en cámara lenta
        playerHealth.Died += OnPlayerDied;
    }

    private void OnDestroy()
    {
        if (playerHealth != null) playerHealth.Died -= OnPlayerDied;
        Time.timeScale = 1f;
    }

    private void OnPlayerDied()
    {
        if (dead) return;
        dead = true;
        StartCoroutine(DeathRoutine());
    }

    private IEnumerator DeathRoutine()
    {
        if (slowMotion) Time.timeScale = slowMotionScale;

        // 1) El texto aparece y la pantalla se oscurece un poco.
        float t = 0f;
        while (t < textFadeIn)
        {
            t += Time.unscaledDeltaTime;
            float k = Mathf.Clamp01(t / Mathf.Max(textFadeIn, 0.01f));
            textAlpha = k;
            dimAlpha = dimAmount * k;

            if (slowMotion && t >= slowMotionTime) Time.timeScale = 1f;
            yield return null;
        }

        Time.timeScale = 1f;

        // 2) El texto se queda un momento.
        yield return new WaitForSecondsRealtime(holdTime);

        // 3) Fundido a negro.
        t = 0f;
        while (t < fadeToBlack)
        {
            t += Time.unscaledDeltaTime;
            blackAlpha = Mathf.Clamp01(t / Mathf.Max(fadeToBlack, 0.01f));
            yield return null;
        }

        blackAlpha = 1f;
        ReloadScene();
    }

    private void ReloadScene()
    {
        Scene scene = SceneManager.GetActiveScene();

        if (scene.buildIndex >= 0)
        {
            SceneManager.LoadScene(scene.buildIndex);
            return;
        }

#if UNITY_EDITOR
        // La escena no está en Build Settings: en el editor se puede recargar igual.
        Debug.LogWarning("DeathScreen: agrega la escena en File > Build Settings (Add Open Scenes) para que funcione también al compilar el juego.", this);
        UnityEditor.SceneManagement.EditorSceneManager.LoadSceneInPlayMode(
            scene.path, new LoadSceneParameters(LoadSceneMode.Single));
#else
        Debug.LogError("DeathScreen: la escena no está en Build Settings, no se puede reiniciar.", this);
#endif
    }

    // Se dibuja encima de todo lo demás (depth negativo).
    private void OnGUI()
    {
        if (!dead || Event.current.type != EventType.Repaint) return;

        GUI.depth = -100;

        if (dimAlpha > 0.001f)
        {
            GUI.color = new Color(0f, 0f, 0f, dimAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }

        if (textAlpha > 0.001f)
        {
            if (style == null)
            {
                style = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    fontStyle = FontStyle.Bold
                };
            }
            if (bandTex == null)
            {
                bandTex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
                for (int y = 0; y < 64; y++)
                {
                    float t = y / 63f;
                    bandTex.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.Clamp01(1f - Mathf.Pow(Mathf.Abs(t * 2f - 1f), 2.2f))));
                }
                bandTex.Apply();
            }

            float sc = Mathf.Max(0.5f, Screen.height / 1080f);
            float k = Mathf.SmoothStep(0f, 1f, textAlpha);
            float grow = Mathf.Lerp(introScale, 1f, k);

            // Banda oscura que se desvanece arriba y abajo.
            GUI.color = new Color(0f, 0f, 0f, bandOpacity * k);
            GUI.DrawTexture(new Rect(0f, Screen.height * 0.5f - 150f * sc, Screen.width, 300f * sc), bandTex);

            style.font = font;
            style.fontSize = Mathf.RoundToInt(fontSize * sc * grow);
            Rect rect = new Rect(0f, Screen.height * 0.5f - 90f * sc, Screen.width, 180f * sc);
            float o = Mathf.Max(2f, 3f * sc);

            // Sombra + brillo rojo suave + texto.
            style.normal.textColor = new Color(0f, 0f, 0f, k * 0.9f);
            GUI.Label(new Rect(rect.x + o, rect.y + o, rect.width, rect.height), deathText, style);
            style.normal.textColor = new Color(textColor.r, 0f, 0f, k * 0.25f);
            GUI.Label(new Rect(rect.x - o, rect.y, rect.width, rect.height), deathText, style);
            GUI.Label(new Rect(rect.x + o, rect.y, rect.width, rect.height), deathText, style);

            style.normal.textColor = new Color(textColor.r, textColor.g, textColor.b, k);
            GUI.Label(rect, deathText, style);

            // Línea fina con rombo debajo.
            float cx = Screen.width * 0.5f;
            float ly = rect.yMax + 6f * sc;
            float lw = Screen.width * 0.22f;
            GUI.color = new Color(textColor.r, textColor.g * 0.8f, textColor.b * 0.8f, 0.8f * k);
            GUI.DrawTexture(new Rect(cx - lw, ly, lw - 14f * sc, Mathf.Max(1f, 1.5f * sc)), Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(cx + 14f * sc, ly, lw - 14f * sc, Mathf.Max(1f, 1.5f * sc)), Texture2D.whiteTexture);
            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, new Vector2(cx, ly + 0.75f * sc));
            GUI.DrawTexture(new Rect(cx - 5f * sc, ly + 0.75f * sc - 5f * sc, 10f * sc, 10f * sc), Texture2D.whiteTexture);
            GUI.matrix = m;
            GUI.color = Color.white;
        }

        if (blackAlpha > 0.001f)
        {
            GUI.color = new Color(0f, 0f, 0f, blackAlpha);
            GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        }

        GUI.color = Color.white;
    }
}