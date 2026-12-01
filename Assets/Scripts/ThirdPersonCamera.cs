using UnityEngine;

/// <summary>
/// Cámara en tercera persona estilo soulslike: órbita libre con el mouse,
/// colisión con paredes y lock-on a enemigos (tecla Q o clic de la rueda).
/// Colócala en la Main Camera. NO la hagas hija del jugador.
/// </summary>
public class ThirdPersonCamera : MonoBehaviour
{
    [Header("Seguimiento")]
    [SerializeField] private Transform target;
    [SerializeField] private Vector3 pivotOffset = new Vector3(0f, 1.6f, 0f);
    [SerializeField] private float distance = 5f;
    [SerializeField] private float followSmoothTime = 0.08f;

    [Header("Cámara libre")]
    [SerializeField] private float mouseSensitivity = 3f;
    [SerializeField] private float minPitch = -20f;
    [SerializeField] private float maxPitch = 60f;
    [SerializeField] private bool invertY = false;
    [Tooltip("Velocidad de giro de la cámara con el stick derecho del mando (grados por segundo).")]
    [SerializeField] private float gamepadLookSpeed = 180f;

    [Header("Colisión")]
    [SerializeField] private LayerMask obstacleMask = ~0;
    [SerializeField] private float collisionRadius = 0.3f;
    [SerializeField] private float minDistance = 0.8f;

    [Header("Lock-on")]
    [SerializeField] private KeyCode lockOnKey = KeyCode.Q;
    [Tooltip("Distancia máxima a la que se puede fijar la cámara a un enemigo. Si el jefe está más lejos que esto, no se fija.")]
    [SerializeField] private float lockOnRange = 40f;
    [Tooltip("Si el enemigo fijado se aleja más que esto, la cámara se suelta. Debe ser mayor que Lock On Range.")]
    [SerializeField] private float lockOnBreakRange = 50f;
    [SerializeField] private float lockOnMaxAngle = 70f;
    [SerializeField] private float lockOnTurnSpeed = 8f;
    [SerializeField] private float lockOnPitch = 18f;
    [Tooltip("Cuánto baja el ángulo de la cámara según la altura del punto de mira del jefe. 0 = no lo usa, 1 = normal, más = mira más hacia arriba.")]
    [SerializeField] private float lockOnAimPitchWeight = 1f;
    [Tooltip("Metros extra que se aleja la cámara cuando está fijada (para que quepa un jefe grande).")]
    [SerializeField] private float lockOnExtraDistance = 1.5f;

    [Header("Escalar")]
    [Tooltip("Altura (desde los pies) a la que apunta la cámara mientras Roach escala. Más bajo = el personaje sube en la pantalla. Prueba entre 0.6 y 1.2.")]
    [SerializeField] private float climbPivotHeight = 0.9f;
    [Tooltip("Metros extra que se aleja la cámara mientras escala.")]
    [SerializeField] private float climbExtraDistance = 0.5f;
    [Tooltip("Qué tan rápido pasa de la vista normal a la de escalar (segundos aprox).")]
    [SerializeField] private float climbBlendTime = 0.3f;

    [Header("Ataque especial")]
    [Tooltip("Ángulo de la cámara respecto a la línea Roach-jefe mientras Roach salta. 90 = perfil, 45-60 = tres cuartos.")]
    [SerializeField] private float specialYawOffset = 60f;
    [Tooltip("Inclinación de la cámara durante el salto (grados). 0 = a la altura de Roach, 25-35 = vista desde arriba tipo 3/4 cenital.")]
    [SerializeField] private float specialCamPitch = 28f;
    [Tooltip("Metros que se acerca (negativo) o se aleja (positivo) la cámara durante el salto. -1.5 = zoom a Roach.")]
    [SerializeField] private float specialDistanceChange = -1.5f;
    [Tooltip("Altura (desde los pies) a la que apunta la cámara durante el salto. Más bajo = Roach sube en la pantalla y queda más centrado. Prueba entre 0.3 y 1.0.")]
    [SerializeField] private float specialPivotHeight = 0.6f;
    [Tooltip("Qué tan rápido gira la cámara hacia el perfil (más = más rápido).")]
    [SerializeField] private float specialTurnSpeed = 6f;
    [SerializeField] private float specialBlendTime = 0.25f;
    [Tooltip("Cuando Roach está a menos de estos metros (planos) del jefe, la cámara deja de recalcular hacia dónde girar y mantiene el último ángulo. Evita giros bruscos al pasar cerca del cuerpo.")]
    [SerializeField] private float specialFreezeYawDistance = 7f;
    [Tooltip("Durante el ataque especial el cuerpo del jefe no empuja la cámara hacia adelante.")]
    [SerializeField] private bool specialIgnoreBossBody = true;

