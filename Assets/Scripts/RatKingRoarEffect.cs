using UnityEngine;

/// <summary>
/// Efecto del grito del Rat King: viento, saliva y ondas que salen de su boca.
/// Lo crea BossAI en el frame del grito (no hay que ponerlo a mano). Todo se genera por código.
/// </summary>
public class RatKingRoarEffect : MonoBehaviour
{
    private static Texture2D softTex, hardTex, ringTex;
    private static Material softMat, hardMat, ringMat;

    private ParticleSystem wind, saliva, rings, lens;
    private Transform mouth, boss;
    private float fallbackHeight;
    private float duration, t;
    private bool stopped;

    private const float WindRate = 70f, SalivaRate = 60f, RingRate = 3f, LensRate = 14f;

    public void Play(Transform mouthPoint, Transform bossRoot, float seconds, float height)
    {
        mouth = mouthPoint;
        boss = bossRoot;
        fallbackHeight = height;
        duration = Mathf.Max(0.2f, seconds);

        EnsureAssets();
        wind = MakeWind();
        saliva = MakeSaliva();
        rings = MakeRings();
        Follow();
        wind.Play(); saliva.Play(); rings.Play();

        // Gotas de baba en el lente de la cámara.
        Camera cam = Camera.main;
        if (cam != null)
        {
            lens = MakeLens(cam.transform);
            lens.Play();
            lens.Emit(14); // el primer salpicón
            Destroy(lens.gameObject, duration + 8f);

            // Empañado leve del lente por el aliento.
            ParticleSystem fog = MakeFog(cam.transform);
            fog.Play();
            for (int i = 0; i < 4; i++)
            {
                var ep = new ParticleSystem.EmitParams();
                ep.position = new Vector3(Random.Range(-0.5f, 0.5f), Random.Range(-0.25f, 0.25f), 0f);
                ep.startSize = Random.Range(1.3f, 2f);
                ep.startLifetime = duration + 1f;
                ep.rotation3D = new Vector3(0f, 0f, Random.Range(0f, 360f));
                fog.Emit(ep, 1);
            }
            fog.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            Destroy(fog.gameObject, duration + 8f);
        }
    }

    private void LateUpdate()
    {
        if (wind == null) return;
        Follow();

        t += Time.deltaTime;
        float k = Mathf.Clamp01(t / 0.25f) * Mathf.Clamp01((duration - t) / 0.3f);
        SetRate(wind, WindRate * k);
        SetRate(saliva, SalivaRate * k);
        SetRate(rings, RingRate * k);
        if (lens != null) SetRate(lens, LensRate * k);

        if (!stopped && t >= duration)
        {
            stopped = true;
            wind.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            saliva.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            rings.Stop(true, ParticleSystemStopBehavior.StopEmitting);
            if (lens != null) lens.Stop(true, ParticleSystemStopBehavior.StopEmitting); // las gotas que quedan se van desvaneciendo solas
            Destroy(gameObject, 3f);
        }
    }

    // El efecto va pegado a la boca y apunta hacia donde mira el jefe, un poco hacia abajo.
    private void Follow()
    {
        if (boss == null) return;
        Vector3 pos = mouth != null ? mouth.position : boss.position + Vector3.up * fallbackHeight;
        Vector3 fwd = boss.forward; fwd.y = 0f;
        if (fwd.sqrMagnitude < 0.001f) fwd = Vector3.forward;
        fwd = (fwd.normalized + Vector3.down * 0.15f).normalized;
        transform.SetPositionAndRotation(pos, Quaternion.LookRotation(fwd));
    }

    private static void SetRate(ParticleSystem ps, float rate)
    {
        ParticleSystem.EmissionModule em = ps.emission;
        em.rateOverTime = rate;
    }

    // ---------- Sistemas de partículas ----------

