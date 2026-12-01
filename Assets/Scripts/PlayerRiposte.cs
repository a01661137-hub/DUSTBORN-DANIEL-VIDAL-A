using System;
using System.Collections;
using UnityEngine;

/// <summary>
/// Ataque especial (contraataque): si parreas con éxito, el boss queda aturdido. Mientras sigue aturdido,
/// pulsa LT (o la tecla Special Key) y Roach salta sobre él y le cae con la espada hacia abajo.
///
/// Los tiempos salen de los frames de TU clip recortado (frame 0 = inicio del clip, no del archivo original).
/// Ejemplo del clip original frames 80-260 a 60 fps: despega en el original 102 -> Takeoff Frame 22,
/// impacta en el original 140 -> Impact Frame 60, Clip Frames 180.
///
/// En el Animator (capa base) crea un estado llamado SpecialAttack con ese clip, sin flechas.
/// Ponlo en ROACH.
/// </summary>
[RequireComponent(typeof(PlayerController), typeof(Health))]
public class PlayerRiposte : MonoBehaviour
{
    [Header("Controles")]
    [Tooltip("Tecla del ataque especial. En el mando es el gatillo izquierdo (LT).")]
    [SerializeField] private KeyCode specialKey = KeyCode.G;

    [Header("Frames de la animación (clip recortado)")]
    [SerializeField] private int clipFrames = 180;
    [SerializeField] private float clipFps = 60f;
    [Tooltip("Frame en que Roach despega.")]
    [SerializeField] private int takeoffFrame = 22;
    [Tooltip("Frame en que la espada pega.")]
    [SerializeField] private int impactFrame = 60;

    [Header("Ataque")]
    [Tooltip("Velocidad de la animación y de todo el ataque. 1 = normal, 1.5 = 50% más rápido, 0.7 = más lento. El despegue, el impacto y la duración se ajustan solos.")]
    [SerializeField] private float animationSpeed = 1f;
    [SerializeField] private float damage = 75f;
    [Tooltip("Altura máxima del salto (metros).")]
    [SerializeField] private float jumpHeight = 3f;
    [Tooltip("A qué distancia horizontal del centro del boss cae Roach. Baja para pegarle más cerca; sube si cae encima del boss.")]
    [SerializeField] private float landDistance = 3f;
    [Tooltip("Lo mínimo que avanza Roach en el salto (metros), aunque ya esté cerca del boss. Sube para un salto más largo.")]
    [SerializeField] private float minJumpDistance = 3f;
    [Tooltip("Distancia máxima al boss para poder usar el ataque especial.")]
    [SerializeField] private float maxStartDistance = 18f;
    [Tooltip("Segundos extra que se mantiene aturdido el boss después del impacto, para que no te golpee al caer.")]
    [SerializeField] private float staggerAfterImpact = 0.8f;
    [Tooltip("Qué tan rápido gira Roach hacia el boss (grados por segundo).")]
    [SerializeField] private float turnSpeed = 720f;

    [Header("Cámara lenta (frames del clip recortado)")]
    [SerializeField] private bool slowMotionEnabled = true;
    [Tooltip("Frame del clip RECORTADO en que empieza la cámara lenta (frame del original menos el frame donde empieza tu recorte). El pico del salto queda a la mitad entre Takeoff Frame e Impact Frame.")]
    [SerializeField] private int slowStartFrame = 30;
    [Tooltip("Frame del clip en que termina la cámara lenta.")]
    [SerializeField] private int slowEndFrame = 54;
    [Tooltip("Velocidad del tiempo durante la cámara lenta. 1 = normal, 0.25 = cuatro veces más lento.")]
    [SerializeField, Range(0.05f, 1f)] private float slowMoScale = 0.25f;
    [Tooltip("Segundos reales que tarda en entrar y salir de la cámara lenta.")]
    [SerializeField] private float slowMoBlendTime = 0.06f;

