using UnityEngine;

/// <summary>
/// Base de movimiento estilo soulslike: caminar/correr, esquiva (roll) con i-frames
/// y sistema de stamina. Requiere un CharacterController en el objeto.
/// Los controles los lee GameInput (teclado y mando).
/// </summary>
[RequireComponent(typeof(CharacterController))]
public class PlayerController : MonoBehaviour
{
    [Header("Movimiento")]
    [SerializeField] private float walkSpeed = 3f;
    [SerializeField] private float runSpeed = 6f;
    [SerializeField] private float rotationSpeed = 12f;
    [SerializeField] private float gravity = -20f;
    [Tooltip("Qué tan rápido alcanza la velocidad (más alto = más brusco).")]
    [SerializeField] private float acceleration = 25f;
    [Tooltip("Qué tan rápido frena al soltar el stick o las teclas.")]
    [SerializeField] private float deceleration = 30f;
    [Tooltip("Si está desmarcado, no puedes correr mientras la cámara está fijada a un enemigo.")]
    [SerializeField] private bool runWhileLockedOn = false;

    [Header("Teclado")]
    [SerializeField] private KeyCode rollKeyboard = KeyCode.V;
    [SerializeField] private KeyCode jumpKey = KeyCode.Space;
    [SerializeField] private KeyCode runKey = KeyCode.LeftShift;

    // Un roll se define con dos números: cuántos metros recorre y cuánto dura (la animación se ajusta a esa duración).
    [System.Serializable]
    public class RollSettings
    {
        [Tooltip("Metros que recorre durante el roll.")]
        public float distance = 6f;
        [Tooltip("Segundos que dura. Menos = roll y animación más rápidos.")]
        public float duration = 0.5f;
    }

    [Header("Salto (Espacio / A)")]
    [Tooltip("Altura del salto parado o caminando, en metros. El tiempo en el aire sale de esta altura y de la gravedad, y la animación se ajusta a ese tiempo.")]
    [SerializeField] private float jumpHeight = 1.2f;
    [Tooltip("Altura del salto corriendo, en metros.")]
    [SerializeField] private float jumpRunHeight = 1.2f;
    [SerializeField] private float jumpStaminaCost = 10f;
    [Tooltip("Mantiene este porcentaje de tu velocidad al saltar corriendo (1 = igual, 0.5 = la mitad).")]
    [SerializeField, Range(0f, 1f)] private float jumpRunMomentum = 1f;
    [Tooltip("Velocidad en el aire del salto corriendo, como múltiplo de tu velocidad de correr. 1 = igual, 1.6 = llega 60% más lejos, 2 = el doble.")]
    [SerializeField, Min(0.1f)] private float jumpRunAirSpeed = 1.6f;

    [Header("Roll corriendo")]
    [SerializeField] private RollSettings rollRun = new RollSettings { distance = 7f, duration = 0.5f };
    [Tooltip("Probabilidad (0 a 1) de que el roll corriendo sea el deslizado en vez del roll normal. 0 = nunca, 1 = siempre.")]
    [SerializeField, Range(0f, 1f)] private float slideChance = 0.5f;
    [SerializeField] private RollSettings rollSlide = new RollSettings { distance = 6.8f, duration = 0.6f };
    [Tooltip("Velocidad mínima para que cuente como 'venías corriendo'.")]
    [SerializeField] private float rollRunThreshold = 4.5f;

    [Header("Roll caminando / quieto")]
    [SerializeField] private RollSettings rollWalk = new RollSettings { distance = 6.6f, duration = 0.7f };
    [Tooltip("Tiempo después del roll en que te levantas: avanzas más lento, sin correr ni esquivar.")]
    [SerializeField] private float rollWalkRecovery = 0.3f;