    [Header("Cinemática del jefe (grito de fase 2)")]
    [Tooltip("Ángulo de lado respecto a la línea Roach-jefe. 0 = de frente, 25 = casi de frente, 60 = tres cuartos.")]
    [SerializeField] private float bossFocusYawOffset = 25f;
    [Tooltip("Inclinación de la cámara al empezar (grados). Más alto = más desde arriba (cenital).")]
    [SerializeField] private float bossFocusStartPitch = 16f;
    [Tooltip("Inclinación en el pico del grito. Más bajo = cámara más a la altura de la cabeza.")]
    [SerializeField] private float bossFocusPeakPitch = 4f;
    [Tooltip("Metros de distancia de la cámara a la cabeza al empezar (plano de pecho para arriba).")]
    [SerializeField] private float bossFocusStartDistance = 10f;
    [Tooltip("Metros de distancia en el pico del grito (más cerca = más close-up).")]
    [SerializeField] private float bossFocusPeakDistance = 6.5f;
    [SerializeField] private float bossFocusTurnSpeed = 5f;
    [Tooltip("Segundos que tarda en entrar y salir de la cinemática.")]
    [SerializeField] private float bossFocusBlendTime = 0.5f;
    [Tooltip("Qué tan rápido sigue la cámara a la cabeza (segundos; menos = más pegada).")]
    [SerializeField] private float bossFocusSmoothTime = 0.15f;

    [Header("Derribo")]
    [Tooltip("Mientras Roach está derribado, la cámara no se puede mover (ni con el mouse ni siguiendo al enemigo fijado).")]
    [SerializeField] private bool freezeOnKnockdown = true;
    [Tooltip("Marcado: la cámara sigue quieta también mientras Roach se levanta y se libera cuando termina. Desmarcado: se libera en cuanto empieza la animación de levantarse.")]
    [SerializeField] private bool freezeDuringGetUp = true;
    [Tooltip("Si la cámara estaba fijada a un enemigo cuando te derriban, se suelta en ese momento.")]
    [SerializeField] private bool releaseLockOnKnockdown = true;

    private PlayerController playerController;
    private float yaw;
    private float pitch;
    private Vector3 pivotPosition;
    private Vector3 pivotVelocity;
    private LockOnTarget lockedTarget;
    private float lockDistanceBlend;
    private float climbBlend;
    private PlayerRiposte riposte;
    private float specialBlend;
    private float specialSide;
    private float specialBaseYaw;
    private bool specialBaseYawSet;
    private Transform specialIgnoreRoot;

    private Transform bossFocusRoot, bossFocusPoint;
    private float bossFocusFallbackHeight = 3f;
    private float bossFocusZoom;
    private float bossFocusBlend;
    private float bossFocusSide;
    private Vector3 bossFocusLastPos;

    private float shakeTimeLeft;
    private float shakeTotal = 1f;
    private float shakeMagnitude;

    // La cámara no gira mientras Roach está en el suelo (derribo y, si se elige, también al levantarse).
    private bool CameraFrozen => freezeOnKnockdown && playerController != null && playerController.IsKnockedDown
                                 && (freezeDuringGetUp || !playerController.IsGettingUp);

    public bool IsLockedOn => lockedTarget != null;
    public Vector3 LockedAimPosition => lockedTarget != null ? lockedTarget.AimPosition : Vector3.zero;

    /// <summary>Suelta el lock-on (lo usa el jefe en la embestida y al golpearte). La cámara queda libre y se puede volver a fijar con Q.</summary>
    public void ReleaseLockOn()
    {
        lockedTarget = null;
    }

    /// <summary>Sacude la cámara un momento (por ejemplo al recibir un golpe).</summary>
    public void Shake(float duration, float magnitude)
    {
        shakeTotal = Mathf.Max(duration, 0.01f);
        shakeTimeLeft = shakeTotal;
        shakeMagnitude = magnitude;
    }

    /// <summary>Empieza la cinemática del jefe: la cámara deja al jugador y encuadra la cabeza del jefe.</summary>
    public void BeginBossFocus(Transform bossRoot, Transform focusPoint, float fallbackHeight)
    {
        bossFocusRoot = bossRoot;
        bossFocusPoint = focusPoint;
        bossFocusFallbackHeight = fallbackHeight;
        bossFocusZoom = 0f;
        bossFocusLastPos = BossFocusPosition();
    }