    // Viento: bocanadas grandes y suaves que se abren en cono.
    private ParticleSystem MakeWind()
    {
        ParticleSystem ps = NewSystem("Viento", softMat);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.0f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(10f, 15f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.7f, 1.1f);
        main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
        main.startColor = new Color(0.9f, 0.93f, 0.95f, 0.35f);

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 22f;
        sh.radius = 0.15f;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.4f, 1f, 2f));

        var rol = ps.rotationOverLifetime;
        rol.enabled = true;
        rol.z = new ParticleSystem.MinMaxCurve(-1.2f, 1.2f);

        FadeOut(ps, 0.15f);
        return ps;
    }

    // Saliva: gotitas que salen disparadas y caen.
    private ParticleSystem MakeSaliva()
    {
        ParticleSystem ps = NewSystem("Saliva", hardMat);
        var main = ps.main;
        main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
        main.startSpeed = new ParticleSystem.MinMaxCurve(6f, 13f);
        main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.14f);
        main.gravityModifier = 1.4f;
        main.startColor = new Color(0.88f, 0.95f, 1f, 0.85f);

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Cone;
        sh.angle = 35f;
        sh.radius = 0.12f;

        FadeOut(ps, 0.05f);
        return ps;
    }

    // Ondas de aire: aros que crecen frente a la boca.
    private ParticleSystem MakeRings()
    {
        ParticleSystem ps = NewSystem("Ondas", ringMat);
        var main = ps.main;
        main.startLifetime = 0.6f;
        main.startSpeed = 0f;
        main.startSize = 0.5f;
        main.startRotation = 0f;
        main.startColor = new Color(1f, 1f, 1f, 0.45f);

        var sh = ps.shape;
        sh.enabled = false;

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 0.3f, 1f, 9f));

        FadeOut(ps, 0.05f);
        return ps;
    }

    // Gotas pegadas a la pantalla: van hijas de la cámara, se quedan quietas, escurren un poco y se desvanecen despacio.
    private ParticleSystem MakeLens(Transform cam)
    {
        ParticleSystem ps = NewSystem("GotasLente", hardMat);
        ps.transform.SetParent(cam, false);
        ps.transform.localPosition = new Vector3(0f, 0f, 0.6f);
        ps.transform.localRotation = Quaternion.identity;

        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startLifetime = new ParticleSystem.MinMaxCurve(1.5f, 2.5f);
        main.startSpeed = 0f;
        main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.09f);
        main.startColor = new Color(0.9f, 0.96f, 1f, 0.75f);

        var sh = ps.shape;
        sh.enabled = true;
        sh.shapeType = ParticleSystemShapeType.Box;
        sh.scale = new Vector3(1.1f, 0.6f, 0.001f);

        // Escurren muy despacio hacia abajo.
        var vol = ps.velocityOverLifetime;
        vol.enabled = true;
        vol.space = ParticleSystemSimulationSpace.Local;
        vol.x = new ParticleSystem.MinMaxCurve(0f);
        vol.y = new ParticleSystem.MinMaxCurve(-0.05f, -0.01f);
        vol.z = new ParticleSystem.MinMaxCurve(0f);

        // Aparecen de golpe, se quedan y se desvanecen al final.
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.04f), new GradientAlphaKey(0.8f, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        var sol = ps.sizeOverLifetime;
        sol.enabled = true;
        sol.size = new ParticleSystem.MinMaxCurve(1f, AnimationCurve.Linear(0f, 1f, 1f, 0.7f));

        ps.GetComponent<ParticleSystemRenderer>().sortingFudge = -10f; // se dibujan por encima del resto
        return ps;
    }

    // Bruma suave pegada a la pantalla: entra rápido, se queda y se va aclarando poco a poco.
    private ParticleSystem MakeFog(Transform cam)
    {
        ParticleSystem ps = NewSystem("EmpañadoLente", softMat);
        ps.transform.SetParent(cam, false);
        ps.transform.localPosition = new Vector3(0f, 0f, 0.62f);
        ps.transform.localRotation = Quaternion.identity;

        var main = ps.main;
        main.simulationSpace = ParticleSystemSimulationSpace.Local;
        main.startSpeed = 0f;
        main.startColor = new Color(0.92f, 0.95f, 0.97f, 0.16f); // poquito: sube el 0.16 para más empañado

        var sh = ps.shape;
        sh.enabled = false;

        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, 0.12f), new GradientAlphaKey(0.7f, 0.5f), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);

        ps.GetComponent<ParticleSystemRenderer>().sortingFudge = -5f;
        return ps;
    }

    private ParticleSystem NewSystem(string name, Material mat)
    {
        GameObject go = new GameObject(name);
        go.transform.SetParent(transform, false);
        ParticleSystem ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear); // se detiene antes de configurar

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = true;
        main.duration = 1f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.maxParticles = 400;

        var em = ps.emission;
        em.enabled = true;
        em.rateOverTime = 0f;

        ParticleSystemRenderer r = go.GetComponent<ParticleSystemRenderer>();
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    // Aparece rápido y se desvanece al final de su vida.
    private static void FadeOut(ParticleSystem ps, float fadeIn)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        Gradient g = new Gradient();
        g.SetKeys(
            new GradientColorKey[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new GradientAlphaKey[] { new GradientAlphaKey(0f, 0f), new GradientAlphaKey(1f, fadeIn), new GradientAlphaKey(0f, 1f) });
        col.color = new ParticleSystem.MinMaxGradient(g);
    }

    // ---------- Texturas y materiales (una sola vez) ----------

    private static void EnsureAssets()
    {
        if (softMat != null) return;

        softTex = MakeTexture((u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            return Mathf.Pow(Mathf.Clamp01(1f - d), 1.6f);
        });
        hardTex = MakeTexture((u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            return Mathf.Clamp01((0.95f - d) / 0.15f);
        });
        ringTex = MakeTexture((u, v) =>
        {
            float d = Mathf.Sqrt(u * u + v * v);
            float x = (d - 0.82f) / 0.1f;
            return Mathf.Exp(-x * x);
        });

        softMat = MakeMaterial(softTex);
        hardMat = MakeMaterial(hardTex);
        ringMat = MakeMaterial(ringTex);
    }

    private static Texture2D MakeTexture(System.Func<float, float, float> alpha)
    {
        const int n = 64;
        Texture2D tex = new Texture2D(n, n, TextureFormat.RGBA32, false);
        tex.wrapMode = TextureWrapMode.Clamp;
        Color[] px = new Color[n * n];
        for (int y = 0; y < n; y++)
            for (int x = 0; x < n; x++)
            {
                float u = (x + 0.5f) / n * 2f - 1f;
                float v = (y + 0.5f) / n * 2f - 1f;
                px[y * n + x] = new Color(1f, 1f, 1f, Mathf.Clamp01(alpha(u, v)));
            }
        tex.SetPixels(px);
        tex.Apply();
        return tex;
    }

    private static Material MakeMaterial(Texture2D tex)
    {
        Material m = new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = tex;
        return m;
    }
}