    [Header("Cámara que sigue el salto")]
    [Tooltip("Segundos antes del despegue en que la cámara empieza a ir de perfil.")]
    [SerializeField] private float cameraLeadTime = 0.15f;
    [Tooltip("Segundos después del impacto en que la cámara sigue de perfil antes de soltarse.")]
    [SerializeField] private float cameraHoldAfterImpact = 0.6f;

    [Header("Pruebas")]
    [Tooltip("Permite usar el ataque especial sin parry (el boss no necesita estar aturdido). Solo para probar.")]
    [SerializeField] private bool allowWithoutParry = false;

    private PlayerController player;
    private Health health;
    private PlayerShield shield;
    private PlayerArmament armament;
    private CharacterController controller;
    private BossAI boss;
    private Coroutine routine;

    public bool IsActive => routine != null;
    /// <summary>La cámara debe seguir el salto de perfil / tres cuartos.</summary>
    public bool CameraActive { get; private set; }
    private float baseFixedDelta;
    /// <summary>Sube 1 cada vez que empieza el ataque especial.</summary>
    public int SpecialSerial { get; private set; }
    // Todos los tiempos se dividen entre la velocidad: a 2 el ataque dura la mitad (animación, despegue e impacto).
    private float Speed => Mathf.Max(0.1f, animationSpeed);
    public float TotalDuration => Mathf.Max(0.1f, clipFrames / Mathf.Max(1f, clipFps) / Speed);
    public float TakeoffTime => takeoffFrame / Mathf.Max(1f, clipFps) / Speed;
    public float ImpactTime => impactFrame / Mathf.Max(1f, clipFps) / Speed;
    /// <summary>Posición del boss (para que la cámara lo encuadre).</summary>
    public Transform Target => boss != null ? boss.transform : null;