    /// <summary>0 = plano abierto, 1 = el acercamiento del pico del grito.</summary>
    public void SetBossFocusZoom(float zoom) { bossFocusZoom = Mathf.Clamp01(zoom); }

    /// <summary>Termina la cinemática: la cámara vuelve suave al jugador.</summary>
    public void EndBossFocus() { bossFocusRoot = null; bossFocusPoint = null; }

    private Vector3 BossFocusPosition()
    {
        if (bossFocusPoint != null) return bossFocusPoint.position;
        if (bossFocusRoot != null) return bossFocusRoot.position + Vector3.up * bossFocusFallbackHeight;
        return bossFocusLastPos;
    }

    private void Start()
    {
        Vector3 angles = transform.eulerAngles;
        yaw = angles.y;
        pitch = Mathf.DeltaAngle(0f, angles.x);

        if (target != null)
        {
            pivotPosition = target.position + pivotOffset;
            playerController = target.GetComponentInParent<PlayerController>();
            riposte = target.GetComponentInParent<PlayerRiposte>();
        }

        SetCursorLocked(true);
    }

    private void Update()
    {
        // Atajos de cursor para poder salir del juego en el editor.
        if (Input.GetKeyDown(KeyCode.Escape)) SetCursorLocked(false);
        if (Input.GetMouseButtonDown(0) && Cursor.lockState != CursorLockMode.Locked) SetCursorLocked(true);

        HandleLockOnInput();
    }

    private void LateUpdate()
    {
        if (target == null) return;

        // Al escalar el cuerpo queda más abajo que al caminar: la cámara apunta más bajo para centrarlo.
        bool climbing = playerController != null && playerController.IsClimbing;
        climbBlend = Mathf.MoveTowards(climbBlend, climbing ? 1f : 0f, Time.deltaTime / Mathf.Max(0.01f, climbBlendTime));
        // Ataque especial: el blend se calcula aquí para que el pivote también baje.
        Transform specialBoss = riposte != null && riposte.CameraActive ? riposte.Target : null;
        specialBlend = Mathf.MoveTowards(specialBlend, specialBoss != null ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, specialBlendTime));

        // Cinemática del jefe (grito de fase 2).
        bool bossFocusing = bossFocusRoot != null;
        bossFocusBlend = Mathf.MoveTowards(bossFocusBlend, bossFocusing ? 1f : 0f, Time.unscaledDeltaTime / Mathf.Max(0.01f, bossFocusBlendTime));
        if (bossFocusing) bossFocusLastPos = BossFocusPosition();
        float focusK = Mathf.SmoothStep(0f, 1f, bossFocusBlend);

        Vector3 offset = pivotOffset;
        offset.y = Mathf.Lerp(pivotOffset.y, climbPivotHeight, climbBlend);
        offset.y = Mathf.Lerp(offset.y, specialPivotHeight, specialBlend);

        Vector3 desiredPivot = target.position + offset;
        if (focusK > 0f) desiredPivot = Vector3.Lerp(desiredPivot, bossFocusLastPos, focusK);
        float smooth = Mathf.Lerp(followSmoothTime, Mathf.Max(0.01f, bossFocusSmoothTime), focusK);

        pivotPosition = Vector3.SmoothDamp(
            pivotPosition, desiredPivot, ref pivotVelocity, smooth);

        // Ataque especial: la cámara sigue a Roach de perfil / tres cuartos mientras salta (no depende de la cámara lenta).
        // Derribado: la cámara se queda como está (sigue a Roach pero no gira).
        if (bossFocusing)
            UpdateBossFocusRotation();
        else if (specialBoss != null)
            UpdateSpecialRotation(specialBoss);
        else if (CameraFrozen)
        {
            // Si estaba fijada al enemigo, se suelta en el momento del golpe. Yaw y pitch no cambian.
            if (releaseLockOnKnockdown && lockedTarget != null) lockedTarget = null;
        }
        else if (lockedTarget != null)
            UpdateLockedRotation();
        else
            UpdateFreeRotation();

        Quaternion rotation = Quaternion.Euler(pitch, yaw, 0f);
        Vector3 direction = rotation * Vector3.back;

        // Con la cámara fijada se aleja un poco para que quepa un jefe grande.
        lockDistanceBlend = Mathf.MoveTowards(lockDistanceBlend, lockedTarget != null ? 1f : 0f, Time.deltaTime * 2f);
        float currentDistance = distance + lockOnExtraDistance * lockDistanceBlend + climbExtraDistance * climbBlend + specialDistanceChange * specialBlend;

