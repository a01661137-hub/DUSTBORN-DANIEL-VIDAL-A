using UnityEngine;

/// <summary>
/// Pasa la velocidad real del personaje al Animator, para que la animación de caminar
/// se active cuando avanza y se detenga cuando se queda quieto.
/// Ponlo en ROACH (el objeto raíz que tiene PlayerController).
/// </summary>
public class PlayerAnimator : MonoBehaviour
{
    [Header("Referencias")]
    [SerializeField] private Animator animator; // el Animator del modelo (si lo dejas vacío, lo busca en los hijos)

    [Header("Caminar y correr (Blend Tree)")]
    [Tooltip("Suaviza el cambio entre quieto, caminando y corriendo.")]
    [SerializeField] private float dampTime = 0.1f;
    [Tooltip("Velocidad de la animación al caminar (1 = normal).")]
    [SerializeField] private float walkAnimSpeed = 1f;
    [Tooltip("Velocidad de la animación al correr (baja el número si se ve muy rápida).")]
    [SerializeField] private float runAnimSpeed = 0.7f;
    [Tooltip("Tu Walk Speed del PlayerController.")]
    [SerializeField] private float walkSpeedReference = 3f;
    [Tooltip("Tu Run Speed del PlayerController.")]
    [SerializeField] private float runSpeedReference = 6f;

    [Header("Cámara fijada: pose de pelea")]
    [SerializeField] private float stanceCrossFade = 0.15f;
    [Tooltip("Velocidad de reproducción al caminar con la cámara fijada.")]
    [SerializeField] private float stanceMoveAnimSpeed = 1.4f;
    [Tooltip("Tiempo mínimo antes de cambiar de dirección, para que no parpadee entre animaciones.")]
    [SerializeField] private float stanceMinHold = 0.15f;

    [Header("Rolls: transiciones")]
    [Tooltip("Mezcla al empezar cualquier roll.")]
    [SerializeField] private float rollCrossFade = 0.08f;
    [Tooltip("Mezcla al terminar el ROLL NORMAL corriendo, hacia seguir corriendo. Más bajo = más rápida.")]
    [SerializeField] private float rollRunExitCrossFade = 0.25f;
    [Tooltip("Mezcla al terminar el DESLIZADO corriendo, hacia seguir corriendo. Más bajo = más rápida.")]
    [SerializeField] private float rollSlideExitCrossFade = 0.25f;
    [Tooltip("Mezcla al terminar el roll de caminar o con la cámara fijada.")]
    [SerializeField] private float rollWalkExitCrossFade = 0.12f;

    [Header("Rolls: compensación de giro (avanzado, déjalo en 0 si no lo usas)")]
    [Tooltip("Grados que se gira el modelo durante el roll caminando para compensar el giro del clip.")]
    [SerializeField] private float rollWalkYawCompensation = 0f;
    [SerializeField] private float rollRunYawCompensation = 0f;
    [SerializeField] private float rollRunAltYawCompensation = 0f;
    [Tooltip("Segundos que tarda en soltarse la compensación al terminar el roll.")]
    [SerializeField] private float rollYawReleaseTime = 0.2f;

    [Header("Ataque")]
    [SerializeField] private float attackCrossFade = 0.08f;
    [Tooltip("Mezcla al terminar el ataque hacia caminar o la guardia.")]
    [SerializeField] private float attackExitCrossFade = 0.15f;

    [Header("Derribo")]
    [Tooltip("Mezcla al terminar el derribo o al levantarte.")]
    [SerializeField] private float exitCrossFade = 0.25f;

    [Header("Escalar")]
    [Tooltip("Velocidad de la animación al escalar cuando mueves el stick al máximo. 1 = normal.")]
    [SerializeField, Min(0.1f)] private float climbAnimSpeed = 1f;
    [SerializeField] private float climbCrossFade = 0.1f;
    [SerializeField] private float climbExitCrossFade = 0.15f;

    [Header("Sacar armas")]
    [SerializeField] private float drawCrossFade = 0.1f;
    [Tooltip("Capa con máscara de cabeza, torso y brazos para sacar/guardar las armas sin dejar de caminar. Debe tener los estados Draw y Sheathe. Si no existe, se usa la animación de cuerpo completo.")]
    [SerializeField] private string drawLayerName = "Draw Layer";
    [SerializeField] private float drawLayerBlendTime = 0.12f;
    [Tooltip("Marcado: el clip del estado Sheathe ya es la animación de guardar (creado al revés) y se reproduce normal, con Speed 1. Desmarcado: Sheathe usa el mismo clip de Draw con Speed -1.")]
    [SerializeField] private bool sheatheClipIsReversed = true;
    [Tooltip("Mezcla al terminar de sacar las armas para volver a caminar.")]
    [SerializeField] private float drawExitCrossFade = 0.25f;

    [Header("Salto")]
    [Tooltip("Velocidad de la animación del salto parado, como múltiplo de la que ajusta el código al tiempo en el aire. 1 = normal, 1.3 = más rápida, 0.8 = más lenta.")]
    [SerializeField, Min(0.1f)] private float jumpAnimSpeed = 1f;
    [Tooltip("Lo mismo, para el salto corriendo.")]
    [SerializeField, Min(0.1f)] private float jumpRunAnimSpeed = 1f;
    [Tooltip("Mezcla al empezar el salto (segundos).")]
    [SerializeField] private float jumpCrossFade = 0.08f;
    [Tooltip("Mezcla al aterrizar y volver a caminar / correr (segundos).")]
    [SerializeField] private float jumpExitCrossFade = 0.15f;

    [Header("Muerte")]
    [Tooltip("Mezcla al pasar a la animación de muerte (segundos).")]
    [SerializeField] private float deathCrossFade = 0.1f;
    [Tooltip("Velocidad de la animación de muerte. 1 = normal, 0.8 = un poco más lenta.")]
    [SerializeField] private float deathAnimSpeed = 1f;

    [Header("Escudo")]
    [Tooltip("Qué tan rápido se mezcla con la animación del escudo al pulsarlo. Más bajo = el escudo aparece más rápido.")]
    [SerializeField] private float guardCrossFade = 0.06f;
    [Tooltip("Velocidad de la animación del escudo. 1 = normal, 1.5 = un 50% más rápida.")]
    [SerializeField, Min(0.1f)] private float guardAnimSpeed = 1.5f;
    [Tooltip("Segundos del inicio del clip que se saltan, para que el escudo llegue arriba antes.")]
    [SerializeField, Min(0f)] private float guardSkipSeconds = 0f;
    [Tooltip("Mezcla al soltar el escudo, hacia caminar o la pose de pelea.")]
    [SerializeField] private float guardExitCrossFade = 0.2f;

    [Header("Escudo: solo los brazos (capa con máscara)")]
    [Tooltip("Marcado: si el Animator tiene la capa de abajo con un estado 'Guard', el escudo anima SOLO los brazos; piernas, torso y cabeza siguen con la pose de pelea o caminar. Si la capa no existe, se usa la animación de cuerpo completo como antes. Desmárcalo para volver a lo anterior.")]
    [SerializeField] private bool useGuardArmsLayer = true;
    [Tooltip("Nombre exacto de la capa en la ventana Animator (pestaña Layers).")]
    [SerializeField] private string guardLayerName = "Guard Layer";
    [Tooltip("Segundos que tardan los brazos en mezclarse al subir o bajar el escudo.")]
    [SerializeField] private float guardLayerBlendTime = 0.1f;
    [Tooltip("Capa opcional con máscara de SOLO cabeza y torso, para los pasos de lado con el escudo arriba y la cámara fijada: la Base Layer da las piernas (estados GuardStepLeft/Right) y esta capa pone encima el torso y la cabeza de la pose de locked idle. Debe tener un estado StanceIdle con la animación de locked idle.")]
    [SerializeField] private string guardTorsoLayerName = "Guard Torso";
    [Header("Pasos de lado sin escudo: solo las piernas (capa con máscara de cabeza, torso y brazos)")]
    [Tooltip("Capa con máscara de cabeza, torso y brazos. Debe tener un estado StanceIdle con el clip que quieres para esa parte del cuerpo (el de StanceForward). Con la cámara fijada y sin escudo, los pasos de lado usan GuardStepLeft/Right solo para las piernas y esta capa pone encima cabeza, torso y brazos. Si la capa no existe, todo queda como antes.")]
    [SerializeField] private string sideStepUpperLayerName = "Side Step Upper";
    [SerializeField] private float sideStepUpperBlendTime = 0.1f;

