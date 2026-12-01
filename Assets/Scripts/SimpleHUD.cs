using UnityEngine;

/// <summary>
/// HUD con estilo: barra de vida de Roach (ámbar, el color de su hemolinfa) con estela de daño y marcas,
/// stamina delgada, frasco con su cantidad y barra ancha del jefe abajo, con su nombre y adornos.
/// También el texto de victoria. Todo se dibuja por código (no necesita imágenes).
///
/// Ponlo en un objeto vacío (igual que antes) y asigna Player, Player Health, Healing y Boss.
/// Para la tipografía: importa una fuente .ttf (por ejemplo Cinzel, Metamorphous o Uncial Antiqua de Google Fonts)
/// y arrástrala al campo "Ui Font". Si lo dejas vacío usa la fuente normal de Unity.
/// </summary>
public class SimpleHUD : MonoBehaviour
{
    [SerializeField] private PlayerController player;
    [SerializeField] private Health playerHealth;
    [SerializeField] private PlayerHealing healing; // opcional: muestra los frascos restantes
    [SerializeField] private BossAI boss; // opcional: muestra su barra al pelear

    [Header("Estilo")]
    [Tooltip("Fuente .ttf para todos los textos del HUD (nombre del jefe, frascos, victoria). Vacío = fuente normal.")]
    [SerializeField] private Font uiFont;
    [Tooltip("Tamaño general del HUD. 1 = normal, 1.2 = 20% más grande.")]
    [SerializeField, Range(0.5f, 2f)] private float uiScale = 1f;
    [Tooltip("Color de la barra de Roach: el de su hemolinfa.")]
    [SerializeField] private Color lifeColor = new Color(0.98f, 0.66f, 0.10f);
    [SerializeField] private Color staminaColor = new Color(0.55f, 0.72f, 0.28f);
    [SerializeField] private Color bossColor = new Color(0.66f, 0.07f, 0.06f);
    [Tooltip("Color de los adornos y del texto de victoria.")]
    [SerializeField] private Color goldColor = new Color(0.93f, 0.76f, 0.38f);
    [Tooltip("Color del nombre del jefe y de los marcos de su barra.")]
    [SerializeField] private Color boneColor = new Color(0.84f, 0.80f, 0.68f);

    [Header("Estela de daño")]
    [Tooltip("Segundos que se queda la estela pálida después de recibir daño, antes de vaciarse.")]
    [SerializeField] private float trailDelay = 0.55f;
    [Tooltip("Qué tan rápido se vacía la estela (porcentaje de la barra por segundo).")]
    [SerializeField] private float trailSpeed = 0.45f;

    private Health bossHealth;
    private string defeatedBossName = "";
    private float bossDefeatedAt = -1f;

    private float playerTrail = -1f, playerLast = 1f, playerHold;
    private float bossTrail = -1f, bossLast = 1f, bossHold;
    private float bossAlpha;

    private GUIStyle textStyle;
    private Texture2D shadeTex, bandTex, circleTex;

    private float S => Mathf.Max(0.5f, Screen.height / 1080f * uiScale);

    private void Start()
    {
        if (boss != null)
        {
            // Se busca el Health directamente: si el boss está apagado, BossAI aún no lo preparó.
            bossHealth = boss.GetComponent<Health>();
            if (bossHealth != null) bossHealth.Died += OnBossDied;
        }
    }

    private void OnDestroy()
    {
        if (bossHealth != null) bossHealth.Died -= OnBossDied;
    }

    // Guardamos el nombre ahora porque el boss se destruye medio segundo después de morir.
    private void OnBossDied()
    {
        defeatedBossName = boss != null ? boss.BossName : "Jefe";
        bossDefeatedAt = Time.unscaledTime;
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;

        if (playerHealth != null && playerHealth.Max > 0f)
            UpdateTrail(ref playerTrail, ref playerLast, ref playerHold, playerHealth.Current / playerHealth.Max, dt);

        bool showBoss = boss != null && bossHealth != null && boss.IsEngaged && !bossHealth.IsDead;
        if (showBoss && bossHealth.Max > 0f)
            UpdateTrail(ref bossTrail, ref bossLast, ref bossHold, bossHealth.Current / bossHealth.Max, dt);
        bossAlpha = Mathf.MoveTowards(bossAlpha, showBoss ? 1f : 0f, dt / 0.6f);
    }

    private void UpdateTrail(ref float trail, ref float last, ref float hold, float now, float dt)
    {
        if (trail < 0f) { trail = now; last = now; }
        if (now < last - 0.0001f) hold = trailDelay; // acaba de recibir daño
        last = now;

        if (now >= trail) { trail = now; hold = 0f; }
        else
        {
            hold -= dt;
            if (hold <= 0f) trail = Mathf.MoveTowards(trail, now, trailSpeed * dt);
        }
    }

