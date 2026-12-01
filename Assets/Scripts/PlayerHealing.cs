using System.Collections;
using UnityEngine;

/// <summary>
/// Curación con las frutitas del Hortus Ultimus. Al pulsar el botón Roach saca las frutitas de la cadera, se las come
/// y se cura al terminar de comérselas. Los tiempos salen de los frames de la animación (clip de curarse).
///
/// En el Animator crea el estado "Heal" (cuerpo completo, para cuando estás quieto) y, para caminar mientras te curas,
/// una capa "Heal Layer" con máscara de cabeza, torso y brazos y un estado "Heal" con el mismo clip.
/// Si estás en lock-on, la cámara se suelta al empezar. Los efectos (brillo, migajas, destello) los pone HealEffects.
/// </summary>
[RequireComponent(typeof(PlayerController), typeof(Health))]
public class PlayerHealing : MonoBehaviour
{
    [Header("Curación")]
    [Tooltip("Tecla del teclado. En el mando es el botón X (el de la izquierda). Ojo: R es de sacar/guardar armas.")]
    [SerializeField] private KeyCode healKeyboard = KeyCode.X;
    [SerializeField, Range(0.01f, 1f)] private float healPercent = 0.2f; // 20% de la vida máxima
    [SerializeField, Range(0.1f, 1f)] private float drinkMoveMultiplier = 0.6f; // 1 = sin penalización
    [SerializeField] private int maxCharges = 3;

    [Header("Animación (frames del clip)")]
    [SerializeField] private int clipFrames = 243;
    [SerializeField] private float clipFps = 60f;
    [Tooltip("Frame en que saca las frutitas: aquí empieza el brillo en las manos.")]
    [SerializeField] private int berryFrame = 60;
    [Tooltip("Frame en que empieza a comérselas: aquí empiezan las migajas.")]
    [SerializeField] private int eatStartFrame = 95;
    [Tooltip("Frame en que termina de comérselas: aquí se cura y sale el destello.")]
    [SerializeField] private int eatEndFrame = 160;
    [Tooltip("Velocidad de la animación y de todo el proceso. 1 = normal, 1.25 = 25% más rápido.")]
    [SerializeField] private float animationSpeed = 1f;

    [Header("Cámara")]
    [Tooltip("Marcado: si la cámara estaba fijada a un enemigo, se suelta al empezar a curarte.")]
    [SerializeField] private bool releaseLockOn = true;

    [Header("Feedback visual")]
    [SerializeField] private Renderer bodyRenderer;
    [SerializeField] private Color healColor = new Color(0.2f, 1f, 0.3f);
    [Tooltip("Segundos que el cuerpo brilla del color de arriba al curarse.")]
    [SerializeField] private float bodyGlowTime = 0.7f;

    private PlayerController player;
    private Health health;
    private Material material;
    private HealEffects effects;
    private ThirdPersonCamera cam;
    private PlayerArmament armament;

    public int Charges { get; private set; }
    public int MaxCharges => maxCharges;
    public bool IsDrinking { get; private set; }

    private float Speed => Mathf.Max(0.1f, animationSpeed);
    /// <summary>Duración total de la curación en segundos.</summary>
    public float TotalDuration => Mathf.Max(0.1f, clipFrames / Mathf.Max(1f, clipFps) / Speed);
    /// <summary>Velocidad con la que el Animator debe reproducir el clip.</summary>
    public float AnimSpeed => Speed;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        health = GetComponent<Health>();
        Charges = maxCharges;

        effects = GetComponent<HealEffects>();
        if (effects == null) effects = gameObject.AddComponent<HealEffects>();

        if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer != null) material = bodyRenderer.material; // instancia propia
    }

    private void Update()
    {
        if (IsDrinking || !GameInput.HealDown(healKeyboard)) return;
        if (!CanDrink()) return;

        StartCoroutine(DrinkRoutine());
    }

    private bool CanDrink()
    {
        if (health.IsDead) return false;
        if (Charges <= 0) return false;
        if (health.Current >= health.Max) return false; // no gastes una carga con la vida llena
        if (player.IsRolling || player.ActionLocked || player.IsGuarding || player.IsClimbing) return false;
        if (player.IsJumping || player.IsKnockedDown || player.IsStunned || player.IsSpecialAttacking) return false;

        return true;
    }

    private IEnumerator DrinkRoutine()
    {
        IsDrinking = true;
        player.IsDrinking = true;
        player.SpeedMultiplier = drinkMoveMultiplier;
        Charges--;

        // Con la cámara fijada a un enemigo, se suelta para poder moverte libre.
        if (releaseLockOn)
        {
            if (cam == null) cam = FindFirstObjectByType<ThirdPersonCamera>();
            if (cam != null) cam.ReleaseLockOn();
        }

        // Si tenía la espada en la mano, se le va a la espalda (el escudo se queda como esté).
        if (armament == null) armament = GetComponent<PlayerArmament>();
        bool hadSword = armament != null && armament.Enabled && armament.SwordInHand;
        if (hadSword) armament.SheathSwordOnly();

        float fps = Mathf.Max(1f, clipFps);
        float tBerries = berryFrame / fps / Speed;
        float tEatStart = eatStartFrame / fps / Speed;
        float tEatEnd = eatEndFrame / fps / Speed;
        float total = TotalDuration;

        bool glowOn = false, crumbsOn = false, healed = false;
        float t = 0f;

        while (t < total)
        {
            t += Time.deltaTime;

            // Si algo lo interrumpe antes de terminar de comer, no hay curación (y no se devuelve la carga).
            if (health.IsDead || player.IsKnockedDown || player.IsStunned) break;

            // Saca las frutitas: empiezan a brillar en las manos.
            if (!glowOn && t >= tBerries) { glowOn = true; effects.SetHandGlow(true); }

            // Empieza a comerlas: salen migajas de la cara.
            if (!crumbsOn && t >= tEatStart) { crumbsOn = true; effects.SetCrumbs(true); }

            // Termina de comerlas: se cura, se apaga el brillo y sale el destello.
            if (!healed && t >= tEatEnd)
            {
                healed = true;
                effects.SetCrumbs(false);
                effects.SetHandGlow(false);
                effects.HealFlash();
                health.Heal(health.Max * healPercent);
                StartCoroutine(BodyGlowRoutine());
            }

            yield return null;
        }

        effects.StopAll();

        player.SpeedMultiplier = 1f;
        player.IsDrinking = false;
        IsDrinking = false;

        // Al terminar, la espada vuelve a la mano si la tenía antes de curarse.
        if (hadSword && armament != null && !health.IsDead) armament.DrawSwordOnly();
    }

    // El cuerpo brilla un momento del color de la curación.
    private IEnumerator BodyGlowRoutine()
    {
        if (material == null) yield break;
        Color baseColor = material.color;
        float t = 0f;
        while (t < bodyGlowTime)
        {
            t += Time.deltaTime;
            float k = Mathf.Sin(Mathf.Clamp01(t / bodyGlowTime) * Mathf.PI);
            material.color = Color.Lerp(baseColor, healColor, k * 0.8f);
            yield return null;
        }
        material.color = baseColor;
    }

    private void OnDisable()
    {
        if (effects != null) effects.StopAll();
        if (player != null && IsDrinking)
        {
            player.SpeedMultiplier = 1f;
            player.IsDrinking = false;
            IsDrinking = false;
        }
    }

    // Para usar más adelante en checkpoints / hogueras.
    public void RefillCharges()
    {
        Charges = maxCharges;
    }
}