using UnityEngine;

/// <summary>
/// Chispas de metal al hacer un parry: destello, lluvia de chispas amarillas y naranjas, pedacitos de metal
/// que saltan y brasas que flotan un momento. Todo se crea por código.
/// Uso: ParrySparks.Spawn(punto, direccion, intensidad);
/// </summary>
public static class ParrySparks
{
    private static Texture2D softTex, hardTex, squareTex;
    private static Material softMat, hardMat, squareMat;

    public static void Spawn(Vector3 point, Vector3 direction, float intensity)
    {
        if (intensity <= 0f) return;
        if (direction.sqrMagnitude < 0.001f) direction = Vector3.up;
        direction.Normalize();
        EnsureAssets();

        var root = new GameObject("ParrySparks");
        root.transform.position = point;
        root.transform.rotation = Quaternion.LookRotation(direction);

        // 1) Destello central, muy corto.
        {
            var ps = Make(root.transform, "Flash", softMat);
            var main = ps.main;
            main.startLifetime = 0.12f;
            main.startSpeed = 0f;
            main.startSize = new ParticleSystem.MinMaxCurve(1.6f * intensity, 2.6f * intensity);
            main.startColor = new Color(1f, 0.92f, 0.6f, 0.9f);
            main.maxParticles = 4;
            Shape(ps, ParticleSystemShapeType.Sphere, 0f, 0.01f);
            Burst(ps, 2);
            Fade(ps, 1f, new Color(1f, 0.95f, 0.7f), new Color(1f, 0.6f, 0.15f), 0.2f);
            ps.Play();
        }

        // 2) Chispas: líneas brillantes que salen disparadas en abanico y caen.
        {
            var ps = Make(root.transform, "Sparks", hardMat);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.3f, 0.8f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(7f * intensity, 20f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.03f, 0.07f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.95f, 0.55f), new Color(1f, 0.55f, 0.1f));
            main.gravityModifier = 1.8f;
            main.maxParticles = 600;
            Shape(ps, ParticleSystemShapeType.Cone, 75f, 0.05f);
            Burst(ps, Mathf.RoundToInt(120 * intensity));
            Fade(ps, 1f, new Color(1f, 0.95f, 0.6f), new Color(1f, 0.4f, 0.05f), 0.55f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.06f;
            r.lengthScale = 3.5f;
            ps.Play();
        }

        // 3) Chispas en todas direcciones, más cortas (le da volumen a la explosión).
        {
            var ps = Make(root.transform, "SparksAll", hardMat);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.2f, 0.5f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(3f * intensity, 10f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.055f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.9f, 0.4f), new Color(1f, 0.5f, 0.05f));
            main.gravityModifier = 1.2f;
            main.maxParticles = 300;
            Shape(ps, ParticleSystemShapeType.Sphere, 0f, 0.05f);
            Burst(ps, Mathf.RoundToInt(60 * intensity));
            Fade(ps, 1f, new Color(1f, 0.9f, 0.5f), new Color(0.9f, 0.3f, 0.05f), 0.5f);
            var r = ps.GetComponent<ParticleSystemRenderer>();
            r.renderMode = ParticleSystemRenderMode.Stretch;
            r.velocityScale = 0.05f;
            r.lengthScale = 2.5f;
            ps.Play();
        }

        // 4) Pedacitos de metal: giran, brillan al salir y se apagan al caer.
        {
            var ps = Make(root.transform, "MetalChunks", squareMat);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.6f, 1.1f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(4f * intensity, 11f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.04f, 0.1f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(0.75f, 0.75f, 0.8f), new Color(1f, 0.7f, 0.3f));
            main.startRotation = new ParticleSystem.MinMaxCurve(0f, Mathf.PI * 2f);
            main.gravityModifier = 3f;
            main.maxParticles = 80;
            Shape(ps, ParticleSystemShapeType.Cone, 70f, 0.05f);
            Burst(ps, Mathf.RoundToInt(16 * intensity));

            var rot = ps.rotationOverLifetime;
            rot.enabled = true;
            rot.z = new ParticleSystem.MinMaxCurve(-14f, 14f);

            var col = ps.colorOverLifetime;
            col.enabled = true;
            var g = new Gradient();
            g.SetKeys(
                new[] { new GradientColorKey(new Color(1f, 0.9f, 0.5f), 0f), new GradientColorKey(new Color(0.7f, 0.7f, 0.75f), 0.35f), new GradientColorKey(new Color(0.45f, 0.45f, 0.5f), 1f) },
                new[] { new GradientAlphaKey(1f, 0f), new GradientAlphaKey(1f, 0.7f), new GradientAlphaKey(0f, 1f) });
            col.color = g;
            ps.Play();
        }