    // ---------------------------------------------------------------------------------------------

    private void OnGUI()
    {
        if (player == null || playerHealth == null) return;
        EnsureAssets();

        float s = S;
        float pct = playerHealth.Max > 0f ? playerHealth.Current / playerHealth.Max : 0f;

        // Vida de Roach.
        Rect lifeRect = new Rect(46f * s, 34f * s, 380f * s, 24f * s);
        Color border = new Color(0.55f, 0.36f, 0.10f);
        if (pct < 0.3f && pct > 0f)
        {
            // Con poca vida el marco late en rojo.
            float pulse = 0.5f + 0.5f * Mathf.Sin(Time.unscaledTime * Mathf.Lerp(4f, 9f, 1f - pct / 0.3f));
            border = Color.Lerp(border, new Color(0.9f, 0.1f, 0.05f), pulse);
        }
        int segments = Mathf.Clamp(Mathf.RoundToInt(playerHealth.Max / 25f), 1, 12);
        DrawFramedBar(lifeRect, pct, playerTrail, lifeColor, new Color(1f, 0.93f, 0.75f), segments, border, 1f);
        DrawDiamond(new Vector2(lifeRect.x - 14f * s, lifeRect.center.y), 9f * s, goldColor, 1f);

        // Stamina: delgada, justo debajo.
        float st = player.MaxStamina > 0f ? player.Stamina / player.MaxStamina : 0f;
        Rect stRect = new Rect(lifeRect.x + 4f * s, lifeRect.yMax + 10f * s, 290f * s, 8f * s);
        DrawFramedBar(stRect, st, st, staminaColor, staminaColor, 0, new Color(0.30f, 0.38f, 0.14f), 1f);

        // Frascos: icono + cantidad con letra grande.
        if (healing != null)
        {
            Rect flask = new Rect(lifeRect.x + 2f * s, stRect.yMax + 14f * s, 26f * s, 40f * s);
            DrawFlask(flask, healing.Charges > 0);
            GUIStyle t = Text(Mathf.RoundToInt(38f * s), TextAnchor.MiddleLeft);
            Rect tr = new Rect(flask.xMax + 12f * s, flask.y - 4f * s, 180f * s, flask.height + 8f * s);
            string txt = healing.Charges + "<size=" + Mathf.RoundToInt(24f * s) + "> / " + healing.MaxCharges + "</size>";
            DrawText(tr, txt, t, healing.Charges > 0 ? goldColor : new Color(0.55f, 0.45f, 0.35f), 1f);
        }

        if (bossAlpha > 0.01f && boss != null && bossHealth != null)
            DrawBossBar();

        if (bossDefeatedAt >= 0f)
            DrawVictoryText();

        // El texto "HAS MUERTO" lo muestra DeathScreen.
    }

    // ---------- Jefe ----------

    private void DrawBossBar()
    {
        float s = S;
        float a = bossAlpha;
        float width = Mathf.Min(820f * s, Screen.width - 120f * s);
        float height = 20f * s;
        float x = (Screen.width - width) / 2f;
        float y = Screen.height - 74f * s;
        Rect bar = new Rect(x, y, width, height);

        // Nombre, centrado arriba, con una línea dorada a cada lado.
        GUIStyle ns = Text(Mathf.RoundToInt(26f * s), TextAnchor.MiddleCenter);
        string name = boss.BossName.ToUpper();
        Vector2 size = ns.CalcSize(new GUIContent(name));
        Rect nameRect = new Rect(x, y - 40f * s, width, 34f * s);
        DrawText(nameRect, name, ns, boneColor, a);

        float lineY = nameRect.center.y;
        float halfText = size.x * 0.5f + 16f * s;
        float cx = Screen.width / 2f;
        float lineLen = Mathf.Max(0f, width * 0.5f - halfText - 20f * s);
        Fill(new Rect(cx - halfText - lineLen, lineY, lineLen, Mathf.Max(1f, 1.5f * s)), Fade(goldColor, 0.7f * a));
        Fill(new Rect(cx + halfText, lineY, lineLen, Mathf.Max(1f, 1.5f * s)), Fade(goldColor, 0.7f * a));

        float pct = bossHealth.Max > 0f ? bossHealth.Current / bossHealth.Max : 0f;
        DrawFramedBar(bar, pct, bossTrail, bossColor, new Color(0.95f, 0.85f, 0.75f), 0, new Color(0.62f, 0.58f, 0.46f), a);

        DrawDiamond(new Vector2(bar.x - 14f * s, bar.center.y), 10f * s, goldColor, a);
        DrawDiamond(new Vector2(bar.xMax + 14f * s, bar.center.y), 10f * s, goldColor, a);
    }

