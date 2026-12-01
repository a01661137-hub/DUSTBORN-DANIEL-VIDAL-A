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
    [SerializeField] private string stompStateName = "Stomp";
    [Tooltip("Estado de la muerte. Se reproduce una vez y se queda en el último frame.")]
    [SerializeField] private string deathStateName = "Death";
    [SerializeField] private float deathCrossFade = 0.15f;
    [SerializeField] private float deathAnimSpeed = 1f;
    private bool wasDead;
    [Tooltip("Estado del grito al llegar a la mitad de vida. Se reproduce una vez completo.")]
    [SerializeField] private string roarStateName = "Roar";
    [SerializeField] private float roarCrossFade = 0.2f;
    [SerializeField] private float phase2AnimSpeed = 1f;
    private bool wasRoaring;    // el estado del pisotón
    [SerializeField] private string chargeStateName = "Charge";  // el estado de la embestida (correr con la espada)
    [SerializeField] private string sweepStateName = "Sweep";    // el estado del barrido (golpe en abanico)

    [Header("Caminar")]
    [SerializeField] private float moveThreshold = 0.3f;
    [SerializeField] private float crossFade = 0.2f;
    [Tooltip("Velocidad del boss (m/s) a la que la animación de caminar se ve a velocidad normal. Si los pies patinan, cámbialo.")]
    [SerializeField] private float walkSpeedAtNormal = 3f;
    [SerializeField] private Vector2 animSpeedLimits = new Vector2(0.6f, 1.8f);
    [SerializeField] private float speedSmoothing = 10f;
    [Tooltip("Marcado: las piernas solo caminan cuando el jefe decide avanzar. Si está pegado a ti y no puede avanzar, se queda en idle aunque el cuerpo se mueva un poco.")]
    [SerializeField] private bool useIntendedSpeed = true;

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

    [Header("Aturdido (parry)")]
    [Tooltip("Nombre del estado del Animator con el clip de cuando el parry lo golpea y queda de rodillas.")]
    [SerializeField] private string staggerStateName = "Stagger";
    [SerializeField] private float staggerCrossFade = 0.05f;
    [Tooltip("Velocidad de la animación. 1 = normal. El clip se reproduce una vez y se queda en el último cuadro (de rodillas) hasta que se recupera.")]
    [SerializeField] private float staggerAnimSpeed = 1f;

    [Header("Sale volando (ataque especial)")]
    [Tooltip("Nombre del estado con el clip de salir volando hacia atrás.")]
    [SerializeField] private string knockbackStateName = "KnockedBack";
    [SerializeField] private float knockbackCrossFade = 0.05f;
    [Tooltip("Velocidad del clip. 1 = normal.")]
    [SerializeField] private float knockbackAnimSpeed = 1f;

    [Header("Levantarse (después de estar tirado)")]
    [Tooltip("Nombre del estado con el clip de levantarse.")]
    [SerializeField] private string getUpStateName = "GetUp";
    [Tooltip("Nombre del estado con el clip de levantarse de rodillas (cuando nadie lo atacó tras el parry).")]
    [SerializeField] private string kneelGetUpStateName = "KneelGetUp";
    private string currentGetUpName;
    [SerializeField] private float getUpCrossFade = 0.1f;
    [Tooltip("Velocidad del clip. 1 = normal.")]
    [SerializeField] private float getUpAnimSpeed = 1f;

    [SerializeField] private bool debugLogs = false;

    private bool wasGettingUp;
    private bool wasKnocked;
    private bool wasStaggered;
    private bool chargeAttackActive;
    private bool chargeRunning;
    private Vector3 lastPosition;
    private float smoothedSpeed;
    private bool walking;
    private bool hasIdle;
    private bool started;
    private bool attacking;
    private int lastAttackSerial;
    private int lastTurnSerial;
    private int lastHopSerial;
    [Header("Saltito")]
    [SerializeField] private float hopCrossFade = 0.1f;
    private float attackClipSpeed = 1f;
    private float settleUntil;
    private float exitWindowUntil;
    private string currentTarget; // estado hacia el que se está mezclando (caminar / quieto)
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

        // El desplazamiento del clip (si el ataque lo usa) llega por aquí, aunque el Animator esté en un hijo.
        RatKingRootMotionRelay relay = animator.GetComponent<RatKingRootMotionRelay>();
        if (relay == null) relay = animator.gameObject.AddComponent<RatKingRootMotionRelay>();
        relay.Setup(animator, boss);

        hasIdle = animator.HasState(0, Animator.StringToHash(idleStateName));
        if (boss != null) { lastAttackSerial = boss.AttackSerial; lastTurnSerial = boss.TurnSerial; lastHopSerial = boss.HopSerial; }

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
        // Las piernas siguen lo que el jefe decide caminar, no los empujones ni el temblor de los colliders.
        if (useIntendedSpeed && boss != null) speed = Mathf.Min(speed, boss.IntendedSpeed);
        smoothedSpeed = Mathf.Lerp(smoothedSpeed, speed, speedSmoothing * dt);

        // ---- Muerte: se reproduce una vez y se queda tirado en el último frame ----
        if (boss != null && boss.IsDead && !boss.DiedAfterKnockback && animator.HasState(0, Animator.StringToHash(deathStateName)))
        {
            if (!wasDead)
            {
                wasDead = true;
                attacking = false;
                chargeAttackActive = false;
                chargeRunning = false;
                animator.speed = deathAnimSpeed;
                animator.CrossFadeInFixedTime(deathStateName, deathCrossFade, 0, 0f);
                if (debugLogs) Debug.Log("[RatKingAnimator] Muere: " + deathStateName);
            }
            else
            {
                AnimatorStateInfo dcur = animator.GetCurrentAnimatorStateInfo(0);
                bool dToIt = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(deathStateName);
                if (!dcur.IsName(deathStateName) && !dToIt)
                    animator.Play(deathStateName, 0, 0.99f);
            }
            animator.speed = deathAnimSpeed;
            return;
        }

        // Muerto y sin clip de muerte: se queda congelado como está (de rodillas o tirado), sin levantarse ni caminar.
        if (boss != null && boss.IsDead && !boss.DiedAfterKnockback)
        {
            animator.speed = 0f;
            return;
        }

        // ---- Golpe del ataque especial: sale volando hacia atrás y queda tirado hasta que termina el clip ----
        bool knocked = boss != null && boss.IsKnockedBack && animator.HasState(0, Animator.StringToHash(knockbackStateName));
        if (knocked)
        {
            if (!wasKnocked)
            {
                wasKnocked = true;
                attacking = false;
                chargeAttackActive = false;
                chargeRunning = false;
                animator.speed = knockbackAnimSpeed;
                animator.CrossFadeInFixedTime(knockbackStateName, knockbackCrossFade, 0, 0f);
                if (debugLogs) Debug.Log("[RatKingAnimator] Sale volando: " + knockbackStateName);
            }
            else
            {
                AnimatorStateInfo kcur = animator.GetCurrentAnimatorStateInfo(0);
                bool toIt = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(knockbackStateName);
                if (!kcur.IsName(knockbackStateName) && !toIt)
                    animator.Play(knockbackStateName, 0, 0.99f);
            }
            animator.speed = knockbackAnimSpeed;
            started = false;
            return;
        }
        if (wasKnocked)
        {
            wasKnocked = false;
            returningFromAttack = true;
            started = false;
            smoothedSpeed = 0f;
            currentTarget = null;
            animator.speed = 1f;
        }

        // ---- Grito de la mitad de vida: se reproduce completo y vuelve a caminar ----
        bool roaring = boss != null && boss.IsPhaseChanging && animator.HasState(0, Animator.StringToHash(roarStateName));
        if (roaring)
        {
            if (!wasRoaring)
            {
                wasRoaring = true;
                attacking = false;
                chargeAttackActive = false;
                chargeRunning = false;
                animator.speed = phase2AnimSpeed;
                animator.CrossFadeInFixedTime(roarStateName, roarCrossFade, 0, 0f);
                if (debugLogs) Debug.Log("[RatKingAnimator] Grita: " + roarStateName);
            }
            else
            {
                AnimatorStateInfo rcur = animator.GetCurrentAnimatorStateInfo(0);
                bool rToIt = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(roarStateName);
                if (!rcur.IsName(roarStateName) && !rToIt)
                    animator.Play(roarStateName, 0, 0.99f);
            }
            animator.speed = phase2AnimSpeed;
            started = false;
            return;
        }
        if (wasRoaring)
        {
            wasRoaring = false;
            returningFromAttack = true;
            started = false;
            smoothedSpeed = 0f;
            currentTarget = null;
            animator.speed = 1f;
        }

        // ---- Levantarse después de estar tirado ----
        // Dos clips: el de levantarse de rodillas (tras el parry) y el de levantarse después de salir volando.
        string wantedGetUp = (boss != null && boss.GetUpFromKneel) ? kneelGetUpStateName : getUpStateName;
        bool gettingUp = boss != null && boss.IsGettingUp && animator.HasState(0, Animator.StringToHash(wantedGetUp));
        if (gettingUp)
        {
            if (!wasGettingUp)
            {
                wasGettingUp = true;
                currentGetUpName = wantedGetUp;
                attacking = false;
                chargeAttackActive = false;
                chargeRunning = false;
                animator.speed = getUpAnimSpeed;
                animator.CrossFadeInFixedTime(currentGetUpName, getUpCrossFade, 0, 0f);
                if (debugLogs) Debug.Log("[RatKingAnimator] Se levanta: " + currentGetUpName);
            }
            else
            {
                AnimatorStateInfo gcur = animator.GetCurrentAnimatorStateInfo(0);
                bool gToIt = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(currentGetUpName);
                if (!gcur.IsName(currentGetUpName) && !gToIt)
                    animator.Play(currentGetUpName, 0, 0.99f);
            }
            animator.speed = getUpAnimSpeed;
            started = false;
            return;
        }
        if (wasGettingUp)
        {
            wasGettingUp = false;
            returningFromAttack = true;
            started = false;
            smoothedSpeed = 0f;
            currentTarget = null;
            animator.speed = 1f;
        }

        // ---- Aturdido por un parry: cae sobre una rodilla y se queda así hasta que se recupera ----
        bool staggered = boss != null && boss.IsStaggered && animator.HasState(0, Animator.StringToHash(staggerStateName));
        if (staggered)
        {
            if (!wasStaggered)
            {
                wasStaggered = true;
                attacking = false;
                chargeAttackActive = false;
                chargeRunning = false;
                animator.speed = staggerAnimSpeed;
                animator.CrossFadeInFixedTime(staggerStateName, staggerCrossFade, 0, 0f);
                if (debugLogs) Debug.Log("[RatKingAnimator] Aturdido: " + staggerStateName);
            }
            else
            {
                // Si una flecha del Animator lo sacó del estado, se le devuelve (queda en el último cuadro).
                AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(0);
                bool inTransitionToIt = animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).IsName(staggerStateName);
                if (!cur.IsName(staggerStateName) && !inTransitionToIt)
                    animator.Play(staggerStateName, 0, 0.99f);
            }
            animator.speed = staggerAnimSpeed;
            started = false;
            return;
        }
        if (wasStaggered)
        {
            // Se recuperó: vuelve a caminar / quieto con una mezcla suave.
            wasStaggered = false;
            returningFromAttack = true;
            started = false;
            smoothedSpeed = 0f;
            currentTarget = null;
            animator.speed = 1f;
        }

        // ---- Saltito de reacomodo (hacia adelante normal, hacia atrás rebobinado) ----
        if (boss != null && boss.HopSerial != lastHopSerial)
        {
            lastHopSerial = boss.HopSerial;
            chargeAttackActive = false;
            chargeRunning = false;
            string hopState = boss.HopAnimState;
            if (animator.HasState(0, Animator.StringToHash(hopState)))
            {
                attacking = true;
                float spd = boss.HopPlaySpeed;
                if (boss.HopBackward)
                {
                    // Empieza en el último instante del clip y corre hacia atrás.
                    attackClipSpeed = -spd;
                    animator.speed = attackClipSpeed;
                    animator.CrossFadeInFixedTime(hopState, hopCrossFade, 0, boss.HopClipSeconds * 0.999f);
                }
                else
                {
                    attackClipSpeed = spd;
                    animator.speed = attackClipSpeed;
                    animator.CrossFadeInFixedTime(hopState, hopCrossFade, 0, 0f);
                }
                if (debugLogs) Debug.Log("[RatKingAnimator] Saltito " + (boss.HopBackward ? "hacia atrás" : "hacia adelante"));
            }
            else Debug.LogWarning("[RatKingAnimator] El Animator no tiene un estado llamado '" + hopState + "' (el saltito).", this);
        }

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
            else if (boss.CurrentAttackShape == AttackShape.Ring)
                StartZarpazo(stompStateName);
            else if (boss.CurrentAttackShape == AttackShape.Charge)
            {
                // Con clip propio (arranca, corre y frena en un solo clip) se reproduce completo como el zarpazo.
                // Sin clip propio, queda el comportamiento de antes (corre solo mientras avanza).
                if (!string.IsNullOrEmpty(boss.CurrentAttackAnimState)
                    && animator.HasState(0, Animator.StringToHash(boss.CurrentAttackAnimState)))
                    StartZarpazo(boss.CurrentAttackAnimState);
                else
                    chargeAttackActive = true;
            }
        }

        // ---- Giro al terminar la embestida ----
        if (boss != null && boss.TurnSerial != lastTurnSerial)
        {
            lastTurnSerial = boss.TurnSerial;
            if (animator.HasState(0, Animator.StringToHash(boss.TurnAnimState)))
            {
                attacking = true;
                chargeAttackActive = false;
                chargeRunning = false;
                attackClipSpeed = attackSpeedMultiplier;
                animator.speed = attackClipSpeed;
                animator.CrossFadeInFixedTime(boss.TurnAnimState, attackCrossFade, 0, 0f);
                if (debugLogs) Debug.Log("[RatKingAnimator] Giro: " + boss.TurnAnimState);
            }
            else Debug.LogWarning("[RatKingAnimator] El Animator no tiene un estado llamado '" + boss.TurnAnimState + "' (el giro).", this);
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

            // Al salir de un ataque la mezcla es larga. Si el boss empieza a caminar mientras esa mezcla sigue,
            // se mantiene larga (antes se cortaba con una mezcla de 0.2 s y por eso el cambio se veía brusco).
            bool leavingAttack = returningFromAttack;
            if (leavingAttack)
            {
                exitWindowUntil = Time.time + attackExitCrossFade;
                currentTarget = null; // el siguiente cambio parte del ataque
            }
            float fade = (leavingAttack || Time.time < exitWindowUntil) ? attackExitCrossFade : crossFade;
            returningFromAttack = false;

            string target = (walking || !hasIdle) ? walkStateName : idleStateName;

            // Si ya va hacia ese mismo estado no se reinicia la mezcla (sin Idle, "quieto" y "caminando" son el mismo estado Walk).
            if (target != currentTarget)
            {
                animator.CrossFadeInFixedTime(target, fade, 0);
                currentTarget = target;
                settleUntil = Time.time + fade + 0.05f;
            }

            if (debugLogs) Debug.Log("[RatKingAnimator] " + (walking ? "Camina" : "Quieto") + " (" + smoothedSpeed.ToString("F2") + " m/s), mezcla " + fade.ToString("F2") + " s hacia " + target);
        }

        if (walking)
        {
            float s = smoothedSpeed / Mathf.Max(0.1f, walkSpeedAtNormal);
            animator.speed = Mathf.Clamp(s, animSpeedLimits.x, animSpeedLimits.y);
        }
        else
        {
            // Sin animación de reposo: se deja avanzar un momento para completar la mezcla y luego se congela.
            animator.speed = (hasIdle || Time.time < settleUntil) ? 1f : 0f;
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

/// <summary>
/// Se agrega solo al objeto que tiene el Animator. Reenvía el desplazamiento del clip al boss
/// (solo lo usa un ataque con "Use Animation Motion"; en lo demás no hace nada).
/// </summary>
public class RatKingRootMotionRelay : MonoBehaviour
{
    private Animator anim;
    private BossAI boss;

    public void Setup(Animator animator, BossAI bossAI)
    {
        anim = animator;
        boss = bossAI;
    }

    private void OnAnimatorMove()
    {
        if (anim == null || boss == null) return;
        boss.ApplyAnimationMotion(anim.deltaPosition);
        boss.ApplyAnimationRotation(anim.deltaRotation);
    }
}