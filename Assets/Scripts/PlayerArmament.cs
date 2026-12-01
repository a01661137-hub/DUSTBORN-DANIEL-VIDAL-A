using UnityEngine;

/// <summary>
/// Roach empieza con la espada y el escudo guardados en la espalda. Al pulsar la tecla (R) / D-pad arriba
/// reproduce la animación "Draw" y, en los eventos DrawSword y DrawShield del clip, cada arma pasa de la
/// espalda a su mano. Con Roach armado, la misma tecla las guarda (sin animación) .
///
/// Preparación:
///  - Sword y Shield: los objetos de la espada y el escudo (los que hoy están en las manos).
///    Su posición/rotación actual dentro de la mano se guarda al empezar, así que déjalos bien puestos en la mano.
///  - Sword Back y Shield Back: dos objetos vacíos dentro del hueso Spine/Chest, donde se ven guardadas.
///  - En el clip "Draw": Animation Events DrawSword y DrawShield.
/// </summary>
[RequireComponent(typeof(PlayerController))]
public class PlayerArmament : MonoBehaviour
{
    [Header("Armas")]
    [Tooltip("El objeto de la espada (hoy hijo de la mano derecha).")]
    [SerializeField] private Transform sword;
    [Tooltip("El objeto del escudo (hoy hijo de la mano izquierda).")]
    [SerializeField] private Transform shield;

    [Header("Espalda")]
    [SerializeField] private Transform swordBack;
    [SerializeField] private Transform shieldBack;

    [Header("Pose guardada (relativa a su punto de la espalda)")]
    // El escudo vive aquí en el código (así el Inspector no lo pisa).
    private static readonly Vector3 ShieldBackPos = new Vector3(0.174f, 0.115f, -0.004f);
    private static readonly Vector3 ShieldBackEuler = new Vector3(-2.175f, 102.035f, 207.327f);
    private static readonly Vector3 ShieldBackScale = new Vector3(0.3674325f, 0.3674323f, 0.3674325f);
    // Pose del escudo EN LA MANO (también fija en el código).
    private static readonly Vector3 ShieldHandPos = new Vector3(-0.0431588f, -0.0563563f, 0.1028577f);
    private static readonly Vector3 ShieldHandEuler = new Vector3(-4.377f, 3.161f, 335.344f);
    private static readonly Vector3 ShieldHandScale = new Vector3(0.3674325f, 0.3674323f, 0.3674325f);
    private static readonly Vector3 swordBackPos = new Vector3(0.547f, 0.232f, 0.102f);
    private static readonly Vector3 swordBackEuler = new Vector3(37.727f, -235.032f, -195.035f);
    private static readonly Vector3 swordBackScale = new Vector3(0.3674323f, 0.3674325f, 0.3674321f);

    [Header("Controles")]
    [Tooltip("Sacar / guardar las armas. En el mando: D-pad arriba.")]
    [SerializeField] private KeyCode toggleKey = KeyCode.R;

    [Header("Animación")]
    [Tooltip("Cuánto dura sacar las armas (segundos). La animación se ajusta a este tiempo. Pon la duración real del clip para que no cambie su velocidad.")]
    [SerializeField] private float drawDuration = 2f;
    [Tooltip("Marcado: si no hay clip 'Draw' o no tiene los eventos, las armas pasan a las manos a la mitad del tiempo.")]
    [SerializeField] private bool fallbackWithoutEvents = true;

    [Tooltip("Velocidad de movimiento mientras sacas o guardas las armas (1 = normal, sin reducción; 0 = quieto).")]
    [SerializeField, Range(0f, 1f)] private float drawMoveSpeed = 1f;
    private bool slowedByDraw;

    [Header("Inicio")]
    [SerializeField] private bool startArmed = false;

    private PlayerController player;
    private Health health;

    private Transform swordHandParent, shieldHandParent;
    private Vector3 swordHandPos, shieldHandPos;
    private Quaternion swordHandRot, shieldHandRot;

    private Vector3 swordHandScale, shieldHandScale;     // escala local en la mano
    private Vector3 swordWorldScale, shieldWorldScale;   // tamaño real en el mundo (se conserva en la espalda)