    // ---------- Victoria ----------

    // "NOMBRE ELIMINADO": aparece con fundido, se queda unos segundos y se va.
    private void DrawVictoryText()
    {
        const float fadeIn = 0.8f;
        const float hold = 3f;
        const float fadeOut = 1.3f;

        float elapsed = Time.unscaledTime - bossDefeatedAt;
        if (elapsed > fadeIn + hold + fadeOut) return;

        float alpha;
        if (elapsed < fadeIn) alpha = elapsed / fadeIn;
        else if (elapsed < fadeIn + hold) alpha = 1f;
        else alpha = 1f - (elapsed - fadeIn - hold) / fadeOut;
        alpha = Mathf.SmoothStep(0f, 1f, alpha);

        float s = S;
        float cy = Screen.height * 0.40f;

        // Banda oscura suave detrás del texto.
        GUI.color = new Color(0f, 0f, 0f, 0.7f * alpha);
        GUI.DrawTexture(new Rect(0f, cy - 120f * s, Screen.width, 240f * s), bandTex);

        // El texto crece un poco al aparecer.
        float grow = Mathf.Lerp(1.12f, 1f, Mathf.Clamp01(elapsed / (fadeIn * 1.4f)));
        GUIStyle vs = Text(Mathf.RoundToInt(72f * s * grow), TextAnchor.MiddleCenter);
        string text = defeatedBossName.ToUpper() + " ELIMINADO";
        Rect rect = new Rect(0f, cy - 50f * s, Screen.width, 100f * s);
        DrawText(rect, text, vs, goldColor, alpha);

        // Líneas finas con un rombo en el centro.
        float lw = Screen.width * 0.34f;
        float ly = cy + 62f * s;
        float cx = Screen.width / 2f;
        Fill(new Rect(cx - lw, ly, lw - 16f * s, Mathf.Max(1f, 1.5f * s)), Fade(goldColor, 0.8f * alpha));
        Fill(new Rect(cx + 16f * s, ly, lw - 16f * s, Mathf.Max(1f, 1.5f * s)), Fade(goldColor, 0.8f * alpha));
        DrawDiamond(new Vector2(cx, ly + 0.75f * s), 9f * s, goldColor, alpha);
    }

    // ---------- Piezas de dibujo ----------

    private void DrawFramedBar(Rect r, float fill, float trail, Color color, Color trailColor, int segments, Color borderColor, float a)
    {
        float s = S;
        float b = Mathf.Max(1f, 2f * s);
        fill = Mathf.Clamp01(fill);
        trail = Mathf.Clamp01(trail);

        // Sombra y marco.
        Fill(new Rect(r.x - b - 2f * s, r.y - b - 2f * s, r.width + 2f * (b + 2f * s), r.height + 2f * (b + 2f * s)), new Color(0.02f, 0.015f, 0.01f, 0.88f * a));
        Fill(new Rect(r.x - b, r.y - b, r.width + 2f * b, r.height + 2f * b), Fade(borderColor, a));
        Fill(r, new Color(0.07f, 0.045f, 0.035f, 0.97f * a));

        // Estela pálida (lo que se acaba de perder).
        if (trail > fill)
        {
            GUI.color = Fade(trailColor, 0.85f * a);
            GUI.DrawTexture(new Rect(r.x + r.width * fill, r.y, r.width * (trail - fill), r.height), shadeTex);
        }

        // Relleno con degradado y brillo arriba.
        if (fill > 0.001f)
        {
            Rect f = new Rect(r.x, r.y, r.width * fill, r.height);
            GUI.color = Fade(color, a);
            GUI.DrawTexture(f, shadeTex);
            Fill(new Rect(f.x, f.y, f.width, f.height * 0.32f), new Color(1f, 1f, 1f, 0.17f * a));
            // Borde brillante en la punta del relleno.
            Fill(new Rect(f.xMax - Mathf.Max(1f, s), f.y, Mathf.Max(1f, s), f.height), new Color(1f, 0.95f, 0.8f, 0.55f * a));
        }

        // Marcas de segmentos.
        for (int i = 1; i < segments; i++)
            Fill(new Rect(r.x + r.width * i / segments - 0.5f * s, r.y, Mathf.Max(1f, s), r.height), new Color(0f, 0f, 0f, 0.55f * a));

        GUI.color = Color.white;
    }

    private void DrawDiamond(Vector2 center, float size, Color color, float a)
    {
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(45f, center);
        Fill(new Rect(center.x - size * 0.5f - 1.5f, center.y - size * 0.5f - 1.5f, size + 3f, size + 3f), new Color(0f, 0f, 0f, 0.85f * a));
        Fill(new Rect(center.x - size * 0.5f, center.y - size * 0.5f, size, size), Fade(color, a));
        Fill(new Rect(center.x - size * 0.22f, center.y - size * 0.22f, size * 0.44f, size * 0.44f), new Color(0.15f, 0.08f, 0.04f, a));
        GUI.matrix = m;
    }