    [Tooltip("Marcado: con la cámara fijada y SIN escudo, los pasos de lado también usan GuardStepLeft/Right (piernas) con el torso y la cabeza de la pose de locked idle. Desmarcado: usan StanceLeft/StanceRight como antes.")]
    [SerializeField] private bool sideStepLegsWithoutShield = true;
    [Tooltip("Marcado: al subir el escudo SIN cámara fijada, piernas y torso usan la misma pose de pelea que con la cámara fijada (quieto y caminando hacia adelante). Desmarcado: usan caminar normal.")]
    [SerializeField] private bool guardUsesStancePose = true;

    // ---- Nombres de los estados del Animator (Base Layer). Si alguno se llama distinto en tu Animator, cámbialo aquí. ----
    private const string SpeedParameter = "Speed";
    private const string LocomotionState = "Locomotion";
    private const string HealState = "Heal"; // curarse con las frutitas (cuerpo completo, estando quieto)
    private const string LocomotionArmedState = "LocomotionArmed"; // opcional: igual que Locomotion pero con el idle de pelea (armas en las manos)
    private const string StanceIdleState = "StanceIdle";
    private const string StanceForwardState = "StanceForward";
    private const string StanceBackState = "StanceBack";
    private const string StanceLeftState = "StanceLeft";
    private const string StanceRightState = "StanceRight";
    private const string GuardStepLeftState = "GuardStepLeft";   // opcional: pasos hacia la izquierda con el escudo arriba
    private const string GuardStepRightState = "GuardStepRight"; // opcional: pasos hacia la derecha con el escudo arriba
    private const string RollRunState = "RollRun";
    private const string RollSlideState = "RollRunAlt";
    private const string RollWalkState = "RollWalk"; // opcional: si no existe, el roll de caminar usa RollRun
    private const string RollBackState = "RollBack";
    private const string RollSideLeftState = "RollSideLeft";
    private const string RollSideRightState = "RollSideRight";
    private const string AttackLightState = "AttackLight";
    private const string AttackLight2State = "AttackLight2";
    private const string AttackLight3State = "AttackLight3";
    private const string AttackHeavyState = "AttackHeavy"; // ataque pesado (gatillo derecho / F sin escudo)
    private const string KnockdownState = "Knockdown";
    private const string GetUpState = "GetUp";
    private const string KnockdownZarpazoState = "KnockdownZarpazo"; // opcional
    private const string GetUpZarpazoState = "GetUpZarpazo";         // opcional
    private const string GuardState = "Guard";
    private const string GuardHitState = "GuardHit";
    private const string SpecialState = "SpecialAttack"; // salto con golpe hacia abajo tras un parry exitoso
    private const string SheatheState = "Sheathe"; // guardar armas: el mismo clip de Draw con Speed -1 (opcional)
    private const string DrawState = "Draw"; // sacar espada y escudo de la espalda (opcional)
    private const string FreeFallState = "FreeFall"; // caída larga en el aire (opcional)
    private const string LandRollState = "LandRoll"; // rodada al aterrizar de una caída larga (opcional)
    private const float FreeFallCrossFade = 0.2f;
    private const float LandRollCrossFade = 0.08f;
    private const float LandRollExitCrossFade = 0.2f;
    private const string MantleState = "Mantle"; // animación de subir a la parte de arriba de la pared (opcional)
    private const float MantleCrossFade = 0.1f;
    private const string ClimbState = "Climb"; // animación de desplazarse pegado a la pared (opcional)
    private const string JumpState = "Jump";       // salto estando parado o caminando
    private const string JumpRunState = "JumpRun"; // salto corriendo (opcional: si no existe usa Jump)
    private const string DeathState = "Death"; // opcional: sin él Roach se queda en la pose en que muera
    private const string ParryState = "Parry"; // opcional: sin él el parry funciona pero sin animación
    private const float ParryCrossFade = 0.05f;
    private const float KnockdownCrossFade = 0.05f;
    private const float GetUpCrossFade = 0.1f;
    private const float GuardHitCrossFade = 0.04f;

    private int speedHash;
    private bool hasSpeedParameter;
    private int defaultStateHash; // estado inicial del Animator (tu Locomotion), por si el nombre no coincide
    private string currentRollStateName;
    private bool currentRollIsLocked;
    private float rollExitFade;      // mezcla de salida del roll en curso
    private bool hasWalkRollState;
    private bool hasGuardStepStates;
    private bool parryAnimAvailable;
    private int lastParrySerial;
    private float parryUntil;
    private float parryClipSpeed = 1f;
    private int lastStanceMode;        // 0 = normal, 1 = pasos de escudo en la Base Layer, 2 = capa de piernas
    private int guardTorsoLayerIndex = -1;
    private bool hasArmedLoco;

    // ---- Curarse (frutitas) ----
    private PlayerHealing healing;
    private bool healAnimAvailable;
    private int healLayerIndex = -1;
    private float healLayerWeight;
    private bool wasHealing;
    private bool healFullBody;      // quieto: cuerpo completo; en movimiento: piernas de caminar + capa de brazos
    private float healStartTime;
    private float healAnimSpeedNow = 1f;
    private const string HealLayerName = "Heal Layer";
    private const float HealCrossFade = 0.15f;
    private int sideUpperIndex = -1;
    private bool sideUpperActive;
    private float sideUpperWeight;
    private float guardTorsoWeight;
    private bool guardTorsoActive;
    private int guardLayerIndex = -1;   // -1 = no hay capa de brazos: el escudo usa el cuerpo completo
    private bool guardLayerActive;
    private float guardLayerWeight;
    private float exitFade = 0.25f; // mezcla que se usa al salir del estado especial que acaba de terminar
    private PlayerCombat combat;
    private int lastAttackSerial;
    private float attackClipSpeed = 1f;
    private string currentAttackStateName;
    private bool exitPending;    // se acaba de terminar un roll/derribo: hay que volver a la guardia o a Locomotion
    private enum StanceState { None, Idle, Forward, Back, Left, Right }
    private StanceState stance = StanceState.None;
    private float stanceChangedAt;
    private Vector3 lastPosition;

    private PlayerController player;
    private PlayerShield shield;
    private Health health;
    private bool wasClimbing;
    private bool fallAvailable, landRollAvailable, wasFreeFalling, wasLandRolling;
    private bool mantleAvailable;
    private bool wasMantling;
    private PlayerArmament armament;
    private bool drawAnimAvailable;
    private bool wasSpecial;
    private float specialClipSpeed = 1f;
    private bool wasDrawing;
    private int drawLayerIndex = -1;
    private bool drawLayerHasSheathe;
    private bool drawLayerActive;
    private float drawLayerWeight;
    private bool drawReverse;
    private bool useSheatheState;
    private string currentDrawState = "Draw";
    private float drawClipSpeed = 1f;
    private float climbEnterTime;
    private int lastJumpSerial;
    private string currentJumpState;
    private float jumpClipSpeed = 1f;
    private bool warnedJump;
    private bool deathStarted;
    private bool deathReached;
    private bool deathAnimAvailable;
    private bool guardAnimAvailable;
    private bool guardHitAnimAvailable;
    private int lastBlockSerial;
    private float guardHitUntil;
    private float guardHitClipSpeed = 1f;
    private string currentKnockdownState;
    private string currentGetUpState;
    private bool wasRolling;
    private bool wasKnockedDown;
    private bool wasGettingUp;
    private float rollClipSpeed = 1f;
    private float knockdownClipSpeed = 1f;
    private float getUpClipSpeed = 1f;

