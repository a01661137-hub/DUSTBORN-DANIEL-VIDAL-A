using UnityEngine;

/// <summary>
/// Equipo en la esquina inferior derecha, estilo Elden Ring: dos hojas de árbol semitransparentes,
/// una arriba a la izquierda (la espada) y otra abajo a la derecha, detrás (el escudo).
/// La hoja brilla en dorado cuando esa arma está en uso: la espada al tenerla en la mano, el escudo al guardia.
///
/// Ponlo en el mismo objeto del SimpleHUD (o en cualquier objeto vacío) y arrastra los dos PNG
/// (Icono_Espada e Icono_Escudo) a los campos de abajo. Importa los PNG como "Default" (no Sprite).
/// </summary>
public class EquipmentHUD : MonoBehaviour
{
    [Header("Referencias (vacío = las busca solo)")]
    [SerializeField] private PlayerArmament armament;
    [SerializeField] private PlayerShield shield;

    [Header("Iconos (PNG con fondo transparente)")]
    [SerializeField] private Texture2D swordIcon;
    [SerializeField] private Texture2D shieldIcon;

    [Header("Posición y tamaño")]
    [Tooltip("Tamaño general. 1 = normal, 1.3 = 30% más grande.")]
    [SerializeField, Range(0.5f, 2f)] private float scale = 1f;
    [Tooltip("Mueve todo el conjunto (píxeles). X positivo = derecha, Y positivo = arriba.")]
    [SerializeField] private Vector2 offset = Vector2.zero;
    [Tooltip("Cuánto se inclinan las hojas (grados). 0 = rectas.")]
    [SerializeField] private float leafTilt = 28f;

    [Header("Aspecto")]
    [Tooltip("Color de las hojas.")]
    [SerializeField] private Color leafColor = new Color(0.20f, 0.34f, 0.17f);
    [Tooltip("Opacidad de las hojas (0 = invisibles, 1 = sólidas). Con 0.5 se ve un poco el fondo.")]
    [SerializeField, Range(0.1f, 1f)] private float leafOpacity = 0.5f;
    [Tooltip("Color del brillo de la hoja del arma en uso.")]
    [SerializeField] private Color glowColor = new Color(0.95f, 0.78f, 0.38f);
    [Tooltip("Opacidad de los íconos cuando esa arma no está en uso.")]
    [SerializeField, Range(0.2f, 1f)] private float idleIconOpacity = 0.7f;

    private Texture2D leafTex;
    private float swordGlow, shieldGlow;

    private float S => Mathf.Max(0.5f, Screen.height / 1080f) * scale;

    private void Start()
    {
        if (armament == null) armament = FindFirstObjectByType<PlayerArmament>();
        if (shield == null) shield = FindFirstObjectByType<PlayerShield>();
    }

    private void Update()
    {
        float dt = Time.unscaledDeltaTime;
        // Sin PlayerArmament (sin sistema de enfundar) la espada se considera siempre en uso.
        bool swordOn = armament == null || !armament.Enabled || armament.IsArmed;
        bool shieldOn = shield != null && shield.IsGuarding;
        swordGlow = Mathf.MoveTowards(swordGlow, swordOn ? 1f : 0f, dt * 4f);
        shieldGlow = Mathf.MoveTowards(shieldGlow, shieldOn ? 1f : 0f, dt * 6f);
    }

    private void OnGUI()
    {
        if (Event.current.type != EventType.Repaint) return;
        EnsureLeaf();

        float s = S;
        float lw = 150f * s, lh = 230f * s;
        float margin = 36f * s;

        // La hoja de atrás (escudo) abajo a la derecha; la de adelante (espada) arriba a la izquierda.
        Vector2 baseP = new Vector2(Screen.width - margin - 150f * s + offset.x, Screen.height - margin - 150f * s - offset.y);
        Vector2 backC = baseP + new Vector2(22f * s, 22f * s);
        Vector2 frontC = baseP + new Vector2(-98f * s, -56f * s);

        // Atrás.
        DrawLeaf(backC, lw * 0.92f, lh * 0.92f, leafTilt, shieldGlow, 0.8f);
        DrawIcon(shieldIcon, backC, lh * 0.50f, 0f, leafTilt, shieldGlow, true);

        // Adelante.
        DrawLeaf(frontC, lw, lh, leafTilt, swordGlow, 1f);
        DrawIcon(swordIcon, frontC, lh * 0.74f, -8f, leafTilt, swordGlow, false);

        // Racha de parries: rombos bajo las hojas. Se llenan con cada parry; con todos llenos se desbloquea el ataque especial.
        if (shield != null && shield.ParriesRequired > 0)
            DrawStreak(backC + new Vector2(-10f * s, lh * 0.5f + 8f * s), shield.ParryStreak, shield.ParriesRequired, shield.SpecialUnlocked);

        GUI.color = Color.white;
    }

