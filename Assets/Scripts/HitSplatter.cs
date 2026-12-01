using UnityEngine;

/// <summary>
/// Sangre y pelitos al golpear al Rat King. Todo se crea por código (no necesita prefabs ni materiales).
/// Uso: HitSplatter.Spawn(punto, direccion, intensidad, colorSangre, colorPelo);
///  - Sangre: chorro de gotas alargadas + gotas grandes + neblina roja.
///  - Pelos: briznas que salen, se frenan, flotan un rato moviéndose y se desvanecen.
/// </summary>
public static class HitSplatter
{
    private static Texture2D softTex, hardTex, streakTex, furTex;
    private static Material softMat, hardMat, streakMat, furMat;

    public static void Spawn(Vector3 point, Vector3 direction, float intensity, Color blood, Color fur, float furScale = 1f)
    {
        if (intensity <= 0f) return;
        if (direction.sqrMagnitude < 0.001f) direction = Vector3.up;
        direction.Normalize();
        EnsureAssets();

        var root = new GameObject("HitSplatter");
        root.transform.position = point;
        root.transform.rotation = Quaternion.LookRotation(direction);

        // 1) Chorro de gotas finas (alargadas por la velocidad).
        {
            var ps = Make(root.transform, "BloodSpray", streakMat, 0.9f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.45f, 1.0f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f * intensity, 11f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(Darker(blood, 0.7f), blood);
            main.gravityModifier = 2.4f;
            main.maxParticles = 800;
            Shape(ps, ParticleSystemShapeType.Cone, 38f, 0.05f);
            Burst(ps, Mathf.RoundToInt(130 * intensity));
            Fade(ps, 0.75f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 2.2f;
            ps.Play();
        }

        // 2) Gotas gordas que caen más lejos.
        {
            var ps = Make(root.transform, "BloodBlobs", hardMat, 1.2f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.2f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f * intensity, 8f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.06f, 0.16f);
            main.startColor = new ParticleSystem.MinMaxGradient(Darker(blood, 0.55f), blood);
            main.gravityModifier = 3.2f;
            main.maxParticles = 200;
            Shape(ps, ParticleSystemShapeType.Cone, 55f, 0.08f);
            Burst(ps, Mathf.RoundToInt(50 * intensity));
            Fade(ps, 0.85f);
            ps.Play();
        }

        // 3) Neblina de sangre: un golpe de color que se expande y se disipa rápido.
        {
            var ps = Make(root.transform, "BloodMist", softMat, 0.5f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 4.5f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.35f, 0.8f * Mathf.Max(1f, intensity));
            main.startColor = new Color(blood.r, blood.g, blood.b, 0.55f);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.3f;
            main.maxParticles = 60;
            Shape(ps, ParticleSystemShapeType.Cone, 50f, 0.1f);
            Burst(ps, Mathf.RoundToInt(20 * intensity));
            Fade(ps, 0.2f);
            var sz = ps.sizeOverLifetime;
            sz.enabled = true;
            sz.size = new ParticleSystem.MinMaxCurve(1f, new AnimationCurve(new Keyframe(0f, 0.5f), new Keyframe(1f, 1.6f)));
            ps.Play();
        }

        // 4) Pelitos: salen, se frenan, flotan y se desvanecen. (furScale = 0 los quita.)
        if (furScale > 0.01f)
        {
            var ps = Make(root.transform, "Fur", furMat, 0.12f);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(1.8f, 2.4f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(2f, 6f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.14f, 0.28f);
            main.startColor = new ParticleSystem.MinMaxGradient(Darker(fur, 0.7f), fur);
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 0.04f;
            main.maxParticles = 300;
            Shape(ps, ParticleSystemShapeType.Cone, 70f, 0.12f);
            Burst(ps, Mathf.RoundToInt(70 * intensity * furScale));

            // Se frenan en el aire (flotan).
            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = 0.35f;
            lim.dampen = 0.12f;

            // Revolotean.
            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.7f;
            noise.frequency = 0.8f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-3f, 3f);

            Fade(ps, 0.95f);
            ps.Play();
        }

        Object.Destroy(root, 4f);
    }

    // ---------- utilidades ----------

    private static Color Darker(Color c, float k)
    {
        return new Color(c.r * k, c.g * k, c.b * k, c.a);
    }

    private static ParticleSystem Make(Transform parent, string name, Material mat, float duration)
    {
        var go = new GameObject(name);
        go.transform.SetParent(parent, false);
        var ps = go.AddComponent<ParticleSystem>();
        ps.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);

        var main = ps.main;
        main.playOnAwake = false;
        main.loop = false;
        main.duration = 0.5f;
        main.simulationSpace = ParticleSystemSimulationSpace.World;
        main.scalingMode = ParticleSystemScalingMode.Hierarchy;

        var emission = ps.emission;
        emission.enabled = true;
        emission.rateOverTime = 0f;

        var r = ps.GetComponent<ParticleSystemRenderer>();
        r.sharedMaterial = mat;
        r.renderMode = ParticleSystemRenderMode.Billboard;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return ps;
    }

    private static void Shape(ParticleSystem ps, ParticleSystemShapeType type, float angle, float radius)
    {
        var s = ps.shape;
        s.enabled = true;
        s.shapeType = type;
        s.angle = angle;
        s.radius = radius;
    }

    private static void Burst(ParticleSystem ps, int count)
    {
        var e = ps.emission;
        e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 1, 400)) });
    }

    // Opaco al principio y se desvanece al final de la vida.
    private static void Fade(ParticleSystem ps, float startAlpha)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(Color.white, 0f), new GradientColorKey(Color.white, 1f) },
            new[] { new GradientAlphaKey(startAlpha, 0f), new GradientAlphaKey(startAlpha, 0.55f), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    private static void EnsureAssets()
    {
        if (softTex == null)
        {
            softTex = MakeTexture(32, 32, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                return Mathf.Clamp01(1f - d);
            }, true);
            softMat = MakeMaterial(softTex);
        }
        if (hardTex == null)
        {
            hardTex = MakeTexture(32, 32, (x, y) =>
            {
                float d = Mathf.Sqrt(x * x + y * y);
                return Mathf.Clamp01((0.95f - d) * 12f);
            }, true);
            hardMat = MakeMaterial(hardTex);
        }
        if (streakTex == null)
        {
            // Briznas: delgadas en X, largas en Y, puntiagudas en las puntas.
            streakTex = MakeTexture(8, 32, (x, y) =>
            {
                float across = Mathf.Clamp01(1f - Mathf.Abs(x) * 1.0f);
                float along = Mathf.Clamp01((1f - Mathf.Abs(y)) * 3f);
                return across * along;
            }, true);
            streakMat = MakeMaterial(streakTex);
        }
        if (furTex == null)
        {
            // Palito curvo chiquito (como un arco).
            furTex = MakeTexture(16, 32, (x, y) =>
            {
                float cx = 0.45f * y * y - 0.2f;
                float across = Mathf.Clamp01(1f - Mathf.Abs(x - cx) / 0.2f);
                float along = Mathf.Clamp01((1f - Mathf.Abs(y)) * 5f);
                return Mathf.Clamp01(across * 2f) * along;
            }, true);
            furMat = MakeMaterial(furTex);
        }
    }

    // f recibe coordenadas -1..1 desde el centro y devuelve el alfa.
    private static Texture2D MakeTexture(int w, int h, System.Func<float, float, float> f, bool clamp)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = (i + 0.5f) / w * 2f - 1f;
                float y = (j + 0.5f) / h * 2f - 1f;
                float a = Mathf.Clamp01(f(x, y));
                px[j * w + i] = new Color(1f, 1f, 1f, a);
            }
        t.SetPixels(px);
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }

    private static Material MakeMaterial(Texture2D tex)
    {
        var shader = Shader.Find("Sprites/Default");
        var m = new Material(shader);
        m.mainTexture = tex;
        m.hideFlags = HideFlags.HideAndDontSave;
        return m;
    }
}