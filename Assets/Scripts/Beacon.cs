using UnityEngine;

/// <summary>
/// Cilindro de luz fijo hacia el cielo que marca a dónde ir.
/// Ponlo en un objeto vacío en el centro de la arena del Rat King. Desaparece al acercarse Roach.
/// Se ve igual de grueso desde lejos (crece con la distancia de la cámara). No gira ni parpadea.
/// </summary>
public class Beacon : MonoBehaviour
{
    public Color color = new Color(1f, 0.15f, 0.1f, 1f);
    [Tooltip("Altura del cilindro en metros.")]
    public float height = 400f;
    [Tooltip("Ancho (diámetro) en metros, de cerca.")]
    public float width = 3f;
    [Tooltip("Ancho mínimo en pantalla como fracción de la distancia a la cámara. 0 = el ancho no cambia con la distancia.")]
    public float minWidthPerDistance = 0.02f;
    [Range(0f, 1f)] public float outerAlpha = 0.45f;
    [Range(0f, 1f)] public float coreAlpha = 0.9f;
    [Tooltip("Roach a menos de estos metros (planos): el cilindro se desvanece y desaparece.")]
    public float hideDistance = 25f;
    public float fadeRange = 15f;
    [Tooltip("Cuando Roach llega a la zona del beacon, la stamina vuelve a gastarse normal.")]
    public bool turnOffFreeStaminaOnArrive = true;
    [Tooltip("Texto fijo arriba de la pantalla mientras el beacon está activo. Vacío = sin texto.")]
    public string objectiveText = "Dirígete a la señal roja";
    [Tooltip("Si está vacío lo busca solo (PlayerController).")]
    public Transform player;

    private Material outerMat;
    private Material coreMat;
    private Transform outer;
    private Transform core;
    private Camera cam;
    private bool dismissed;
    private float dismissK = 1f;

    /// <summary>Apaga el rayo con un desvanecimiento rápido y ya no vuelve a salir (cuando Roach llega).</summary>
    public void Dismiss()
    {
        dismissed = true;
        TutorialPrompt.HideObjective();
    }

    private Material MakeMat()
    {
        Material m = new Material(Shader.Find("Sprites/Default"));
        m.renderQueue = 3500;
        m.SetFloat("unity_GUIZTestMode", 8f); // que no lo tapen árboles ni edificios, si el shader lo soporta
        return m;
    }

    private Transform MakeCylinder(string name, Material mat)
    {
        GameObject c = GameObject.CreatePrimitive(PrimitiveType.Cylinder);
        c.name = name;
        Destroy(c.GetComponent<Collider>());
        c.transform.SetParent(transform, false);
        Renderer r = c.GetComponent<Renderer>();
        r.sharedMaterial = mat;
        r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        r.receiveShadows = false;
        return c.transform;
    }

    private void Start()
    {
        cam = Camera.main;
        if (player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }

        if (!string.IsNullOrEmpty(objectiveText)) TutorialPrompt.ShowObjective(objectiveText);
        outerMat = MakeMat();
        coreMat = MakeMat();
        outer = MakeCylinder("BeaconOuter", outerMat);
        core = MakeCylinder("BeaconCore", coreMat);
    }

    private void OnDestroy()
    {
        TutorialPrompt.HideObjective();
    }

    private void Update()
    {
        if (outerMat == null) return;
        if (cam == null) cam = Camera.main;

        float w = width;
        if (cam != null && minWidthPerDistance > 0f)
        {
            float dist = Vector3.Distance(cam.transform.position, transform.position);
            w = Mathf.Max(width, dist * minWidthPerDistance);
        }

        // El cilindro de Unity mide 2 de alto y 1 de diámetro.
        outer.localScale = new Vector3(w, height * 0.5f, w);
        outer.localPosition = new Vector3(0f, height * 0.5f, 0f);
        core.localScale = new Vector3(w * 0.4f, height * 0.5f, w * 0.4f);
        core.localPosition = new Vector3(0f, height * 0.5f, 0f);

        float fade = 1f;
        if (player != null)
        {
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            fade = Mathf.Clamp01((d.magnitude - hideDistance) / Mathf.Max(0.01f, fadeRange));
        }
        dismissK = Mathf.MoveTowards(dismissK, dismissed ? 0f : 1f, Time.unscaledDeltaTime / 0.8f);
        fade *= dismissK;
        outer.gameObject.SetActive(fade > 0.01f);
        core.gameObject.SetActive(fade > 0.01f);
        if (turnOffFreeStaminaOnArrive && fade < 0.99f) TutorialPrompt.FreeStamina = false;

        Color o = color;
        o.a = outerAlpha * fade;
        outerMat.color = o;

        Color c = Color.Lerp(color, Color.white, 0.5f);
        c.a = coreAlpha * fade;
        coreMat.color = c;
    }
}