    [Header("Roll con la cámara fijada")]
    [Tooltip("Roll hacia adelante.")]
    [SerializeField] private RollSettings rollLocked = new RollSettings { distance = 3.3f, duration = 0.5f };
    [Tooltip("Sin dirección (o hacia atrás): salto hacia atrás.")]
    [SerializeField] private RollSettings rollBack = new RollSettings { distance = 3.4f, duration = 0.45f };
    [Tooltip("Hacia los lados.")]
    [SerializeField] private RollSettings rollSide = new RollSettings { distance = 4f, duration = 0.6f };
    [Tooltip("Tiempo de levantarse después de cualquier roll con la cámara fijada.")]
    [SerializeField] private float lockedRollRecovery = 0.15f;

    [Header("Roll (todos)")]
    [Tooltip("Forma de la velocidad durante el roll: izquierda = inicio, derecha = final. No cambia la distancia total, solo cómo se reparte.")]
    [SerializeField]
    private AnimationCurve rollSpeedCurve = new AnimationCurve(
        new Keyframe(0f, 1.4f), new Keyframe(1f, 0.5f));
    [Tooltip("Segundos de invulnerabilidad al inicio del roll.")]
    [SerializeField] private float invulnerableTime = 0.25f;
    [SerializeField] private float rollStaminaCost = 20f;

    // Ajustes internos de la salida del roll (ya no se muestran en el Inspector).
    private const float RecoverySpeedMultiplier = 0.35f; // velocidad al empezar a levantarte del roll de caminar
    private const float ExitAcceleration = 6f;           // aceleración suave después del roll de caminar
    private const float ExitAccelTime = 0.6f;
    private const float ExitTurnSpeed = 720f;            // qué tan rápido gira el impulso hacia donde apuntas

    [Header("Derribo (Embestida y Barrido del jefe)")]
    [Tooltip("Fase 1 del derribo: cuánto dura la animación de caer y quedarte en el suelo (hasta que empieza a levantarse). La animación se ajusta a este tiempo.")]
    [SerializeField] private float knockdownDuration = 1.0f;
    [Tooltip("Fase 2 del derribo: cuánto dura la animación de levantarse. La animación se ajusta a este tiempo.")]
    [SerializeField] private float getUpDuration = 1.0f;
    [Tooltip("Tiempo extra bloqueado DESPUÉS de que termina la animación de levantarse, mientras el Animator regresa a la normalidad. Iguala o supera la Transition Duration de la flecha GetUp > Locomotion (0.25).")]
    [SerializeField] private float getUpExitLock = 0.3f;
    [Tooltip("Si está marcado, eres invulnerable también mientras te levantas. Desmárcalo para que el jefe pueda golpearte en ese momento.")]
    [SerializeField] private bool getUpInvulnerable = true;
    [Tooltip("Cuántos metros te lanza hacia atrás al derribarte (si no hay una pared en medio).")]
    [SerializeField] private float knockbackDistance = 3.5f;
    [Tooltip("En cuánto tiempo recorres esa distancia. Debe cubrir la parte de la animación en que sales volando, antes de caer al suelo.")]
    [SerializeField] private float knockbackTime = 0.7f;
    [Tooltip("Gira al personaje hacia el jefe al ser derribado (para animaciones de caer de espaldas). Desmárcalo si tu animación cae hacia adelante.")]
    [SerializeField] private bool knockdownFaceAttacker = true;

    [Header("Derribo del Zarpazo (animación distinta)")]
    [Tooltip("Cuánto dura la animación de caer del Zarpazo.")]
    [SerializeField] private float zarpazoKnockdownDuration = 1.0f;
    [Tooltip("Cuánto dura la animación de levantarse después del Zarpazo.")]
    [SerializeField] private float zarpazoGetUpDuration = 1.0f;
    [Tooltip("Marcado: el desplazamiento lo hace la propia animación del Zarpazo (hace falta RootMotionRelay en el modelo) y se ignoran Distance y Time de abajo. Desmarcado: te lanza el código.")]
    [SerializeField] private bool zarpazoUseClipMotion = true;
    [Tooltip("Multiplica el desplazamiento que trae la animación. 1 = como viene en el clip, 1.5 = un 50% más lejos, 0.5 = la mitad.")]
    [SerializeField, Min(0f)] private float zarpazoClipMotionScale = 1.5f;
    [SerializeField] private float zarpazoKnockbackDistance = 2.5f;
    [SerializeField] private float zarpazoKnockbackTime = 0.6f;
    [Tooltip("Gira al personaje hacia el jefe al caer por el Zarpazo. Desmárcalo si esa animación cae hacia adelante o de lado.")]
    [SerializeField] private bool zarpazoFaceAttacker = true;