        if (specialBoss == null && specialBlend <= 0f) { specialSide = 0f; specialBaseYawSet = false; }
        if (specialBoss != null)
        {
            if (specialIgnoreRoot == null || !specialBoss.IsChildOf(specialIgnoreRoot) && !specialIgnoreRoot.IsChildOf(specialBoss))
            {
                BossAI ai = specialBoss.GetComponentInParent<BossAI>();
                specialIgnoreRoot = ai != null ? ai.transform : specialBoss;
            }
        }
        bool ignoreBossNow = specialIgnoreBossBody && specialBlend > 0f && specialIgnoreRoot != null;
        if (!bossFocusing && bossFocusBlend <= 0f) bossFocusSide = 0f;

        if (focusK > 0f)
            currentDistance = Mathf.Lerp(currentDistance, Mathf.Lerp(bossFocusStartDistance, bossFocusPeakDistance, bossFocusZoom), focusK);

        float finalDistance = currentDistance;
        RaycastHit hit;
        bool blocked = (bossFocusBlend > 0f || ignoreBossNow)
            ? SphereCastIgnoringBoss(direction, currentDistance, out hit)
            : Physics.SphereCast(pivotPosition, collisionRadius, direction, out hit,
                currentDistance, obstacleMask, QueryTriggerInteraction.Ignore);
        if (blocked)
        {
            finalDistance = Mathf.Max(minDistance, hit.distance);
        }

        transform.position = pivotPosition + direction * finalDistance;
        transform.rotation = rotation;

