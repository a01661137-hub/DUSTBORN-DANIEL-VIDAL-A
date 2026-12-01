using UnityEngine;

/// <summary>
/// Aviso de tutorial en pantalla (texto con botones de mando dibujados) y cámara lenta de tutorial.
/// Se crea solo la primera vez que se usa; no hay que ponerlo en ningún objeto.
/// En el texto, lo que va entre llaves se dibuja como botón: {A} {B} {Y} {X} {L} {R} {L3} {R3}.
/// Ejemplo: "Presiona {A} para saltar".
/// </summary>
public class TutorialPrompt : MonoBehaviour
{
    private static TutorialPrompt instance;

    public static TutorialPrompt Instance
    {
        get
        {
            if (instance == null)
            {
                GameObject go = new GameObject("TutorialPrompt (auto)");
                instance = go.AddComponent<TutorialPrompt>();
            }
            return instance;
        }
    }

    public static void Show(string text) { Instance.SetText(text); }
    public static void Hide() { if (instance != null) instance.SetText(null); }

    /// <summary>Objetivo fijo arriba de la pantalla (por ejemplo "Dirígete a la señal roja").</summary>
    public static void ShowObjective(string text) { Instance.objective = text; }
    public static void HideObjective() { if (instance != null) instance.objective = null; }

    /// <summary>Mientras sea true, correr, rodar y saltar no gastan stamina (tutorial).</summary>
    public static bool FreeStamina;

    // ---- Cámara lenta de tutorial ----
    private static int slowOwners;

    public static void EnterSlowMo(float scale)
    {
        slowOwners++;
        Time.timeScale = Mathf.Clamp(scale, 0.02f, 1f);
        Time.fixedDeltaTime = 0.02f * Time.timeScale;
    }

    public static void ExitSlowMo()
    {
        slowOwners = Mathf.Max(0, slowOwners - 1);
        if (slowOwners > 0) return;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = 0.02f;
    }

    // ---- Dibujo ----
    private string text;
    private string objective;
    private string shownObjective;
    private float objAlpha;
    private string shownText;
    private float alpha;
    private Texture2D circle;
    private Texture2D panel;
    private GUIStyle style;

    private void SetText(string t)
    {
        text = t;
        if (!string.IsNullOrEmpty(t)) shownText = t;
    }

    private void Awake()
    {
        instance = this;
        circle = MakeCircle(64);
        panel = new Texture2D(1, 1);
        panel.SetPixel(0, 0, new Color(0f, 0f, 0f, 0.55f));
        panel.Apply();
    }

    private void OnDestroy()
    {
        if (instance == this) instance = null;
    }

    private static Texture2D MakeCircle(int size)
    {
        Texture2D t = new Texture2D(size, size, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        float r = size * 0.5f;
        for (int y = 0; y < size; y++)
            for (int x = 0; x < size; x++)
            {
                float d = Vector2.Distance(new Vector2(x + 0.5f, y + 0.5f), new Vector2(r, r));
                float a = Mathf.Clamp01((r - d) * 1.5f);
                t.SetPixel(x, y, new Color(1f, 1f, 1f, a));
            }
        t.Apply();
        return t;
    }

    private static Color BadgeColor(string b)
    {
        switch (b.ToUpperInvariant())
        {
            case "A": return new Color(0.30f, 0.75f, 0.35f);
            case "B": return new Color(0.85f, 0.25f, 0.22f);
            case "X": return new Color(0.25f, 0.5f, 0.9f);
            case "Y": return new Color(0.95f, 0.78f, 0.2f);
            default: return new Color(0.55f, 0.55f, 0.58f);
        }
    }

    private void DrawObjective()
    {
        objAlpha = Mathf.MoveTowards(objAlpha, string.IsNullOrEmpty(objective) ? 0f : 1f, Time.unscaledDeltaTime * 3f);
        if (!string.IsNullOrEmpty(objective)) shownObjective = objective;
        if (objAlpha <= 0.01f || string.IsNullOrEmpty(shownObjective)) return;

        float ui = Screen.height / 1080f;
        GUIStyle st = new GUIStyle(GUI.skin.label);
        st.alignment = TextAnchor.MiddleCenter;
        st.fontStyle = FontStyle.Bold;
        st.fontSize = Mathf.RoundToInt(36f * ui);
        Vector2 size = st.CalcSize(new GUIContent(shownObjective));
        float w = size.x + 80f * ui;
        float h = 70f * ui;
        Rect r = new Rect((Screen.width - w) * 0.5f, 40f * ui, w, h);

        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, objAlpha);
        GUI.DrawTexture(r, panel);
        GUI.color = new Color(0.1f, 0.05f, 0.05f, objAlpha);
        GUI.Label(new Rect(r.x + 2f, r.y + 2f, r.width, r.height), shownObjective, st);
        GUI.color = new Color(1f, 0.45f, 0.35f, objAlpha);
        GUI.Label(r, shownObjective, st);
        GUI.color = old;
    }

    private void OnGUI()
    {
        DrawObjective();
        alpha = Mathf.MoveTowards(alpha, string.IsNullOrEmpty(text) ? 0f : 1f, Time.unscaledDeltaTime * 4f);
        if (alpha <= 0.01f || string.IsNullOrEmpty(shownText)) return;

        float ui = Screen.height / 1080f;
        if (style == null)
        {
            style = new GUIStyle(GUI.skin.label);
            style.alignment = TextAnchor.MiddleLeft;
            style.fontStyle = FontStyle.Bold;
            style.wordWrap = false;
        }
        style.fontSize = Mathf.RoundToInt(34f * ui);

        // Se parte el texto en pedazos: texto normal y botones {X}.
        string[] parts = shownText.Split(new[] { '{', '}' });
        float badge = 54f * ui;
        float gap = 8f * ui;
        float total = 0f;
        float[] widths = new float[parts.Length];
        for (int i = 0; i < parts.Length; i++)
        {
            bool isBadge = i % 2 == 1;
            widths[i] = isBadge ? Mathf.Max(badge, style.CalcSize(new GUIContent(parts[i])).x + 20f * ui) : style.CalcSize(new GUIContent(parts[i])).x;
            total += widths[i] + (isBadge ? gap * 2f : 0f);
        }

        float h = 84f * ui;
        float padX = 40f * ui;
        float x0 = (Screen.width - total) * 0.5f;
        float y0 = Screen.height * 0.78f;

        Color old = GUI.color;
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(new Rect(x0 - padX, y0, total + padX * 2f, h), panel);

        float x = x0;
        for (int i = 0; i < parts.Length; i++)
        {
            bool isBadge = i % 2 == 1;
            if (isBadge)
            {
                x += gap;
                Color c = BadgeColor(parts[i]);
                c.a = alpha;
                GUI.color = c;
                Rect r = new Rect(x, y0 + (h - badge) * 0.5f, widths[i], badge);
                GUI.DrawTexture(r, circle, ScaleMode.StretchToFill);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                GUIStyle c2 = new GUIStyle(style) { alignment = TextAnchor.MiddleCenter };
                GUI.color = new Color(0.08f, 0.08f, 0.08f, alpha);
                GUI.Label(r, parts[i], c2);
                GUI.color = new Color(1f, 1f, 1f, alpha);
                x += widths[i] + gap;
            }
            else
            {
                GUI.color = new Color(0.97f, 0.93f, 0.82f, alpha);
                GUI.Label(new Rect(x, y0, widths[i] + 4f, h), parts[i], style);
                x += widths[i];
            }
        }
        GUI.color = old;
    }
}