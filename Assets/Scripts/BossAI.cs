using System.Collections;
using System.Collections.Generic;
using UnityEngine;

/// <summary>
/// Forma de la zona de daño de cada ataque.
/// TipSphere = Zarpazo (esfera donde cae la punta de la espada, al frente del boss)
/// Fan       = Barrido (abanico ancho frente al boss)
/// Ring      = Pisotón (círculo alrededor del boss, el boss salta)
/// Charge    = Embestida (el boss avanza en línea recta hasta una zona marcada en el piso)
/// </summary>
public enum AttackShape { TipSphere, Fan, Ring, Charge }

/// <summary>
/// Datos de un ataque del boss. Se editan desde el Inspector.
/// </summary>
[System.Serializable]
public class BossAttack
{
    public string name = "Zarpazo";
    public AttackShape shape = AttackShape.TipSphere;
    public float damage = 25f;

    [Header("Animación (opcional)")]
    [Tooltip("Nombre del estado del Animator para este ataque. Vacío = el estado normal del zarpazo (Attack). Úsalo para el zarpazo con salto.")]
    public string animationState = "";

    [Tooltip("Frames de la animación en los que sale polvo EXTRA (además del polvo del golpe). Ejemplo: 160. Vacío = ninguno.")]
    public int[] extraDustFrames = new int[0];
    [Tooltip("Fps del clip, para convertir los frames de arriba a segundos.")]
    public float clipFps = 60f;

    [Tooltip("Marcado: mientras dura la ventana de golpe (Active) sale polvo siguiendo la punta de la espada, en curva, en vez de una sola nube al final. Pensado para el Barrido.")]
    public bool dustTrail = false;

    [Header("Espada clavada (opcional, Zarpazo)")]
    [Tooltip("Frame (del clip original) en que la espada se clava y se queda quieta en el piso. 0 = no se clava. Necesita llenar 'Phase 2 Stuck Parts' en Boss AI.")]
    public int plantSwordFrame = 0;
    [Tooltip("Frame en que la saca y vuelve a la mano.")]
    public int pullSwordFrame = 0;
    [Tooltip("Frames totales del clip (ya recortado). El código reparte el ataque en proporción: no depende de la velocidad de la animación.")]
    public int plantClipFrames = 250;
    [Tooltip("Metros que se hunde al clavarse. 0 = se queda donde la animación la deja.")]
    public float plantSinkOffset = 0f;

    [Header("Cuándo se usa (distancia al jugador)")]
    public float minRange = 3f;
    public float maxRange = 7f;
    [Min(0.01f)] public float weight = 1f; // probabilidad relativa

    [Header("Tiempos (segundos)")]
    public float windup = 0.7f;    // aviso: el jugador puede esquivar
    public float active = 0.25f;   // ventana en la que sí daña
    public float recovery = 0.9f;  // el boss queda expuesto

    [Header("Zona de golpe")]
    public float reach = 2f;       // Fan: alcance del abanico. Charge: qué tan adelante está el círculo de daño
    public float radius = 1.2f;    // grosor de la zona de daño

    [Header("Solo TipSphere (Zarpazo)")]
    public float stepDistance = 5f; // cuánto avanza el boss mientras da el zarpazo (para alcanzarte a distancia larga)

    [Header("Solo Fan (Barrido)")]
    [Range(30f, 360f)] public float arcAngle = 150f; // apertura del abanico en grados

    [Header("Solo Charge (Embestida)")]
    public float lungeDistance = 22f; // cuánto avanza el boss (la zona marcada en el piso)
    [Tooltip("Marcado: el boss avanza lo que se desplaza el clip (se necesita que el clip NO tenga Bake Into Pose en Position XZ). Lunge Distance y Charge Extra Distance se ignoran. La velocidad la da la duración del ataque.")]
    public bool useAnimationMotion = false;
    [Header("Giro al terminar (opcional, Embestida)")]
    [Tooltip("Estado del Animator con el giro de 180° que se reproduce al terminar el ataque (por ejemplo TurnAround). Vacío = sin giro.")]
    public string turnAroundState = "";
    [Tooltip("Frames del clip del giro.")]
    public int turnClipFrames = 132;
    public float turnClipFps = 60f;
    [Tooltip("Con Use Animation Motion: solo usa el avance hacia adelante del clip y descarta el desvío lateral (para que corra recto).")]
    public bool straightAnimationMotion = true;
}

/// <summary>
/// IA de boss con máquina de estados: Idle, Chase, Attack, PhaseChange, Staggered y Dead.
/// Requiere CharacterController y Health en el mismo objeto.
/// </summary>
[RequireComponent(typeof(CharacterController), typeof(Health))]
public class BossAI : MonoBehaviour
{
    private enum State { Idle, Chase, Attack, PhaseChange, Staggered, KnockedBack, GettingUp, Dead }

    [Header("Referencias")]
    [SerializeField] private string bossName = "Gran Mutante";
    [SerializeField] private Transform player;
    [SerializeField] private Renderer bodyRenderer;

    [Header("Detección")]
    [SerializeField] private float aggroRange = 30f;

    [Header("Movimiento")]
    [SerializeField] private float moveSpeed = 3.5f;
    [SerializeField] private float turnSpeed = 6f;
    [SerializeField] private float stoppingDistance = 2.2f;
    [SerializeField] private float gravity = -20f;

    [Header("Ataques")]
    [SerializeField] private bool debugLog = true; // avisa en la Console cuando un ataque no te toca
    [SerializeField] private bool showAttackZones = true; // dibuja las zonas con Gizmos (activa el botón Gizmos)
    [SerializeField] private bool showChargeMarker = true; // dibuja en el piso, sin Gizmos, la zona a la que llegará la embestida
    [Header("Temblor de cámara (en todos los ataques, te peguen o no)")]
    [SerializeField] private bool attackShakeEnabled = true;
    [SerializeField, Min(0.05f)] private float attackShakeDuration = 0.3f;
    [SerializeField, Min(0f)] private float attackShakeMagnitude = 0.15f; // sube el valor para un temblor más fuerte

    [Header("Polvo y tierra al golpear")]
    [SerializeField] private bool dustEnabled = true;
    [SerializeField, Min(0.1f)] private float dustSizeMultiplier = 1f; // agranda o achica todas las nubes
    [SerializeField] private Color dustColor = new Color(0.55f, 0.43f, 0.31f, 0.75f);
    [SerializeField] private Color debrisColor = new Color(0.22f, 0.16f, 0.1f, 1f);

    [Header("Derribo del jugador")]
    [SerializeField] private bool knockdownOnCharge = true; // la Embestida te tira al suelo
    [SerializeField] private bool knockdownOnSweep = true;  // el Barrido te tira al suelo
    [SerializeField] private bool knockdownOnZarpazo = true; // el Zarpazo te tira al suelo (con su propia animación)
    [SerializeField] private bool knockdownOnStomp = true;   // el Pisotón te tira al suelo (con la animación de siempre)

    [Header("Embestida: pasa de largo")]
    [Tooltip("Metros extra que sigue avanzando después del recorrido normal (Lunge Distance), para que te pase de largo y termine detrás de ti. La velocidad no cambia: el avance dura más.")]
    [SerializeField, Min(0f)] private float chargeExtraDistance = 18f;
    [Tooltip("Durante la embestida el boss puede atravesar al jugador (si no, se frena contra él y no pasa de largo).")]
    [SerializeField] private bool chargePassesThroughPlayer = true;
    [Tooltip("La espada también golpea durante la embestida: cuenta como zona de daño todo lo largo de la hoja (del pivote a la punta). 0 = solo el cuerpo.")]
    [SerializeField, Min(0f)] private float chargeBladeHitRadius = 1f;

    [Header("Zonas de golpe")]
    [SerializeField, Min(0.1f)] private float hitboxSizeMultiplier = 1.5f; // agranda la zona de todos los ataques
    [SerializeField] private float restTime = 0.5f; // pausa mínima entre ataques
    [SerializeField]
    private List<BossAttack> moveset = new List<BossAttack>
    {
        new BossAttack
        {
            name = "Pisotón", shape = AttackShape.Ring, damage = 30f,
            minRange = 0f, maxRange = 3f, windup = 1f, active = 0.25f, recovery = 1.2f,
            radius = 2.5f, stepDistance = 0f
        },
        new BossAttack
        {
            name = "Barrido", shape = AttackShape.Fan, damage = 28f,
            minRange = 3f, maxRange = 6f, windup = 0.8f, active = 0.5f, recovery = 1f,
            stepDistance = 0f,
            reach = 5f, radius = 1f, arcAngle = 150f
        },
        new BossAttack
        {
            name = "Zarpazo", shape = AttackShape.TipSphere, damage = 25f,
            minRange = 6f, maxRange = 10f, windup = 0.8f, active = 0.3f, recovery = 1f,
            radius = 1.2f, stepDistance = 5f
        },
        new BossAttack
        {
            name = "Embestida", shape = AttackShape.Charge, damage = 35f,
            minRange = 10f, maxRange = 25f, windup = 1f, active = 0.5f, recovery = 1.5f,
            reach = 4f, radius = 1.3f, lungeDistance = 22f
        }
    };

    [Header("Fase 2")]
    [SerializeField, Range(0.1f, 0.9f)] private float phase2HealthPercent = 0.5f;
    [SerializeField] private float phase2SpeedMultiplier = 1.3f;
    [SerializeField] private float phase2DamageMultiplier = 1.25f;
    [SerializeField] private float phase2WindupMultiplier = 0.75f; // más rápido = más difícil
    [SerializeField] private float phaseChangeDuration = 1.5f;

    [Header("Parry (aturdimiento)")]
    [SerializeField] private float staggerDuration = 2.5f; // solo se usa si Stagger Clip Frames vale 0
    [Header("Aturdido (clip de la caída)")]
    [Tooltip("Frames totales del clip de la caída y el levantarse (0 = usar Stagger Duration).")]
    [SerializeField] private int staggerClipFrames = 298;
    [SerializeField] private float staggerClipFps = 60f;
    [Tooltip("Frame en que ya cayó por completo: desde aquí se puede hacer el ataque especial.")]
    [SerializeField] private int riposteStartFrame = 150;
    [Tooltip("Frame en que empieza a levantarse: aquí se cierra la ventana (2 s después del anterior) y entra el clip de levantarse de rodillas.")]
    [SerializeField] private int riposteEndFrame = 270;
    [Tooltip("Frames del clip de levantarse de rodillas (el de cuando nadie lo ataca). 0 = no hay: pasa directo a caminar.")]
    [SerializeField] private int kneelGetUpClipFrames = 350;
    [SerializeField] private float kneelGetUpClipFps = 60f;
    /// <summary>El levantarse en curso es el de rodillas (tras el parry), no el de después de salir volando.</summary>
    public bool GetUpFromKneel { get; private set; }
    [Header("Parry")]
    [SerializeField] private float riposteDamageMultiplier = 2f; // daño extra que recibe aturdido
    [SerializeField] private Color staggerColor = new Color(0.2f, 0.8f, 1f);

    [Header("Colores (feedback sin animaciones)")]
    [SerializeField] private Color phase2Color = new Color(0.5f, 0.05f, 0.05f);
    [SerializeField] private Color telegraphColor = Color.yellow;
    [SerializeField] private Color hitFlashColor = Color.white;

    [Header("Espada del boss")]
    [SerializeField] private Transform weaponPivot;   // Bone Blade Pivot
    [SerializeField] private Transform weaponTip;     // Bone Blade Tip (Empty en la punta de la hoja)

    [Header("Zarpazo (animación y zona en la punta)")]
    [SerializeField] private Vector3 raiseDirection = new Vector3(0f, 1f, -0.35f); // hacia dónde apunta la punta al levantar la espada (x = derecha, y = arriba, z = frente)
    [SerializeField, Range(-0.9f, 0.5f)] private float zarpazoDrop = -0.3f; // qué tan abajo cae la punta (más negativo = cae más cerca del boss)

    [Header("Barrido (animación de la espada)")]
    [SerializeField] private Vector3 slashStartDirection = new Vector3(1f, 1f, 0f); // hacia dónde apunta la punta al preparar el corte
    [SerializeField, Range(-0.9f, 0.5f)] private float slashEndDrop = -0.3f; // qué tan abajo termina la punta
    [SerializeField, Range(0f, 1f)] private float slashEndOvershoot = 0.8f; // 0 = termina en el centro, 1 = casi al lado opuesto
    [SerializeField] private bool mirrorSlash = false; // marca esto si el corte sale del lado equivocado
    [SerializeField] private bool showPreview = true; // muestra los ataques en la vista Scene al seleccionar al boss, sin Play

