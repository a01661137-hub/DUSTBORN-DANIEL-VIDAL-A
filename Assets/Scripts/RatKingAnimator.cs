using UnityEngine;

/// <summary>
/// Animaciones del Rat King: caminar, quedarse quieto y el Zarpazo.
/// Ponlo en el objeto raíz "Rat King" (el que tiene BossAI).
/// Mide la velocidad real del boss para caminar y lee BossAI para saber cuándo ataca.
/// </summary>
public class RatKingAnimator : MonoBehaviour
{
    [SerializeField] private Animator animator;   // si lo dejas vacío lo busca en los hijos
    [SerializeField] private BossAI boss;         // si lo dejas vacío usa el del mismo objeto

    [Header("Nombres de los estados en el Animator Controller")]
    [SerializeField] private string walkStateName = "Walk";
    [SerializeField] private string idleStateName = "Idle";     // opcional: si no existe, la caminata se congela al parar
    [SerializeField] private string zarpazoStateName = "Attack"; // el estado del zarpazo
    [SerializeField] private string chargeStateName = "Charge";  // el estado de la embestida (correr con la espada)
    [SerializeField] private string sweepStateName = "Sweep";    // el estado del barrido (golpe en abanico)

    [Header("Caminar")]
    [SerializeField] private float moveThreshold = 0.3f;
    [SerializeField] private float crossFade = 0.2f;
    [Tooltip("Velocidad del boss (m/s) a la que la animación de caminar se ve a velocidad normal. Si los pies patinan, cámbialo.")]
    [SerializeField] private float walkSpeedAtNormal = 3f;
    [SerializeField] private Vector2 animSpeedLimits = new Vector2(0.6f, 1.8f);
    [SerializeField] private float speedSmoothing = 10f;

    [Header("Zarpazo")]
    [SerializeField] private float attackCrossFade = 0.1f;
    [Tooltip("Mezcla al terminar cualquier ataque y volver a caminar o quedarse quieto (segundos). Más alto = el cambio se ve más suave.")]
    [SerializeField] private float attackExitCrossFade = 0.45f;
    [Tooltip("Ajusta la velocidad de la animación para que dure lo mismo que el ataque (windup + active + recovery).")]
    [SerializeField] private bool fitAnimationToAttackTime = true;
    [SerializeField] private float attackSpeedMultiplier = 1f; // si la animación va muy rápida o lenta, cámbialo
    [SerializeField] private Vector2 attackSpeedLimits = new Vector2(0.5f, 3f);

    [Header("Embestida")]
    [Tooltip("La animación de correr se reproduce mientras el boss avanza (la fase de daño). Antes de eso se queda quieto, avisándote.")]
    [SerializeField] private float chargeCrossFade = 0.1f;
    [Tooltip("Velocidad de reproducción de la animación de correr. Más = zancadas más rápidas.")]
    [SerializeField] private float chargeAnimSpeed = 1.5f;

    [SerializeField] private bool debugLogs = false;

    private bool chargeAttackActive;
    private bool chargeRunning;
    private Vector3 lastPosition;
    private float smoothedSpeed;
    private bool walking;
    private bool hasIdle;
    private bool started;
    private bool attacking;
    private int lastAttackSerial;
    private float attackClipSpeed = 1f;
    private float settleTimer;
    private bool returningFromAttack; // el siguiente cambio a caminar/quieto viene de un ataque

    private void Awake()
    {
        if (animator == null) animator = GetComponentInChildren<Animator>();
        if (boss == null) boss = GetComponent<BossAI>();
        lastPosition = transform.position;
    }