        // 5) Brasas: puntitos naranjas que flotan y se apagan.
        {
            var ps = Make(root.transform, "Embers", softMat);
            var main = ps.main;
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.8f, 1.6f);
            main.startSpeed = new ParticleSystem.MinMaxCurve(1.5f, 5f * intensity);
            main.startSize = new ParticleSystem.MinMaxCurve(0.05f, 0.12f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.6f, 0.1f), new Color(1f, 0.3f, 0.05f));
            main.gravityModifier = -0.05f;
            main.maxParticles = 120;
            Shape(ps, ParticleSystemShapeType.Sphere, 0f, 0.1f);
            Burst(ps, Mathf.RoundToInt(28 * intensity));

            var lim = ps.limitVelocityOverLifetime;
            lim.enabled = true;
            lim.limit = 0.4f;
            lim.dampen = 0.1f;

            var noise = ps.noise;
            noise.enabled = true;
            noise.strength = 0.5f;
            noise.frequency = 0.9f;
            noise.quality = ParticleSystemNoiseQuality.Low;

            Fade(ps, 1f, new Color(1f, 0.7f, 0.2f), new Color(0.8f, 0.2f, 0.05f), 0.4f);
            ps.Play();
        }

        // 6) Luz naranja que parpadea un instante (ilumina el piso y al personaje).
        {
            var lightGo = new GameObject("SparkLight");
            lightGo.transform.SetParent(root.transform, false);
            var l = lightGo.AddComponent<Light>();
            l.type = LightType.Point;
            l.color = new Color(1f, 0.65f, 0.25f);
            l.intensity = 8f * intensity;
            l.range = 9f;
            l.shadows = LightShadows.None;
            Object.Destroy(lightGo, 0.12f);
        }

        Object.Destroy(root, 3f);
    }

    // ---------- utilidades ----------

    private static ParticleSystem Make(Transform parent, string name, Material mat)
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
        e.SetBursts(new[] { new ParticleSystem.Burst(0f, (short)Mathf.Clamp(count, 1, 600)) });
    }

    // Color que va de "caliente" (blanco-amarillo) a "frío" (naranja-rojo) y se apaga al final.
    private static void Fade(ParticleSystem ps, float alpha, Color hot, Color cold, float fadeStart)
    {
        var col = ps.colorOverLifetime;
        col.enabled = true;
        var g = new Gradient();
        g.SetKeys(
            new[] { new GradientColorKey(hot, 0f), new GradientColorKey(cold, 1f) },
            new[] { new GradientAlphaKey(alpha, 0f), new GradientAlphaKey(alpha, fadeStart), new GradientAlphaKey(0f, 1f) });
        col.color = g;
    }

    private static void EnsureAssets()
    {
        if (softTex == null)
        {
            softTex = MakeTexture(32, 32, (x, y) => Mathf.Clamp01(1f - Mathf.Sqrt(x * x + y * y)));
            softMat = MakeMaterial(softTex);
        }
        if (hardTex == null)
        {
            hardTex = MakeTexture(16, 16, (x, y) => Mathf.Clamp01((0.95f - Mathf.Sqrt(x * x + y * y)) * 8f));
            hardMat = MakeMaterial(hardTex);
        }
        if (squareTex == null)
        {
            // Trocito de metal: cuadrado un poco irregular con borde duro.
            squareTex = MakeTexture(16, 16, (x, y) =>
            {
                float d = Mathf.Max(Mathf.Abs(x), Mathf.Abs(y * 0.8f + x * 0.2f));
                return Mathf.Clamp01((0.9f - d) * 10f);
            });
            squareMat = MakeMaterial(squareTex);
        }
    }

    private static Texture2D MakeTexture(int w, int h, System.Func<float, float, float> f)
    {
        var t = new Texture2D(w, h, TextureFormat.RGBA32, false);
        t.wrapMode = TextureWrapMode.Clamp;
        var px = new Color[w * h];
        for (int j = 0; j < h; j++)
            for (int i = 0; i < w; i++)
            {
                float x = (i + 0.5f) / w * 2f - 1f;
                float y = (j + 0.5f) / h * 2f - 1f;
                px[j * w + i] = new Color(1f, 1f, 1f, Mathf.Clamp01(f(x, y)));
            }
        t.SetPixels(px);
        t.Apply();
        t.hideFlags = HideFlags.HideAndDontSave;
        return t;
    }

    private static Material MakeMaterial(Texture2D tex)
    {
        var m = new Material(Shader.Find("Sprites/Default"));
        m.mainTexture = tex;
        m.hideFlags = HideFlags.HideAndDontSave;
        return m;
    }
}
