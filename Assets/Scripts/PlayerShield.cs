using UnityEngine;

public enum HitOutcome { Hit, Blocked, Parried, GuardBroken }

/// <summary>
/// Escudo con dos usos:
///  - Mantener la tecla: BLOQUEO. Reduce el daño de golpes frontales a cambio de stamina.
///  - Con el escudo arriba, pulsar el parry (F / RT) justo antes de que llegue el golpe: PARRY. Anula el daño y aturde al enemigo.
/// Si te quedas sin stamina al bloquear, se rompe la guardia y recibes el golpe completo.
/// </summary>
[RequireComponent(typeof(PlayerController), typeof(Health))]
public class PlayerShield : MonoBehaviour
{
    [Header("Controles")]
    [Tooltip("Clic derecho por defecto. Si ya tenías el script en la escena, cámbialo a mano en el Inspector (Guard Key).")]
    [SerializeField] private KeyCode guardKey = KeyCode.Mouse1; // Mouse1 = clic derecho

    [Header("Bloqueo")]
    [SerializeField] private float guardAngle = 140f; // arco frontal que protege el escudo
    [SerializeField, Range(0f, 1f)] private float blockDamageReduction = 0.8f; // 0.8 = recibes 20%
    [SerializeField] private float staminaPerDamage = 1f; // stamina gastada por cada punto de daño bloqueado
    [SerializeField, Range(0.1f, 1f)] private float guardMoveMultiplier = 0.6f;
    [SerializeField] private float guardBreakLockTime = 1.2f; // tiempo sin poder usar el escudo tras romperse

    [Tooltip("Al bloquear un golpe, el escudo se baja y Roach queda aturdido este tiempo (no puede moverse, atacar ni guardar). 0 = no interrumpe.")]
    [SerializeField] private float blockStunDuration = 0.35f;

    [Header("Stamina del escudo")]
    [Tooltip("Stamina que cuesta subir el escudo (cada vez que lo pulsas). Si no tienes tanta, no se levanta.")]
    [SerializeField] private float guardStartStaminaCost = 5f;
    [Tooltip("Stamina que se va por segundo mientras lo mantienes. 0 = no se gasta. Sube el número para que se vacíe más rápido.")]
    [SerializeField] private float guardStaminaPerSecond = 8f;

    [Header("Parry (solo con el escudo arriba)")]
    [Tooltip("Tecla del parry. En el mando es el gatillo derecho (RT).")]
    [SerializeField] private KeyCode parryKey = KeyCode.F;
    [SerializeField] private float parryWindow = 0.25f;   // tiempo tras pulsar en el que el golpe se parrea
    [SerializeField] private float parryCooldown = 0.8f;  // evita parrear aporreando la tecla
    [Tooltip("Cuánto dura la animación del parry. La animación se ajusta a este tiempo.")]
    [SerializeField] private float parryAnimDuration = 0.45f;
    [Tooltip("Velocidad de movimiento mientras haces el parry (0 = te quedas quieto, 1 = normal).")]
    [SerializeField, Range(0f, 1f)] private float parryMoveSpeed = 0f;

    [Header("Visual (opcional)")]
    [SerializeField] private GameObject shieldVisual;
    [SerializeField] private bool visibleWhenIdle = true; // si es falso, solo se ve mientras guardas
    [SerializeField] private Color blockColor = new Color(0.55f, 0.6f, 0.7f);
    [SerializeField] private Color parryColor = Color.cyan;
    [SerializeField] private Color blockHitColor = Color.white;

    private PlayerController player;
    private Health health;
    private PlayerArmament armament;
    private Material shieldMaterial;

    private float parryEndTime;
    private float nextParryTime;
    private float guardLockedUntil;
    private float flashUntil;
    private Color flashColor;

    public bool IsGuarding { get; private set; }

    [Header("Racha de parries (desbloquea el ataque especial)")]
    [Tooltip("Cuántos parries seguidos hacen falta para poder usar el ataque especial. 0 = siempre disponible.")]
    [SerializeField, Min(0)] private int parriesToUnlockSpecial = 3;

    /// <summary>Parries seguidos. Un golpe que entra completo la pone en 0; un golpe bloqueado la conserva.</summary>
    public int ParryStreak { get; private set; }
    public int ParriesRequired => parriesToUnlockSpecial;
    /// <summary>Ya se puede usar el ataque especial (racha completa).</summary>
    public bool SpecialUnlocked => parriesToUnlockSpecial <= 0 || ParryStreak >= parriesToUnlockSpecial;

    /// <summary>Lo llama el enemigo después de resolver un golpe: actualiza la racha.</summary>
    public void RegisterOutcome(HitOutcome outcome, bool damageApplied)
    {
        switch (outcome)
        {
            case HitOutcome.Parried:
                ParryStreak++;
                break;
            case HitOutcome.Hit:
            case HitOutcome.GuardBroken:
                // Solo cuenta si el golpe de verdad entró (una esquiva con i-frames no rompe la racha).
                if (damageApplied) ParryStreak = 0;
                break;
                // Blocked: se conserva.
        }
    }

    /// <summary>Se llama al usar el ataque especial: la racha vuelve a empezar.</summary>
    public void ConsumeSpecial()
    {
        ParryStreak = 0;
    }

    // Sube 1 cada vez que bloqueas un golpe (el parry no cuenta). Lo lee PlayerAnimator.
    public int BlockSerial { get; private set; }
    public float BlockStunDuration => blockStunDuration;

    // Sube 1 cada vez que haces el parry (lo lee PlayerAnimator para la animación).
    public int ParrySerial { get; private set; }
    public float ParryAnimDuration => parryAnimDuration;
    public bool IsParrying => Time.time < parryAnimUntil;
    private float parryAnimUntil;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        health = GetComponent<Health>();
        armament = GetComponent<PlayerArmament>();