    [Header("Pruebas")]
    [Tooltip("Desmárcalo para que el boss solo te persiga y no ataque (para probar animaciones).")]
    [SerializeField] private bool attacksEnabled = true;
    [Tooltip("Si escribes el nombre de un ataque del Moveset (por ejemplo: Zarpazo), el boss usa SOLO ese ataque y a cualquier distancia. Vacío = comportamiento normal.")]
    [SerializeField] private string testOnlyAttack = "";
    [Tooltip("Marcado: los ataques no te hacen daño ni te derriban (para probar animaciones sin morir).")]
    [SerializeField] private bool testNoDamage = false;

    [Header("Animación del boss")]
    [Tooltip("Marcado: la animación del Animator mueve la espada y la zona del Zarpazo sigue la punta real de la hoja. Desmarcado: la espada se balancea por código (como el cubo).")]
    [SerializeField] private bool animatorControlsWeapon = true;

    private CharacterController controller;
    private Health health;
    private Health playerHealth;
    private PlayerShield playerShield;
    private PlayerHitFeedback playerFeedback;
    private PlayerController playerMovement;
    private ThirdPersonCamera cameraShaker;
    private CharacterController playerCharacterController;
    private bool playerCollisionIgnored;
    private float playerRadius = 0.5f;
    private bool weaponAnimationEnabled;
    private Material material;
    private Color phase1Color;

    // Pose de reposo de la espada, guardada al empezar el juego.
    private Quaternion restRotation = Quaternion.identity;
    private Vector3 restPivotLocalPos;
    private Vector3 restTipOffset; // del pivote a la punta, en el espacio del padre
    private bool bladeReady;
    private Quaternion poseStart = Quaternion.identity;
    private Quaternion poseEnd = Quaternion.identity;
    private Vector3 strikeFromDir = Vector3.up;   // hacia dónde apunta la punta al empezar el golpe (espacio del boss)
    private Vector3 strikeToDir = Vector3.forward; // y al terminarlo

    // Marcadores en el piso de la embestida.
    private GameObject chargeStrip;
    private GameObject chargeDisc;
    private Vector3 chargeDir = Vector3.forward;

    private State state = State.Idle;
    private int phase = 1;
    private float verticalVelocity;
    private float nextAttackTime;
    private float nextNoAttackLog;
    private bool telegraphing;
    private bool hitboxActive;
    private bool playerHitThisAttack;
    private BossAttack currentAttack;
    private Coroutine flashRoutine;

    public string BossName => bossName;
    public Health Health => health;
    public bool IsEngaged { get; private set; }

    // Los lee RatKingAnimator.
    public int AttackSerial { get; private set; }
    public AttackShape CurrentAttackShape { get; private set; }
    public string CurrentAttackAnimState { get; private set; } // vacío = animación por defecto del ataque
    public float CurrentAttackDuration { get; private set; } = 1f;
    public bool IsAttacking => state == State.Attack;
    public bool IsHitboxActive => hitboxActive; // true mientras el golpe daña (en la Embestida, mientras corre)

    private float SpeedMultiplier => phase == 2 ? phase2SpeedMultiplier : 1f;
    private Color BaseColor => state == State.Staggered ? staggerColor : (phase == 2 ? phase2Color : phase1Color);

    private void Awake()
    {
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();

        if (bodyRenderer == null) bodyRenderer = GetComponentInChildren<Renderer>();
        if (bodyRenderer != null)
        {
            material = bodyRenderer.material; // instancia propia
            phase1Color = material.color;
        }

        CaptureRest();
    }

    private void Start()
    {
        if (player == null)
        {
            Debug.LogError("BossAI: asigna al jugador en el campo Player.", this);
            enabled = false;
            return;
        }

        playerHealth = player.GetComponent<Health>();
        playerShield = player.GetComponent<PlayerShield>();
        playerFeedback = player.GetComponent<PlayerHitFeedback>();
        playerMovement = player.GetComponent<PlayerController>();
        if (Camera.main != null) cameraShaker = Camera.main.GetComponent<ThirdPersonCamera>();

        CharacterController playerController = player.GetComponent<CharacterController>();
        playerCharacterController = playerController;
        if (playerController != null)
            playerRadius = playerController.radius * Mathf.Max(player.lossyScale.x, player.lossyScale.z);

        if (playerHealth == null)
            Debug.LogError("BossAI: el objeto del campo Player no tiene el componente Health. " +
                           "Arrastra al objeto raíz del jugador (ROACH), no a un hijo.", this);
    }

    private void OnEnable()
    {
        health.Damaged += OnDamaged;
        health.Died += OnDied;
    }

    private void OnDisable()
    {
        health.Damaged -= OnDamaged;
        health.Died -= OnDied;
        SetPlayerCollision(true);
    }

    private void OnDestroy()
    {
        HideChargeMarker(true);
    }

    private void Update()
    {
        // Si la embestida se cortó (aturdimiento, muerte), se vuelve a activar la colisión con el jugador.
        if (playerCollisionIgnored && state != State.Attack) SetPlayerCollision(true);

        if (state == State.Dead) return;

        HandleBodyOverlap();
        if (hopping && state != State.Attack) { hopping = false; hopAirborne = false; } // el saltito se cortó (parry, derribo...)
        // Si el ataque se interrumpe (parry, derribo...) con la espada clavada, se suelta sola.
        if (swordPlanted && state != State.Attack && state != State.PhaseChange) SetSwordPlanted(false);
        IntendedSpeed = 0f; // UpdateChase lo pone en cuanto avanza de verdad
        switch (state)
        {
            case State.Idle: UpdateIdle(); break;
            case State.Chase: UpdateChase(); break;
                // Attack y PhaseChange los controlan sus corrutinas.
        }

        if (!knockbackFlying && !hopping) ApplyGravity(); // durante el saltito la altura la da el clip
    }

    // ---------- Estados ----------

    private void UpdateIdle()
    {
        if (dormantUntilTutorial) return; // tutorial: no se activa hasta que Roach llegue al beacon
        if (playerHealth != null && playerHealth.IsDead) return;

        if (FlatDirectionToPlayer().magnitude <= aggroRange)
        {
            IsEngaged = true;
            state = State.Chase;
        }
    }

    private void UpdateChase()
    {
        if (playerHealth != null && playerHealth.IsDead)
        {
            IsEngaged = false;
            state = State.Idle;
            return;
        }

        if (phase == 1 && health.Current <= health.Max * phase2HealthPercent)
        {
            StartCoroutine(PhaseChangeRoutine());
            return;
        }

        Vector3 toPlayer = FlatDirectionToPlayer();
        float distance = toPlayer.magnitude;
        Vector3 direction = toPlayer.normalized;

        // Pegado a ti, justo después de un ataque, o casi tocándote: no gira ni avanza (si no, el cuerpo entero vibra).
        float edgeNow = EdgeDistanceToPlayer(distance);
        bool settling = Time.time < attackEndedAt + postAttackSettleTime && edgeNow < settleEdgeDistance;
        if (!settling) FacePlayer(turnSpeed);

        // MODO PRUEBA: solo salta hacia adelante, hacia ti, una y otra vez. Sin ataques y sin caminar.
        if (testHopForwardOnly)
        {
            if (Time.time >= nextHopTime && Time.time >= nextAttackTime && edgeNow > testHopMinEdgeDistance)
                StartCoroutine(HopRoutine(false));
            return;
        }

        // IA: decide qué ataque QUIERE hacer y, si Roach no está en su rango, a veces se reacomoda con un saltito.
        if (attacksEnabled && hopEnabled && !settling && TryPlanHop(distance, out bool hopBackward))
        {
            StartCoroutine(HopRoutine(hopBackward));
            return;
        }

        BossAttack next = attacksEnabled ? ChooseAttack(distance) : null;
        if (next != null)
        {
            if (debugLog)
                Debug.Log("[BossAI] elige '" + next.name + "' a distancia " + distance.ToString("F1"), this);
            StartCoroutine(AttackRoutine(next));
            return;
        }

        if (debugLog && Time.time >= nextAttackTime && Time.time >= nextNoAttackLog)
        {
            nextNoAttackLog = Time.time + 1.5f;
            Debug.Log("[BossAI] ningún ataque sirve a distancia " + distance.ToString("F1") +
                      ". Revisa Min Range y Max Range en la lista Moveset.", this);
        }

        // Avanza hacia ti, pero medido entre los BORDES de los dos cuerpos (no entre centros) y sin meterse en ti:
        // si no, empuja contra tu collider cada fotograma y tiembla de lado a lado.
        if (distance > stoppingDistance && !settling)
        {
            float step = moveSpeed * SpeedMultiplier * Time.deltaTime;
            float edge = EdgeDistanceToPlayer(distance);
            step = Mathf.Min(step, edge - contactGap);
            if (step > 0.001f)
            {
                controller.Move(direction * step);
                IntendedSpeed = step / Mathf.Max(0.0001f, Time.deltaTime);
            }
            else if (debugLog && Time.time >= nextNoMoveLog)
            {
                nextNoMoveLog = Time.time + 1f;
                Debug.Log("[BossAI] no avanza hacia ti: distancia entre centros " + distance.ToString("F2") + " m, entre bordes " + edge.ToString("F2")
                          + " m, Contact Gap " + contactGap.ToString("F2") + " m, Stopping Distance " + stoppingDistance.ToString("F2") + " m.", this);
            }
        }
    }

    /// <summary>Velocidad (m/s) con la que el jefe CAMINA por su propia decisión este fotograma. 0 si está parado, aunque se mueva por empujones o colliders. La lee RatKingAnimator para las piernas.</summary>
    public float IntendedSpeed { get; private set; }
    private float nextNoMoveLog;

    [Header("Quieto al terminar un ataque pegado a ti")]
    [Tooltip("Segundos que se queda sin girar ni avanzar después de un ataque, si estás pegado a él. Evita la vibración entre un pisotón y el siguiente.")]
    [SerializeField] private float postAttackSettleTime = 0.5f;
    [Tooltip("Solo cuenta como 'pegado' si el espacio entre los bordes de los dos cuerpos es menor que esto (metros).")]
    [SerializeField] private float settleEdgeDistance = 2f;
    private float attackEndedAt = -99f;

    [Header("Cuerpos encimados")]
    [Tooltip("Marcado: si los cuerpos del jefe y del jugador quedan metidos uno en el otro (por ejemplo tras un pisotón), se ignora la colisión entre ellos hasta que se separen. Así no se empujan cada fotograma y no vibra.")]
    [SerializeField] private bool separateOverlap = true;
    [Tooltip("Cuánto deben estar metidos (metros) para ignorar la colisión.")]
    [SerializeField] private float overlapEnter = 0.03f;
    [Tooltip("A cuántos metros de separación (entre bordes) se vuelve a activar la colisión.")]
    [SerializeField] private float overlapExit = 0.25f;
    private bool overlapIgnoring;

    private void HandleBodyOverlap()
    {
        if (!separateOverlap || controller == null || playerCharacterController == null || player == null) return;

        float edge = EdgeDistanceToPlayer(FlatDirectionToPlayer().magnitude);
        if (!overlapIgnoring && edge < -overlapEnter)
        {
            overlapIgnoring = true;
            Physics.IgnoreCollision(controller, playerCharacterController, true);
            if (debugLog) Debug.Log("[BossAI] cuerpos encimados (" + edge.ToString("F2") + " m): se ignora la colisión hasta que se separen.", this);
        }
        else if (overlapIgnoring && edge > overlapExit)
        {
            overlapIgnoring = false;
            if (!playerCollisionIgnored) Physics.IgnoreCollision(controller, playerCharacterController, false);
        }
    }

    [Header("Contacto con el jugador")]
    [Tooltip("Metros que deja libres entre su cuerpo y el tuyo al avanzar hacia ti. Más alto = se detiene antes de tocarte (menos temblor).")]
    [SerializeField] private float contactGap = 0.15f;