    private void DrawStreak(Vector2 center, int filled, int total, bool unlocked)
    {
        float s = S;
        float size = 13f * s;
        float gap = 12f * s;
        float totalW = total * size + (total - 1) * gap;
        float pulse = unlocked ? 0.75f + 0.25f * Mathf.Sin(Time.unscaledTime * 6f) : 1f;

        for (int i = 0; i < total; i++)
        {
            Vector2 c = new Vector2(center.x - totalW * 0.5f + size * 0.5f + i * (size + gap), center.y);
            bool on = i < filled;

            Matrix4x4 m = GUI.matrix;
            GUIUtility.RotateAroundPivot(45f, c);
            GUI.color = new Color(0f, 0f, 0f, 0.8f);
            GUI.DrawTexture(new Rect(c.x - size * 0.5f - 2f, c.y - size * 0.5f - 2f, size + 4f, size + 4f), Texture2D.whiteTexture);
            GUI.color = on ? new Color(glowColor.r, glowColor.g, glowColor.b, pulse) : new Color(0.22f, 0.20f, 0.16f, 0.9f);
            GUI.DrawTexture(new Rect(c.x - size * 0.5f, c.y - size * 0.5f, size, size), Texture2D.whiteTexture);
            GUI.matrix = m;
        }
    }

    // ---------- Dibujo ----------

    private void DrawLeaf(Vector2 center, float w, float h, float angle, float glow, float dim)
    {
        Matrix4x4 m = GUI.matrix;
        GUIUtility.RotateAroundPivot(angle, center);

        // Brillo dorado detrás (un poco más grande).
        if (glow > 0.01f)
        {
            GUI.color = new Color(glowColor.r, glowColor.g, glowColor.b, 0.85f * glow);
            GUI.DrawTexture(new Rect(center.x - w * 0.54f, center.y - h * 0.53f, w * 1.08f, h * 1.06f), leafTex);
        }

        // La hoja: se ve el fondo un poco; más opaca y clara si está en uso.
        float a = Mathf.Lerp(leafOpacity * 0.85f, Mathf.Min(1f, leafOpacity + 0.2f), glow) * dim;
        Color c = Color.Lerp(leafColor, leafColor * 1.25f, glow);
        GUI.color = new Color(c.r, c.g, c.b, a);
        GUI.DrawTexture(new Rect(center.x - w * 0.5f, center.y - h * 0.5f, w, h), leafTex);

        GUI.matrix = m;
    }

    private void DrawIcon(Texture2D icon, Vector2 center, float height, float extraAngle, float leafAngle, float glow, bool round)
    {
        if (icon == null) return;
        float aspect = (float)icon.width / icon.height;
        float h = height;
        float w = h * aspect;
        float alpha = Mathf.Lerp(idleIconOpacity, 1f, glow);

        Matrix4x4 m = GUI.matrix;
        // El escudo (redondo) se dibuja derecho; la espada sigue la inclinación de su hoja.
        float angle = round ? 0f : leafAngle + extraAngle;
        GUIUtility.RotateAroundPivot(angle, center);

        Rect r = new Rect(center.x - w * 0.5f, center.y - h * 0.5f, w, h);
        // Sombra suave para que se despegue de la hoja.
        GUI.color = new Color(0f, 0f, 0f, 0.55f * alpha);
        GUI.DrawTexture(new Rect(r.x + 3f * S, r.y + 4f * S, r.width, r.height), icon);
        GUI.color = new Color(1f, 1f, 1f, alpha);
        GUI.DrawTexture(r, icon);

        GUI.matrix = m;
    }

    // ---------- Textura de la hoja ----------

    // Hoja común de árbol: puntiaguda, con nervio central, venas laterales y un tallito abajo.
    private void EnsureLeaf()
    {
        if (leafTex != null) return;

        const int W = 192, H = 288;
        leafTex = new Texture2D(W, H, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp, hideFlags = HideFlags.HideAndDontSave };
        var px = new Color[W * H];
        const float stemEnd = 0.09f;

        for (int y = 0; y < H; y++)
        {
            float t = y / (float)(H - 1); // 0 = base (abajo), 1 = punta (arriba)
            for (int x = 0; x < W; x++)
            {
                float u = (x + 0.5f) / W * 2f - 1f; // -1..1
                float au = Mathf.Abs(u);
                float v = 0f, alpha = 0f;

                if (t < stemEnd)
                {
                    // Tallito.
                    if (au < 0.035f) { alpha = 1f; v = 0.7f; }
                }
                else
                {
                    float s = (t - stemEnd) / (1f - stemEnd);
                    float hw = 0.92f * Mathf.Pow(Mathf.Sin(Mathf.PI * Mathf.Pow(s, 0.72f)), 0.9f);
                    hw *= 1f + 0.025f * Mathf.Sin(s * 70f); // bordecito apenas dentado
                    float distPx = (hw - au) * (W * 0.5f);
                    alpha = Mathf.Clamp01(distPx);
                    if (alpha > 0f)
                    {
                        v = 1f - 0.12f * au; // un poco más oscuro hacia los bordes
                        if (distPx < 4f) v *= 0.62f;                 // borde
                        if (au < 0.014f) v *= 0.62f;                 // nervio central
                        else
                        {
                            // Venas laterales: salen del nervio hacia la punta.
                            float s0 = s - au / 0.85f;
                            float f = Mathf.Repeat(s0 - 0.10f, 0.105f);
                            if (s0 > 0.06f && au < hw * 0.88f && f < 0.011f) v *= 0.72f;
                        }
                    }
                }
                px[y * W + x] = new Color(v, v, v, alpha);
            }
        }
        leafTex.SetPixels(px);
        leafTex.Apply();
    }
}