    // Compensación de giro durante el roll.
    private Transform modelTransform;
    private Quaternion modelBaseRotation = Quaternion.identity;
    private float currentYawCompensation;
    private float rollStartTime;
    private float rollTotalTime = 1f;
    private bool yawApplied;
    private float appliedYaw;
    private float yawReleaseStart = -1f;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        combat = GetComponent<PlayerCombat>();
        shield = GetComponent<PlayerShield>();
        health = GetComponent<Health>();
        if (animator == null) animator = GetComponentInChildren<Animator>();

        if (animator == null)
        {
            Debug.LogWarning("PlayerAnimator: no encontré ningún Animator en ROACH ni en sus hijos. " +
                             "Agrega el componente Animator al modelo o arrástralo al campo Animator.", this);
            enabled = false;
            return;
        }

        // El movimiento lo hace PlayerController, no la animación.
        animator.applyRootMotion = false;

        ValidateStates();

        currentKnockdownState = KnockdownState;
        currentGetUpState = GetUpState;
        SetupGuardLayer();
        SetupGuardTorsoLayer();
        hasArmedLoco = animator.HasState(0, Animator.StringToHash(LocomotionArmedState));
        if (hasArmedLoco) Debug.Log("[Armas] Usando LocomotionArmed: idle de pelea cuando tiene las armas en las manos.", this);
        fallAvailable = animator.HasState(0, Animator.StringToHash(FreeFallState));
        landRollAvailable = animator.HasState(0, Animator.StringToHash(LandRollState));
        if (player != null) { player.FreeFallAvailable = fallAvailable; player.LandRollAvailable = landRollAvailable; }
        mantleAvailable = animator.HasState(0, Animator.StringToHash(MantleState));
        if (player != null) player.MantleClipAvailable = mantleAvailable;
        healing = GetComponent<PlayerHealing>();
        healAnimAvailable = animator.HasState(0, Animator.StringToHash(HealState));
        SetupHealLayer();
        if (!healAnimAvailable)
            Debug.LogWarning("[Curación] La Base Layer no tiene un estado llamado '" + HealState + "': estando quieto no se verá la animación de curarse (revisa el nombre, sin espacios al final).", this);
        SetupSideUpperLayer();
        SetupDrawLayer();
        hasGuardStepStates = animator.HasState(0, Animator.StringToHash(GuardStepLeftState))
                             && animator.HasState(0, Animator.StringToHash(GuardStepRightState));
        armament = GetComponent<PlayerArmament>();
        drawAnimAvailable = animator.HasState(0, Animator.StringToHash(DrawState));
        parryAnimAvailable = animator.HasState(0, Animator.StringToHash(ParryState));
        deathAnimAvailable = animator.HasState(0, Animator.StringToHash(DeathState));
        if (shield != null) lastParrySerial = shield.ParrySerial;
        if (player != null) lastJumpSerial = player.JumpSerial;
        hasWalkRollState = animator.HasState(0, Animator.StringToHash(RollWalkState));
        guardAnimAvailable = animator.HasState(0, Animator.StringToHash(GuardState));
        guardHitAnimAvailable = animator.HasState(0, Animator.StringToHash(GuardHitState));
        if (shield != null) lastBlockSerial = shield.BlockSerial;

        // Solo se rota el modelo (el hijo con el Animator), nunca el objeto raíz ROACH.
        if (animator.transform != transform)
        {
            modelTransform = animator.transform;
            modelBaseRotation = modelTransform.localRotation;
        }

        speedHash = Animator.StringToHash(SpeedParameter);
        foreach (AnimatorControllerParameter p in animator.parameters)
        {
            if (p.nameHash == speedHash && p.type == AnimatorControllerParameterType.Float)
            {
                hasSpeedParameter = true;
                break;
            }
        }

        if (!hasSpeedParameter)
        {
            Debug.LogWarning("PlayerAnimator: el Animator no tiene un parámetro Float llamado '" + SpeedParameter +
                             "'. Créalo en la ventana Animator > Parameters.", this);
        }