        // El temblor se suma al final de cada frame y se apaga solo.
        if (shakeTimeLeft > 0f)
        {
            shakeTimeLeft -= Time.deltaTime;
            float falloff = Mathf.Clamp01(shakeTimeLeft / shakeTotal);
            transform.position += Random.insideUnitSphere * shakeMagnitude * falloff;
        }
    }

    // Durante la cinemática el cuerpo del jefe no cuenta como pared (si no, la cámara se pegaría a su espada o a su pecho).
    private bool SphereCastIgnoringBoss(Vector3 direction, float dist, out RaycastHit best)
    {
        best = default;
        bool found = false;
        float bestDist = float.MaxValue;
        Transform playerRoot = playerController != null ? playerController.transform : null;
        RaycastHit[] hits = Physics.SphereCastAll(pivotPosition, collisionRadius, direction, dist, obstacleMask, QueryTriggerInteraction.Ignore);
        foreach (RaycastHit h in hits)
        {
            if (h.distance <= 0f) continue;
            if (bossFocusRoot != null && h.transform.IsChildOf(bossFocusRoot)) continue;
            if (specialIgnoreBossBody && specialBlend > 0f && specialIgnoreRoot != null && h.transform.IsChildOf(specialIgnoreRoot)) continue;
            if (playerRoot != null && h.transform.IsChildOf(playerRoot)) continue;
            if (h.distance < bestDist) { bestDist = h.distance; best = h; found = true; }
        }
        return found;
    }

    // Cinemática: la cámara se pone de frente al jefe (con un poco de lado) y sube/baja el ángulo con el acercamiento.
    private void UpdateBossFocusRotation()
    {
        // La cámara se pone delante de la cara del jefe (mirando contra hacia donde él mira), sin depender de dónde estés tú.
        // Así, aunque estés pegado a él o a su costado, no la deja grabándolo por la espalda.
        Vector3 dir = -bossFocusRoot.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f)
        {
            dir = bossFocusRoot.position - target.position;
            dir.y = 0f;
            if (dir.sqrMagnitude < 0.01f) return;
        }

        float baseYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
        if (bossFocusSide == 0f)
        {
            float d = Mathf.DeltaAngle(baseYaw, yaw);
            bossFocusSide = d >= 0f ? 1f : -1f;
        }

        float k = 1f - Mathf.Exp(-bossFocusTurnSpeed * Time.unscaledDeltaTime);
        yaw = Mathf.LerpAngle(yaw, baseYaw + bossFocusSide * bossFocusYawOffset, k);
        float wantedPitch = Mathf.Lerp(bossFocusStartPitch, bossFocusPeakPitch, bossFocusZoom);
        pitch = Mathf.Lerp(pitch, Mathf.Clamp(wantedPitch, minPitch, maxPitch), k);
    }

    // Durante el salto: la cámara gira hacia un lado de la línea Roach-jefe (perfil o tres cuartos) y sigue a Roach.
    private void UpdateSpecialRotation(Transform boss)
    {
        Vector3 dir = boss.position - target.position;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.01f) return;

        // Cerca del jefe la dirección Roach→jefe cambia muy rápido (o se invierte al pasar encima): se mantiene el último ángulo.
        if (!specialBaseYawSet || dir.magnitude > specialFreezeYawDistance)
        {
            specialBaseYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            specialBaseYawSet = true;
        }
        float baseYaw = specialBaseYaw;

        // Se queda del lado en el que ya estaba la cámara, para que no cruce al otro lado de golpe.
        if (specialSide == 0f)
        {
            float d = Mathf.DeltaAngle(baseYaw, yaw);
            specialSide = d >= 0f ? 1f : -1f;
        }

        float k = 1f - Mathf.Exp(-specialTurnSpeed * Time.unscaledDeltaTime);
        yaw = Mathf.LerpAngle(yaw, baseYaw + specialSide * specialYawOffset, k);
        pitch = Mathf.Lerp(pitch, Mathf.Clamp(specialCamPitch, minPitch, maxPitch), k);
    }

    private void UpdateFreeRotation()
    {
        if (Cursor.lockState != CursorLockMode.Locked) return;

        yaw += Input.GetAxis("Mouse X") * mouseSensitivity;
        pitch -= Input.GetAxis("Mouse Y") * mouseSensitivity * (invertY ? -1f : 1f);

        Vector2 stick = GameInput.LookStick;
        yaw += stick.x * gamepadLookSpeed * Time.deltaTime;
        pitch -= stick.y * gamepadLookSpeed * Time.deltaTime * (invertY ? -1f : 1f);
        pitch = Mathf.Clamp(pitch, minPitch, maxPitch);
    }

    private void UpdateLockedRotation()
    {
        Vector3 aim = lockedTarget.AimPosition;
        Vector3 dir = aim - target.position;
        float aimHeight = aim.y - pivotPosition.y; // qué tan arriba del pivote está el punto de mira
        dir.y = 0f;

        if (dir.sqrMagnitude > 0.01f)
        {
            float targetYaw = Mathf.Atan2(dir.x, dir.z) * Mathf.Rad2Deg;
            yaw = Mathf.LerpAngle(yaw, targetYaw, lockOnTurnSpeed * Time.deltaTime);
        }

        // Si el punto de mira está alto (la cabeza de un jefe grande), la cámara baja el ángulo para encuadrarlo.
        float targetPitch = lockOnPitch;
        float horizontal = Mathf.Max(dir.magnitude, 1f);
        targetPitch -= Mathf.Atan2(aimHeight, horizontal) * Mathf.Rad2Deg * lockOnAimPitchWeight;
        targetPitch = Mathf.Clamp(targetPitch, minPitch, maxPitch);

        pitch = Mathf.Lerp(pitch, targetPitch, lockOnTurnSpeed * Time.deltaTime);
    }

    private void HandleLockOnInput()
    {
        if (target == null) return;
        if (CameraFrozen) return; // no se puede fijar ni soltar la cámara con Roach en el suelo

        if (GameInput.LockOnDown(lockOnKey))
            lockedTarget = lockedTarget != null ? null : FindBestTarget();

        // Soltar el lock-on si el enemigo murió, se desactivó o se alejó demasiado.
        if (lockedTarget != null)
        {
            bool gone = !lockedTarget.isActiveAndEnabled;
            bool tooFar = Vector3.Distance(target.position, lockedTarget.transform.position) > lockOnBreakRange;
            if (gone || tooFar) lockedTarget = null;
        }
    }

    // Elige el enemigo más cercano al centro de la pantalla dentro del rango.
    private LockOnTarget FindBestTarget()
    {
        LockOnTarget best = null;
        float bestAngle = lockOnMaxAngle;

        Vector3 camForward = transform.forward;
        camForward.y = 0f;

        foreach (LockOnTarget candidate in LockOnTarget.All)
        {
            Vector3 toTarget = candidate.AimPosition - target.position;
            if (toTarget.magnitude > lockOnRange) continue;

            toTarget.y = 0f;
            float angle = Vector3.Angle(camForward, toTarget);
            if (angle < bestAngle)
            {
                bestAngle = angle;
                best = candidate;
            }
        }

        return best;
    }

    private static void SetCursorLocked(bool locked)
    {
        Cursor.lockState = locked ? CursorLockMode.Locked : CursorLockMode.None;
        Cursor.visible = !locked;
    }
}