    [Header("Stamina")]
    [SerializeField] private float maxStamina = 100f;
    [SerializeField] private float staminaRegenPerSecond = 25f;
    [SerializeField] private float staminaRegenDelay = 1f;
    [SerializeField] private float runStaminaPerSecond = 10f;

    [Header("Referencias")]
    [SerializeField] private Transform cameraTransform;
    [SerializeField] private ThirdPersonCamera thirdPersonCamera;

    private CharacterController controller;
    private Health health;
    private Vector3 verticalVelocity;
    private LockedRollKind lockedRollKind = LockedRollKind.None;
    private Vector3 currentVelocity; // velocidad horizontal suavizada
    private Vector3 rollDirection;
    private float currentRollDistance;
    private float curveIntegral = 1f;
    private float currentRollDuration = 0.5f;
    private float recoveryTimer;
    private float exitAccelTimer;
    private float currentRecoveryTime;
    private bool rollWasRun;
    private bool rollIsAlt;
    private float rollTimer;
    private float regenTimer;
    private float knockdownTimer;
    private Vector3 knockbackDirection;
    private float knockbackElapsed;
    private bool actionLocked;

    public float Stamina { get; private set; }
    public float MaxStamina => maxStamina;
    public bool IsRolling => rollTimer > 0f;
    public bool IsInvulnerable => rollTimer > currentRollDuration - invulnerableTime;

    // Duración del roll en curso (la lee PlayerAnimator para ajustar la animación).
    public float CurrentRollDuration => currentRollDuration;

    // Qué roll se eligió (lo lee PlayerAnimator para reproducir la animación correcta).
    public bool CurrentRollIsRun => rollWasRun;
    public bool CurrentRollIsAlt => rollIsAlt;

    // Con la cámara fijada el roll puede ser hacia atrás o de lado (lo lee PlayerAnimator).
    public enum LockedRollKind { None, Back, Left, Right }
    public LockedRollKind CurrentLockedRoll => lockedRollKind;

    // Fase en que te levantas después de rodar (la lee PlayerAnimator).
    public bool IsRollRecovering => recoveryTimer > 0f;
    public float RollRecoveryTime => currentRecoveryTime;

    // Derribado por el jefe: no puedes moverte, atacar, guardar ni curarte hasta levantarte.
    public bool IsKnockedDown => knockdownTimer > 0f;
    public bool IsGettingUp => knockdownTimer > 0f && knockdownTimer <= KdGetUp + getUpExitLock; // fase 2: levantándote
    public float KnockdownDuration => KdFall;

    // Tipo de derribo (lo lee PlayerAnimator para elegir la animación).
    public enum KnockdownKind { Standard, Zarpazo }
    public KnockdownKind CurrentKnockdownKind => knockdownKind;

    // El derribo del Zarpazo se mueve con el desplazamiento de la animación (lo lee RootMotionRelay).
    public bool UsesClipMotion => IsLandRolling || (IsKnockedDown && knockdownKind == KnockdownKind.Zarpazo && zarpazoUseClipMotion);
    public float ClipMotionScale => IsLandRolling ? LandRollMotionScale : zarpazoClipMotionScale;
    private KnockdownKind knockdownKind = KnockdownKind.Standard;

    private float KdFall => knockdownKind == KnockdownKind.Zarpazo ? zarpazoKnockdownDuration : knockdownDuration;
    private float KdGetUp => knockdownKind == KnockdownKind.Zarpazo ? zarpazoGetUpDuration : getUpDuration;
    private float KdDistance => knockdownKind == KnockdownKind.Zarpazo ? zarpazoKnockbackDistance : knockbackDistance;
    private float KdTime => knockdownKind == KnockdownKind.Zarpazo ? zarpazoKnockbackTime : knockbackTime;
    private bool KdFaceAttacker => knockdownKind == KnockdownKind.Zarpazo ? zarpazoFaceAttacker : knockdownFaceAttacker;