    // Momentos del ataque: la cámara se engancha aquí en el siguiente paso.
    public event Action Started;   // al pulsar el botón
    public event Action Takeoff;   // al despegar
    public event Action Impact;    // al pegar
    public event Action Finished;  // al terminar

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        health = GetComponent<Health>();
        shield = GetComponent<PlayerShield>();
        armament = GetComponent<PlayerArmament>();
        controller = GetComponent<CharacterController>();
    }

    private void Update()
    {
        if (routine != null) return;
        if (health.IsDead) return;
        if (Cursor.lockState != CursorLockMode.Locked) return;
        if (!GameInput.SpecialDown(specialKey)) return;

        if (player.IsRolling || player.IsJumping || player.IsDrinking || player.IsClimbing
            || player.IsKnockedDown || player.IsStunned || player.ActionLocked) return;

        if (boss == null) boss = FindFirstObjectByType<BossAI>();
        if (boss == null) return;

        // Solo con el boss en el suelo (entre el frame de caída y el de levantarse), no durante la caída ni al levantarse.
        bool canRiposte = boss.IsRiposteWindow || allowWithoutParry;
        if (!canRiposte) return;
        // Hace falta la racha de parries seguidos (por defecto 3), salvo en modo prueba.
        if (!allowWithoutParry && shield != null && !shield.SpecialUnlocked) return;

        Vector3 toBoss = boss.transform.position - transform.position;
        toBoss.y = 0f;
        if (toBoss.magnitude > maxStartDistance) return;

        routine = StartCoroutine(SpecialRoutine());
    }

    private IEnumerator SpecialRoutine()
    {
        SpecialSerial++;
        if (shield != null) { shield.CancelGuard(); shield.ConsumeSpecial(); }
        if (armament != null && armament.Enabled && !armament.IsArmed) armament.InstantDraw();

        float total = TotalDuration;
        float takeoff = Mathf.Clamp(TakeoffTime, 0f, total);
        float impact = Mathf.Clamp(ImpactTime, takeoff + 0.05f, total);

        player.ActionLocked = true;
        player.SpecialDuration = total;
        player.IsSpecialAttacking = true;

        // El boss sigue aturdido hasta poco después del impacto.
        boss.ExtendStagger(Time.time + impact + staggerAfterImpact);

        Vector3 bossPos = AimPoint();
        Vector3 startPos = transform.position;
        Vector3 flatToPlayer = startPos - bossPos;
        flatToPlayer.y = 0f;
        float startDist = flatToPlayer.magnitude;
        Vector3 dirFromBoss = startDist > 0.01f ? flatToPlayer / startDist : -transform.forward;
        // Dirección fija hacia el boss: el salto, la caída y la cara de Roach usan SIEMPRE esta, aunque estés pegado.
        Vector3 dirToBoss = -dirFromBoss;
        transform.rotation = Quaternion.LookRotation(dirToBoss, Vector3.up);

        // Durante el salto Roach atraviesa los colliders del boss y de su espada (si no, se topa con ellos y no avanza).
        IgnoreBossColliders(true);

        // Dónde cae: avanza hacia el boss lo que haga falta para quedar a Land Distance de su centro,
        // pero nunca menos de Min Jump Distance, y sin pasar de su centro.
        float travel = Mathf.Max(minJumpDistance, startDist - landDistance);
        travel = Mathf.Min(travel, Mathf.Max(0f, startDist - 0.5f));
        Vector3 landFlat = startPos + dirToBoss * travel;
        landFlat.y = startPos.y;
        float landY = FindGroundY(landFlat, startPos.y);
        Vector3 landPos = new Vector3(landFlat.x, landY, landFlat.z);

        Started?.Invoke();

        float t = 0f;
        bool tookOff = false, hit = false;

        while (t < total)
        {
            if (health.IsDead || player.IsKnockedDown) break;

            t += Time.deltaTime;
            Vector3 target = transform.position;

            // La cámara va de perfil desde un poco antes del despegue hasta un rato después del impacto.
            CameraActive = t >= takeoff - cameraLeadTime && t <= impact + cameraHoldAfterImpact;

            // Cámara lenta entre dos frames del clip (t ya avanza con el tiempo escalado, igual que la animación).
            if (slowMotionEnabled)
            {
                float frame = t * clipFps * Speed;
                bool inSlow = frame >= slowStartFrame && frame <= slowEndFrame;
                SetTimeScale(inSlow ? slowMoScale : 1f);
            }

            // Mira al boss todo el tiempo.
            // Si ya está encima del centro del boss, mantiene la dirección del inicio (no se voltea al otro lado).
            Vector3 look = AimPoint() - transform.position;
            look.y = 0f;
            if (look.sqrMagnitude < 0.01f || Vector3.Dot(look.normalized, dirToBoss) < 0.3f) look = dirToBoss;
            transform.rotation = Quaternion.RotateTowards(transform.rotation, Quaternion.LookRotation(look), turnSpeed * Time.deltaTime);

            if (t >= takeoff && !tookOff) { tookOff = true; Takeoff?.Invoke(); }

            if (t >= takeoff)
            {
                // Del despegue al impacto: avanza en arco hacia el punto de caída.
                float s = Mathf.Clamp01((t - takeoff) / (impact - takeoff));
                float eased = Mathf.SmoothStep(0f, 1f, s);
                target = Vector3.Lerp(startPos, landPos, eased);
                target.y = Mathf.Lerp(startPos.y, landPos.y, s) + jumpHeight * 4f * s * (1f - s);
            }
            else
            {
                target = startPos;
            }

            Vector3 delta = target - transform.position;
            controller.Move(delta);

            if (t >= impact && !hit)
            {
                hit = true;
                DoImpact();
                Impact?.Invoke();
            }

            yield return null;
        }

        // Si algo cortó el ataque antes del impacto, no hay golpe.
        RestoreTime();
        CameraActive = false;
        IgnoreBossColliders(false);
        player.IsSpecialAttacking = false;
        player.ActionLocked = false;
        routine = null;
        Finished?.Invoke();
    }

    // Cambia la velocidad del tiempo con una transición corta (en segundos reales).
    private void SetTimeScale(float target)
    {
        if (baseFixedDelta <= 0f) baseFixedDelta = Time.fixedDeltaTime;
        float step = (1f - slowMoScale) / Mathf.Max(0.01f, slowMoBlendTime) * Time.unscaledDeltaTime;
        Time.timeScale = Mathf.MoveTowards(Time.timeScale, target, step);
        Time.fixedDeltaTime = baseFixedDelta * Time.timeScale;
    }

    private void RestoreTime()
    {
        if (baseFixedDelta <= 0f) return;
        Time.timeScale = 1f;
        Time.fixedDeltaTime = baseFixedDelta;
    }

    [Header("Sangre y pelos en el impacto")]
    [SerializeField] private bool hitEffectEnabled = true;
    [Tooltip("1 = como un golpe normal. Este es el golpe especial: más grande.")]
    [SerializeField, Range(0.2f, 4f)] private float hitEffectIntensity = 2.2f;
    [SerializeField] private Color bloodColor = new Color(0.55f, 0.02f, 0.03f, 1f);
    [SerializeField] private Color furColor = new Color(0.42f, 0.36f, 0.3f, 1f);

    // A dónde apunta el ataque: el pecho del boss (si su modelo es Humanoid) y si no, el centro de sus colliders.
    // Así no depende de dónde esté el pivote del objeto, que en un jefe enorme puede quedar corrido.
    private Vector3 AimPoint()
    {
        Animator a = boss.GetComponentInChildren<Animator>();
        if (a != null && a.isHuman)
        {
            Transform chest = a.GetBoneTransform(HumanBodyBones.Chest);
            if (chest == null) chest = a.GetBoneTransform(HumanBodyBones.Spine);
            if (chest == null) chest = a.GetBoneTransform(HumanBodyBones.Hips);
            if (chest != null) return chest.position;
        }
        CharacterController cc = boss.GetComponent<CharacterController>();
        if (cc != null) return cc.bounds.center;
        return boss.transform.position;
    }

    private void DoImpact()
    {
        if (boss == null) return;
        Health bossHealth = boss.GetComponent<Health>();
        if (bossHealth != null) bossHealth.TakeDamage(damage);
        if (hitEffectEnabled)
        {
            Vector3 from = transform.position + Vector3.up * 1.2f;
            Collider bc = boss.GetComponentInChildren<Collider>();
            Vector3 p = bc != null ? bc.ClosestPoint(from) : from + transform.forward;
            Vector3 dir = (transform.forward + Vector3.up * 0.3f).normalized;
            HitSplatter.Spawn(p, dir, hitEffectIntensity, bloodColor, furColor);
        }
        // Sale volando hacia atrás; si el golpe lo mató, también, pero se queda tirado.
        if (bossHealth == null || !bossHealth.IsDead) boss.Knockback(transform.position);
        else boss.DeathKnockback(transform.position);
    }

    // Altura del piso en ese punto, ignorando a Roach y al boss.
    private readonly RaycastHit[] hits = new RaycastHit[16];
    private float FindGroundY(Vector3 point, float fallback)
    {
        Vector3 origin = new Vector3(point.x, point.y + 5f, point.z);
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, hits, 30f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            Transform t = hits[i].collider.transform;
            if (t.IsChildOf(transform)) continue;
            if (boss != null && t.IsChildOf(boss.transform)) continue;
            if (hits[i].point.y > best) best = hits[i].point.y;
        }
        // El controller se apoya a media altura de su capsula: se suma la diferencia entre el pivote y los pies.
        if (best == float.NegativeInfinity) return fallback;
        float feetOffset = transform.position.y - (controller.bounds.min.y);
        return best + feetOffset + 0.02f;
    }

    private Collider[] ignored;

    private void IgnoreBossColliders(bool ignore)
    {
        if (ignore)
        {
            if (boss == null || controller == null) return;
            ignored = boss.GetComponentsInChildren<Collider>(true);
        }
        if (ignored == null || controller == null) return;
        foreach (Collider c in ignored)
            if (c != null) Physics.IgnoreCollision(controller, c, ignore);
        if (!ignore) ignored = null;
    }

    private void OnDisable()
    {
        RestoreTime();
        CameraActive = false;
        IgnoreBossColliders(false);
        if (routine != null && player != null)
        {
            player.IsSpecialAttacking = false;
            player.ActionLocked = false;
            routine = null;
        }
    }
}