        if (shieldVisual != null)
        {
            Renderer r = shieldVisual.GetComponentInChildren<Renderer>(true);
            if (r != null)
            {
                shieldMaterial = r.material; // instancia propia
                shieldMaterial.color = blockColor;
            }
            shieldVisual.SetActive(visibleWhenIdle);
        }
    }

    private void Update()
    {
        bool freeToGuard = !health.IsDead
                           && !player.IsRolling
                           && !player.IsDrinking
                           && !player.IsClimbing
                           && !player.ActionLocked
                           && Time.time >= guardLockedUntil;

        // Con las armas guardadas (o sacándolas), subir el escudo las pone en las manos al instante, sin animación.
        if (freeToGuard && armament != null && armament.Enabled && (!armament.IsArmed || armament.IsDrawing)
            && Cursor.lockState == CursorLockMode.Locked && GameInput.GuardHeld(guardKey))
            armament.InstantDraw();

        bool canGuard = freeToGuard
                        && (armament == null || !armament.Enabled || (armament.IsArmed && !armament.IsDrawing));

        bool wantsGuard = canGuard && GameInput.GuardHeld(guardKey);

        // Subir el escudo cuesta stamina; sin ella no se levanta.
        if (wantsGuard && !IsGuarding && !player.TryConsumeStamina(guardStartStaminaCost)) wantsGuard = false;

        if (wantsGuard && !IsGuarding) StartGuard(GameInput.GuardDown(guardKey));
        else if (!wantsGuard && IsGuarding) StopGuard();

        // Mantenerlo va vaciando la stamina poco a poco. Si se acaba, el escudo se baja.
        if (IsGuarding && guardStaminaPerSecond > 0f)
        {
            if (!player.TryConsumeStamina(guardStaminaPerSecond * Time.deltaTime))
            {
                player.TryConsumeStamina(player.Stamina);
                guardLockedUntil = Time.time + guardBreakLockTime;
                StopGuard();
            }
        }

        // Parry: solo con el escudo arriba. Abre la ventana de parry y arranca la animación.
        if (IsGuarding && GameInput.ParryDown(parryKey) && Time.time >= nextParryTime)
        {
            parryEndTime = Time.time + parryWindow;
            nextParryTime = Time.time + parryCooldown;
            parryAnimUntil = Time.time + parryAnimDuration;
            ParrySerial++;
        }

        // Durante el parry casi no te mueves.
        if (IsGuarding) player.SpeedMultiplier = IsParrying ? parryMoveSpeed : guardMoveMultiplier;

        if (IsGuarding) UpdateVisual();
    }

    private void StartGuard(bool freshPress)
    {
        IsGuarding = true;
        player.IsGuarding = true;
        player.SpeedMultiplier = guardMoveMultiplier;

        if (shieldVisual != null) shieldVisual.SetActive(true);
    }

    /// <summary>Baja el escudo de golpe (lo usa PlayerCombat al atacar mientras guardas).</summary>
    public void CancelGuard()
    {
        if (IsGuarding) StopGuard();
    }

    private void StopGuard()
    {
        IsGuarding = false;
        player.IsGuarding = false;
        if (!player.IsDrinking) player.SpeedMultiplier = 1f;

        if (shieldVisual != null) shieldVisual.SetActive(visibleWhenIdle);
        if (shieldMaterial != null) shieldMaterial.color = blockColor;
    }

    /// <summary>
    /// Lo llaman los enemigos antes de hacer daño. Decide qué pasa con el golpe.
    /// </summary>
    /// <param name="finalDamage">Daño que debe aplicarse al jugador tras bloquear/parrear.</param>
    public HitOutcome ResolveHit(float damage, Transform attacker, out float finalDamage)
    {
        finalDamage = damage;
        if (!IsGuarding) return HitOutcome.Hit;

        // El escudo solo protege de golpes que vienen de frente.
        Vector3 toAttacker = attacker.position - transform.position;
        toAttacker.y = 0f;
        if (Vector3.Angle(transform.forward, toAttacker) > guardAngle * 0.5f) return HitOutcome.Hit;

        // Parry: el golpe llega dentro de la ventana de tiempo.
        if (Time.time < parryEndTime)
        {
            finalDamage = 0f;
            parryEndTime = 0f;
            Flash(parryColor, 0.35f);
            return HitOutcome.Parried;
        }

        // Bloqueo normal: cuesta stamina.
        float staminaCost = damage * staminaPerDamage;
        if (player.TryConsumeStamina(staminaCost))
        {
            finalDamage = damage * (1f - blockDamageReduction);
            BlockSerial++;
            Flash(blockHitColor, 0.12f);

            // El golpe interrumpe el escudo: se baja y no puedes moverte, atacar ni guardar un momento.
            if (blockStunDuration > 0f)
            {
                player.StartStun(blockStunDuration);
                StopGuard();
            }
            return HitOutcome.Blocked;
        }

        // Sin stamina: la guardia se rompe y el golpe entra completo.
        player.TryConsumeStamina(player.Stamina);
        guardLockedUntil = Time.time + guardBreakLockTime;
        StopGuard();
        return HitOutcome.GuardBroken;
    }

    private void Flash(Color color, float duration)
    {
        flashColor = color;
        flashUntil = Time.time + duration;
    }

    // Cian = ventana de parry, gris = bloqueo normal, blanco/cian = reacción al golpe.
    private void UpdateVisual()
    {
        if (shieldMaterial == null) return;

        if (Time.time < flashUntil) shieldMaterial.color = flashColor;
        else if (Time.time < parryEndTime) shieldMaterial.color = parryColor;
        else shieldMaterial.color = blockColor;
    }
}