    private void Start()
    {
        if (animator == null)
        {
            Debug.LogWarning("[RatKingAnimator] No hay Animator en el Rat King ni en sus hijos.", this);
            enabled = false;
            return;
        }

        animator.applyRootMotion = false;
        hasIdle = animator.HasState(0, Animator.StringToHash(idleStateName));
        if (boss != null) lastAttackSerial = boss.AttackSerial;

        if (!animator.HasState(0, Animator.StringToHash(walkStateName)))
            Debug.LogWarning("[RatKingAnimator] El Animator no tiene un estado llamado '" + walkStateName + "'.", this);
        if (!animator.HasState(0, Animator.StringToHash(zarpazoStateName)))
            Debug.LogWarning("[RatKingAnimator] El Animator no tiene un estado llamado '" + zarpazoStateName + "' (el zarpazo).", this);
        if (!animator.HasState(0, Animator.StringToHash(sweepStateName)))
            Debug.LogWarning("[RatKingAnimator] El Animator no tiene un estado llamado '" + sweepStateName + "' (el barrido).", this);
        if (!animator.HasState(0, Animator.StringToHash(chargeStateName)))
            Debug.LogWarning("[RatKingAnimator] El Animator no tiene un estado llamado '" + chargeStateName + "' (la embestida).", this);
    }

    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f || animator == null) return;

        Vector3 delta = transform.position - lastPosition;
        delta.y = 0f;
        lastPosition = transform.position;
        float speed = delta.magnitude / dt;
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, speedSmoothing * dt);

        // ---- Zarpazo ----
        if (boss != null && boss.AttackSerial != lastAttackSerial)
        {
            lastAttackSerial = boss.AttackSerial;
            chargeAttackActive = false;
            chargeRunning = false;

            if (boss.CurrentAttackShape == AttackShape.TipSphere)
                StartZarpazo(zarpazoStateName);
            else if (boss.CurrentAttackShape == AttackShape.Fan)
                StartZarpazo(sweepStateName);
            else if (boss.CurrentAttackShape == AttackShape.Charge)
                chargeAttackActive = true;
        }

        // ---- Embestida: corre solo mientras avanza (fase de daño) ----
        if (chargeAttackActive)
        {
            if (boss == null || !boss.IsAttacking)
            {
                // Terminó la embestida.
                returningFromAttack = true;
                chargeAttackActive = false;
                chargeRunning = false;
                started = false;
                smoothedSpeed = 0f;
            }
            else if (boss.IsHitboxActive)
            {
                if (!chargeRunning)
                {
                    chargeRunning = true;
                    animator.CrossFadeInFixedTime(chargeStateName, chargeCrossFade, 0, 0f);
                    if (debugLogs) Debug.Log("[RatKingAnimator] Embestida: corre");
                }
                animator.speed = chargeAnimSpeed;
                return;
            }
            else if (chargeRunning)
            {
                // Se acabó el avance; queda quieto en la recuperación.
                returningFromAttack = true;
                chargeRunning = false;
                started = false;
                smoothedSpeed = 0f;
            }
        }

        if (attacking)
        {
            if (boss != null && boss.IsAttacking)
            {
                animator.speed = attackClipSpeed;
                return; // mientras ataca no se toca nada más
            }

            // Terminó el ataque: vuelve a caminar o a quedarse quieto.
            returningFromAttack = true;
            attacking = false;
            started = false;
        }

        // ---- Caminar / quieto ----
        bool shouldWalk = smoothedSpeed > moveThreshold;

        if (!started || shouldWalk != walking)
        {
            started = true;
            walking = shouldWalk;

            // Al salir de un ataque la mezcla es más larga para que el cambio no se vea brusco.
            float fade = returningFromAttack ? attackExitCrossFade : crossFade;
            returningFromAttack = false;
            settleTimer = fade + 0.05f;

            if (walking || !hasIdle)
                animator.CrossFadeInFixedTime(walkStateName, fade, 0);
            else
                animator.CrossFadeInFixedTime(idleStateName, fade, 0);

            if (debugLogs) Debug.Log("[RatKingAnimator] " + (walking ? "Camina" : "Quieto") + " (" + smoothedSpeed.ToString("F2") + " m/s)");
        }

        if (walking)
        {
            float s = smoothedSpeed / Mathf.Max(0.1f, walkSpeedAtNormal);
            animator.speed = Mathf.Clamp(s, animSpeedLimits.x, animSpeedLimits.y);
        }
        else
        {
            settleTimer -= dt;
            // Sin animación de reposo: se deja avanzar un momento para completar la transición y luego se congela.
            animator.speed = (hasIdle || settleTimer > 0f) ? 1f : 0f;
        }
    }

    // Sirve para cualquier ataque de un solo clip (zarpazo, barrido): la animación se ajusta a la duración del ataque.
    private void StartZarpazo(string defaultState)
    {
        attacking = true;
        animator.speed = 1f;

        // Un ataque puede traer su propia animación (zarpazo con salto). Si no existe en el Animator, se usa la normal.
        string stateName = defaultState;
        if (boss != null && !string.IsNullOrEmpty(boss.CurrentAttackAnimState))
        {
            if (animator.HasState(0, Animator.StringToHash(boss.CurrentAttackAnimState))) stateName = boss.CurrentAttackAnimState;
            else Debug.LogWarning("[RatKingAnimator] El Animator no tiene un estado llamado '" + boss.CurrentAttackAnimState + "'. Uso '" + defaultState + "'.", this);
        }
        animator.CrossFadeInFixedTime(stateName, attackCrossFade, 0, 0f);

        attackClipSpeed = 1f;
        if (fitAnimationToAttackTime && boss != null)
        {
            animator.Update(0f); // para poder leer la duración del estado nuevo
            float length = animator.GetNextAnimatorStateInfo(0).length;
            if (length <= 0.01f) length = animator.GetCurrentAnimatorStateInfo(0).length;
            if (length > 0.01f)
                attackClipSpeed = Mathf.Clamp(length / boss.CurrentAttackDuration, attackSpeedLimits.x, attackSpeedLimits.y);
        }
        attackClipSpeed *= attackSpeedMultiplier;

        if (debugLogs) Debug.Log("[RatKingAnimator] " + stateName + ", velocidad de animación " + attackClipSpeed.ToString("F2"));
    }
}