    private bool swordInHand, shieldInHand;

    // Deja el objeto con el mismo tamaño real que tenía en la mano, aunque el padre nuevo tenga otra escala.
    private static void KeepWorldScale(Transform t, Vector3 worldScale)
    {
        Vector3 p = t.parent != null ? t.parent.lossyScale : Vector3.one;
        t.localScale = new Vector3(
            p.x != 0f ? worldScale.x / p.x : worldScale.x,
            p.y != 0f ? worldScale.y / p.y : worldScale.y,
            p.z != 0f ? worldScale.z / p.z : worldScale.z);
    }
    private bool sheathing;
    private float drawEndTime;
    private float drawStartTime;
    private bool eventsSeen;
    private bool fallbackDone;

    /// <summary>Roach tiene las armas en las manos (pueden atacar y guardiar).</summary>
    public bool IsArmed => swordInHand && shieldInHand;
    /// <summary>Está en medio de la animación de sacar las armas.</summary>
    public bool IsDrawing => Time.time < drawEndTime;
    /// <summary>La animación de sacar va al revés (guardando las armas).</summary>
    public bool IsSheathing => sheathing && IsDrawing;
    public float DrawDuration => drawDuration;
    /// <summary>Sube 1 cada vez que empieza a sacar las armas. Lo lee PlayerAnimator.</summary>
    public int DrawSerial { get; private set; }
    /// <summary>Si no hay armas asignadas el sistema no hace nada y Roach puede atacar siempre.</summary>
    public bool Enabled => sword != null || shield != null;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        health = GetComponent<Health>();

        if (sword != null)
        {
            swordHandParent = sword.parent;
            swordHandPos = sword.localPosition;
            swordHandRot = sword.localRotation;
            swordHandScale = sword.localScale;
            swordWorldScale = sword.lossyScale;
        }
        if (shield != null)
        {
            shieldHandParent = shield.parent;
            shieldHandPos = ShieldHandPos;
            shieldHandRot = Quaternion.Euler(ShieldHandEuler);
            shieldHandScale = ShieldHandScale;
            shieldWorldScale = shield.lossyScale;
        }

        // El Animator del modelo avisa de los eventos al objeto donde está él.
        Animator anim = GetComponentInChildren<Animator>();
        if (anim != null)
        {
            ArmamentEventRelay relay = anim.GetComponent<ArmamentEventRelay>();
            if (relay == null) relay = anim.gameObject.AddComponent<ArmamentEventRelay>();
            relay.target = this;
        }