    // Distancia entre los bordes de las cápsulas del jefe y del jugador.
    private float EdgeDistanceToPlayer(float centerDistance)
    {
        float bossR = controller != null ? controller.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z) : 0f;
        float playerR = 0.4f;
        if (playerCharacterController != null)
            playerR = playerCharacterController.radius * Mathf.Max(playerCharacterController.transform.lossyScale.x, playerCharacterController.transform.lossyScale.z);
        return centerDistance - bossR - playerR;
    }

    private BossAttack ChooseAttack(float distance)
    {
        if (Time.time < nextAttackTime) return null;

        // Modo prueba: solo un ataque, sin importar la distancia.
        if (!string.IsNullOrWhiteSpace(testOnlyAttack))
        {
            foreach (BossAttack a in moveset)
                if (string.Equals(a.name, testOnlyAttack.Trim(), System.StringComparison.OrdinalIgnoreCase)) return a;
            return null;
        }

        // El ataque que ya había decidido hacer tiene prioridad en cuanto Roach queda en su rango.
        if (hopEnabled && wantedAttack != null && distance >= wantedAttack.minRange && distance <= wantedAttack.maxRange && !wantedHopPending)
            return wantedAttack;

        float totalWeight = 0f;
        foreach (BossAttack a in moveset)
            if (distance >= a.minRange && distance <= a.maxRange) totalWeight += a.weight;

        if (totalWeight <= 0f) return null;

        float roll = Random.value * totalWeight;
        foreach (BossAttack a in moveset)
        {
            if (distance < a.minRange || distance > a.maxRange) continue;
            roll -= a.weight;
            if (roll <= 0f) return a;
        }

        return null;
    }

    // ---------- Saltito (reacomodo) ----------

    [Header("Saltito (reacomodo antes de atacar)")]
    [SerializeField] private bool hopEnabled = true;
    [Tooltip("Nombre del estado del Animator con el clip del saltito (grabado hacia ADELANTE). Hacia atrás se reproduce rebobinado.")]
    [SerializeField] private string hopStateName = "Hop";
    [Tooltip("Frames del clip ya recortado.")]
    [SerializeField] private int hopClipFrames = 161;
    [SerializeField] private float hopFps = 60f;
    [Tooltip("Frame (del clip recortado) en que despega: sale polvo y empieza el arco del salto.")]
    [SerializeField] private int hopTakeoffFrame = 100;
    [Tooltip("Frame (del clip recortado) en que aterriza: sale polvo, tiembla la cámara y termina el arco.")]
    [SerializeField] private int hopLandFrame = 120;
    [Tooltip("Velocidad del saltito. 1 = como se grabó, 1.5 = 50% más rápido.")]
    [SerializeField] private float hopSpeed = 1.25f;
    [Tooltip("DISTANCIA del salto: multiplica lo que avanza el clip. 1 = lo que trae el clip, 2 = el doble de lejos. Necesita Position XZ SIN Bake Into Pose en el clip.")]
    [SerializeField] private float hopMotionScale = 1.5f;
    [Tooltip("ALTURA del salto: multiplica lo que sube el clip. 1 = lo que trae, 2 = el doble de alto. Necesita Position Y SIN Bake Into Pose en el clip.")]
    [SerializeField] private float hopHeightScale = 2f;
    [Tooltip("Metros que avanza el saltito (aproximado, solo para decidir si le sirve a la IA). Después del primer salto el juego mide el real; mira la Console.")]
    [SerializeField] private float hopDistanceEstimate = 5f;
    [Tooltip("Probabilidad de que, si Roach NO está en el rango del ataque que quiere hacer, se reacomode con un saltito (si no, camina o usa otro ataque).")]
    [SerializeField, Range(0f, 1f)] private float hopChance = 0.7f;
    [Tooltip("Probabilidad de hacer un saltito aunque Roach YA esté en rango, solo para que sea menos predecible.")]
    [SerializeField, Range(0f, 1f)] private float hopRandomChance = 0.15f;
    [Tooltip("Segundos mínimos entre un saltito y el siguiente.")]
    [SerializeField] private float hopCooldown = 2.5f;
    [Tooltip("Cuánto se puede pasar del rango del ataque al caer (metros).")]
    [SerializeField] private float hopTolerance = 1.5f;
    [Tooltip("Pausa antes de poder atacar después de caer (segundos).")]
    [SerializeField] private float hopAfterPause = 0.25f;

    [Header("Saltito: modo prueba")]
    [Tooltip("SOLO PARA PROBAR: el boss no ataca ni camina; solo salta hacia adelante, hacia ti, cada Hop Cooldown segundos. Desmárcalo después.")]
    [SerializeField] private bool testHopForwardOnly = true;
    [Tooltip("En modo prueba no salta si el espacio entre los bordes de los dos cuerpos es menor que esto (metros). Aléjate para verlo saltar.")]
    [SerializeField] private float testHopMinEdgeDistance = 1.5f;

    // Los lee RatKingAnimator.
    public int HopSerial { get; private set; }
    public bool HopBackward { get; private set; }
    public string HopAnimState => hopStateName;
    public float HopPlaySpeed => Mathf.Max(0.1f, hopSpeed * SpeedMultiplier);
    public float HopClipSeconds => Mathf.Max(0.05f, hopClipFrames / Mathf.Max(1f, hopFps));

    private bool hopping;
    private Vector3 hopAxis = Vector3.forward;
    private float nextHopTime;
    private float measuredHopForward, measuredHopBack;
    private BossAttack wantedAttack;
    private float wantedSince;
    private bool wantedHopPending;   // ya decidió que va a saltar (tirada hecha)
    private bool wantedRollDone;

    private bool hopAirborne;
    private float HopForwardMeters => measuredHopForward > 0.5f ? measuredHopForward : hopDistanceEstimate;
    private float HopBackMeters => measuredHopBack > 0.5f ? measuredHopBack : hopDistanceEstimate;

    private BossAttack PickWantedAttack()
    {
        float total = 0f;
        foreach (BossAttack a in moveset) total += a.weight;
        if (total <= 0f) return null;
        float roll = Random.value * total;
        foreach (BossAttack a in moveset)
        {
            roll -= a.weight;
            if (roll <= 0f) return a;
        }
        return moveset.Count > 0 ? moveset[moveset.Count - 1] : null;
    }

    private bool HopPathBlocked(Vector3 dir, float meters)
    {
        float r = controller != null ? controller.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z) : 0.5f;
        // El rayo sale desde el borde de su cuerpo (no desde el centro) y mide solo lo que va a saltar.
        Vector3 origin = transform.position + Vector3.up * 1.2f + dir * (r + 0.1f);
        RaycastHit[] hits = Physics.RaycastAll(origin, dir, meters + 0.3f, ~0, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            Transform t = h.collider.transform;
            if (t.IsChildOf(transform)) continue;
            if (player != null && t.IsChildOf(player)) continue;
            return true;
        }
        return false;
    }

    // Decide si hace un saltito ahora. Devuelve true si sí (y en qué dirección).
    private bool TryPlanHop(float distance, out bool backward)
    {
        backward = false;
        if (Time.time < nextAttackTime || Time.time < nextHopTime) return false;
        if (!string.IsNullOrWhiteSpace(testOnlyAttack)) return false;

        // Elige (una sola vez) el ataque que quiere hacer y tira los dados de si va a saltar.
        if (wantedAttack == null || Time.time - wantedSince > 4f)
        {
            wantedAttack = PickWantedAttack();
            wantedSince = Time.time;
            wantedRollDone = false;
            wantedHopPending = false;
        }
        if (wantedAttack == null) return false;

        bool inRange = distance >= wantedAttack.minRange && distance <= wantedAttack.maxRange;
        float tol = Mathf.Max(0f, hopTolerance);

        if (!wantedRollDone)
        {
            wantedRollDone = true;
            wantedHopPending = Random.value < (inRange ? hopRandomChance : hopChance);
        }
        if (!wantedHopPending) return false;

        bool forwardOk = distance - HopForwardMeters >= wantedAttack.minRange - tol
                         && distance - HopForwardMeters <= wantedAttack.maxRange + tol
                         && distance - HopForwardMeters > 0.5f;
        bool backOk = distance + HopBackMeters >= wantedAttack.minRange - tol
                      && distance + HopBackMeters <= wantedAttack.maxRange + tol
                      && !HopPathBlocked(-FlatForward(), HopBackMeters);

        if (!inRange)
        {
            // Necesita acercarse o alejarse: solo salta si la dirección correcta le sirve.
            bool needForward = distance > wantedAttack.maxRange;
            bool ok = needForward ? forwardOk : backOk;
            if (!ok) { wantedHopPending = false; return false; }
            backward = !needForward;
        }
        else
        {
            // Ya está en rango: salta a cualquier lado que lo deje en rango.
            if (forwardOk && backOk) backward = Random.value < 0.5f;
            else if (forwardOk) backward = false;
            else if (backOk) backward = true;
            else { wantedHopPending = false; return false; }
        }

        if (debugLog)
            Debug.Log("[BossAI] quiere '" + wantedAttack.name + "' a distancia " + distance.ToString("F1") + ": saltito " + (backward ? "hacia atrás" : "hacia adelante"), this);
        wantedHopPending = false; // ya saltó; al caer se evalúa de nuevo con el mismo ataque
        return true;
    }

    // Lee en qué frame del clip del saltito va realmente el Animator. false = todavía no está en ese estado.
    private bool ReadHopFrame(Animator anim, float clipFrames, out float frame, out bool done)
    {
        frame = 0f;
        done = false;
        if (anim == null) return false;

        AnimatorStateInfo info;
        if (anim.IsInTransition(0))
        {
            info = anim.GetNextAnimatorStateInfo(0);
            if (!info.IsName(hopStateName)) return false;
        }
        else
        {
            info = anim.GetCurrentAnimatorStateInfo(0);
            if (!info.IsName(hopStateName)) return false;
        }

        float nt = info.normalizedTime;
        frame = Mathf.Clamp(nt, 0f, 1f) * clipFrames;
        done = HopBackward ? nt <= 0.002f : nt >= 0.998f;
        return true;
    }

    private IEnumerator HopRoutine(bool backward)
    {
        state = State.Attack;
        currentAttack = null;
        hopping = true;
        telegraphing = false;
        hitboxActive = false;
        hopAxis = FlatForward();
        Vector3 startPos = transform.position;

        float speed = HopPlaySpeed;
        float fps = Mathf.Max(1f, hopFps);
        float n = hopClipFrames;
        float duration = n / fps / speed;

        // Hacia atrás el clip va rebobinado: los frames se recorren al revés.
        float t1 = (backward ? n - hopLandFrame : hopTakeoffFrame) / fps / speed;
        float t2 = (backward ? n - hopTakeoffFrame : hopLandFrame) / fps / speed;
        if (t2 < t1) { float tmp = t1; t1 = t2; t2 = tmp; }

        HopBackward = backward;
        HopSerial++;

        float t = 0f;
        bool e1 = false, e2 = false;
        Vector3 airStart = startPos;
        float dirSign = backward ? -1f : 1f;
        float span = Mathf.Max(1f, hopLandFrame - hopTakeoffFrame);
        float timeout = duration * 1.6f + 0.6f;
        Animator hopAnim = GetComponentInChildren<Animator>();
        while (t < timeout)
        {
            t += Time.deltaTime;

            // El arco sigue el frame REAL de la animación (así siempre van juntos, sin importar mezclas ni velocidades).
            float frame;
            bool animDone;
            if (!ReadHopFrame(hopAnim, n, out frame, out animDone))
            {
                if (t < 0.3f)
                {
                    // Todavía no entra el estado Hop: espera.
                    if (!e1) { FacePlayer(turnSpeed); hopAxis = FlatForward(); }
                    yield return null;
                    continue;
                }
                // Sin animación disponible: usa un reloj propio.
                float tf = t * fps * speed;
                frame = backward ? n - tf : tf;
                animDone = backward ? frame <= 0f : frame >= n;
            }
            float p = backward ? (hopLandFrame - frame) / span : (frame - hopTakeoffFrame) / span;

            // Hasta que despega sigue mirando a Roach; después queda fijo.
            if (!e1) { FacePlayer(turnSpeed); hopAxis = FlatForward(); }

            if (!e1 && p >= 0f)
            {
                e1 = true;
                SpawnDustAt(transform.position, 2.2f, 1.2f, 22, true);
            }

            if (!e2 && p >= 1f)
            {
                e2 = true;
                verticalVelocity = -2f;
                ShakeCamera();
                SpawnDustAt(transform.position, 3f, 1.5f, 30, true);
            }
            if (animDone && e2) break;
            yield return null;
        }

        hopAirborne = false;
        float moved = Mathf.Abs(Vector3.Dot(transform.position - startPos, hopAxis));
        if (moved > 0.5f)
        {
            if (backward) measuredHopBack = moved;
            else measuredHopForward = moved;
        }
        if (debugLog)
            Debug.Log("[BossAI] el saltito " + (backward ? "hacia atrás" : "hacia adelante") + " avanzó " + moved.ToString("F1")
                      + " m. Si se ve muy corto, sube Hop Motion Scale. Si no avanza nada, desmarca Bake Into Pose Position XZ en el clip.", this);

        hopping = false;
        nextHopTime = Time.time + hopCooldown;
        nextAttackTime = Time.time + hopAfterPause;
        wantedRollDone = true;     // tras caer ataca (o camina) sin volver a tirar el dado para el mismo ataque
        wantedHopPending = false;
        attackEndedAt = Time.time;
        state = State.Chase;
    }

    // ---------- Corrutinas ----------

    private bool turningAround;
    /// <summary>Sube 1 cada vez que empieza el giro al terminar un ataque.</summary>
    public int TurnSerial { get; private set; }
    public string TurnAnimState { get; private set; }

    /// <summary>Lo llama RatKingAnimator: gira al boss lo que giró el clip (solo durante el giro).</summary>
    public void ApplyAnimationRotation(Quaternion worldDelta)
    {
        if (!turningAround) return;
        transform.rotation = worldDelta * transform.rotation;
    }

    /// <summary>Lo llama RatKingAnimator: mueve al boss lo que se desplazó el clip (solo en ataques con Use Animation Motion).</summary>
    public void ApplyAnimationMotion(Vector3 worldDelta)
    {
        // Saltito: se mueve lo que se mueve el clip (adelante, o al revés si va rebobinado), en línea recta,
        // con la distancia y la altura multiplicadas por Hop Motion Scale y Hop Height Scale.
        if (hopping)
        {
            Vector3 flat = new Vector3(worldDelta.x, 0f, worldDelta.z);
            Vector3 move = hopAxis * (Vector3.Dot(flat, hopAxis) * hopMotionScale);
            move.y = worldDelta.y * hopHeightScale;

            // No se mete dentro del jugador al saltar hacia él.
            Vector3 toPlayer = FlatDirectionToPlayer();
            float d = toPlayer.magnitude;
            Vector3 mFlat = new Vector3(move.x, 0f, move.z);
            if (d > 0.01f && mFlat.sqrMagnitude > 0f && Vector3.Dot(mFlat, toPlayer / d) > 0f)
            {
                float allowed = Mathf.Max(0f, EdgeDistanceToPlayer(d) - contactGap);
                if (mFlat.magnitude > allowed)
                {
                    Vector3 limited = mFlat.normalized * allowed;
                    move.x = limited.x; move.z = limited.z;
                }
            }
            if (move.sqrMagnitude > 0f) controller.Move(move);
            return;
        }

        if (state != State.Attack || currentAttack == null || !currentAttack.useAnimationMotion) return;
        worldDelta.y = 0f;
        // Solo el avance hacia adelante: el clip puede traer un poco de desvío lateral y así no se va en diagonal.
        if (currentAttack.shape == AttackShape.Charge && currentAttack.straightAnimationMotion)
        {
            // Durante el aviso sigue hacia donde mira; al empezar el golpe queda fija la dirección de la embestida.
            Vector3 dir = hitboxActive ? chargeDir : FlatForward();
            worldDelta = dir * Vector3.Dot(worldDelta, dir);
        }
        if (worldDelta.sqrMagnitude > 0f) controller.Move(worldDelta);
    }

    // Polvo extra en frames concretos del clip (por ejemplo, cuando saca la espada del suelo).
    private IEnumerator ExtraDustRoutine(BossAttack attack)
    {
        float start = Time.time;
        float fps = Mathf.Max(1f, attack.clipFps);
        foreach (int frame in attack.extraDustFrames)
        {
            float at = start + frame / fps;
            while (Time.time < at) yield return null;
            ShakeCamera();
            SpawnImpactDust(attack);
        }
    }

    private IEnumerator AttackRoutine(BossAttack attack)
    {
        state = State.Attack;
        currentAttack = attack;
        playerHitThisAttack = false;
        wantedAttack = null; // el siguiente ataque se decide de nuevo

        bool enraged = phase == 2;
        float windup = attack.windup * (enraged ? phase2WindupMultiplier : 1f);
        float damage = attack.damage * (enraged ? phase2DamageMultiplier : 1f);

        // Solo el Zarpazo y el Barrido mueven la espada.
        weaponAnimationEnabled = !animatorControlsWeapon && bladeReady
                                 && (attack.shape == AttackShape.TipSphere || attack.shape == AttackShape.Fan);

        // Lo lee RatKingAnimator para reproducir la animación del ataque.
        CurrentAttackShape = attack.shape;
        CurrentAttackAnimState = attack.animationState;
        CurrentAttackDuration = Mathf.Max(0.1f, windup + attack.active + attack.recovery);
        AttackSerial++;
        AttackWindupStarted?.Invoke();
        if (weaponAnimationEnabled)
            GetPoses(attack, out poseStart, out poseEnd);

        if (attack.extraDustFrames != null && attack.extraDustFrames.Length > 0)
            StartCoroutine(ExtraDustRoutine(attack));

        if (attack.plantSwordFrame > 0 && attack.pullSwordFrame > attack.plantSwordFrame && phase2StuckParts != null && phase2StuckParts.Length > 0)
            StartCoroutine(SwordPlantRoutine(attack, CurrentAttackDuration));

        // El pisotón salta durante el aviso y cae justo cuando empieza el golpe.
        // (Si el pisotón trae su propia animación, el salto lo hace el clip, no el código.)
        if (attack.shape == AttackShape.Ring && string.IsNullOrEmpty(attack.animationState))
            verticalVelocity = -gravity * windup * 0.5f;

        // 1) Aviso: se pone amarillo y sigue al jugador, pero deja de girar al final
        //    para que el jugador pueda esquivar hacia un lado.
        telegraphing = true;
        float t = 0f;
        while (t < windup)
        {
            t += Time.deltaTime;
            PoseWindup(t / Mathf.Max(windup, 0.01f));
            SetColor(telegraphColor);
            if (t < windup * 0.6f) FacePlayer(turnSpeed);
            if (attack.shape == AttackShape.Charge) UpdateChargeMarker(attack, false);
            yield return null;
        }
        telegraphing = false;
        SetColor(BaseColor);

        // 2) Golpe: la zona de daño está activa.
        hitboxActive = true;
        float active = Mathf.Max(attack.active, 0.01f);

        // El pisotón levanta polvo en cuanto cae.
        if (attack.shape == AttackShape.Ring)
        {
            ShakeCamera();
            SpawnImpactDust(attack);
        }
        float trailTimer = 0f;
        // La embestida mantiene su velocidad y avanza más metros, así que el avance dura más.
        float lungeTime = attack.active;
        float lungeSpeed = 0f;
        if (attack.shape == AttackShape.Charge)
        {
            chargeDir = FlatForward();
            UpdateChargeMarker(attack, true);

            // Con "Use Animation Motion" el avance lo da el clip: aquí no se calcula velocidad ni tiempo extra.
            if (!attack.useAnimationMotion)
            {
                lungeSpeed = attack.lungeDistance / active;
                lungeTime = LungeDistance(attack) / Mathf.Max(lungeSpeed, 0.01f);
            }

            // La cámara fijada se queda fijada si esquivas; solo se suelta si la embestida te derriba.
            if (chargePassesThroughPlayer) SetPlayerCollision(false);
        }

        t = 0f;
        float dustTrailTimer = 0f;
        while (t < lungeTime)
        {
            t += Time.deltaTime;
            PoseStrike(t / active);

            // Rastro de polvo en curva siguiendo la punta de la espada (Barrido).
            if (attack.dustTrail && dustEnabled)
            {
                dustTrailTimer -= Time.deltaTime;
                if (dustTrailTimer <= 0f)
                {
                    dustTrailTimer = 0.04f;
                    Vector3 trailPoint;
                    if (weaponTip != null) trailPoint = weaponTip.position;
                    else
                    {
                        float halfArc = attack.arcAngle * 0.5f;
                        float ang = Mathf.Lerp(-halfArc, halfArc, Mathf.Clamp01(t / active));
                        trailPoint = transform.position + Quaternion.AngleAxis(ang, Vector3.up) * FlatForward() * attack.reach;
                    }
                    SpawnDustAt(trailPoint, 0.8f, 0.9f, 5, true);
                }
            }

            if (attack.shape == AttackShape.Charge)
            { if (!attack.useAnimationMotion) controller.Move(chargeDir * lungeSpeed * Time.deltaTime); }
            else if (attack.shape == AttackShape.TipSphere && attack.stepDistance > 0f)
                controller.Move(FlatForward() * (attack.stepDistance / active) * Time.deltaTime);

            // Rastro de polvo detrás del boss mientras embiste.
            if (attack.shape == AttackShape.Charge && dustEnabled)
            {
                trailTimer -= Time.deltaTime;
                if (trailTimer <= 0f)
                {
                    trailTimer = 0.07f;
                    SpawnDustAt(transform.position, 1.5f, 1.2f, 4, false);
                }
            }

            DoHitCheck(attack, damage);
            yield return null;
        }
        hitboxActive = false;
        HideChargeMarker(false);
        SetPlayerCollision(true);

        // Zarpazo, barrido y final de la embestida levantan polvo al terminar el golpe.
        if (attack.shape != AttackShape.Ring)
        {
            ShakeCamera();
            if (!attack.dustTrail) SpawnImpactDust(attack);
        }

        if (!playerHitThisAttack && debugLog) LogMiss(attack);

        // 3) Recuperación: el boss queda quieto y vulnerable.
        // La espada vuelve despacio a su posición de reposo.
        t = 0f;
        float recovery = Mathf.Max(attack.recovery, 0.01f);
        while (t < recovery)
        {
            t += Time.deltaTime;
            PoseRecover(t / recovery);
            yield return null;
        }
        ResetPose();

        // 4) Giro al terminar (el clip gira el cuerpo; el objeto gira con él).
        if (!string.IsNullOrEmpty(attack.turnAroundState))
        {
            TurnAnimState = attack.turnAroundState;
            TurnSerial++;
            turningAround = true;
            yield return new WaitForSeconds(Mathf.Max(0.1f, attack.turnClipFrames / Mathf.Max(1f, attack.turnClipFps)));
            turningAround = false;

            // Ajuste final para quedar mirándote exactamente.
            float fix = 0f;
            while (fix < 0.4f)
            {
                fix += Time.deltaTime;
                FacePlayer(turnSpeed * 2f);
                yield return null;
            }
        }

        nextAttackTime = Time.time + restTime;
        currentAttack = null;
        attackEndedAt = Time.time;
        state = State.Chase;
    }

    /// <summary>Está haciendo el grito al llegar a la mitad de vida.</summary>
    public bool IsPhaseChanging => state == State.PhaseChange;
    /// <summary>Sube 1 cada vez que empieza el grito.</summary>
    public int PhaseSerial { get; private set; }

    [Header("Animación de fase 2 (clip completo)")]
    [Tooltip("Frames del clip completo de fase 2. 0 = no hay animación: dura Phase Change Duration.")]
    [SerializeField] private int phase2ClipFrames = 554;
    [SerializeField] private float phase2ClipFps = 60f;
    [Tooltip("Frames en que la espada pega o sale del suelo (polvo en la punta de la espada): zarpazo que la clava y cuando la saca.")]
    [SerializeField] private int[] phase2SwordDustFrames = new int[] { 81, 417 };
    [Tooltip("Frames en que pisa fuerte (polvo alrededor de sus pies y temblor).")]
    [SerializeField] private int[] phase2StompFrames = new int[] { 193 };
    [Tooltip("Frame en que empieza el grito: ahí empieza el temblor de cámara.")]
    [SerializeField] private int phase2ShakeStartFrame = 193;
    [Tooltip("Frame en que termina el grito (termina el temblor).")]
    [SerializeField] private int phase2ShakeEndFrame = 290;
    [SerializeField] private float phase2ShakeMagnitude = 0.2f;

    [Header("Espada clavada (fase 2 y Zarpazo)")]
    [Tooltip("Partes de la espada que se quedan fijas en el suelo mientras está clavada (fase 2 y Zarpazo): arrastra aquí el MODELO de la espada y el Bone Blade Tip. No pongas el Bone Blade Pivot. Vacío = la espada sigue pegada a la mano.")]
    [SerializeField] private Transform[] phase2StuckParts;
    [Tooltip("Frame en que la espada se clava y se queda quieta en el piso.")]
    [SerializeField] private int phase2SwordPlantFrame = 81;
    [Tooltip("Frame en que la saca y vuelve a la mano.")]
    [SerializeField] private int phase2SwordPullFrame = 417;

    [Tooltip("Metros que se hunde la espada en el piso al clavarse (hacia abajo). Sube el valor si queda flotando; 0 = se queda donde la animación la dejó.")]
    [SerializeField] private float phase2PlantSinkOffset = 0.15f;
    [Tooltip("Segundos que tarda en hundirse esos metros. 0 = de golpe.")]
    [SerializeField] private float phase2PlantSinkTime = 0.12f;

    private bool swordPlanted;

    private void SetSwordPlanted(bool planted)
    {
        SetSwordPlanted(planted, phase2PlantSinkOffset, phase2PlantSinkTime);
    }

    private void SetSwordPlanted(bool planted, float sink, float sinkTime)
    {
        swordPlanted = planted;
        if (phase2StuckParts == null) return;
        foreach (Transform t in phase2StuckParts)
        {
            if (t == null) continue;
            PinToWorldPose pin = t.GetComponent<PinToWorldPose>();
            if (planted) { if (pin == null) pin = t.gameObject.AddComponent<PinToWorldPose>(); pin.SinkTo(sink, sinkTime); }
            else if (pin != null) pin.Release();
        }
    }

    // Zarpazo: la espada se queda clavada entre dos frames del clip (se reparten en proporción a la duración del ataque).
    private IEnumerator SwordPlantRoutine(BossAttack attack, float duration)
    {
        float total = Mathf.Max(1, attack.plantClipFrames);
        float start = Time.time;
        float plantAt = start + attack.plantSwordFrame / total * duration;
        float pullAt = start + Mathf.Max(attack.pullSwordFrame, attack.plantSwordFrame) / total * duration;

        while (Time.time < plantAt) yield return null;
        SetSwordPlanted(true, attack.plantSinkOffset, 0.05f);
        while (Time.time < pullAt) yield return null;
        SetSwordPlanted(false);
    }

    [Header("Cámara y efectos del grito de fase 2")]
    [Tooltip("Marcado: la cámara deja al jugador y encuadra la cabeza del jefe durante el grito.")]
    [SerializeField] private bool phase2CameraEnabled = true;
    [Tooltip("Hueso de la cabeza (o un objeto vacío en la cabeza). La cámara lo sigue mientras baja y sube la cabeza. Si lo dejas vacío usa la cabeza del Humanoid, y si no hay, un punto a Focus Height metros sobre el jefe.")]
    [SerializeField] private Transform phase2FocusPoint;
    [SerializeField] private float phase2FocusHeight = 3f;
    [Tooltip("Frame en que empieza a acercarse al pico (la cabeza empieza a subir, después de clavar la espada).")]
    [SerializeField] private int phase2ZoomStartFrame = 90;
    [Tooltip("Frame del pico: cabeza arriba, pisotón. Ahí la cámara queda quieta, con el acercamiento máximo.")]
    [SerializeField] private int phase2ZoomPeakFrame = 193;
    [Tooltip("Frame en que la cámara vuelve al jugador (un poco después de terminar el grito).")]
    [SerializeField] private int phase2CameraEndFrame = 310;
    [Tooltip("Punto de la boca de donde sale el viento y la saliva. Vacío = el mismo punto de la cabeza.")]
    [SerializeField] private Transform phase2MouthPoint;
    [SerializeField] private bool phase2RoarEffect = true;

    private Transform ResolveFocusPoint()
    {
        if (phase2FocusPoint != null) return phase2FocusPoint;
        Animator a = GetComponentInChildren<Animator>();
        if (a != null && a.isHuman)
        {
            Transform h = a.GetBoneTransform(HumanBodyBones.Head);
            if (h != null) return h;
        }
        return null;
    }

    // La cámara baja con la cabeza, sube con ella, se queda quieta en el pico del grito y regresa al jugador.
    private IEnumerator PhaseCameraRoutine()
    {
        if (!phase2CameraEnabled || cameraShaker == null) yield break;

        float fps = Mathf.Max(1f, phase2ClipFps);
        float start = Time.time;
        cameraShaker.BeginBossFocus(transform, ResolveFocusPoint(), phase2FocusHeight);
        try
        {
            while (true)
            {
                float frame = (Time.time - start) * fps;
                if (frame >= phase2CameraEndFrame) break;
                float z = Mathf.InverseLerp(phase2ZoomStartFrame, Mathf.Max(phase2ZoomStartFrame + 1, phase2ZoomPeakFrame), frame);
                cameraShaker.SetBossFocusZoom(Mathf.SmoothStep(0f, 1f, z));
                yield return null;
            }
        }
        finally
        {
            if (cameraShaker != null) cameraShaker.EndBossFocus();
        }
    }

    // Polvo, pisotón y temblor en los frames del clip de fase 2.
    private IEnumerator PhaseEventsRoutine()
    {
        float fps = Mathf.Max(1f, phase2ClipFps);
        float start = Time.time;

        // Se juntan todos los eventos y se disparan en orden de tiempo.
        var events = new System.Collections.Generic.List<(int frame, int kind)>();
        if (phase2SwordDustFrames != null) foreach (int f in phase2SwordDustFrames) events.Add((f, 0));
        if (phase2StompFrames != null) foreach (int f in phase2StompFrames) events.Add((f, 1));
        if (phase2ShakeStartFrame > 0 && phase2ShakeEndFrame > phase2ShakeStartFrame)
        {
            events.Add((phase2ShakeStartFrame, 2));
            if (phase2RoarEffect) events.Add((phase2ShakeStartFrame, 3));
        }
        if (phase2StuckParts != null && phase2StuckParts.Length > 0)
        {
            events.Add((phase2SwordPlantFrame, 4));
            events.Add((phase2SwordPullFrame, 5));
        }
        // Mismo frame: primero el polvo y luego soltar o clavar la espada (para que el polvo salga de donde está la punta).
        events.Sort((x, y) => x.frame != y.frame ? x.frame.CompareTo(y.frame) : x.kind.CompareTo(y.kind));

        foreach (var e in events)
        {
            float at = start + e.frame / fps;
            while (Time.time < at) yield return null;

            if (e.kind == 0)
            {
                Vector3 p = weaponTip != null ? weaponTip.position : transform.position + FlatForward() * 3f;
                SpawnDustAt(p, 2f, 1.4f, 25, true);
                ShakeCamera();
            }
            else if (e.kind == 1)
            {
                SpawnDustAt(transform.position, 3.5f, 1.4f, 30, true);
                ShakeCamera();
            }
            else if (e.kind == 2)
            {
                if (cameraShaker != null)
                    cameraShaker.Shake((phase2ShakeEndFrame - phase2ShakeStartFrame) / fps, phase2ShakeMagnitude);
            }
            else if (e.kind == 4) SetSwordPlanted(true);
            else if (e.kind == 5) SetSwordPlanted(false);
            else
            {
                // Viento y saliva saliendo de la boca durante el grito.
                Transform mouth = phase2MouthPoint != null ? phase2MouthPoint : ResolveFocusPoint();
                RatKingRoarEffect fx = new GameObject("RoarFX").AddComponent<RatKingRoarEffect>();
                fx.Play(mouth, transform, (phase2ShakeEndFrame - phase2ShakeStartFrame) / fps, phase2FocusHeight);
            }
        }
    }

    private IEnumerator PhaseChangeRoutine(bool changePhase = true)
    {
        state = State.PhaseChange;
        if (changePhase && !testRoarOnEveryHit) phase = 2; // en la prueba y en el tutorial no se cambia de fase
        SetColor(!changePhase || testRoarOnEveryHit ? BaseColor : phase2Color);
        PhaseSerial++;

        float roarTime = phase2ClipFrames > 0 ? phase2ClipFrames / Mathf.Max(1f, phase2ClipFps) : phaseChangeDuration;
        if (phase2ClipFrames > 0) { StartCoroutine(PhaseEventsRoutine()); StartCoroutine(PhaseCameraRoutine()); }

        // Invulnerable mientras ruge, para que no lo maten en plena transición.
        health.Invulnerable = true;
        yield return new WaitForSeconds(roarTime);
        health.Invulnerable = false;
        SetSwordPlanted(false); // por si el clip terminó antes del frame de sacarla

        nextAttackTime = Time.time + restTime;
        state = State.Chase;
    }

    // ---------- Tutorial de combate ----------

    [Header("Tutorial de combate")]
    [Tooltip("Marcado: el jefe se queda quieto (aunque Roach se acerque) hasta que el tutorial lo active con el grito. Lo quita el script TutorialCombat.")]
    [SerializeField] private bool dormantUntilTutorial = false;

    /// <summary>Se dispara cada vez que el jefe empieza un ataque (al empezar el aviso).</summary>
    public event System.Action AttackWindupStarted;

    public void SetDormant(bool dormant) { dormantUntilTutorial = dormant; }

    /// <summary>Hace el grito de la fase 2 (con la cámara cinemática) SIN cambiar de fase, y luego empieza a pelear.</summary>
    public void BeginTutorialEncounter()
    {
        dormantUntilTutorial = false;
        if (state != State.Idle && state != State.Chase) return;
        IsEngaged = true;
        StartCoroutine(PhaseChangeRoutine(false));
    }

    // Recorrido total de la embestida: el normal más los metros extra para pasar de largo.
    private float LungeDistance(BossAttack attack)
    {
        return attack.lungeDistance + chargeExtraDistance;
    }

    // Activa o desactiva la colisión entre el boss y el jugador (para que la embestida lo atraviese).
    private void SetPlayerCollision(bool collide)
    {
        if (playerCharacterController == null || controller == null) return;
        if (collide == !playerCollisionIgnored) return; // ya está en ese estado
        Physics.IgnoreCollision(controller, playerCharacterController, !collide);
        playerCollisionIgnored = !collide;
    }

    // ---------- Daño ----------

    private void DoHitCheck(BossAttack attack, float damage)
    {
        if (playerHitThisAttack || playerHealth == null) return;
        if (!IsPlayerInside(attack)) return;

        playerHitThisAttack = true;

        // El escudo decide si el golpe entra, se bloquea o se parrea.
        float finalDamage = damage;
        HitOutcome outcome = HitOutcome.Hit;
        if (playerShield != null)
            outcome = playerShield.ResolveHit(damage, transform, out finalDamage);

        // Modo prueba: el golpe no quita vida ni derriba, pero el escudo, el bloqueo y el parry sí funcionan.
        if (testNoDamage) finalDamage = 0f;

        bool damageApplied = false;
        float healthBefore = playerHealth.Current;
        if (finalDamage > 0f)
            damageApplied = playerHealth.TakeDamage(finalDamage); // respeta los i-frames de la esquiva

        if (debugLog)
            Debug.Log("[BossAI] '" + attack.name + "' (" + outcome + "): daño del ataque " + damage.ToString("F1") + ", daño final " + finalDamage.ToString("F1")
                      + ", vida de Roach " + healthBefore.ToString("F1") + " -> " + playerHealth.Current.ToString("F1") + " de " + playerHealth.Max.ToString("F0")
                      + (damageApplied ? "" : " (no se aplicó)"), playerHealth);

        // La Embestida, el Barrido, el Pisotón y el Zarpazo derriban al jugador (solo si el golpe sí entró, no si lo bloqueas).
        // El Zarpazo usa su propia animación de derribo; los demás, la de siempre.
        bool knocksDown = (attack.shape == AttackShape.Charge && knockdownOnCharge)
                          || (attack.shape == AttackShape.Fan && knockdownOnSweep)
                          || (attack.shape == AttackShape.Ring && knockdownOnStomp)
                          || (attack.shape == AttackShape.TipSphere && knockdownOnZarpazo);
        if (damageApplied && knocksDown && outcome != HitOutcome.Blocked && playerMovement != null)
            playerMovement.StartKnockdown(transform.position,
                attack.shape == AttackShape.TipSphere ? PlayerController.KnockdownKind.Zarpazo : PlayerController.KnockdownKind.Standard);

        // Racha de parries: el parry suma, un golpe que entra completo la reinicia, un bloqueo la conserva.
        if (playerShield != null) playerShield.RegisterOutcome(outcome, damageApplied);

        if (outcome == HitOutcome.Parried)
        {
            if (parrySparksEnabled && player != null)
            {
                // Chispas en el choque: delante de Roach, hacia el lado del boss.
                Vector3 toBoss = transform.position - player.position;
                toBoss.y = 0f;
                toBoss = toBoss.sqrMagnitude > 0.001f ? toBoss.normalized : player.forward;
                Vector3 point = player.position + Vector3.up * 1.3f + toBoss * 0.7f;
                // El parry que completa la racha (el que desbloquea el especial) suelta más chispas.
                float sparkK = playerShield != null && playerShield.ParriesRequired > 0 && playerShield.SpecialUnlocked ? 1.7f : 1f;
                ParrySparks.Spawn(point, toBoss + Vector3.up * 0.35f, parrySparksIntensity * sparkK);
            }
            Stagger();
        }
    }

    [Header("Chispas del parry")]
    [SerializeField] private bool parrySparksEnabled = true;
    [Tooltip("1 = normal. Sube para más chispas y más luz.")]
    [SerializeField, Range(0.2f, 3f)] private float parrySparksIntensity = 1.2f;

    private float EffectiveRadius(BossAttack attack)
    {
        return attack.radius * hitboxSizeMultiplier;
    }

    // Solo cuenta la distancia horizontal: el centro del boss queda más alto que el jugador
    // y una esfera 3D pasaría por encima de él sin tocarlo.
    private bool IsPlayerInside(BossAttack attack)
    {
        if (attack.shape == AttackShape.Fan) return IsInsideFan(attack);

        Vector3 toPlayer = player.position - GetHitCenter(attack);
        toPlayer.y = 0f;
        if (toPlayer.magnitude <= EffectiveRadius(attack) + playerRadius) return true;

        // Embestida: la espada completa también cuenta, no solo el cuerpo del boss.
        if (attack.shape == AttackShape.Charge && IsPlayerOnBlade()) return true;
        return false;
    }

    // Distancia horizontal del jugador a la hoja (el segmento pivote-punta) menor al radio de la espada.
    private bool IsPlayerOnBlade()
    {
        if (chargeBladeHitRadius <= 0f || weaponPivot == null || weaponTip == null) return false;

        Vector3 a = weaponPivot.position; a.y = 0f;
        Vector3 b = weaponTip.position; b.y = 0f;
        Vector3 p = player.position; p.y = 0f;

        Vector3 ab = b - a;
        float lengthSqr = ab.sqrMagnitude;
        float k = lengthSqr > 0.0001f ? Mathf.Clamp01(Vector3.Dot(p - a, ab) / lengthSqr) : 0f;
        Vector3 closest = a + ab * k;

        return (p - closest).magnitude <= chargeBladeHitRadius * hitboxSizeMultiplier + playerRadius;
    }

    // Centro de la esfera de daño (a la altura del jugador). No aplica al abanico.
    private Vector3 GetHitCenter(BossAttack attack)
    {
        Vector3 center;

        switch (attack.shape)
        {
            case AttackShape.Ring:
                center = transform.position;
                break;

            case AttackShape.Charge:
                center = transform.position + FlatForward() * attack.reach;
                break;

            default: // TipSphere: donde cae la punta al terminar el golpe
                if (animatorControlsWeapon && weaponTip != null)
                    center = weaponTip.position; // la punta real, movida por la animación
                else if (bladeReady)
                    center = TipWorldForPose(AimPose(GetCrossDirection(zarpazoDrop, 0f)));
                else
                    center = transform.position + FlatForward() * attack.reach;
                break;
        }

        center.y = player != null ? player.position.y : transform.position.y;
        return center;
    }

    // ---------- Abanico (Barrido) ----------

    private float FanRange(BossAttack attack)
    {
        return attack.reach + EffectiveRadius(attack);
    }

    private bool IsInsideFan(BossAttack attack)
    {
        Vector3 toPlayer = player.position - transform.position;
        toPlayer.y = 0f;
        float distance = toPlayer.magnitude;
        if (distance > FanRange(attack) + playerRadius) return false;
        if (distance < 0.1f) return true;

        return Vector3.Angle(FlatForward(), toPlayer) <= attack.arcAngle * 0.5f;
    }

    private void LogMiss(BossAttack attack)
    {
        float distance;
        float needed;

        if (attack.shape == AttackShape.Fan)
        {
            Vector3 d = player.position - transform.position;
            d.y = 0f;
            distance = d.magnitude;
            needed = FanRange(attack) + playerRadius;
        }
        else
        {
            Vector3 d = player.position - GetHitCenter(attack);
            d.y = 0f;
            distance = d.magnitude;
            needed = EffectiveRadius(attack) + playerRadius;
        }

        Debug.Log("[BossAI] '" + attack.name + "' no tocó al jugador: distancia " + distance.ToString("F1") +
                  ", debe ser menor a " + needed.ToString("F1") +
                  (attack.shape == AttackShape.Fan ? " y estar dentro del ángulo del abanico" : "") +
                  ". Sube Reach y Radius de ese ataque.", this);
    }

    // ---------- Poses de la espada ----------

    // Guarda cómo está la espada en reposo (para animarla y volver a esa pose).
    private void CaptureRest()
    {
        bladeReady = false;
        if (weaponPivot == null) return;

        restRotation = weaponPivot.localRotation;
        restPivotLocalPos = weaponPivot.localPosition;

        if (weaponTip == null) return;

        Transform parent = weaponPivot.parent;
        Vector3 tipInParent = parent != null ? parent.InverseTransformPoint(weaponTip.position) : weaponTip.position;
        restTipOffset = tipInParent - restPivotLocalPos;
        bladeReady = restTipOffset.sqrMagnitude > 0.0001f;
    }

    // Rotación del pivote para que la punta apunte hacia "directionBoss" (en el espacio local del boss).
    // Funciona sin importar hacia dónde apunte el modelo en reposo.
    private Quaternion AimPose(Vector3 directionBoss)
    {
        Vector3 world = transform.TransformDirection(directionBoss);
        Vector3 inParent = weaponPivot.parent != null ? weaponPivot.parent.InverseTransformDirection(world) : world;
        if (inParent.sqrMagnitude < 0.0001f) return restRotation;

        Quaternion delta = Quaternion.FromToRotation(restTipOffset.normalized, inParent.normalized);
        return delta * restRotation;
    }

    // Posición en el mundo de la punta si el pivote tuviera esa rotación.
    private Vector3 TipWorldForPose(Quaternion pose)
    {
        Quaternion delta = pose * Quaternion.Inverse(restRotation);
        Vector3 local = restPivotLocalPos + delta * restTipOffset;
        return weaponPivot.parent != null ? weaponPivot.parent.TransformPoint(local) : local;
    }

    // Lado de la mano: +1 si el pivote está a la derecha del boss, -1 si está a la izquierda.
    private float HandSide()
    {
        float side = transform.InverseTransformPoint(weaponPivot.position).x >= 0f ? 1f : -1f;
        return mirrorSlash ? -side : side;
    }

    // Dirección (espacio local del boss) para que la punta caiga al frente del boss.
    // overshoot 0 = sobre la línea central, 1 = casi al lado opuesto de la mano.
    private Vector3 GetCrossDirection(float drop, float overshoot)
    {
        Vector3 pivotBoss = transform.InverseTransformPoint(weaponPivot.position);
        float length = (transform.InverseTransformPoint(weaponTip.position) - pivotBoss).magnitude;

        float y = drop * length;
        float flat = Mathf.Sqrt(Mathf.Max(length * length - y * y, 0f)); // largo de la hoja sobre el suelo

        float targetX = -HandSide() * overshoot * flat;                  // posición lateral de la punta (0 = centro)
        float sideways = Mathf.Clamp(targetX - pivotBoss.x, -flat * 0.95f, flat * 0.95f);
        float forward = Mathf.Sqrt(Mathf.Max(flat * flat - sideways * sideways, 0f));
        return new Vector3(sideways, y, forward);
    }

    private Vector3 GetSlashStartDirection()
    {
        Vector3 d = slashStartDirection;
        d.x = Mathf.Abs(d.x) * HandSide();
        return d;
    }

    // Poses de inicio y fin de la espada según el ataque.
    private void GetPoses(BossAttack attack, out Quaternion start, out Quaternion end)
    {
        if (attack.shape == AttackShape.Fan)
        {
            strikeFromDir = GetSlashStartDirection();
            strikeToDir = GetCrossDirection(slashEndDrop, slashEndOvershoot);
        }
        else
        {
            strikeFromDir = raiseDirection;
            strikeToDir = GetCrossDirection(zarpazoDrop, 0f);
        }

        start = AimPose(strikeFromDir);
        end = AimPose(strikeToDir);
    }

    private void PoseWindup(float k)
    {
        k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(k));
        SetPose(Quaternion.Slerp(restRotation, poseStart, k));
    }

    private void PoseStrike(float k)
    {
        k = Mathf.Clamp01(k);
        if (!weaponAnimationEnabled) return;

        if (currentAttack != null && currentAttack.shape == AttackShape.Fan)
        {
            // Barrido: visto de frente, la punta sube y baja en línea recta (diagonal).
            // Se interpolan solo derecha/izquierda y arriba/abajo; el frente se calcula para mantener el largo de la hoja.
            Vector3 a = strikeFromDir.normalized;
            Vector3 b = strikeToDir.normalized;
            float x = Mathf.Lerp(a.x, b.x, k);
            float y = Mathf.Lerp(a.y, b.y, k);
            float z = Mathf.Sqrt(Mathf.Max(0f, 1f - x * x - y * y));
            SetPose(AimPose(new Vector3(x, y, z)));
        }
        else
        {
            // Zarpazo: arco directo de arriba hacia abajo.
            SetPose(AimPose(Vector3.Slerp(strikeFromDir, strikeToDir, k)));
        }
    }

    private void PoseRecover(float k)
    {
        SetPose(Quaternion.Slerp(poseEnd, restRotation, Mathf.Clamp01(k)));
    }

    private void SetPose(Quaternion pose)
    {
        if (weaponPivot != null && weaponAnimationEnabled) weaponPivot.localRotation = pose;
    }

    private void ResetPose()
    {
        if (weaponPivot != null && weaponAnimationEnabled) weaponPivot.localRotation = restRotation;
    }

    // ---------- Marcador de la embestida (en el piso, visible sin Gizmos) ----------

    // Dibuja la franja por la que pasará la zona de daño y un círculo donde termina.
    private void UpdateChargeMarker(BossAttack attack, bool striking)
    {
        if (!showChargeMarker) return;

        Vector3 dir = striking ? chargeDir : FlatForward();
        float r = EffectiveRadius(attack) + playerRadius;

        Vector3 start = transform.position + dir * attack.reach;
        Vector3 end = start + dir * LungeDistance(attack);
        float y = GroundY(end) + 0.05f;
        start.y = y;
        end.y = y;

        if (chargeStrip == null) chargeStrip = CreateMarker(PrimitiveType.Cube);
        if (chargeDisc == null) chargeDisc = CreateMarker(PrimitiveType.Cylinder);

        Color color = striking ? new Color(1f, 0.1f, 0.05f, 0.45f) : new Color(1f, 0.9f, 0.1f, 0.35f);
        SetMarkerColor(chargeStrip, color);
        SetMarkerColor(chargeDisc, color);

        Vector3 middle = (start + end) * 0.5f;
        chargeStrip.transform.SetPositionAndRotation(middle, Quaternion.LookRotation(dir));
        chargeStrip.transform.localScale = new Vector3(r * 2f, 0.02f, LungeDistance(attack));

        chargeDisc.transform.SetPositionAndRotation(end, Quaternion.identity);
        chargeDisc.transform.localScale = new Vector3(r * 2.4f, 0.01f, r * 2.4f);
    }

    private void HideChargeMarker(bool destroy)
    {
        if (destroy)
        {
            if (chargeStrip != null) Destroy(chargeStrip);
            if (chargeDisc != null) Destroy(chargeDisc);
            chargeStrip = null;
            chargeDisc = null;
            return;
        }

        if (chargeStrip != null) chargeStrip.SetActive(false);
        if (chargeDisc != null) chargeDisc.SetActive(false);
    }

    private GameObject CreateMarker(PrimitiveType type)
    {
        GameObject marker = GameObject.CreatePrimitive(type);
        marker.name = "ChargeMarker";

        Collider col = marker.GetComponent<Collider>();
        if (col != null) Destroy(col);

        Renderer rend = marker.GetComponent<Renderer>();
        rend.material = new Material(Shader.Find("Sprites/Default"));
        rend.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        rend.receiveShadows = false;
        return marker;
    }

    private static void SetMarkerColor(GameObject marker, Color color)
    {
        marker.SetActive(true);
        marker.GetComponent<Renderer>().material.color = color;
    }

    // Altura del piso bajo un punto (ignora al boss y al jugador).
    private float GroundY(Vector3 point)
    {
        float fallback = player != null ? player.position.y : transform.position.y;
        Vector3 origin = new Vector3(point.x, Mathf.Max(transform.position.y, fallback) + 5f, point.z);

        RaycastHit[] hits = Physics.RaycastAll(origin, Vector3.down, 60f, ~0, QueryTriggerInteraction.Ignore);
        float bestDistance = float.MaxValue;
        float groundY = fallback;

        foreach (RaycastHit hit in hits)
        {
            if (hit.collider.transform.IsChildOf(transform) || hit.collider.transform.IsChildOf(player)) continue;
            if (hit.distance < bestDistance)
            {
                bestDistance = hit.distance;
                groundY = hit.point.y;
            }
        }

        return groundY;
    }

    // ---------- Temblor, polvo y tierra ----------

    // Cada ataque hace temblar la pantalla cuando cae, aunque el jugador esté lejos o lo haya esquivado.
    private void ShakeCamera()
    {
        if (attackShakeEnabled && cameraShaker != null)
            cameraShaker.Shake(attackShakeDuration, attackShakeMagnitude);
    }

    private void SpawnImpactDust(BossAttack attack)
    {
        if (!dustEnabled) return;

        float r = EffectiveRadius(attack);

        switch (attack.shape)
        {
            case AttackShape.Ring:
                SpawnDustAt(transform.position, r * 0.9f, 1.4f, 30, true);
                break;

            case AttackShape.TipSphere:
                SpawnDustAt(GetHitCenter(attack), r * 0.6f, 1.1f, 18, true);
                break;

            case AttackShape.Fan:
                float half = attack.arcAngle * 0.5f * 0.8f;
                for (int i = 0; i < 5; i++)
                {
                    float angle = Mathf.Lerp(-half, half, i / 4f);
                    Vector3 point = transform.position + Quaternion.AngleAxis(angle, Vector3.up) * FlatForward() * attack.reach * 0.8f;
                    SpawnDustAt(point, 1.2f, 1f, 10, i % 2 == 0);
                }
                break;

            case AttackShape.Charge:
                SpawnDustAt(transform.position, r * 0.8f, 1.6f, 35, true);
                break;
        }
    }

    private void SpawnDustAt(Vector3 position, float spread, float size, int count, bool debris)
    {
        position.y = GroundY(position) + 0.05f;
        ImpactDust.Burst(position, spread, size * dustSizeMultiplier, count, dustColor, debrisColor, debris);
    }

    // ---------- Aturdimiento, daño recibido, muerte ----------

    private float staggerEndTime;
    private float staggerStartTime;
    private float riposteOpenAt;
    private float riposteCloseAt;
    private bool specialLock; // el ataque especial en curso mantiene la ventana abierta

    /// <summary>Está en el suelo y el jugador puede hacerle el ataque especial (entre los frames de caída y de levantarse).</summary>
    public bool IsRiposteWindow => IsStaggered && ((Time.time >= riposteOpenAt && Time.time < riposteCloseAt) || specialLock);
    /// <summary>Segundos desde que lo aturdió el parry.</summary>
    public float StaggerElapsed => IsStaggered ? Time.time - staggerStartTime : 0f;

    /// <summary>El boss está aturdido por un parry (es el momento del contraataque).</summary>
    public bool IsDead => state == State.Dead;
    public bool IsStaggered => state == State.Staggered;

    /// <summary>Segundos que le quedan de aturdimiento (0 si no está aturdido).</summary>
    public float StaggerTimeLeft => IsStaggered ? Mathf.Max(0f, staggerEndTime - Time.time) : 0f;

    // ---------- Salir volando (golpe del ataque especial) ----------

    [Header("Salir volando (ataque especial)")]
    [Tooltip("Frames totales del clip de salir volando (recortado). 120 a 60 fps = 2 s.")]
    [SerializeField] private int knockbackClipFrames = 120;
    [SerializeField] private float knockbackClipFps = 60f;
    [Tooltip("Frame del clip en que sale disparado.")]
    [SerializeField] private int knockbackTakeoffFrame = 10;
    [Tooltip("Frame del clip en que cae al piso.")]
    [SerializeField] private int knockbackLandFrame = 24;
    [Tooltip("Metros que sale volando hacia atrás (entre el frame de salida y el de caída).")]
    [SerializeField] private float knockbackDistance = 8f;
    [Tooltip("Metros EXTRA que se eleva en el vuelo, además de la altura que ya trae la animación. Sube para que vuele más alto.")]
    [SerializeField] private float knockbackExtraHeight = 2f;
    private bool knockbackFlying;

    /// <summary>Está saliendo volando por el golpe del ataque especial y quedando en el suelo.</summary>
    public bool IsKnockedBack => state == State.KnockedBack || (state == State.Dead && DiedAfterKnockback);
    /// <summary>Murió por el golpe del ataque especial: sale volando y se queda tirado, sin levantarse.</summary>
    public bool DiedAfterKnockback { get; private set; }
    [Tooltip("Frames del clip de levantarse (recortado). 0 = no hay animación de levantarse: pasa directo a caminar.")]
    [SerializeField] private int getUpClipFrames = 120;
    [SerializeField] private float getUpClipFps = 60f;

    /// <summary>Se está levantando después de estar tirado (se le puede hacer daño normal).</summary>
    public bool IsGettingUp => state == State.GettingUp;
    public int GetUpSerial { get; private set; }

    /// <summary>Sube 1 cada vez que sale volando.</summary>
    public int KnockbackSerial { get; private set; }

    [Header("Salir volando (ataque especial)")]
    [Tooltip("Si está activo, sale disparado siempre hacia ATRÁS de su propio cuerpo (como lo anima el clip), sin importar dónde cayó Roach. Si no, se aleja del punto del golpe.")]
    public bool knockbackAlongBodyBack = true;

    private Vector3 KnockbackDirection(Vector3 fromPosition)
    {
        Vector3 back = -transform.forward;
        back.y = 0f;
        if (knockbackAlongBodyBack && back.sqrMagnitude > 0.01f) return back.normalized;

        Vector3 away = transform.position - fromPosition;
        away.y = 0f;
        return away.sqrMagnitude > 0.01f ? away.normalized : back.normalized;
    }

    /// <summary>El golpe del ataque especial lo manda volando, lejos de ese punto.</summary>
    public void Knockback(Vector3 fromPosition)
    {
        if (state == State.Dead) return;

        StopAllCoroutines();
        flashRoutine = null;
        ResetPose();
        HideChargeMarker(false);
        health.DamageTakenMultiplier = 1f;
        specialLock = false;

        Vector3 away = KnockbackDirection(fromPosition);
        StartCoroutine(KnockbackRoutine(away));
    }

    /// <summary>El golpe del ataque especial lo mató: sale volando igual, pero se queda tirado (no se levanta).</summary>
    public void DeathKnockback(Vector3 fromPosition)
    {
        if (state != State.Dead || DiedAfterKnockback) return;
        DiedAfterKnockback = true;

        Vector3 away = KnockbackDirection(fromPosition);
        StartCoroutine(KnockbackRoutine(away, true));
    }

    private IEnumerator KnockbackRoutine(Vector3 away, bool lethal = false)
    {
        if (!lethal)
        {
            state = State.KnockedBack;
            telegraphing = false;
            hitboxActive = false;
            currentAttack = null;
            SetColor(staggerColor);
        }
        KnockbackSerial++;

        float fps = Mathf.Max(1f, knockbackClipFps);
        float total = Mathf.Max(0.2f, knockbackClipFrames / fps);
        float takeoff = knockbackTakeoffFrame / fps;
        float land = Mathf.Max(takeoff + 0.02f, knockbackLandFrame / fps);

        float t = 0f;
        while (t < total)
        {
            float dt = Time.deltaTime;
            float from = Mathf.Max(t, takeoff);
            t += dt;
            float to = Mathf.Min(t, land);

            // Solo se desplaza entre el frame en que sale disparado y el que cae. El resto del clip lo ve tirado en el suelo.
            if (to > from)
            {
                float s0 = (from - takeoff) / (land - takeoff);
                float s1 = (to - takeoff) / (land - takeoff);

                // Arco extra de altura (se suma a la altura que ya trae la animación). Sin gravedad mientras vuela.
                knockbackFlying = true;
                float dy = knockbackExtraHeight * 4f * (s1 * (1f - s1) - s0 * (1f - s0));
                controller.Move(away * (knockbackDistance * (s1 - s0)) + Vector3.up * dy);
            }
            else if (knockbackFlying)
            {
                knockbackFlying = false;
                verticalVelocity = 0f;
            }

            yield return null;
        }
        knockbackFlying = false;
        verticalVelocity = 0f;

        // Murió por el golpe: se queda tirado para siempre.
        if (lethal) yield break;

        // Tirado en el suelo terminó: se levanta (con la animación de levantarse, si hay frames puestos).
        if (getUpClipFrames > 0)
        {
            GetUpFromKneel = false;
            state = State.GettingUp;
            GetUpSerial++;
            yield return new WaitForSeconds(getUpClipFrames / Mathf.Max(1f, getUpClipFps));
        }

        nextAttackTime = Time.time + restTime;
        state = State.Chase;
        SetColor(BaseColor);
    }

    /// <summary>Alarga el aturdimiento hasta ese momento (Time.time). Nunca lo acorta.</summary>
    public void ExtendStagger(float untilTime)
    {
        if (!IsStaggered) return;
        specialLock = true;
        if (untilTime > staggerEndTime) staggerEndTime = untilTime;
    }

    // Un parry interrumpe el ataque: el boss queda aturdido y recibe más daño.
    private void Stagger()
    {
        if (state == State.Dead) return;

        StopAllCoroutines();
        flashRoutine = null;
        ResetPose();
        HideChargeMarker(false);
        StartCoroutine(StaggerRoutine());
    }

    private IEnumerator StaggerRoutine()
    {
        state = State.Staggered;
        telegraphing = false;
        hitboxActive = false;
        currentAttack = null;

        SetColor(staggerColor);

        // El aturdimiento dura lo que el clip de la caída (si pusiste sus frames); la ventana del contraataque va dentro.
        float fps = Mathf.Max(1f, staggerClipFps);
        // El aturdimiento llega hasta el frame en que empieza a levantarse (se corta ahí y entra el clip de levantarse de rodillas).
        float total = staggerClipFrames > 0 ? Mathf.Min(riposteEndFrame, staggerClipFrames) / fps : staggerDuration;
        staggerStartTime = Time.time;
        staggerEndTime = staggerStartTime + total;
        riposteOpenAt = staggerStartTime + (staggerClipFrames > 0 ? riposteStartFrame / fps : 0f);
        riposteCloseAt = staggerStartTime + (staggerClipFrames > 0 ? riposteEndFrame / fps : total);
        specialLock = false;

        health.DamageTakenMultiplier = 1f;
        while (Time.time < staggerEndTime) // el contraataque puede alargar el aturdimiento
        {
            // Recibe daño extra solo mientras está en el suelo (ventana del contraataque).
            health.DamageTakenMultiplier = IsRiposteWindow ? riposteDamageMultiplier : 1f;
            yield return null;
        }

        specialLock = false;
        health.DamageTakenMultiplier = 1f;

        // Nadie lo atacó con el especial: se levanta de rodillas (puedes pegarle normal mientras tanto).
        if (kneelGetUpClipFrames > 0)
        {
            GetUpFromKneel = true;
            state = State.GettingUp;
            GetUpSerial++;
            yield return new WaitForSeconds(kneelGetUpClipFrames / Mathf.Max(1f, kneelGetUpClipFps));
        }

        nextAttackTime = Time.time + restTime;
        state = State.Chase;
        SetColor(BaseColor);
    }

    [Header("Pruebas")]
    [Tooltip("SOLO PARA PROBAR: cada golpe que recibe activa el grito de la mitad de vida. Desmárcalo para volver a lo normal.")]
    [SerializeField] private bool testRoarOnEveryHit = false;

    private void OnDamaged(float amount)
    {
        if (testRoarOnEveryHit && state != State.Dead && state != State.PhaseChange && health.Current > 0f)
        {
            StopAllCoroutines();
            flashRoutine = null;
            ResetPose();
            HideChargeMarker(false);
            hitboxActive = false;
            telegraphing = false;
            currentAttack = null;
            knockbackFlying = false;
            specialLock = false;
            health.DamageTakenMultiplier = 1f;
            SetPlayerCollision(true);
            StartCoroutine(PhaseChangeRoutine());
            return;
        }

        if (telegraphing || state == State.Dead) return;

        if (flashRoutine != null) StopCoroutine(flashRoutine);
        flashRoutine = StartCoroutine(HitFlashRoutine());
    }

    private IEnumerator HitFlashRoutine()
    {
        SetColor(hitFlashColor);
        yield return new WaitForSeconds(0.08f);
        SetColor(BaseColor);
        flashRoutine = null;
    }

    private void OnDied()
    {
        state = State.Dead;
        IsEngaged = false;
        hitboxActive = false;
        StopAllCoroutines();
        HideChargeMarker(true);
    }

    // ---------- Utilidades ----------

    private Vector3 FlatDirectionToPlayer()
    {
        Vector3 d = player.position - transform.position;
        d.y = 0f;
        return d;
    }

    private Vector3 FlatForward()
    {
        Vector3 f = transform.forward;
        f.y = 0f;
        return f.sqrMagnitude > 0.0001f ? f.normalized : Vector3.forward;
    }

    [Header("Giro cuando estás muy cerca")]
    [Tooltip("No gira si ya te está mirando con menos de estos grados de diferencia. Evita que tiemble de lado a lado.")]
    [SerializeField] private float faceDeadZoneDegrees = 4f;
    [Tooltip("Dentro de esta distancia (metros) gira cada vez más despacio, porque cualquier movimiento tuyo cambia mucho el ángulo.")]
    [SerializeField] private float closeTurnDistance = 3f;
    [Tooltip("Qué tanto gira cuando estás pegado a él (0.25 = a un cuarto de la velocidad normal).")]
    [SerializeField, Range(0.05f, 1f)] private float closeTurnMinMultiplier = 0.25f;
    [Tooltip("Si estás más cerca que esto (metros, entre centros), deja de girar del todo.")]
    [SerializeField] private float faceMinDistance = 0.8f;

    [Header("Giro suavizado (pegado a ti)")]
    [Tooltip("Segundos de retraso con que el jefe 'sigue' tu posición cuando estás pegado a él. Más alto = menos nervioso, pero tarda más en orientarse al rodearlo.")]
    [SerializeField] private float aimSmoothClose = 0.35f;
    [Tooltip("A partir de cuántos metros (entre bordes) deja de suavizar y te sigue directo.")]
    [SerializeField] private float closeSmoothDistance = 4f;
    [Tooltip("Velocidad máxima de giro (grados por segundo) cuando estás pegado. Lejos puede girar más rápido.")]
    [SerializeField] private float closeMaxTurnRate = 150f;
    [SerializeField] private float farMaxTurnRate = 540f;

    private Vector3 aimPoint, aimVelocity;
    private float lastAimTime = -99f;

    // Gira hacia el jugador. Apunta a una versión suavizada de tu posición (más suave cuanto más pegado estés),
    // con zona muerta y velocidad de giro limitada, para que tus pasos no lo hagan oscilar de lado a lado.
    private void FacePlayer(float speed)
    {
        Vector3 playerPos = player.position;
        Vector3 toReal = playerPos - transform.position; toReal.y = 0f;
        float dReal = toReal.magnitude;
        if (dReal < faceMinDistance || dReal < 0.001f) return;

        float edge = EdgeDistanceToPlayer(dReal);
        float farK = Mathf.Clamp01(edge / Mathf.Max(0.1f, closeSmoothDistance)); // 0 = pegado, 1 = lejos

        // Si hace rato que no apuntaba, empieza directo en tu posición.
        if (Time.time - lastAimTime > 0.25f) { aimPoint = playerPos; aimVelocity = Vector3.zero; }
        lastAimTime = Time.time;
        aimPoint = Vector3.SmoothDamp(aimPoint, playerPos, ref aimVelocity, Mathf.Lerp(aimSmoothClose, 0.02f, farK));

        Vector3 to = aimPoint - transform.position; to.y = 0f;
        if (to.sqrMagnitude < 0.0001f) return;

        Quaternion target = Quaternion.LookRotation(to.normalized);
        float angle = Quaternion.Angle(transform.rotation, target);
        if (angle < faceDeadZoneDegrees) return;

        float mult = Mathf.Lerp(closeTurnMinMultiplier, 1f, farK);
        float step = angle * Mathf.Clamp01(speed * mult * Time.deltaTime);
        step = Mathf.Min(step, Mathf.Lerp(closeMaxTurnRate, farMaxTurnRate, farK) * Time.deltaTime);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, target, step);
    }

    private void Face(Vector3 direction, float speed)
    {
        if (direction.sqrMagnitude < 0.001f) return;
        Quaternion target = Quaternion.LookRotation(direction);
        transform.rotation = Quaternion.Slerp(transform.rotation, target, speed * Time.deltaTime);
    }

    private void ApplyGravity()
    {
        if (controller.isGrounded && verticalVelocity < 0f) verticalVelocity = -2f;
        verticalVelocity += gravity * Time.deltaTime;
        controller.Move(Vector3.up * verticalVelocity * Time.deltaTime);
    }

    private void SetColor(Color color)
    {
        if (material != null) material.color = color;
    }

    // ---------- Gizmos ----------

    private void DrawFanGizmo(BossAttack attack, Color color, bool filled)
    {
        float y = player != null ? player.position.y : transform.position.y;
        Vector3 origin = transform.position;
        origin.y = y;

        Vector3 forward = FlatForward();
        float half = attack.arcAngle * 0.5f;
        float range = FanRange(attack) + playerRadius;
        const int steps = 16;

        Gizmos.color = color;
        Vector3 previous = origin + Quaternion.AngleAxis(-half, Vector3.up) * forward * range;
        Gizmos.DrawLine(origin, previous);
        for (int i = 1; i <= steps; i++)
        {
            float angle = Mathf.Lerp(-half, half, i / (float)steps);
            Vector3 point = origin + Quaternion.AngleAxis(angle, Vector3.up) * forward * range;
            Gizmos.DrawLine(previous, point);
            if (filled) Gizmos.DrawLine(origin, point);
            previous = point;
        }
        Gizmos.DrawLine(previous, origin);
    }

    // Línea de la zona de la embestida (inicio y final) con esfera de daño en ambos extremos.
    private void DrawChargeGizmo(BossAttack attack, Color color)
    {
        Vector3 dir = FlatForward();
        Vector3 start = GetHitCenter(attack);
        Vector3 end = start + dir * LungeDistance(attack);

        Gizmos.color = color;
        Gizmos.DrawLine(start, end);
        Gizmos.DrawWireSphere(start, EffectiveRadius(attack));
        Gizmos.DrawWireSphere(end, EffectiveRadius(attack));
    }

    // Amarillo = aviso, rojo = el golpe daña ahora (activa Gizmos en la vista Game).
    private void OnDrawGizmos()
    {
        if (!showAttackZones || state != State.Attack || currentAttack == null) return;

        switch (currentAttack.shape)
        {
            case AttackShape.Fan:
                DrawFanGizmo(currentAttack, hitboxActive ? new Color(1f, 0f, 0f, 0.8f) : Color.yellow, hitboxActive);
                break;

            case AttackShape.Charge:
                DrawChargeGizmo(currentAttack, hitboxActive ? Color.red : Color.yellow);
                if (hitboxActive)
                {
                    Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
                    Gizmos.DrawSphere(GetHitCenter(currentAttack), EffectiveRadius(currentAttack));
                }
                break;

            default: // TipSphere y Ring
                Vector3 center = GetHitCenter(currentAttack);
                if (!hitboxActive && currentAttack.shape == AttackShape.TipSphere)
                    center += FlatForward() * currentAttack.stepDistance; // donde quedará al terminar el avance
                if (hitboxActive)
                {
                    Gizmos.color = new Color(1f, 0f, 0f, 0.5f);
                    Gizmos.DrawSphere(center, EffectiveRadius(currentAttack));
                }
                else
                {
                    Gizmos.color = Color.yellow;
                    Gizmos.DrawWireSphere(center, EffectiveRadius(currentAttack));
                }
                break;
        }
    }

    // Vista previa de todos los ataques en la vista Scene, con el boss seleccionado y sin dar Play.
    // Déjalo con la espada en su pose de reposo (el pivote sin girar).
    private void OnDrawGizmosSelected()
    {
        if (Application.isPlaying || !showPreview || weaponPivot == null || weaponTip == null) return;

        CaptureRest();

        Color preview = new Color(0f, 0.9f, 1f);
        foreach (BossAttack attack in moveset)
        {
            Gizmos.color = preview;

            switch (attack.shape)
            {
                case AttackShape.Fan:
                    DrawFanGizmo(attack, preview, false);
                    break;

                case AttackShape.Charge:
                    DrawChargeGizmo(attack, preview);
                    break;

                case AttackShape.Ring:
                    Gizmos.DrawWireSphere(GetHitCenter(attack), EffectiveRadius(attack));
                    break;

                default: // TipSphere
                    if (bladeReady)
                    {
                        Vector3 start = GetHitCenter(attack);
                        Vector3 end = start + FlatForward() * attack.stepDistance;
                        Gizmos.DrawWireSphere(start, EffectiveRadius(attack));
                        Gizmos.DrawLine(start, end);
                        Gizmos.DrawWireSphere(end, EffectiveRadius(attack));
                    }
                    break;
            }
        }
    }
}