    // La cámara está fijada a un enemigo (lo lee PlayerAnimator para el caminar de lado).
    public bool IsLockedOn => thirdPersonCamera != null && thirdPersonCamera.IsLockedOn;
    public float GetUpDuration => KdGetUp;

    // Lo activa PlayerCombat mientras ataca: bloquea movimiento y esquiva.
    // También cuenta como bloqueado mientras estás derribado.
    public bool ActionLocked
    {
        get => actionLocked || IsKnockedDown || IsStunned || IsLandRolling;
        set => actionLocked = value;
    }

    /// <summary>Roach está haciendo el ataque especial (contraataque tras un parry). PlayerRiposte lo mueve; aquí no hay caminar ni gravedad, y no recibe daño.</summary>
    public bool IsSpecialAttacking { get; set; }
    /// <summary>Duración (s) del ataque especial en curso. La lee PlayerAnimator para ajustar la animación.</summary>
    public float SpecialDuration { get; set; } = 3f;

    // Aturdido un momento (por ejemplo al bloquear un golpe con el escudo): sin moverte, atacar ni guardar.
    private float stunUntil;
    public bool IsStunned => Time.time < stunUntil;
    public void StartStun(float duration)
    {
        stunUntil = Mathf.Max(stunUntil, Time.time + duration);
    }

    /// <summary>Lo llama BossAI al derribarte. fromPosition = de dónde viene el golpe.</summary>
    public void StartKnockdown(Vector3 fromPosition, KnockdownKind kind = KnockdownKind.Standard)
    {
        if (IsKnockedDown || (health != null && health.IsDead)) return;
        knockdownKind = kind;

        IsJumping = false;
        IsFreeFalling = false;
        IsLandRolling = false;
        IsClimbing = false; // un derribo te suelta de la pared

        // Cancela cualquier roll o recuperación en curso.
        rollTimer = 0f;
        recoveryTimer = 0f;
        currentVelocity = Vector3.zero;

        Vector3 away = transform.position - fromPosition;
        away.y = 0f;
        if (away.sqrMagnitude < 0.01f) away = -transform.forward;
        away.Normalize();

        knockbackDirection = away;
        knockbackElapsed = 0f;
        if (KdFaceAttacker) transform.rotation = Quaternion.LookRotation(-away);

        knockdownTimer = KdFall + KdGetUp + getUpExitLock; // caer + levantarse + regresar a la normalidad
        regenTimer = staminaRegenDelay;
    }

    // Caída larga (la controla PlayerFall; las lee PlayerAnimator).
    /// <summary>Lleva mucho tiempo en el aire: animación de caída libre.</summary>
    public bool IsFreeFalling { get; set; }
    /// <summary>Rodada al aterrizar: avanza con el clip y no se puede controlar.</summary>
    public bool IsLandRolling { get; private set; }
    public float FreeFallAnimSpeed { get; set; } = 1f;
    public float LandRollAnimSpeed { get; private set; } = 1f;
    public float LandRollMotionScale { get; private set; } = 1f;
    /// <summary>El Animator tiene los estados FreeFall / LandRoll (lo pone PlayerAnimator).</summary>
    public bool FreeFallAvailable { get; set; }
    public bool LandRollAvailable { get; set; }

    public void BeginLandRoll(float animSpeed, float motionScale)
    {
        IsLandRolling = true;
        LandRollAnimSpeed = animSpeed;
        LandRollMotionScale = motionScale;
        currentVelocity = Vector3.zero;
        verticalVelocity = new Vector3(0f, -2f, 0f);
    }

    public void EndLandRoll()
    {
        IsLandRolling = false;
        currentVelocity = Vector3.zero;
    }

    // Escalar: lo controla PlayerClimb. Mientras escalas, este script no mueve al personaje.
    public bool IsClimbing { get; private set; }
    public float ClimbInput { get; set; } // 0 = quieto en la pared, 1 = subiendo a toda velocidad