        if (startArmed) { SetSword(true); SetShield(true); }
        else { SetSword(false); SetShield(false); }
    }

    private void Update()
    {
        if (!Enabled) return;
        if (health != null && health.IsDead) return;

        if (IsDrawing)
        {
            if (drawMoveSpeed < 0.999f)
            {
                player.SpeedMultiplier = drawMoveSpeed;
                slowedByDraw = true;
            }
            // Respaldo por si el clip no tiene los eventos.
            if (fallbackWithoutEvents && !eventsSeen && !fallbackDone && Time.time >= drawStartTime + drawDuration * 0.5f)
            {
                fallbackDone = true;
                SetSword(!sheathing);
                SetShield(!sheathing);
            }
            return;
        }

        // Terminó de guardar: las dos armas quedan en la espalda aunque el clip no tenga eventos.
        if (sheathing)
        {
            sheathing = false;
            SetSword(false);
            SetShield(false);
        }

        if (slowedByDraw)
        {
            slowedByDraw = false;
            if (!player.IsGuarding && !player.IsDrinking) player.SpeedMultiplier = 1f;
        }

        bool canToggle = !player.IsRolling && !player.IsJumping && !player.IsDrinking && !player.IsClimbing
                         && !player.ActionLocked && !player.IsGuarding;
        if (!canToggle || Cursor.lockState != CursorLockMode.Locked) return;

        if (GameInput.ArmDown(toggleKey))
        {
            if (IsArmed) StartDraw(true);
            else StartDraw(false);
        }
    }

    /// <summary>Las armas pasan a las manos al instante, sin animación (lo usa PlayerCombat al atacar con ellas guardadas).</summary>
    public void InstantDraw()
    {
        drawEndTime = 0f;
        sheathing = false;
        SetSword(true);
        SetShield(true);
    }

    /// <summary>La espada está en la mano.</summary>
    public bool SwordInHand => swordInHand;

    /// <summary>Guarda solo la espada en la espalda al instante (lo usa PlayerHealing). El escudo no se toca.</summary>
    public void SheathSwordOnly()
    {
        if (!swordInHand) return;
        drawEndTime = 0f;      // cancela cualquier sacado/guardado en curso
        sheathing = false;
        SetSword(false);
    }

    /// <summary>Pone solo la espada en la mano al instante (lo usa PlayerHealing al terminar).</summary>
    public void DrawSwordOnly()
    {
        if (swordInHand) return;
        drawEndTime = 0f;
        sheathing = false;
        SetSword(true);
    }

    private void StartDraw(bool reverse)
    {
        sheathing = reverse;
        drawStartTime = Time.time;
        drawEndTime = Time.time + Mathf.Max(0.2f, drawDuration);
        eventsSeen = false;
        fallbackDone = false;
        DrawSerial++;
    }

    [ContextMenu("Imprimir pose actual de las armas")]
    private void PrintPoses()
    {
        if (sword != null)
            Debug.Log("[PlayerArmament] Espada  pos " + sword.localPosition.ToString("F3") + "  rot " + sword.localEulerAngles.ToString("F3") + "  escala " + sword.localScale.ToString("F4"), this);
        if (shield != null)
            Debug.Log("[PlayerArmament] Escudo  pos " + shield.localPosition.ToString("F3") + "  rot " + shield.localEulerAngles.ToString("F3") + "  escala " + shield.localScale.ToString("F4"), this);
    }

    // ---- Los llama el relay desde los Animation Events del clip ----
    // Al sacar, el evento pone el arma en la mano; al guardar (clip al revés) la deja en la espalda.
    public void OnDrawSword() { eventsSeen = true; SetSword(!sheathing); }
    public void OnDrawShield() { eventsSeen = true; SetShield(!sheathing); }

    private void SetSword(bool inHand)
    {
        swordInHand = inHand;
        if (sword == null) return;
        if (inHand && swordHandParent != null)
        {
            sword.SetParent(swordHandParent, false);
            sword.localPosition = swordHandPos;
            sword.localRotation = swordHandRot;
            sword.localScale = swordHandScale;
        }
        else if (!inHand && swordBack != null)
        {
            sword.SetParent(swordBack, false);
            sword.localPosition = swordBackPos;
            sword.localRotation = Quaternion.Euler(swordBackEuler);
            if (swordBackScale.x > 0f) sword.localScale = swordBackScale;
            else KeepWorldScale(sword, swordWorldScale);
        }
        else if (!inHand) sword.gameObject.SetActive(false);
        if (inHand) sword.gameObject.SetActive(true);
    }

    private void SetShield(bool inHand)
    {
        shieldInHand = inHand;
        if (shield == null) return;
        if (inHand && shieldHandParent != null)
        {
            shield.SetParent(shieldHandParent, false);
            shield.localPosition = shieldHandPos;
            shield.localRotation = shieldHandRot;
            shield.localScale = shieldHandScale;
        }
        else if (!inHand && shieldBack != null)
        {
            shield.SetParent(shieldBack, false);
            shield.localPosition = ShieldBackPos;
            shield.localRotation = Quaternion.Euler(ShieldBackEuler);
            shield.localScale = ShieldBackScale;
        }
        else if (!inHand) shield.gameObject.SetActive(false);
        if (inHand) shield.gameObject.SetActive(true);
    }
}

/// <summary>
/// Se agrega solo al objeto del Animator. Recibe los Animation Events DrawSword y DrawShield del clip.
/// </summary>
public class ArmamentEventRelay : MonoBehaviour
{
    [HideInInspector] public PlayerArmament target;

    public void DrawSword() { if (target != null) target.OnDrawSword(); }
    public void DrawShield() { if (target != null) target.OnDrawShield(); }
}