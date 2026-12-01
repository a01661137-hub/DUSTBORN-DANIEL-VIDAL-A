using System.Collections;
using UnityEngine;

/// <summary>
/// Efectos de la curación, hechos por código (no necesitas prefabs ni texturas):
///  - Brillo verde-amarillo en las manos mientras sostiene las frutitas.
///  - Migajas pequeñas que salen de la cara mientras come.
///  - Destello de luz alrededor de Roach cuando se cura.
/// Lo usa PlayerHealing, que lo agrega solo a ROACH. Los huesos de las manos y la cabeza se buscan en el Avatar Humanoid;
/// si tu modelo no es Humanoid, arrastra los huesos a los campos de abajo.
/// </summary>
public class HealEffects : MonoBehaviour
{
    [Header("Huesos (solo si el modelo no es Humanoid)")]
    [SerializeField] private Transform rightHandOverride;
    [SerializeField] private Transform leftHandOverride;
    [SerializeField] private Transform headOverride;

    [Header("Brillo en las manos")]
    [SerializeField] private Color glowColor = new Color(0.8f, 1f, 0.25f);
    [SerializeField] private float glowLightIntensity = 2.2f;
    [SerializeField] private float glowLightRange = 3f;
    [Tooltip("Tamaño del halo suave alrededor de cada mano.")]
    [SerializeField] private float glowHaloSize = 0.45f;
    [SerializeField] private float glowFadeTime = 0.25f;

    [Header("Migajas de la fruta")]
    [SerializeField] private Color crumbColorA = new Color(0.95f, 0.85f, 0.25f);
    [SerializeField] private Color crumbColorB = new Color(0.55f, 0.85f, 0.2f);
    [SerializeField] private float crumbsPerSecond = 26f;
    [Tooltip("Qué tan adelante de la cabeza (en metros) sale la boca.")]
    [SerializeField] private float mouthForward = 0.12f;
    [Tooltip("Qué tan abajo del centro de la cabeza (en metros) sale la boca.")]
    [SerializeField] private float mouthDown = 0.06f;

    [Header("Destello al curarse")]
    [SerializeField] private Color healColor = new Color(0.75f, 1f, 0.4f);
    [SerializeField] private float flashLightIntensity = 4f;
    [SerializeField] private float flashLightRange = 6f;
    [SerializeField] private float flashDuration = 0.9f;
    [Tooltip("Altura (desde los pies) del centro del destello.")]
    [SerializeField] private float flashHeight = 1f;

    private Animator animator;
    private Transform rightHand, leftHand, head;

    private GameObject[] glowRoots = new GameObject[2];
    private ParticleSystem[] glowSparks = new ParticleSystem[2];
    private ParticleSystem[] glowHalos = new ParticleSystem[2];
    private Light[] glowLights = new Light[2];
    private float glowTarget;
    private float glowLevel;

    private GameObject crumbsRoot;
    private ParticleSystem crumbs;
    private bool crumbsOn;

    private static Texture2D softTexture, hardTexture;
    private static Material softMaterial, hardMaterial;

    private void Awake()
    {
        animator = GetComponentInChildren<Animator>();
        FindBones();
    }

    private void FindBones()
    {
        rightHand = rightHandOverride;
        leftHand = leftHandOverride;
        head = headOverride;

        if (animator != null && animator.isHuman)
        {
            if (rightHand == null) rightHand = animator.GetBoneTransform(HumanBodyBones.RightHand);
            if (leftHand == null) leftHand = animator.GetBoneTransform(HumanBodyBones.LeftHand);
            if (head == null) head = animator.GetBoneTransform(HumanBodyBones.Head);
        }

        if (rightHand == null || leftHand == null || head == null)
            Debug.LogWarning("[HealEffects] No encontré los huesos de las manos o la cabeza (¿el modelo no es Humanoid?). Arrástralos a los campos del componente HealEffects en ROACH.", this);
    }

    // ---------- Brillo en las manos ----------