    /// <summary>La animación de escalar solo empieza cuando esto es true (PlayerClimb lo activa ya subido al piso).</summary>
    public bool ClimbPoseReady { get; set; }

    /// <summary>Está subiendo a la parte de arriba de la pared (la animación "Mantle"). Lo pone PlayerClimb.</summary>
    public bool IsMantling { get; set; }
    /// <summary>El Animator tiene un estado "Mantle". Lo pone PlayerAnimator.</summary>
    public bool MantleClipAvailable { get; set; }
    /// <summary>Velocidad con la que se reproduce la animación de subir. Lo pone PlayerClimb.</summary>
    public float MantleAnimSpeed { get; set; } = 1f;

    public void BeginClimb()
    {
        IsClimbing = true;
        IsMantling = false;
        ClimbPoseReady = false;
        IsJumping = false;
        verticalVelocity = Vector3.zero;
        currentVelocity = Vector3.zero;
    }

    public void EndClimb()
    {
        IsClimbing = false;
        IsMantling = false;
        ClimbPoseReady = false;
        verticalVelocity = Vector3.zero;
        currentVelocity = Vector3.zero;
    }

    // Salto: lo lee PlayerAnimator.
    public bool IsJumping { get; private set; }
    public int JumpSerial { get; private set; }
    public bool JumpIsRun { get; private set; }
    /// <summary>Tiempo que dura el salto en el aire (segundos), calculado con la altura y la gravedad.</summary>
    public float JumpAirTime => 2f * Mathf.Sqrt(2f * currentJumpHeight * Mathf.Abs(gravity)) / Mathf.Abs(gravity);
    private float currentJumpHeight = 1.2f;
    private float jumpStartTime;

    // Lo usa PlayerHealing mientras bebe: más lento, sin correr, sin esquivar ni atacar.
    public bool IsDrinking { get; set; }

    // Lo usa PlayerShield mientras el escudo está arriba.
    public bool IsGuarding { get; set; }
    public float SpeedMultiplier { get; set; } = 1f;

    // Gasta stamina si alcanza. Reinicia el retraso de regeneración.
    public bool TryConsumeStamina(float amount)
    {
        if (Stamina < amount) return false;

        if (TutorialPrompt.FreeStamina) return true; // tutorial: no gasta
        Stamina -= amount;
        regenTimer = staminaRegenDelay;
        return true;
    }

    private PlayerArmament armament;

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
        armament = GetComponent<PlayerArmament>();
        Stamina = maxStamina;

        // Promedio de la curva: sirve para que la distancia del roll sea exactamente la que pones.
        float sum = 0f;
        const int samples = 32;
        for (int i = 0; i < samples; i++) sum += Mathf.Max(0f, rollSpeedCurve.Evaluate((i + 0.5f) / samples));
        curveIntegral = Mathf.Max(0.01f, sum / samples);