        lastPosition = transform.position;
    }

    // Se calcula con el cambio de posición, porque CharacterController.velocity
    // no sirve aquí (PlayerController mueve horizontal y gravedad en llamadas separadas).
    private void LateUpdate()
    {
        float dt = Time.deltaTime;
        if (dt <= 0f) return;

        UpdateGuardLayer(dt);
        UpdateSideUpperLayer(dt);
        UpdateGuardTorsoLayer(dt);
        UpdateDrawLayer(dt);
        UpdateArmedLocomotion();
        UpdateHealLayer(dt);

        // El primer estado que se reproduce es el inicial del Animator (Locomotion).
        if (defaultStateHash == 0)
            defaultStateHash = animator.GetCurrentAnimatorStateInfo(0).shortNameHash;

        Vector3 delta = transform.position - lastPosition;
        delta.y = 0f;
        lastPosition = transform.position;

        float speed = delta.magnitude / dt;
        if (speed < 0.05f) speed = 0f; // evita movimientos fantasma por gravedad o choques

        // Muerte: se reproduce una vez y el cuerpo se queda en el último frame.
        if (health != null && health.IsDead)
        {
            if (!deathStarted)
            {
                deathStarted = true;
                stance = StanceState.None;
                if (modelTransform != null) modelTransform.localRotation = modelBaseRotation;
                if (deathAnimAvailable)
                {
                    animator.speed = 1f;
                    animator.CrossFadeInFixedTime(DeathState, deathCrossFade, 0, 0f);
                }
            }
            if (deathAnimAvailable)
            {
                exitPending = false;
                // Solo se fuerza el último frame si el clip ya empezó y una flecha lo sacó del estado.
                // (Antes se forzaba desde el primer fotograma y por eso se saltaba el inicio.)
                if (IsInState(DeathState)) deathReached = true;
                else if (deathReached) HoldState(DeathState, 1f);
                animator.speed = deathAnimSpeed;
            }
            return;
        }

        // Derribo: al empezar se reproduce su animación, ajustada a la duración del derribo.
        bool knockedDown = player != null && player.IsKnockedDown;
        if (knockedDown && !wasKnockedDown)
        {
            // Si había compensación de giro de un roll, se quita de golpe.
            if (modelTransform != null && yawApplied)
            {
                modelTransform.localRotation = modelBaseRotation;
                yawApplied = false;
                yawReleaseStart = -1f;
            }

            // El Zarpazo tiene su propia animación; si no existe se usa la del derribo normal.
            bool zarpazo = player.CurrentKnockdownKind == PlayerController.KnockdownKind.Zarpazo;
            currentKnockdownState = zarpazo ? ResolveState(KnockdownZarpazoState, KnockdownState) : KnockdownState;
            currentGetUpState = zarpazo ? ResolveState(GetUpZarpazoState, GetUpState) : GetUpState;

            animator.CrossFadeInFixedTime(currentKnockdownState, KnockdownCrossFade, 0, 0f);
            knockdownClipSpeed = MeasureClipSpeed(player.KnockdownDuration);
        }
        wasKnockedDown = knockedDown;

        // Fase 2: al empezar a levantarse se pasa a la animación de levantarse.
        bool gettingUp = knockedDown && player.IsGettingUp;
        if (gettingUp && !wasGettingUp)
        {
            animator.CrossFadeInFixedTime(currentGetUpState, GetUpCrossFade, 0, 0f);
            getUpClipSpeed = MeasureClipSpeed(player.GetUpDuration);
        }
        wasGettingUp = gettingUp;

        if (knockedDown)
        {
            stance = StanceState.None; // al terminar se vuelve a elegir la pose de pelea
            exitPending = true;
            exitFade = exitCrossFade;
            if (gettingUp) HoldState(currentGetUpState, 0.99f);
            animator.speed = gettingUp ? getUpClipSpeed : knockdownClipSpeed;
            return; // mientras estás en el suelo no se toca el Blend Tree
        }

        // Ataque especial (contraataque tras el parry): una sola animación de cuerpo completo ajustada a su duración.
        bool special = player != null && player.IsSpecialAttacking;
        if (special && animator.HasState(0, Animator.StringToHash(SpecialState)))
        {
            if (!wasSpecial)
            {
                wasSpecial = true;
                if (modelTransform != null && yawApplied)
                {
                    modelTransform.localRotation = modelBaseRotation;
                    yawApplied = false;
                    yawReleaseStart = -1f;
                }
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(SpecialState, 0.08f, 0, 0f);
                specialClipSpeed = MeasureClipSpeed(player.SpecialDuration, SpecialState, 3f);
            }
            else
            {
                HoldState(SpecialState, 0.99f);
            }

            stance = StanceState.None;
            exitPending = true;
            exitFade = 0.3f;
            animator.speed = specialClipSpeed;
            return;
        }
        if (wasSpecial)
        {
            wasSpecial = false;
            animator.speed = 1f;
        }

        // Subir a la parte de arriba de la pared: clip "Mantle" completo, a la velocidad que dicte PlayerClimb.
        if (player != null && player.IsClimbing && player.IsMantling && mantleAvailable)
        {
            if (!wasMantling)
            {
                wasMantling = true;
                if (modelTransform != null && yawApplied)
                {
                    modelTransform.localRotation = modelBaseRotation;
                    yawApplied = false;
                    yawReleaseStart = -1f;
                }
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(MantleState, MantleCrossFade, 0, 0f);
            }
            animator.speed = Mathf.Max(0.05f, player.MantleAnimSpeed);

            stance = StanceState.None;
            exitPending = true;
            exitFade = climbExitCrossFade;
            return;
        }
        if (wasMantling)
        {
            wasMantling = false;
            animator.speed = 1f;
        }

        // Escalar: una sola animación para cualquier dirección. Quieta cuando no mueves el stick.
        bool climbing = player != null && player.IsClimbing && player.ClimbPoseReady;
        if (climbing && animator.HasState(0, Animator.StringToHash(ClimbState)))
        {
            if (!wasClimbing)
            {
                wasClimbing = true;
                climbEnterTime = Time.time;
                if (modelTransform != null && yawApplied)
                {
                    modelTransform.localRotation = modelBaseRotation;
                    yawApplied = false;
                    yawReleaseStart = -1f;
                }
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(ClimbState, climbCrossFade, 0, 0f);
            }
            else
            {
                HoldState(ClimbState, 0f);
            }

            stance = StanceState.None; // al soltarte se vuelve a elegir la pose de pelea
            exitPending = true;
            exitFade = climbExitCrossFade;

            float climbSpeed = player.ClimbInput * climbAnimSpeed;
            // Al agarrarte la animación avanza un instante, para que la mezcla de entrada termine aunque estés quieto.
            if (Time.time < climbEnterTime + climbCrossFade + 0.05f) climbSpeed = Mathf.Max(climbSpeed, 1f);
            animator.speed = climbSpeed;
            return;
        }
        if (wasClimbing)
        {
            wasClimbing = false;
            animator.speed = 1f;
        }

        // Curarse con las frutitas. Quieto: clip "Heal" de cuerpo completo. Caminando: las piernas siguen en Locomotion
        // y la capa "Heal Layer" (cabeza, torso y brazos) pone encima el clip.
        bool healingNow = player != null && player.IsDrinking && (healAnimAvailable || healLayerIndex >= 0)
                          && !player.IsKnockedDown && !player.IsClimbing;
        if (healingNow)
        {
            // Con histéresis para que no parpadee entre los dos modos.
            bool healMoving = healFullBody ? speed > 0.35f : speed >= 0.15f;
            bool wantFull = healAnimAvailable && !(healMoving && healLayerIndex >= 0);
            healAnimSpeedNow = healing != null ? healing.AnimSpeed : 1f;
            bool healJustChanged = false; // el fotograma en que se manda un CrossFade no se fuerza el estado (se saltaría al final)

            if (!wasHealing)
            {
                healJustChanged = true;
                wasHealing = true;
                healStartTime = Time.time;
                healFullBody = wantFull;
                if (modelTransform != null && yawApplied)
                {
                    modelTransform.localRotation = modelBaseRotation;
                    yawApplied = false;
                    yawReleaseStart = -1f;
                }
                stance = StanceState.None;
                if (healLayerIndex >= 0)
                    animator.Play(Animator.StringToHash(HealLayerName + "." + HealState), healLayerIndex, 0f);
                if (healFullBody) animator.CrossFadeInFixedTime(HealState, HealCrossFade, 0, 0f);
            }
            else if (wantFull != healFullBody)
            {
                healJustChanged = true;
                healFullBody = wantFull;
                float elapsed = (Time.time - healStartTime) * healAnimSpeedNow;
                if (healFullBody)
                {
                    animator.CrossFadeInFixedTime(HealState, HealCrossFade, 0, elapsed);
                }
                else
                {
                    stance = StanceState.None;
                    int loco = Animator.StringToHash(LocomotionState);
                    if (!animator.HasState(0, loco) && defaultStateHash != 0) loco = defaultStateHash;
                    animator.CrossFadeInFixedTime(loco, 0.2f, 0, 0f);
                }
            }

            animator.speed = healAnimSpeedNow;
            if (healFullBody)
            {
                if (!healJustChanged) HoldState(HealState, 0.99f);
                stance = StanceState.None;
                exitPending = true;
                exitFade = drawExitCrossFade;
                return;
            }
            // Caminando: se sigue con la lógica de abajo para que las piernas caminen normal.
        }
        else if (wasHealing)
        {
            wasHealing = false;
            healFullBody = false;
            animator.speed = 1f;
        }

        // Sacar las armas de la espalda: reproduce "Draw" ajustada a la duración que pone PlayerArmament.
        bool drawing = armament != null && armament.IsDrawing;
        if (drawing && drawAnimAvailable && drawLayerIndex < 0)
        {
            if (!wasDrawing)
            {
                wasDrawing = true;
                if (modelTransform != null && yawApplied)
                {
                    modelTransform.localRotation = modelBaseRotation;
                    yawApplied = false;
                    yawReleaseStart = -1f;
                }
                drawReverse = armament.IsSheathing;
                useSheatheState = drawReverse && animator.HasState(0, Animator.StringToHash(SheatheState));
                currentDrawState = useSheatheState ? SheatheState : DrawState;
                animator.speed = 1f;
                // Guardar las armas = el mismo clip al revés: empieza en el último frame y retrocede.
                // Sin mezcla: con velocidad negativa el Animator también corre la mezcla al revés y nunca llega al clip.
                // Como Draw termina en la pose de reposo, el salto al último frame no se nota.
                if (useSheatheState && sheatheClipIsReversed) animator.CrossFadeInFixedTime(SheatheState, drawCrossFade, 0, 0f); // clip ya invertido: se reproduce normal
                else if (useSheatheState) animator.CrossFade(SheatheState, 0.05f, 0, 1f); // estado con Speed -1: empieza al final y retrocede
                else if (drawReverse) animator.Play(DrawState, 0, 1f);
                else animator.CrossFadeInFixedTime(DrawState, drawCrossFade, 0, 0f);
                drawClipSpeed = MeasureClipSpeed(armament.DrawDuration);
            }
            else
            {
                bool playsBackwards = drawReverse && !(useSheatheState && sheatheClipIsReversed);
                HoldState(currentDrawState, playsBackwards ? 0.01f : 0.99f);
            }

            stance = StanceState.None;
            exitPending = true;
            exitFade = drawExitCrossFade;
            animator.speed = (drawReverse && !useSheatheState) ? -drawClipSpeed : drawClipSpeed;
            // (con estado Sheathe, el sentido lo decide el propio estado: Speed -1 o clip ya invertido)
            return;
        }
        if (wasDrawing)
        {
            wasDrawing = false;
            animator.speed = 1f;
        }

        // Rodada al aterrizar de una caída larga: clip completo, avanza con su propio desplazamiento.
        bool landRolling = player != null && player.IsLandRolling && landRollAvailable;
        if (landRolling)
        {
            if (!wasLandRolling)
            {
                wasLandRolling = true;
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(LandRollState, LandRollCrossFade, 0, 0f);
            }
            animator.speed = Mathf.Max(0.05f, player.LandRollAnimSpeed);
            stance = StanceState.None;
            exitPending = true;
            exitFade = LandRollExitCrossFade;
            return;
        }
        if (wasLandRolling)
        {
            wasLandRolling = false;
            animator.speed = 1f;
        }

        // Caída libre: animación en bucle (el clip no mueve al personaje, lo mueves tú).
        bool freeFalling = player != null && player.IsFreeFalling && fallAvailable;
        if (freeFalling)
        {
            if (!wasFreeFalling)
            {
                wasFreeFalling = true;
                animator.speed = 1f;
                animator.CrossFadeInFixedTime(FreeFallState, FreeFallCrossFade, 0, 0f);
            }
            animator.speed = Mathf.Max(0.05f, player.FreeFallAnimSpeed);
            stance = StanceState.None;
            exitPending = true;
            exitFade = FreeFallCrossFade;
            return;
        }
        if (wasFreeFalling)
        {
            wasFreeFalling = false;
            animator.speed = 1f;
        }

        // Salto: parado/caminando usa "Jump", corriendo usa "JumpRun". La animación se ajusta al tiempo en el aire.
        bool jumping = player != null && player.IsJumping;
        if (jumping && player.JumpSerial != lastJumpSerial)
        {
            lastJumpSerial = player.JumpSerial;
            string wanted = player.JumpIsRun && animator.HasState(0, Animator.StringToHash(JumpRunState)) ? JumpRunState : JumpState;
            currentJumpState = animator.HasState(0, Animator.StringToHash(wanted)) ? wanted : null;

            if (currentJumpState != null)
            {
                if (modelTransform != null && yawApplied)
                {
                    modelTransform.localRotation = modelBaseRotation;
                    yawApplied = false;
                    yawReleaseStart = -1f;
                }
                animator.CrossFadeInFixedTime(currentJumpState, jumpCrossFade, 0, 0f);
                jumpClipSpeed = MeasureClipSpeed(player.JumpAirTime, currentJumpState, 3f)
                                * (currentJumpState == JumpRunState ? jumpRunAnimSpeed : jumpAnimSpeed);
            }
            else if (!warnedJump)
            {
                warnedJump = true;
                Debug.LogWarning("PlayerAnimator: el Animator no tiene un estado llamado '" + JumpState + "' en Base Layer. El salto funciona pero sin animación.", this);
            }
        }

        if (jumping && currentJumpState != null)
        {
            stance = StanceState.None; // al aterrizar se vuelve a elegir la pose de pelea
            exitPending = true;
            exitFade = jumpExitCrossFade;
            HoldState(currentJumpState, 0.99f);
            animator.speed = jumpClipSpeed;
            return;
        }

        // Esquivar: al empezar el roll se reproduce su animación, ajustada a la duración real.
        bool rolling = player != null && player.IsRolling;
        if (rolling && !wasRolling)
        {
            // PlayerController decide qué roll toca (corriendo, deslizado, caminando o con la cámara fijada).
            bool isRun = player.CurrentRollIsRun;
            bool isAlt = player.CurrentRollIsAlt;
            string stateName = isAlt ? RollSlideState
                : isRun ? RollRunState
                : (hasWalkRollState ? RollWalkState : RollRunState);

            // Con la cámara fijada: hacia atrás o de lado.
            PlayerController.LockedRollKind lockedKind = player.CurrentLockedRoll;
            if (lockedKind == PlayerController.LockedRollKind.Back) stateName = RollBackState;
            else if (lockedKind == PlayerController.LockedRollKind.Left) stateName = RollSideLeftState;
            else if (lockedKind == PlayerController.LockedRollKind.Right) stateName = RollSideRightState;
            currentRollIsLocked = lockedKind != PlayerController.LockedRollKind.None;

            currentRollStateName = stateName;
            rollExitFade = currentRollIsLocked ? rollWalkExitCrossFade
                : isAlt ? rollSlideExitCrossFade
                : isRun ? rollRunExitCrossFade
                : rollWalkExitCrossFade;
            animator.CrossFadeInFixedTime(stateName, rollCrossFade, 0, 0f);
            rollClipSpeed = MeasureRollClipSpeed();

            currentYawCompensation = currentRollIsLocked ? 0f
                : (isAlt ? rollRunAltYawCompensation
                    : (isRun ? rollRunYawCompensation : rollWalkYawCompensation));
            rollStartTime = Time.time;
            rollTotalTime = Mathf.Max(0.05f, player.CurrentRollDuration + player.RollRecoveryTime);
        }
        wasRolling = rolling;

        // La animación cubre el roll y el tiempo de levantarse.
        bool inRollPhase = rolling || (player != null && player.IsRollRecovering);

        // Giro de compensación: va de 0 a los grados indicados a lo largo del roll y la recuperación.
        if (modelTransform != null)
        {
            if (inRollPhase && Mathf.Abs(currentYawCompensation) > 0.01f)
            {
                float progress = Mathf.Clamp01((Time.time - rollStartTime) / rollTotalTime);
                appliedYaw = currentYawCompensation * progress;
                modelTransform.localRotation = modelBaseRotation * Quaternion.Euler(0f, appliedYaw, 0f);
                yawApplied = true;
                yawReleaseStart = -1f;
            }
            else if (yawApplied)
            {
                // Al terminar el roll la compensación se suelta poco a poco (sin saltos),
                // mientras el Animator mezcla de vuelta a caminar.
                if (yawReleaseStart < 0f) yawReleaseStart = Time.time;
                float t = Mathf.Clamp01((Time.time - yawReleaseStart) / Mathf.Max(rollYawReleaseTime, 0.01f));
                modelTransform.localRotation = modelBaseRotation * Quaternion.Euler(0f, appliedYaw * (1f - t), 0f);

                if (t >= 1f)
                {
                    modelTransform.localRotation = modelBaseRotation;
                    yawApplied = false;
                    yawReleaseStart = -1f;
                }
            }
        }

        if (inRollPhase)
        {
            stance = StanceState.None; // al terminar se vuelve a elegir la pose de pelea
            exitPending = true;
            exitFade = rollExitFade;
            HoldState(currentRollStateName, Mathf.Clamp01((Time.time - rollStartTime) / rollTotalTime));
            animator.speed = rollClipSpeed;
            return; // mientras ruedas no se toca el Blend Tree
        }

        // Ataque: la animación se ajusta a la duración total del golpe (preparación + daño + recuperación).
        bool attacking = combat != null && combat.IsAttacking;
        if (attacking && combat.AttackSerial != lastAttackSerial)
        {
            lastAttackSerial = combat.AttackSerial;

            string attackState = AttackLightState;
            if (combat.CurrentComboStep == 1 && animator.HasState(0, Animator.StringToHash(AttackLight2State)))
                attackState = AttackLight2State;
            else if (combat.CurrentComboStep == 2 && animator.HasState(0, Animator.StringToHash(AttackLight3State)))
                attackState = AttackLight3State;

            // Ataque pesado (gatillo derecho sin escudo): usa su propia animación si existe.
            if (combat.CurrentAttackIsHeavy && animator.HasState(0, Animator.StringToHash(AttackHeavyState)))
                attackState = AttackHeavyState;

            currentAttackStateName = attackState;
            animator.CrossFadeInFixedTime(attackState, attackCrossFade, 0, 0f);
            attackClipSpeed = MeasureClipSpeed(combat.CurrentAttackDuration, attackState, 5f);
        }

        if (attacking)
        {
            stance = StanceState.None;
            exitPending = true;
            exitFade = attackExitCrossFade;
            HoldState(currentAttackStateName, 0.99f);
            animator.speed = attackClipSpeed;
            return;
        }

        // Parry: animación de cuerpo completo mientras dura (el escudo sigue arriba al terminar si lo mantienes).
        if (shield != null && shield.ParrySerial != lastParrySerial)
        {
            lastParrySerial = shield.ParrySerial;
            if (parryAnimAvailable)
            {
                parryUntil = Time.time + shield.ParryAnimDuration;
                animator.CrossFadeInFixedTime(ParryState, ParryCrossFade, 0, 0f);
                parryClipSpeed = MeasureClipSpeed(shield.ParryAnimDuration, ParryState, 5f);
            }
        }

        if (parryAnimAvailable && Time.time < parryUntil)
        {
            stance = StanceState.None;
            exitPending = true;
            exitFade = guardExitCrossFade;
            HoldState(ParryState, 0.99f);
            animator.speed = parryClipSpeed;
            return;
        }

        // Escudo: sostener F reproduce la guardia; un golpe con el escudo arriba, la reacción.
        bool blockedNow = shield != null && shield.BlockSerial != lastBlockSerial;
        if (blockedNow) lastBlockSerial = shield.BlockSerial;

        // Golpe bloqueado: el escudo se baja y Roach hace la reacción mientras dura el aturdimiento del bloqueo.
        float hitDuration = shield != null ? shield.BlockStunDuration : 0.35f;
        if (blockedNow && guardHitAnimAvailable)
        {
            guardHitUntil = Time.time + hitDuration;
            animator.CrossFadeInFixedTime(GuardHitState, GuardHitCrossFade, 0, 0f);
            guardHitClipSpeed = MeasureClipSpeed(hitDuration);
        }

        if (guardHitAnimAvailable && Time.time < guardHitUntil)
        {
            stance = StanceState.None;
            exitPending = true;
            exitFade = guardExitCrossFade;
            HoldState(GuardHitState, 0.99f);
            animator.speed = guardHitClipSpeed;
            return;
        }

        bool guarding = guardLayerIndex < 0 && shield != null && shield.IsGuarding && guardAnimAvailable;
        if (guarding)
        {
            // Entra a la guardia al pulsar el escudo (también al volver tras el aturdimiento).
            if (!IsInState(GuardState))
                animator.CrossFadeInFixedTime(GuardState, guardCrossFade, 0, guardSkipSeconds);

            stance = StanceState.None;
            exitPending = true;
            exitFade = guardExitCrossFade;
            animator.speed = guardAnimSpeed;
            return;
        }

        if (hasSpeedParameter)
            animator.SetFloat(speedHash, speed, dampTime, dt);

        // Con la cámara fijada: pose de pelea, y la animación depende de hacia dónde caminas.
        UpdateStance(delta, dt, speed);

        bool moving = speed > 0.1f;

        animator.speed = moving ? PlaybackSpeed(speed) : 1f;

        // Caminar con la cámara fijada: velocidad propia de las poses de guardia.
        if (moving && stance != StanceState.None && stance != StanceState.Idle)
            animator.speed = stanceMoveAnimSpeed;
    }

    // Busca la capa de brazos del escudo. Si falta algo, se usa el escudo de cuerpo completo.
    private void SetupGuardLayer()
    {
        guardLayerIndex = -1;
        if (!useGuardArmsLayer) return;

        int index = animator.GetLayerIndex(guardLayerName);
        if (index <= 0)
        {
            string layers = "";
            for (int i = 0; i < animator.layerCount; i++) layers += "'" + animator.GetLayerName(i) + "' ";
            Debug.LogWarning("[Escudo] Capas que tiene el Animator: " + layers, this);
            Debug.LogWarning("PlayerAnimator: no encontré la capa '" + guardLayerName + "' en el Animator. " +
                             "El escudo usa la animación de cuerpo completo.", this);
            return;
        }

        // En capas distintas a la base, el estado se busca con 'Capa.Estado'.
        int fullHash = Animator.StringToHash(guardLayerName + "." + GuardState);
        if (!animator.HasState(index, fullHash))
        {
            Debug.LogWarning("PlayerAnimator: la capa '" + guardLayerName + "' no tiene un estado llamado '" + GuardState +
                             "'. El escudo usa la animación de cuerpo completo.", this);
            return;
        }

        guardLayerIndex = index;
        animator.SetLayerWeight(guardLayerIndex, 0f);
    }

    // Capa opcional de torso y cabeza para los pasos de lado con el escudo.
    private void SetupGuardTorsoLayer()
    {
        guardTorsoLayerIndex = -1;
        if (guardLayerIndex < 0 || string.IsNullOrEmpty(guardTorsoLayerName)) return;

        int index = animator.GetLayerIndex(guardTorsoLayerName);
        if (index <= 0)
        {
            string layers = "";
            for (int i = 0; i < animator.layerCount; i++) layers += "'" + animator.GetLayerName(i) + "' ";
            Debug.LogWarning("[Escudo] No encontré la capa de torso '" + guardTorsoLayerName + "'. Capas del Animator: " + layers, this);
            return;
        }

        if (!animator.HasState(index, Animator.StringToHash(guardTorsoLayerName + "." + StanceIdleState)))
        {
            Debug.LogWarning("[Escudo] La capa '" + guardTorsoLayerName + "' necesita un estado llamado '" + StanceIdleState + "'.", this);
            return;
        }

        guardTorsoLayerIndex = index;
        animator.SetLayerWeight(index, 0f);
    }

    // Torso y cabeza de la pose de locked idle: entran al caminar de lado con el escudo arriba (y la cámara fijada).
    private void UpdateGuardTorsoLayer(float dt)
    {
        if (guardTorsoLayerIndex < 0) return;

        // Sin escudo y con la capa "Side Step Upper", esa capa se encarga (con brazos); esta solo entra con el escudo arriba.
        bool torsoForUnarmed = sideStepLegsWithoutShield && sideUpperIndex < 0;
        bool want = (guardLayerActive || torsoForUnarmed) && player != null && player.IsLockedOn
                    && (stance == StanceState.Left || stance == StanceState.Right);

        if (want && !guardTorsoActive)
            animator.PlayInFixedTime(Animator.StringToHash(guardTorsoLayerName + "." + StanceIdleState), guardTorsoLayerIndex, 0f);
        guardTorsoActive = want;

        float step = dt / Mathf.Max(guardLayerBlendTime, 0.01f);
        guardTorsoWeight = Mathf.MoveTowards(guardTorsoWeight, want ? 1f : 0f, step);
        animator.SetLayerWeight(guardTorsoLayerIndex, guardTorsoWeight);
    }

    // Cabeza, torso y brazos del clip de StanceForward: entran en los pasos de lado sin escudo (cámara fijada).
    private void SetupSideUpperLayer()
    {
        sideUpperIndex = -1;
        if (string.IsNullOrEmpty(sideStepUpperLayerName)) return;

        int index = animator.GetLayerIndex(sideStepUpperLayerName);
        if (index <= 0)
        {
            Debug.Log("[Piernas] No hay capa '" + sideStepUpperLayerName + "' en el Animator: los pasos de lado usan el cuerpo completo de GuardStepLeft/Right.", this);
            return;
        }
        if (!animator.HasState(index, Animator.StringToHash(sideStepUpperLayerName + "." + StanceIdleState)))
        {
            Debug.LogWarning("[Piernas] La capa '" + sideStepUpperLayerName + "' necesita un estado llamado '" + StanceIdleState + "'.", this);
            return;
        }

        sideUpperIndex = index;
        animator.SetLayerWeight(index, 0f);
    }

    private void UpdateSideUpperLayer(float dt)
    {
        if (sideUpperIndex < 0) return;

        bool want = sideStepLegsWithoutShield && player != null && player.IsLockedOn
                    && (stance == StanceState.Left || stance == StanceState.Right)
                    && !guardLayerActive && !drawLayerActive
                    && !player.IsRolling && !player.IsKnockedDown && !player.IsClimbing;

        if (want && !sideUpperActive)
            animator.PlayInFixedTime(Animator.StringToHash(sideStepUpperLayerName + "." + StanceIdleState), sideUpperIndex, 0f);
        sideUpperActive = want;

        sideUpperWeight = Mathf.MoveTowards(sideUpperWeight, want ? 1f : 0f, dt / Mathf.Max(sideStepUpperBlendTime, 0.01f));
        animator.SetLayerWeight(sideUpperIndex, sideUpperWeight);
    }

    // Capa de cabeza, torso y brazos para curarse mientras caminas.
    private void SetupHealLayer()
    {
        healLayerIndex = -1;
        int index = animator.GetLayerIndex(HealLayerName);
        if (index <= 0)
        {
            Debug.Log("[Curación] No hay capa '" + HealLayerName + "': mientras caminas no se verá la animación de curarse (solo estando quieto).", this);
            return;
        }
        if (!animator.HasState(index, Animator.StringToHash(HealLayerName + "." + HealState)))
        {
            Debug.LogWarning("[Curación] La capa '" + HealLayerName + "' necesita un estado llamado '" + HealState + "'.", this);
            return;
        }
        healLayerIndex = index;
        animator.SetLayerWeight(index, 0f);
    }

    private void UpdateHealLayer(float dt)
    {
        if (healLayerIndex < 0) return;
        bool want = wasHealing && !healFullBody;
        healLayerWeight = Mathf.MoveTowards(healLayerWeight, want ? 1f : 0f, dt / 0.15f);
        animator.SetLayerWeight(healLayerIndex, healLayerWeight);
    }

    // Con las armas en las manos se usa LocomotionArmed (idle de pelea); sin ellas, Locomotion (el de siempre).
    // Las dos usan el parámetro Speed y las mismas animaciones de caminar y correr; solo cambia el idle.
    private void UpdateArmedLocomotion()
    {
        if (!hasArmedLoco || animator.IsInTransition(0)) return;

        bool wantArmed = armament != null && armament.Enabled && armament.IsArmed && !armament.IsDrawing;
        // Si el nombre de Locomotion no coincide (por ejemplo, un espacio al final), se usa el estado inicial del Animator.
        int locoHash = Animator.StringToHash(LocomotionState);
        if (!animator.HasState(0, locoHash) && defaultStateHash != 0) locoHash = defaultStateHash;
        int armedHash = Animator.StringToHash(LocomotionArmedState);

        AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(0);
        bool inLoco = cur.shortNameHash == locoHash;
        bool inArmed = cur.shortNameHash == armedHash;
        if (!inLoco && !inArmed) return;
        if (inArmed == wantArmed) return;

        // Mismo punto del ciclo de caminar para que no dé un salto al cambiar.
        float phase = cur.normalizedTime - Mathf.Floor(cur.normalizedTime);
        animator.CrossFadeInFixedTime(wantArmed ? armedHash : locoHash, 0.25f, 0, phase * cur.length);
    }

    // Capa de sacar/guardar armas (cabeza, torso y brazos): se mezcla encima mientras las piernas siguen caminando.
    private void SetupDrawLayer()
    {
        drawLayerIndex = -1;
        if (string.IsNullOrEmpty(drawLayerName)) return;

        int index = animator.GetLayerIndex(drawLayerName);
        if (index <= 0)
        {
            // sin capa: se usa el cuerpo completo
            Debug.Log("[Armas] No encontré la capa '" + drawLayerName + "' en el Animator: sacar armas usa el cuerpo completo (por eso las piernas se quedan quietas).", this);
            return;
        }

        if (!animator.HasState(index, Animator.StringToHash(drawLayerName + "." + DrawState)))
        {
            Debug.LogWarning("PlayerAnimator: la capa '" + drawLayerName + "' no tiene un estado llamado '" + DrawState +
                             "'. Sacar armas usa la animación de cuerpo completo.", this);
            return;
        }

        drawLayerHasSheathe = animator.HasState(index, Animator.StringToHash(drawLayerName + "." + SheatheState));
        drawLayerIndex = index;
        Debug.Log("[Armas] Usando la capa '" + drawLayerName + "' (índice " + index + ")" + (drawLayerHasSheathe ? " con Sheathe." : ", sin estado Sheathe en la capa."), this);
        animator.SetLayerWeight(index, 0f);
    }

    private void UpdateDrawLayer(float dt)
    {
        if (drawLayerIndex < 0) return;

        bool want = armament != null && armament.IsDrawing
                    && (health == null || !health.IsDead)
                    && player != null && !player.IsKnockedDown && !player.IsClimbing;

        if (want && !drawLayerActive)
        {
            bool reverse = armament.IsSheathing;
            string state = DrawState;
            float startTime = 0f;
            if (reverse && drawLayerHasSheathe)
            {
                state = SheatheState;
                if (!sheatheClipIsReversed) startTime = 1f; // mismo clip con Speed -1: empieza al final y retrocede
            }
            int hash = Animator.StringToHash(drawLayerName + "." + state);
            animator.Play(hash, drawLayerIndex, startTime);
        }
        drawLayerActive = want;

        drawLayerWeight = Mathf.MoveTowards(drawLayerWeight, want ? 1f : 0f, dt / Mathf.Max(drawLayerBlendTime, 0.01f));
        animator.SetLayerWeight(drawLayerIndex, drawLayerWeight);
    }

    // Brazos del escudo: la capa entra al subir el escudo y sale al bajarlo; el resto del cuerpo no se toca.
    private void UpdateGuardLayer(float dt)
    {
        if (guardLayerIndex < 0) return;

        bool want = shield != null && shield.IsGuarding && Time.time >= guardHitUntil && Time.time >= parryUntil
                    && player != null && !player.IsKnockedDown && !player.IsRolling;

        // Al subir el escudo, la animación de los brazos empieza desde el principio.
        if (want && !guardLayerActive)
        {
            int fullHash = Animator.StringToHash(guardLayerName + "." + GuardState);
            animator.PlayInFixedTime(fullHash, guardLayerIndex, guardSkipSeconds);
        }
        guardLayerActive = want;

        float step = dt / Mathf.Max(guardLayerBlendTime, 0.01f);
        guardLayerWeight = Mathf.MoveTowards(guardLayerWeight, want ? 1f : 0f, step);
        animator.SetLayerWeight(guardLayerIndex, guardLayerWeight);
    }

    // Si una flecha del Animator sacó al personaje de un estado especial (roll, levantarse) antes de tiempo,
    // se le devuelve a ese estado para que el código decida a dónde ir al terminar.
    private void HoldState(string stateName, float normalizedTime)
    {
        if (string.IsNullOrEmpty(stateName)) return;
        int hash = Animator.StringToHash(stateName);
        if (!animator.HasState(0, hash)) return;

        AnimatorStateInfo cur = animator.GetCurrentAnimatorStateInfo(0);
        if (cur.shortNameHash == hash) return;

        if (animator.IsInTransition(0) && animator.GetNextAnimatorStateInfo(0).shortNameHash == hash) return;

        animator.Play(hash, 0, normalizedTime);
    }

    // ¿El Animator está (o va a estar) en ese estado? Durante una mezcla solo importa el destino.
    private bool IsInState(string stateName)
    {
        AnimatorStateInfo info = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);
        return info.IsName(stateName);
    }

    // Devuelve el estado preferido si existe en el Animator; si no, el de respaldo.
    private string ResolveState(string preferred, string fallback)
    {
        if (!string.IsNullOrEmpty(preferred) && animator.HasState(0, Animator.StringToHash(preferred)))
            return preferred;
        return fallback;
    }

    // ¿El Animator está (o va a estar) en alguno de los estados de pose de pelea?
    // Durante una mezcla solo importa el estado de destino.
    private bool IsInStanceState()
    {
        AnimatorStateInfo info = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);

        return info.IsName(StanceIdleState) || info.IsName(StanceForwardState)
            || info.IsName(StanceBackState) || info.IsName(StanceLeftState)
            || info.IsName(StanceRightState)
            || info.IsName(GuardStepLeftState) || info.IsName(GuardStepRightState);
    }

    // Avisa en la Console si algún nombre de estado no existe en el Animator.
    private void ValidateStates()
    {
        string[] names =
        {
            RollRunState, RollSlideState, KnockdownState, GetUpState,
            RollBackState, RollSideLeftState, RollSideRightState,
            AttackLightState, AttackLight2State, AttackLight3State, GuardState, GuardHitState,
            StanceIdleState, StanceForwardState, StanceBackState, StanceLeftState, StanceRightState,
            LocomotionState, DeathState
        };

        foreach (string stateName in names)
        {
            if (string.IsNullOrEmpty(stateName)) continue;
            if (!animator.HasState(0, Animator.StringToHash(stateName)))
            {
                Debug.LogWarning("PlayerAnimator: el Animator no tiene un estado llamado '" + stateName +
                                 "' en Base Layer. Revisa el nombre en la ventana Animator o en este componente.", this);
            }
        }
    }

    // Pose de pelea con la cámara fijada. Elige el estado según la dirección de movimiento
    // respecto a hacia dónde mira el personaje. Al soltar la cámara, vuelve a Locomotion.
    private void UpdateStance(Vector3 delta, float dt, float speed)
    {
        bool locked = player != null && player.IsLockedOn;

        // Escudo arriba sin cámara fijada: también se usa la pose de pelea (con los brazos de la capa del escudo).
        bool guardPose = !locked && guardUsesStancePose && guardLayerActive;
        bool useStance = locked || guardPose;

        // Si justo terminó un roll o un derribo, el código decide a dónde volver
        // (las flechas de salida del Animator ya no hacen falta).
        bool leftSpecialState = exitPending;
        exitPending = false;
        float fade = leftSpecialState ? exitFade : stanceCrossFade;

        if (!useStance)
        {
            // Sin cámara fijada: se regresa a Locomotion si venimos de un roll/derribo o de una pose de pelea.
            if (stance != StanceState.None || leftSpecialState || IsInStanceState())
            {
                stance = StanceState.None;

                // Se vuelve a Locomotion por nombre; si ese nombre no existe, al estado inicial del Animator.
                int locomotionHash = Animator.StringToHash(LocomotionState);
                if (!animator.HasState(0, locomotionHash)) locomotionHash = defaultStateHash;
                animator.CrossFadeInFixedTime(locomotionHash, fade, 0, 0f);
            }
            return;
        }

        // Si el Animator salió de la pose por su cuenta (por ejemplo al terminar un roll,
        // cuyo estado regresa a Locomotion), se vuelve a entrar a la pose de pelea.
        if (stance != StanceState.None && !IsInStanceState())
            stance = StanceState.None;

        // Justo al salir de un roll la velocidad medida aún es casi 0 aunque tengas la tecla presionada.
        // En ese momento se usa la dirección de las teclas para elegir la pose correcta desde el primer fotograma.
        Vector3 moveDir = delta / dt;
        bool useInput = false;
        if (leftSpecialState && speed < 0.3f)
        {
            Vector2 moveInput = GameInput.Move;
            float h = moveInput.x;
            float v = moveInput.y;
            Camera cam = Camera.main;
            if ((Mathf.Abs(h) > 0.1f || Mathf.Abs(v) > 0.1f) && cam != null)
            {
                Vector3 camF = cam.transform.forward; camF.y = 0f; camF.Normalize();
                Vector3 camR = cam.transform.right; camR.y = 0f; camR.Normalize();
                moveDir = (camF * v + camR * h).normalized;
                useInput = true;
            }
        }

        StanceState wanted;
        if (speed < 0.3f && !useInput)
        {
            wanted = StanceState.Idle;
        }
        else if (guardPose)
        {
            // Sin cámara fijada el cuerpo mira hacia donde caminas: siempre es "hacia adelante".
            wanted = StanceState.Forward;
        }
        else
        {
            // La dirección se mide respecto a la cámara (que mira al enemigo) y no al cuerpo,
            // porque tras un roll el cuerpo tarda en volver a mirar al enemigo.
            Vector3 local;
            Camera refCam = Camera.main;
            if (refCam != null)
            {
                Vector3 rf = refCam.transform.forward; rf.y = 0f; rf.Normalize();
                Vector3 rr = refCam.transform.right; rr.y = 0f; rr.Normalize();
                local = new Vector3(Vector3.Dot(moveDir, rr), 0f, Vector3.Dot(moveDir, rf));
            }
            else
            {
                local = transform.InverseTransformDirection(moveDir);
            }
            if (Mathf.Abs(local.z) >= Mathf.Abs(local.x))
                wanted = local.z >= 0f ? StanceState.Forward : StanceState.Back;
            else
                wanted = local.x >= 0f ? StanceState.Right : StanceState.Left;
        }

        // Con el escudo arriba, los pasos de lado usan sus propias animaciones (si existen en el Animator).
        bool sideStep = wanted == StanceState.Left || wanted == StanceState.Right;
        // Con el escudo arriba, los pasos de lado usan los estados GuardStepLeft/Right de la Base Layer (piernas);
        // la capa de torso (si existe) pone encima el torso y la cabeza de la pose de locked idle.
        int mode = ((guardLayerActive || sideStepLegsWithoutShield) && sideStep && hasGuardStepStates) ? 1 : 0;
        if (wanted == stance && mode == lastStanceMode) return;
        if (wanted != stance && stance != StanceState.None && Time.time - stanceChangedAt < stanceMinHold) return;

        stance = wanted;
        lastStanceMode = mode;
        stanceChangedAt = Time.time;

        string stateName;
        switch (wanted)
        {
            case StanceState.Forward: stateName = StanceForwardState; break;
            case StanceState.Back: stateName = StanceBackState; break;
            case StanceState.Left: stateName = mode == 1 ? GuardStepLeftState : StanceLeftState; break;
            case StanceState.Right: stateName = mode == 1 ? GuardStepRightState : StanceRightState; break;
            default: stateName = StanceIdleState; break;
        }

        animator.CrossFadeInFixedTime(stateName, fade, 0, 0f);
    }

    // La duración del roll la decide PlayerController (Roll Walk Duration / Roll Run Duration).
    // Se incluye el tiempo de recuperación: la animación se estira hasta que terminas de levantarte.
    private float MeasureRollClipSpeed()
    {
        float rollDuration = player != null ? player.CurrentRollDuration + player.RollRecoveryTime : 0.5f;
        return MeasureClipSpeed(rollDuration);
    }

    // Acelera o frena la animación del estado al que el Animator está pasando
    // para que dure exactamente targetDuration segundos.
    private readonly System.Collections.Generic.Dictionary<int, float> clipLengthCache =
        new System.Collections.Generic.Dictionary<int, float>();

    // Si se pasa stateName, la duración del clip se mide una vez y se guarda: así la velocidad
    // siempre es la misma aunque el Animator venga de otra transición al empezar el golpe.
    /// <summary>Duración (s) del clip del golpe del combo, ya medida. 0 si aún no se ha reproducido.</summary>
    public float GetAttackClipLength(int step)
    {
        string name = step == 1 ? AttackLight2State : step == 2 ? AttackLight3State : AttackLightState;
        if (animator != null && !animator.HasState(0, Animator.StringToHash(name))) name = AttackLightState;
        return clipLengthCache.TryGetValue(Animator.StringToHash(name), out float len) ? len : 0f;
    }

    private float MeasureClipSpeed(float targetDuration, string stateName = null, float maxSpeed = 3f)
    {
        if (targetDuration <= 0.01f) return 1f;

        // La duración que reporta el Animator depende de animator.speed (escudo, caminar, etc.).
        // Se mide siempre con velocidad 1 para que el resultado no cambie según lo que hacías antes.
        float previousSpeed = animator.speed;
        animator.speed = 1f;
        animator.Update(0f); // aplica el cambio de estado ahora mismo para poder leerlo
        AnimatorStateInfo info = animator.IsInTransition(0)
            ? animator.GetNextAnimatorStateInfo(0)
            : animator.GetCurrentAnimatorStateInfo(0);
        animator.speed = previousSpeed;

        float length = Mathf.Abs(info.length);
        bool valid = length > 0.01f && !float.IsInfinity(length);

        if (!string.IsNullOrEmpty(stateName))
        {
            int hash = Animator.StringToHash(stateName);
            if (valid && info.shortNameHash == hash)
                clipLengthCache[hash] = length;          // lectura confiable: se guarda
            else if (clipLengthCache.TryGetValue(hash, out float cached))
                length = cached;                          // lectura dudosa: usa la guardada
            else
                valid = false;
            if (clipLengthCache.ContainsKey(hash)) valid = clipLengthCache[hash] > 0.01f;
            if (valid && clipLengthCache.TryGetValue(hash, out float c2)) length = c2;
        }

        if (!valid || length <= 0.01f) return 1f;
        return Mathf.Clamp(length / targetDuration, 0.5f, maxSpeed);
    }

    private float PlaybackSpeed(float speed)
    {
        // Entre la velocidad de caminar y la de correr, la animación pasa poco a poco de una a otra.
        float t = Mathf.InverseLerp(walkSpeedReference, runSpeedReference, speed);
        return Mathf.Lerp(walkAnimSpeed, runAnimSpeed, t);
    }
}