    public void SetHandGlow(bool on)
    {
        glowTarget = on ? 1f : 0f;
        if (on) EnsureGlow();
    }

    private void EnsureGlow()
    {
        EnsureAssets();
        Transform[] hands = { rightHand, leftHand };
        for (int i = 0; i < 2; i++)
        {
            if (glowRoots[i] != null || hands[i] == null) continue;

            GameObject root = new GameObject(i == 0 ? "HealGlowRight" : "HealGlowLeft");
            root.transform.SetParent(hands[i], false);
            root.transform.localPosition = Vector3.zero;
            glowRoots[i] = root;

            Light l = root.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = glowColor;
            l.intensity = 0f;
            l.range = glowLightRange;
            l.shadows = LightShadows.None;
            glowLights[i] = l;

            // Chispas que se irradian desde la mano.
            GameObject sparkGo = new GameObject("Sparks");
            sparkGo.transform.SetParent(root.transform, false);
            ParticleSystem sparks = sparkGo.AddComponent<ParticleSystem>();
            sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var m = sparks.main;
            m.playOnAwake = false;
            m.loop = true;
            m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
            m.startSpeed = new ParticleSystem.MinMaxCurve(0.15f, 0.5f);
            m.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            m.startColor = new ParticleSystem.MinMaxGradient(glowColor, new Color(1f, 0.95f, 0.45f));
            m.gravityModifier = -0.04f;
            m.simulationSpace = ParticleSystemSimulationSpace.World;
            m.maxParticles = 80;
            var e = sparks.emission;
            e.rateOverTime = 0f;
            var s = sparks.shape;
            s.enabled = true;
            s.shapeType = ParticleSystemShapeType.Sphere;
            s.radius = 0.06f;
            FadeAndShrink(sparks, 1f, 0.2f);
            SetRenderer(sparks, softMaterial);
            glowSparks[i] = sparks;

            // Halo suave pegado a la mano.
            GameObject haloGo = new GameObject("Halo");
            haloGo.transform.SetParent(root.transform, false);
            ParticleSystem halo = haloGo.AddComponent<ParticleSystem>();
            halo.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var hm = halo.main;
            hm.playOnAwake = false;
            hm.loop = true;
            hm.startLifetime = 0.45f;
            hm.startSpeed = 0f;
            hm.startSize = glowHaloSize;
            hm.startColor = new Color(glowColor.r, glowColor.g, glowColor.b, 0.4f);
            hm.simulationSpace = ParticleSystemSimulationSpace.Local;
            hm.maxParticles = 12;
            var he = halo.emission;
            he.rateOverTime = 0f;
            var hs = halo.shape;
            hs.enabled = false;
            FadeAndShrink(halo, 1f, 1f);
            SetRenderer(halo, softMaterial);
            glowHalos[i] = halo;

            sparks.Play();
            halo.Play();
        }
    }

    // ---------- Migajas ----------

    public void SetCrumbs(bool on)
    {
        crumbsOn = on;
        if (on) EnsureCrumbs();
        if (crumbs != null)
        {
            var e = crumbs.emission;
            e.rateOverTime = on ? crumbsPerSecond : 0f;
        }
    }

    private void EnsureCrumbs()
    {
        if (crumbs != null) return;
        EnsureAssets();

        crumbsRoot = new GameObject("HealCrumbs");
        crumbs = crumbsRoot.AddComponent<ParticleSystem>();
        crumbs.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = crumbs.main;
        m.playOnAwake = false;
        m.loop = true;
        m.startLifetime = new ParticleSystem.MinMaxCurve(0.5f, 0.9f);
        m.startSpeed = new ParticleSystem.MinMaxCurve(0.5f, 1.3f);
        m.startSize = new ParticleSystem.MinMaxCurve(0.02f, 0.045f);
        m.startColor = new ParticleSystem.MinMaxGradient(crumbColorA, crumbColorB);
        m.gravityModifier = 1.3f;
        m.simulationSpace = ParticleSystemSimulationSpace.World;
        m.maxParticles = 120;
        var e = crumbs.emission;
        e.rateOverTime = 0f;
        var s = crumbs.shape;
        s.enabled = true;
        s.shapeType = ParticleSystemShapeType.Cone;
        s.angle = 35f;
        s.radius = 0.03f;
        FadeAndShrink(crumbs, 1f, 0.7f);
        SetRenderer(crumbs, hardMaterial);
        crumbs.Play();
    }

