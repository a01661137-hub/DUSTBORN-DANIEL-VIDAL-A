using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Combate cuerpo a cuerpo: clic izquierdo = combo de 3 golpes ligeros (el clic derecho es el escudo).
/// Cada ataque tiene preparación (windup), ventana de daño (active) y recuperación (recovery).
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerCombat : MonoBehaviour
{
    [SerializeField] private WeaponData weapon;
    [SerializeField] private LayerMask hittableMask = ~0;
    [SerializeField] private float hitHeightOffset = 0f;

    [Header("Combo (clic izquierdo)")]
    [Tooltip("Daño de cada golpe del combo como multiplicador del ataque ligero. Golpe 1, 2 y 3.")]
    [SerializeField] private float[] comboDamageMultipliers = { 1f, 1.1f, 1.4f };
    [Tooltip("Velocidad de cada golpe. 1 = normal, 1.5 = 50% más rápido (animación, daño y recuperación). Golpe 1, 2 y 3.")]
    [SerializeField] private float[] comboSpeedMultipliers = { 1f, 2f, 1f };
    [Tooltip("Frame del clip donde entra el siguiente golpe, contado como frames que se cortan del final. Ej: clip de 90 frames y quieres encadenar en el 50 -> 40. Un clic ANTES de ese frame encadena; después ya no (el golpe se reproduce completo y el combo se pierde). Golpe 1, 2 y 3 (el 3 no se usa).")]
    [SerializeField] private int[] chainCutFrames = { 40, 40, 0 };
    [Tooltip("Frames por segundo con los que se hicieron tus clips (casi siempre 30).")]
    [SerializeField] private float clipFrameRate = 30f;
    [Tooltip("Pausa después de completar los 3 golpes, en la que no se puede empezar otro combo (segundos).")]
    [SerializeField] private float comboEndCooldown = 0.75f;


    [Header("Ataque pesado (gatillo derecho / F, sin escudo arriba)")]
    [Tooltip("Tecla del ataque pesado. En el mando es el gatillo derecho (RT). Con el escudo arriba ese botón solo hace parry.")]
    [SerializeField] private KeyCode heavyKey = KeyCode.F;
    [Tooltip("Velocidad del ataque pesado. 1 = normal, 1.3 = más rápido (animación, daño y recuperación). Los tiempos y el daño se editan en Weapon Data > Heavy Attack.")]
    [SerializeField] private float heavySpeedMultiplier = 1f;

    [Header("Visual opcional (para el cubo)")]
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private float swingAngle = 70f;

    private PlayerController player;
    private PlayerShield shield;
    private Health health;
    private Coroutine attackRoutine;
    private AttackData currentAttack;
    private bool hitboxActive;
    private int comboStep = -1;          // golpe en curso (0..2)
    private bool chainQueued;            // se dio clic para el siguiente golpe
    private int pendingStep = -1;        // siguiente golpe que arranca al terminar el actual
    private float cooldownUntil = -10f;
    private PlayerAnimator playerAnimator;
    private PlayerArmament armament;
    private float attackProgress;
    private float damageMultiplier = 1f;
    private float speedMultiplier = 1f;
    private readonly HashSet<Health> alreadyHit = new HashSet<Health>();

    public bool IsAttacking => attackRoutine != null;

    // Los lee PlayerAnimator para reproducir la animación del ataque.
    public int AttackSerial { get; private set; }
    public bool CurrentAttackIsHeavy { get; private set; }
    /// <summary>Golpe del combo en curso: 0 = primero, 1 = segundo, 2 = tercero.</summary>
    public int CurrentComboStep { get; private set; }
    public float CurrentAttackDuration { get; private set; } = 0.5f;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        shield = GetComponent<PlayerShield>();
        health = GetComponent<Health>();
        playerAnimator = GetComponent<PlayerAnimator>();
        armament = GetComponent<PlayerArmament>();
    }

    private void Update()
    {
        if (weapon == null || player.IsRolling || player.IsDrinking || player.IsJumping || player.IsClimbing || player.IsSpecialAttacking) return;
        if (armament != null && armament.Enabled && (!armament.IsArmed || armament.IsDrawing))
        {
            // Con las armas guardadas, atacar las pone en las manos al instante (sin animación) y el golpe sale.
            bool blocked = player.IsKnockedDown || player.IsStunned || (health != null && health.IsDead)
                           || Cursor.lockState != CursorLockMode.Locked;
            if (blocked || !(GameInput.AttackDown || (GameInput.HeavyDown(heavyKey) && !player.IsGuarding))) return;
            armament.InstantDraw();
        }
        if (player.IsKnockedDown || player.IsStunned) { CancelCombo(); return; }
        if (health != null && health.IsDead) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;

        // Clic izquierdo = ataque. El clic derecho es el escudo (PlayerShield).
        bool click = GameInput.AttackDown;
        int steps = Mathf.Max(1, comboDamageMultipliers.Length);

        if (IsAttacking)
        {
            // Un clic durante el golpe se recuerda; el siguiente golpe arranca cuando este termine,
            // pero solo si el clic ocurrió dentro de la ventana o antes de ella en este mismo golpe.
            if (click && comboStep < steps - 1)
            {
                float cut = ChainCutFraction(comboStep);
                // Solo vale el clic ANTES del punto de encadenado; después ya no se puede.
                if (cut <= 0f || attackProgress < 1f - cut) chainQueued = true;
            }
            return;
        }

        // Terminó un golpe y había clic recordado dentro de la cadena: sigue el combo.
        if (pendingStep >= 0)
        {
            int step = pendingStep;
            pendingStep = -1;
            StartCombo(step);
            return;
        }

        // Pausa después de completar el combo: no se puede empezar otro.
        if (Time.time < cooldownUntil) return;

        // Ataque pesado: gatillo derecho (RT) o F, solo SIN el escudo arriba (con el escudo arriba ese botón es el parry).
        if (GameInput.HeavyDown(heavyKey) && !player.IsGuarding)
        {
            StartHeavy();
            return;
        }

        if (click) StartCombo(0);
    }

    private void StartHeavy()
    {
        int steps = Mathf.Max(1, comboDamageMultipliers.Length);
        // Se registra como el último golpe del combo para que no encadene con nada.
        if (!TryAttack(weapon.heavyAttack, true, steps - 1)) comboStep = -1;
    }

    // Frames cortados convertidos a fracción del golpe (0..1) usando la duración real del clip.
    private float ChainCutFraction(int step)
    {
        int cut = chainCutFrames != null && chainCutFrames.Length > step ? chainCutFrames[step] : 0;
        return FramesToFraction(step, cut);
    }

    private float FramesToFraction(int step, int frames)
    {
        if (frames <= 0) return 0f;

        float clipLength = playerAnimator != null ? playerAnimator.GetAttackClipLength(step) : 0f;
        float totalFrames = clipLength * Mathf.Max(1f, clipFrameRate);
        if (totalFrames < 1f) return 0.3f; // el clip aún no se midió: valor de respaldo
        return Mathf.Clamp01(frames / totalFrames);
    }

    private void StartCombo(int step)
    {
        bool wasGuarding = player.IsGuarding;
        if (!TryAttack(weapon.lightAttack, false, step)) { comboStep = -1; return; }
        // Si el ataque sale (hay stamina), se baja el escudo aunque sigas manteniendo el clic derecho.
        if (wasGuarding && shield != null) shield.CancelGuard();
    }

    private void CancelCombo()
    {
        comboStep = -1;
        pendingStep = -1;
        chainQueued = false;
    }

    private bool TryAttack(AttackData attack, bool heavy, int step)
    {
        if (!player.TryConsumeStamina(attack.staminaCost)) return false;

        // Si venía un golpe anterior, se corta limpio antes de empezar el siguiente.
        if (attackRoutine != null)
        {
            StopCoroutine(attackRoutine);
            attackRoutine = null;
            hitboxActive = false;
            ResetSwing();
        }

        comboStep = step;
        chainQueued = false;
        CurrentComboStep = step;
        damageMultiplier = comboDamageMultipliers.Length > step ? comboDamageMultipliers[step] : 1f;
        speedMultiplier = comboSpeedMultipliers.Length > step ? Mathf.Max(0.1f, comboSpeedMultipliers[step]) : 1f;
        if (heavy)
        {
            damageMultiplier = 1f; // el daño del pesado sale tal cual de Weapon Data > Heavy Attack
            speedMultiplier = Mathf.Max(0.1f, heavySpeedMultiplier);
        }
        attackProgress = 0f;

        CurrentAttackIsHeavy = heavy;
        CurrentAttackDuration = Mathf.Max(0.1f, (attack.windup + attack.active + attack.recovery) / speedMultiplier);
        AttackSerial++;
        attackRoutine = StartCoroutine(AttackRoutine(attack));
        return true;
    }

    private IEnumerator AttackRoutine(AttackData attack)
    {
        currentAttack = attack;
        player.ActionLocked = true;
        alreadyHit.Clear();

        float total = attack.windup + attack.active + attack.recovery;
        float t = 0f;
        bool finishedNormally = true;
        int myStep = comboStep;
        int steps = Mathf.Max(1, comboDamageMultipliers.Length);

        while (t < total)
        {
            if (player.IsKnockedDown) { finishedNormally = false; break; } // un derribo corta el ataque en curso

            t += Time.deltaTime * speedMultiplier;
            attackProgress = t / total;
            // Con combo, el golpe se corta en el frame elegido (sin la mano regresando) y entra el siguiente.
            if (chainQueued && myStep < steps - 1)
            {
                float cut = ChainCutFraction(myStep);
                // El corte nunca llega antes de que termine la ventana de daño: si no, el golpe se cancela sin pegar.
                if (cut > 0f && attackProgress >= 1f - cut && t >= attack.windup + attack.active) break;
            }

            hitboxActive = t >= attack.windup && t < attack.windup + attack.active;
            if (hitboxActive) DoHitCheck(attack);

            UpdateSwing(t / total);
            yield return null;
        }

        hitboxActive = false;
        ResetSwing();
        attackRoutine = null;

        int next = -1;
        if (finishedNormally)
        {
            // Hubo clic a tiempo: sigue el combo. Si no, se reinicia.
            if (chainQueued && myStep < steps - 1) next = myStep + 1;
            else if (myStep >= steps - 1 && !CurrentAttackIsHeavy) cooldownUntil = Time.time + comboEndCooldown;
        }
        chainQueued = false;

        // El siguiente golpe arranca en este mismo fotograma, sin soltar el bloqueo de acciones:
        // así no hay un instante en el que se pueda subir el escudo, rodar o cambiar de animación.
        if (next >= 0)
        {
            StartCombo(next);
            if (attackRoutine != null) yield break;
        }

        player.ActionLocked = false;
        comboStep = -1;
    }

    private Vector3 GetHitCenter(AttackData attack)
    {
        return transform.position + transform.forward * attack.reach + Vector3.up * hitHeightOffset;
    }

    // Cada enemigo recibe daño una sola vez por ataque.
    private void DoHitCheck(AttackData attack)
    {
        Collider[] hits = Physics.OverlapSphere(
            GetHitCenter(attack), attack.radius, hittableMask, QueryTriggerInteraction.Ignore);

        foreach (Collider c in hits)
        {
            Health target = c.GetComponentInParent<Health>();
            if (target == null || target.gameObject == gameObject) continue;
            if (!alreadyHit.Add(target)) continue;

            target.TakeDamage(attack.damage * damageMultiplier);

            if (hitEffectEnabled && target.GetComponent<BossAI>() != null)
            {
                Vector3 p = c.ClosestPoint(GetHitCenter(attack));
                Vector3 dir = (transform.forward + Vector3.up * 0.25f).normalized;
                HitSplatter.Spawn(p, dir, hitEffectIntensity, bloodColor, furColor);
            }
        }
    }

    [Header("Sangre y pelos al golpear al Rat King")]
    [SerializeField] private bool hitEffectEnabled = true;
    [Tooltip("1 = normal. Sube para más sangre y más pelos.")]
    [SerializeField, Range(0.2f, 3f)] private float hitEffectIntensity = 1f;
    [SerializeField] private Color bloodColor = new Color(0.55f, 0.02f, 0.03f, 1f);
    [SerializeField] private Color furColor = new Color(0.42f, 0.36f, 0.3f, 1f);

    private void UpdateSwing(float normalized)
    {
        if (weaponPivot == null) return;
        float angle = Mathf.Lerp(-swingAngle, swingAngle, Mathf.Clamp01(normalized));
        weaponPivot.localRotation = Quaternion.Euler(0f, angle, 0f);
    }

    private void ResetSwing()
    {
        if (weaponPivot != null) weaponPivot.localRotation = Quaternion.identity;
    }

    // Muestra la zona de golpe en rojo mientras el ataque daña (activa Gizmos en la vista Game).
    private void OnDrawGizmos()
    {
        if (!hitboxActive || currentAttack == null) return;
        Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
        Gizmos.DrawSphere(GetHitCenter(currentAttack), currentAttack.radius);
    }
}