        if (cameraTransform == null && Camera.main != null)
            cameraTransform = Camera.main.transform;
    }

    private void Update()
    {
        Vector3 input = GetCameraRelativeInput();

        if (knockdownTimer > 0f) knockdownTimer -= Time.deltaTime;

        // Invulnerable en los i-frames del roll y mientras estás derribado (y levantándote, si así lo eliges).
        bool downInvulnerable = IsKnockedDown && (!IsGettingUp || getUpInvulnerable);
        if (health != null) health.Invulnerable = IsInvulnerable || downInvulnerable || IsSpecialAttacking || IsLandRolling;
        bool dead = health != null && health.IsDead;

        if (!IsRolling && recoveryTimer > 0f) recoveryTimer -= Time.deltaTime;
        if (exitAccelTimer > 0f) exitAccelTimer -= Time.deltaTime;

        if ((IsClimbing || IsSpecialAttacking) && !dead)
        {
            // PlayerClimb / PlayerRiposte mueven al personaje: aquí no hay caminar, gravedad ni roll.
            if (IsSpecialAttacking) { verticalVelocity = Vector3.zero; currentVelocity = Vector3.zero; }
            HandleStaminaRegen();
            return;
        }

        if (IsKnockedDown)
        {
            HandleKnockdown();
        }
        else if (IsRolling)
        {
            currentVelocity = Vector3.zero;
            HandleRoll();
        }
        else if (!ActionLocked && !dead)
        {
            TryStartRoll(input);
            TryStartJump();
            HandleMovement(input);
        }
        else
        {
            // Atacando o muerto: se frena con suavidad en vez de cortarse en seco.
            currentVelocity = Vector3.MoveTowards(currentVelocity, Vector3.zero, deceleration * Time.deltaTime);
            if (currentVelocity.sqrMagnitude > 0.0001f) controller.Move(currentVelocity * Time.deltaTime);
        }

        ApplyGravity();
        HandleStaminaRegen();
    }

    // Derribado: sales lanzado hacia atrás. Arrancas rápido y frenas poco a poco hasta
    // recorrer exactamente knockbackDistance metros en knockbackTime segundos.
    private void HandleKnockdown()
    {
        currentVelocity = Vector3.zero;

        // Con el desplazamiento de la animación, el código no te lanza.
        if (UsesClipMotion) return;

        float time = Mathf.Max(KdTime, 0.05f);
        if (knockbackElapsed >= time) return;

        float t = knockbackElapsed / time;                 // 0 al inicio, 1 al final
        float startSpeed = 2f * KdDistance / time;         // la velocidad baja linealmente hasta 0
        float speed = startSpeed * (1f - t);

        controller.Move(knockbackDirection * speed * Time.deltaTime);
        knockbackElapsed += Time.deltaTime;
    }

    // Dirección de input relativa a la cámara, sobre el plano horizontal.
    private Vector3 GetCameraRelativeInput()
    {
        Vector2 move = GameInput.Move;
        float h = move.x;
        float v = move.y;

        Vector3 forward = cameraTransform.forward;
        Vector3 right = cameraTransform.right;
        forward.y = 0f;
        right.y = 0f;

        return (forward.normalized * v + right.normalized * h).normalized;
    }

    private void HandleMovement(Vector3 input)
    {
        bool locked = thirdPersonCamera != null && thirdPersonCamera.IsLockedOn;
        if (locked) FaceLockedTarget();

        bool hasInput = input.sqrMagnitude >= 0.01f;
        Vector3 targetVelocity = Vector3.zero;

        if (hasInput)
        {
            bool recovering = recoveryTimer > 0f;
            // Después de un roll corriendo se puede seguir corriendo sin frenar (la recuperación solo frena al roll de caminar).
            bool wantsRun = (Input.GetKey(runKey) || GameInput.RunHeld) && Stamina > 0f && !IsDrinking && !IsGuarding && (!recovering || rollWasRun)
                            && (!locked || runWhileLockedOn);
            // En un salto corriendo se mantiene la velocidad de correr (aunque sueltes Shift) y se multiplica por Jump Run Air Speed.
            bool airRun = IsJumping && JumpIsRun;
            float speed = ((wantsRun || airRun) ? runSpeed : walkSpeed) * SpeedMultiplier;
            if (airRun) speed *= jumpRunAirSpeed;

            // Al levantarte del roll avanzas más lento y la velocidad vuelve poco a poco a la normal.
            if (recovering && !rollWasRun)
            {
                float progress = 1f - Mathf.Clamp01(recoveryTimer / Mathf.Max(currentRecoveryTime, 0.01f));
                speed *= Mathf.Lerp(RecoverySpeedMultiplier, 1f, progress);
            }
            targetVelocity = input * speed;

            if (wantsRun)
            {
                if (!TutorialPrompt.FreeStamina)
                {
                    Stamina = Mathf.Max(0f, Stamina - runStaminaPerSecond * Time.deltaTime);
                    regenTimer = staminaRegenDelay;
                }
            }

            // Sin lock-on el personaje mira hacia donde camina; con lock-on sigue mirando al enemigo (strafe).
            if (!locked)
            {
                Quaternion targetRot = Quaternion.LookRotation(input);
                transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
            }
        }

        // Acelera al empezar y frena al soltar, en lugar de saltar de 0 a la velocidad máxima.
        float rate = hasInput ? acceleration : deceleration;
        if (hasInput && exitAccelTimer > 0f && !rollWasRun) rate = Mathf.Min(rate, ExitAcceleration);
        if (hasInput && exitAccelTimer > 0f && currentVelocity.sqrMagnitude > 0.01f && targetVelocity.sqrMagnitude > 0.01f)
        {
            // Justo después del roll la velocidad cambia de módulo suavemente, pero la DIRECCIÓN gira
            // rápido hacia donde apuntas, para que no patine hacia donde ibas antes de mover la cámara.
            float mag = Mathf.MoveTowards(currentVelocity.magnitude, targetVelocity.magnitude, rate * Time.deltaTime);
            Vector3 dir = Vector3.RotateTowards(currentVelocity.normalized, targetVelocity.normalized,
                ExitTurnSpeed * Mathf.Deg2Rad * Time.deltaTime, 0f);
            currentVelocity = dir * mag;
        }
        else
        {
            currentVelocity = Vector3.MoveTowards(currentVelocity, targetVelocity, rate * Time.deltaTime);
        }

        if (currentVelocity.sqrMagnitude > 0.0001f)
            controller.Move(currentVelocity * Time.deltaTime);
    }

    private void FaceLockedTarget()
    {
        Vector3 toTarget = thirdPersonCamera.LockedAimPosition - transform.position;
        toTarget.y = 0f;
        if (toTarget.sqrMagnitude < 0.01f) return;

        Quaternion targetRot = Quaternion.LookRotation(toTarget);
        transform.rotation = Quaternion.Slerp(transform.rotation, targetRot, rotationSpeed * Time.deltaTime);
    }

    private void TryStartJump()
    {
        if (IsRolling || IsJumping || IsDrinking || IsGuarding) return;
        if (armament != null && armament.IsDrawing) return;
        if (!GameInput.JumpDown(jumpKey)) return;
        if (!controller.isGrounded) return;
        if (!TryConsumeStamina(jumpStaminaCost)) return;

        JumpIsRun = currentVelocity.magnitude >= rollRunThreshold;
        if (JumpIsRun) currentVelocity *= jumpRunMomentum;

        currentJumpHeight = JumpIsRun ? jumpRunHeight : jumpHeight;
        verticalVelocity.y = Mathf.Sqrt(2f * currentJumpHeight * Mathf.Abs(gravity));
        IsJumping = true;
        jumpStartTime = Time.time;
        JumpSerial++;
    }

    private void TryStartRoll(Vector3 input)
    {
        if (IsJumping) return; // no se esquiva en el aire
        if (armament != null && armament.IsDrawing) return; // no se esquiva mientras sacas las armas
        if (!GameInput.RollDown(rollKeyboard)) return;
        if (IsDrinking) return;
        if (recoveryTimer > 0f) return; // no se puede encadenar otro roll mientras te levantas
        if (Stamina < rollStaminaCost) return;

        // Qué roll toca: corriendo (normal o deslizado), con la cámara fijada o caminando.
        bool lockedOn = thirdPersonCamera != null && thirdPersonCamera.IsLockedOn;
        bool wasRunning = !lockedOn && currentVelocity.magnitude >= rollRunThreshold;
        rollWasRun = wasRunning;
        rollIsAlt = wasRunning && Random.value < slideChance;

        RollSettings pick = rollIsAlt ? rollSlide : wasRunning ? rollRun : lockedOn ? rollLocked : rollWalk;
        currentRollDistance = pick.distance;
        currentRollDuration = pick.duration;
        currentRecoveryTime = wasRunning ? 0f : (lockedOn ? lockedRollRecovery : rollWalkRecovery);

        lockedRollKind = LockedRollKind.None;

        // Con la cámara fijada: hacia atrás (sin dirección o con S) o de lado (A o D).
        // El personaje sigue mirando al enemigo mientras esquiva.
        Vector3 lockedRollDirection = Vector3.zero;
        if (lockedOn)
        {
            Vector3 toTarget = thirdPersonCamera.LockedAimPosition - transform.position;
            toTarget.y = 0f;
            toTarget = toTarget.sqrMagnitude > 0.01f ? toTarget.normalized : transform.forward;
            Vector3 right = Vector3.Cross(Vector3.up, toTarget);

            float lz = Vector3.Dot(input, toTarget);
            float lx = Vector3.Dot(input, right);

            if (input.sqrMagnitude < 0.01f || (lz < 0f && Mathf.Abs(lz) >= Mathf.Abs(lx)))
            {
                lockedRollKind = LockedRollKind.Back;
                lockedRollDirection = -toTarget;
                currentRollDistance = rollBack.distance;
                currentRollDuration = rollBack.duration;
            }
            else if (Mathf.Abs(lx) > Mathf.Abs(lz))
            {
                lockedRollKind = lx > 0f ? LockedRollKind.Right : LockedRollKind.Left;
                lockedRollDirection = lx > 0f ? right : -right;
                currentRollDistance = rollSide.distance;
                currentRollDuration = rollSide.duration;
            }

            if (lockedRollKind != LockedRollKind.None)
            {
                currentRecoveryTime = lockedRollRecovery;
                rollWasRun = false;
                rollIsAlt = false;
            }
        }

        if (!TutorialPrompt.FreeStamina)
        {
            Stamina -= rollStaminaCost;
            regenTimer = staminaRegenDelay;
        }
        rollTimer = currentRollDuration;

        if (lockedRollKind != LockedRollKind.None)
        {
            rollDirection = lockedRollDirection;
            return; // no se gira el cuerpo: sigue mirando al enemigo
        }

        // Si no hay input, esquiva hacia donde mira el personaje.
        rollDirection = input.sqrMagnitude > 0.01f ? input : transform.forward;
        transform.rotation = Quaternion.LookRotation(rollDirection);
    }

    private void HandleRoll()
    {
        rollTimer -= Time.deltaTime;

        float progress = 1f - Mathf.Clamp01(rollTimer / Mathf.Max(currentRollDuration, 0.01f));
        float baseSpeed = currentRollDistance / Mathf.Max(currentRollDuration, 0.01f);
        float speed = baseSpeed * Mathf.Max(0f, rollSpeedCurve.Evaluate(progress)) / curveIntegral;
        controller.Move(rollDirection * speed * Time.deltaTime);

        if (rollTimer <= 0f)
        {
            recoveryTimer = currentRecoveryTime; // empieza a levantarse (0 = sin recuperación)
            exitAccelTimer = ExitAccelTime;  // la velocidad cambia suave después del roll

            // Si el roll fue corriendo, sigues con parte del impulso en vez de frenar en seco.
            if (rollWasRun)
            {
                // Si sigues manteniendo correr, sales del roll ya a velocidad de correr (sin frenazo).
                bool keepRunning = Input.GetKey(runKey) || GameInput.RunHeld;
                currentVelocity = rollDirection * (keepRunning ? runSpeed * SpeedMultiplier : Mathf.Min(speed, runSpeed));
            }
        }
    }

    private void ApplyGravity()
    {
        // El salto termina al tocar el suelo (después de un momento, para no cortarlo al despegar).
        if (IsJumping && Time.time > jumpStartTime + 0.15f && controller.isGrounded) IsJumping = false;

        if (controller.isGrounded && verticalVelocity.y < 0f)
            verticalVelocity.y = -2f;

        verticalVelocity.y += gravity * Time.deltaTime;
        controller.Move(verticalVelocity * Time.deltaTime);
    }

    private void HandleStaminaRegen()
    {
        if (IsRolling || IsGuarding) return;

        if (regenTimer > 0f)
        {
            regenTimer -= Time.deltaTime;
            return;
        }

        Stamina = Mathf.Min(maxStamina, Stamina + staminaRegenPerSecond * Time.deltaTime);
    }
}