    // ---------- Destello al curarse ----------

    public void HealFlash()
    {
        EnsureAssets();
        StartCoroutine(FlashRoutine());
    }

    private IEnumerator FlashRoutine()
    {
        Vector3 center = transform.position + Vector3.up * flashHeight;

        GameObject root = new GameObject("HealFlash");
        root.transform.position = center;

        // Luz que sube de golpe y se apaga.
        Light l = root.AddComponent<Light>();
        l.type = LightType.Point;
        l.color = healColor;
        l.range = flashLightRange;
        l.intensity = flashLightIntensity;
        l.shadows = LightShadows.None;

        // Halo grande que se expande.
        ParticleSystem aura = NewBurst(root.transform, "Aura", Vector3.zero);
        var am = aura.main;
        am.startLifetime = 0.8f;
        am.startSpeed = 0f;
        am.startSize = 3.2f;
        am.startColor = new Color(healColor.r, healColor.g, healColor.b, 0.35f);
        am.simulationSpace = ParticleSystemSimulationSpace.World;
        am.maxParticles = 4;
        var ae = aura.emission;
        ae.rateOverTime = 0f;
        ae.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)1) });
        var ash = aura.shape;
        ash.enabled = false;
        var asl = aura.sizeOverLifetime;
        asl.enabled = true;
        asl.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, 0.3f), new Keyframe(0.35f, 0.9f), new Keyframe(1f, 1f)));
        FadeAndShrink(aura, 1f, 1f, false);
        SetRenderer(aura, softMaterial);
        aura.Play();

        // Chispas que suben alrededor del cuerpo.
        ParticleSystem sparks = NewBurst(root.transform, "Sparks", Vector3.down * (flashHeight - 0.1f));
        var sm = sparks.main;
        sm.startLifetime = new ParticleSystem.MinMaxCurve(1f, 1.6f);
        sm.startSpeed = 0f;
        sm.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.14f);
        sm.startColor = new ParticleSystem.MinMaxGradient(healColor, new Color(1f, 0.95f, 0.4f));
        sm.simulationSpace = ParticleSystemSimulationSpace.World;
        sm.maxParticles = 120;
        var se = sparks.emission;
        se.rateOverTime = 0f;
        se.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)70) });
        var ss = sparks.shape;
        ss.enabled = true;
        ss.shapeType = ParticleSystemShapeType.Circle;
        ss.radius = 0.55f;
        ss.rotation = new Vector3(90f, 0f, 0f);
        var vol = sparks.velocityOverLifetime;
        vol.enabled = true;
        vol.space = ParticleSystemSimulationSpace.World;
        vol.x = new ParticleSystem.MinMaxCurve(0f, 0f);
        vol.y = new ParticleSystem.MinMaxCurve(1.1f, 2f);
        vol.z = new ParticleSystem.MinMaxCurve(0f, 0f);
        FadeAndShrink(sparks, 1f, 0.2f);
        SetRenderer(sparks, softMaterial);
        sparks.Play();

        float t = 0f;
        while (t < flashDuration)
        {
            t += Time.deltaTime;
            float k = 1f - Mathf.Clamp01(t / flashDuration);
            l.intensity = flashLightIntensity * k * k;
            if (root != null) root.transform.position = transform.position + Vector3.up * flashHeight;
            yield return null;
        }
        l.intensity = 0f;
        Destroy(root, 2.5f);
    }

    private ParticleSystem NewBurst(Transform parent, string name, Vector3 localPos)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(parent, false);
        go.transform.localPosition = localPos;
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        var m = ps.main;
        m.playOnAwake = false;
        m.loop = false;
        m.duration = 0.5f;
        return ps;
    }

    // ---------- Actualización ----------

    private void LateUpdate()
    {
        // Brillo: entra y sale suave; la luz late un poco.
        glowLevel = Mathf.MoveTowards(glowLevel, glowTarget, Time.deltaTime / Mathf.Max(0.01f, glowFadeTime));
        float pulse = 0.85f + 0.15f * Mathf.Sin(Time.time * 9f);
        for (int i = 0; i < 2; i++)
        {
            if (glowRoots[i] == null) continue;
            if (glowLights[i] != null) glowLights[i].intensity = glowLightIntensity * glowLevel * pulse;
            if (glowSparks[i] != null)
            {
                var e = glowSparks[i].emission;
                e.rateOverTime = 18f * glowLevel;
            }
            if (glowHalos[i] != null)
            {
                var he = glowHalos[i].emission;
                he.rateOverTime = 10f * glowLevel;
            }
        }

        // Las migajas salen de la boca (cerca de la cara, hacia donde mira el modelo).
        if (crumbsRoot != null && head != null)
        {
            Vector3 fwd = animator != null ? animator.transform.forward : transform.forward;
            fwd.y = 0f;
            fwd = fwd.sqrMagnitude > 0.0001f ? fwd.normalized : transform.forward;
            crumbsRoot.transform.position = head.position + fwd * mouthForward + Vector3.down * mouthDown;
            crumbsRoot.transform.rotation = Quaternion.LookRotation(fwd + Vector3.down * 0.6f);
        }
    }

    /// <summary>Apaga todo de golpe (por ejemplo si Roach muere o lo derriban mientras come).</summary>
    public void StopAll()
    {
        SetHandGlow(false);
        SetCrumbs(false);
    }

    private void OnDestroy()
    {
        if (crumbsRoot != null) Destroy(crumbsRoot);
    }

    // ---------- Utilidades de partículas ----------

    // Las partículas aparecen y desaparecen suave, y se encogen al final.
    private static void FadeAndShrink(ParticleSystem ps, float startSize, float endSize, bool shrink = true)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.15f), new GradientAlphaKey(0f, 1f) });
        col.color = g;

        if (!shrink) return;
        var size = ps.sizeOverLifetime;
        size.enabled = true;
        size.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(
            new Keyframe(0f, startSize), new Keyframe(1f, endSize)));
    }

    private static void SetRenderer(ParticleSystem ps, Material material)
    {
        ParticleSystemRenderer r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = material;
        r.renderMode = ParticleSystemRenderMode.Billboard;
    }

    private static void EnsureAssets()
    {
        if (softTexture == null)
        {
            const int size = 64;
            softTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            softTexture.wrapMode = TextureWrapMode.Clamp;
            hardTexture = new Texture2D(size, size, TextureFormat.RGBA32, false);
            hardTexture.wrapMode = TextureWrapMode.Clamp;

            for (int y = 0; y < size; y++)
            {
                for (int x = 0; x < size; x++)
                {
                    float dx = (x + 0.5f) / size * 2f - 1f;
                    float dy = (y + 0.5f) / size * 2f - 1f;
                    float d = Mathf.Clamp01(Mathf.Sqrt(dx * dx + dy * dy));
                    softTexture.SetPixel(x, y, new Color(1f, 1f, 1f, Mathf.Pow(1f - d, 2f)));
                    hardTexture.SetPixel(x, y, new Color(1f, 1f, 1f, d < 0.85f ? 1f : Mathf.Clamp01((1f - d) / 0.15f)));
                }
            }
            softTexture.Apply();
            hardTexture.Apply();
        }

        if (softMaterial == null)
        {
            softMaterial = new Material(Shader.Find("Sprites/Default"));
            softMaterial.mainTexture = softTexture;
        }
        if (hardMaterial == null)
        {
            hardMaterial = new Material(Shader.Find("Sprites/Default"));
            hardMaterial.mainTexture = hardTexture;
        }
    }
}