/// <summary>Deja un objeto quieto en el mundo (posición y rotación) aunque su padre se mueva. Lo usa BossAI para la espada clavada.</summary>
[DefaultExecutionOrder(32000)]
public class PinToWorldPose : MonoBehaviour
{
    private Vector3 pos;
    private Quaternion rot;
    private float sink, sinkTarget, sinkSpeed;
    private Vector3 handLocalPos;
    private Quaternion handLocalRot;

    private void Awake()
    {
        pos = transform.position;
        rot = transform.rotation;
        // Pose original respecto a la mano: se restaura exacta al soltarla (el hundimiento no se queda).
        handLocalPos = transform.localPosition;
        handLocalRot = transform.localRotation;
    }

    /// <summary>Suelta el objeto: vuelve a su posición y rotación originales en la mano, sin hundimiento.</summary>
    public void Release()
    {
        enabled = false;
        transform.localPosition = handLocalPos;
        transform.localRotation = handLocalRot;
        Destroy(this);
    }

    /// <summary>Hunde el objeto esos metros hacia abajo, en esos segundos (0 = de golpe).</summary>
    public void SinkTo(float meters, float seconds)
    {
        sinkTarget = meters;
        sinkSpeed = seconds > 0.001f ? Mathf.Abs(meters) / seconds : float.MaxValue;
        if (seconds <= 0.001f) sink = meters;
    }

    private void LateUpdate()
    {
        sink = Mathf.MoveTowards(sink, sinkTarget, sinkSpeed * Time.deltaTime);
        transform.SetPositionAndRotation(pos + Vector3.down * sink, rot);
    }
}