    // Frasquito: cuerpo redondo, cuello y corcho.
    private void DrawFlask(Rect r, bool full)
    {
        Color glass = new Color(0.20f, 0.15f, 0.11f, 0.95f);
        Color liquid = full ? lifeColor : new Color(0.30f, 0.23f, 0.17f);
        Rect body = new Rect(r.x, r.y + r.height * 0.34f, r.width, r.width);
        Rect neck = new Rect(r.x + r.width * 0.34f, r.y + r.height * 0.10f, r.width * 0.32f, r.height * 0.34f);
        Rect cork = new Rect(r.x + r.width * 0.28f, r.y, r.width * 0.44f, r.height * 0.14f);

        Fill(new Rect(neck.x - 2f, neck.y, neck.width + 4f, neck.height), glass);
        GUI.color = glass;
        GUI.DrawTexture(new Rect(body.x - 2.5f, body.y - 2.5f, body.width + 5f, body.height + 5f), circleTex);
        GUI.color = liquid;
        GUI.DrawTexture(body, circleTex);
        Fill(neck, Fade(liquid, 0.9f));
        Fill(cork, new Color(0.45f, 0.30f, 0.16f));
        // Brillo.
        GUI.color = new Color(1f, 1f, 1f, full ? 0.35f : 0.12f);
        GUI.DrawTexture(new Rect(body.x + body.width * 0.18f, body.y + body.height * 0.16f, body.width * 0.26f, body.height * 0.26f), circleTex);
        GUI.color = Color.white;
    }

    private GUIStyle Text(int size, TextAnchor anchor)
    {
        if (textStyle == null)
        {
            textStyle = new GUIStyle(GUI.skin.label) { fontStyle = FontStyle.Bold, richText = true, wordWrap = false };
        }
        textStyle.font = uiFont;
        textStyle.fontSize = Mathf.Max(8, size);
        textStyle.alignment = anchor;
        return textStyle;
    }

    // Texto con sombra y un contorno oscuro suave.
    private void DrawText(Rect r, string text, GUIStyle style, Color color, float a)
    {
        float s = S;
        float o = Mathf.Max(1f, 2f * s);
        Color shadow = new Color(0f, 0f, 0f, 0.85f * a);

        // La sombra no lleva etiquetas de color: se dibuja con el mismo texto pero en negro.
        style.normal.textColor = shadow;
        GUI.Label(new Rect(r.x + o, r.y + o, r.width, r.height), text, style);
        GUI.Label(new Rect(r.x - o * 0.5f, r.y + o * 0.5f, r.width, r.height), text, style);

        style.normal.textColor = Fade(color, a);
        GUI.Label(r, text, style);
        GUI.color = Color.white;
    }

    private static Color Fade(Color c, float a)
    {
        return new Color(c.r, c.g, c.b, c.a * Mathf.Clamp01(a));
    }

    private static void Fill(Rect r, Color c)
    {
        GUI.color = c;
        GUI.DrawTexture(r, Texture2D.whiteTexture);
    }

    private void EnsureAssets()
    {
        if (shadeTex == null)
        {
            // Degradado vertical: claro arriba, más oscuro abajo (se tiñe con el color de la barra).
            shadeTex = new Texture2D(1, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 32; y++)
            {
                float v = Mathf.Lerp(0.55f, 1f, y / 31f);
                shadeTex.SetPixel(0, y, new Color(v, v, v, 1f));
            }
            shadeTex.Apply();
        }
        if (bandTex == null)
        {
            // Banda que se desvanece arriba y abajo.
            bandTex = new Texture2D(1, 64, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 64; y++)
            {
                float t = y / 63f;
                float a = 1f - Mathf.Pow(Mathf.Abs(t * 2f - 1f), 2.2f);
                bandTex.SetPixel(0, y, new Color(1f, 1f, 1f, Mathf.Clamp01(a)));
            }
            bandTex.Apply();
        }
        if (circleTex == null)
        {
            circleTex = new Texture2D(32, 32, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
            for (int y = 0; y < 32; y++)
                for (int x = 0; x < 32; x++)
                {
                    float dx = (x + 0.5f) / 16f - 1f, dy = (y + 0.5f) / 16f - 1f;
                    float a = Mathf.Clamp01((0.96f - Mathf.Sqrt(dx * dx + dy * dy)) * 14f);
                    circleTex.SetPixel(x, y, new Color(1f, 1f, 1f, a));
                }
            circleTex.Apply();
        }
    }
}