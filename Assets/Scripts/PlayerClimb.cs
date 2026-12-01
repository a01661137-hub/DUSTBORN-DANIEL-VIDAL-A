using UnityEngine;

/// <summary>
/// Escalar paredes. Roach se agarra a un objeto con el componente Climbable cuando está cerca, de frente,
/// y la pared es lo bastante alta y recta. Con el stick izquierdo se mueve en cualquier dirección por la pared
/// (el personaje gira hacia donde va, con la misma animación). Al llegar arriba sube y vuelve a caminar normal.
/// Ponlo en ROACH junto a PlayerController.
/// </summary>
[RequireComponent(typeof(PlayerController), typeof(CharacterController))]
public class PlayerClimb : MonoBehaviour
{
    [Header("Controles")]
    [Tooltip("Agarrarse a la pared (y soltarse). En el mando es Y.")]
    [SerializeField] private KeyCode climbKey = KeyCode.E;
    [Tooltip("Soltarse de la pared y caer. En el mando es A.")]
    [SerializeField] private KeyCode dropKey = KeyCode.Space;

    [Header("Detectar la pared")]
    [Tooltip("Qué tan cerca debe estar la pared para poder agarrarte.")]
    [SerializeField] private float grabDistance = 1.2f;
    [Tooltip("Altura del pecho (desde los pies). De aquí sale el rayo que busca la pared.")]
    [SerializeField] private float grabHeight = 1.0f;
    [Tooltip("Altura mínima de la pared para poder escalarla (metros, desde tus pies hasta la parte de arriba de la pared).")]
    [SerializeField] private float minWallHeight = 2.5f;
    [Tooltip("Cuánto se puede inclinar la pared (grados) y seguir contando como recta.")]
    [SerializeField, Range(0f, 45f)] private float maxWallTilt = 15f;
    [SerializeField] private LayerMask climbMask = ~0;

    [Header("Escalar")]
    [SerializeField] private float climbSpeed = 2f;
    [Tooltip("Qué tan rápido gira el cuerpo hacia donde te mueves (grados por segundo).")]
    [SerializeField] private float bodyTurnSpeed = 540f;
    [Tooltip("Distancia del centro de Roach a la pared.")]
    [SerializeField] private float holdDistance = 0.45f;
    [Tooltip("Acerca el modelo a la pared sin mover la cápsula (metros hacia el frente). Sube de 0.05 en 0.05 hasta que se vea pegado. Solo afecta mientras escalas.")]
    [SerializeField] private float modelWallOffset = 0.15f;
    [Tooltip("Altura mínima de los pies sobre el piso mientras escalas. Al agarrarte, Roach sube hasta esta altura, y al bajar no puede pasar de aquí (si sigues bajando, se suelta). Sube el valor si el modelo aún atraviesa el piso.")]
    [SerializeField] private float minHeightAboveGround = 0.6f;
    [Tooltip("Alrededor de qué altura (desde los pies) gira el cuerpo al cambiar de dirección. Más o menos el centro del pecho.")]
    [SerializeField] private float bodyPivotHeight = 1.0f;
    [Tooltip("Altura de la cabeza (desde los pies). Cuando ahí ya no hay pared, estás llegando arriba.")]
    [SerializeField] private float topCheckHeight = 1.7f;
    [SerializeField] private float attachTime = 0.2f;

    [Header("Llegar arriba (sin animación Mantle)")]
    [SerializeField] private float mantleTime = 0.6f;
    [Tooltip("Cuánto avanza hacia adentro de la parte de arriba al subir (metros).")]
    [SerializeField] private float mantleForward = 0.7f;

    [Header("Llegar arriba (con animación Mantle)")]
    [Tooltip("Velocidad de la animación y del movimiento. 1 = normal, 1.25 = 25% más rápido.")]
    [SerializeField] private float mantleSpeed = 1f;
    [SerializeField] private float mantleClipFps = 60f;
    [Tooltip("Frame (del clip recortado) en que Roach ya llegó a la altura de arriba. Hasta aquí solo sube.")]
    [SerializeField] private int mantleUpEndFrame = 90;
    [Tooltip("Frame en que empieza a avanzar hacia adentro de la superficie.")]
    [SerializeField] private int mantleForwardStartFrame = 75;
    [Tooltip("Frame en que queda de pie arriba. Ahí termina el movimiento y vuelves a tener control.")]
    [SerializeField] private int mantleEndFrame = 140;
    [Tooltip("Altura final sobre la superficie de arriba (metros). 0 = pies sobre la superficie. Si al terminar se ve flotando, pon un valor negativo (-0.05, -0.1...). Si se hunde, positivo.")]
    [SerializeField] private float mantleLandOffset = 0f;
    [Tooltip("Marcado: al terminar de subir, Roach se pega al piso al instante (no se queda flotando hasta que le actúa la gravedad).")]
    [SerializeField] private bool snapToGroundAtEnd = true;
    [Tooltip("Marcado: al empezar la animación de subir, el cuerpo se queda a la misma altura que tenía escalando (sin bajar de golpe), y luego la animación toma el control poco a poco.")]
    [SerializeField] private bool keepHeightOnMantle = true;
    [Tooltip("Frames en que se va soltando esa altura fija. Más = tarda más en dejar que la animación mueva el cuerpo.")]
    [SerializeField] private int keepHeightFrames = 30;

    [Header("Aviso en pantalla")]
    [SerializeField] private bool showPrompt = true;

    private enum Phase { None, Attach, Climb, Mantle }

    private PlayerController player;
    private CharacterController controller;
    private Health health;
    private Transform cameraTransform;
    private Transform model;                // hijo con el Animator (el que se gira al escalar)
    [Header("Balanceo del cuerpo")]
    [Tooltip("Marcado: cancela el vaivén de lado a lado de la cadera durante la animación de escalar (solo se mueven las extremidades). Si lo desmarcas, vuelve al movimiento original del clip.")]
    [SerializeField] private bool cancelBodySway = true;
    [Tooltip("Cuánto cancela (0 = nada, 1 = todo).")]
    [SerializeField, Range(0f, 1f)] private float swayCancelAmount = 1f;

    private Transform hips;
    private float mantleHipsBaseline;
    private bool hasMantleBaseline;
    private float swayBaseline;
    private bool swayActive;
    private float swayWeight;

    private float offsetBlend;
    private Vector3 modelBasePos;
    private Quaternion modelBaseRot;
    private bool modelDirty;

    private Phase phase = Phase.None;
    private Vector3 wallNormal = Vector3.back;   // horizontal, apunta hacia afuera de la pared
    private float phaseTimer;
    private Vector3 startPos;
    private Vector3 targetPos;
    private Quaternion startRot;
    private float roll;                      // giro del cuerpo sobre sí mismo (0 = cabeza hacia arriba)
    private float rollTarget;
    private bool canGrab;
    private GUIStyle promptStyle;
    private readonly RaycastHit[] hits = new RaycastHit[16];

    public bool IsClimbing => phase != Phase.None;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();

        // La cápsula del personaje no puede quedar metida en la pared: la distancia mínima es su radio.
        float radius = controller.radius * Mathf.Max(transform.lossyScale.x, transform.lossyScale.z);
        holdDistance = Mathf.Max(holdDistance, radius + 0.05f);

        Animator anim = GetComponentInChildren<Animator>();
        if (anim != null && anim.isHuman) hips = anim.GetBoneTransform(HumanBodyBones.Hips);
        if (anim != null && anim.transform != transform)
        {
            model = anim.transform;
            modelBasePos = model.localPosition;
            modelBaseRot = model.localRotation;
        }
        else
        {
            Debug.LogWarning("PlayerClimb: el Animator debe estar en un hijo del objeto ROACH (el modelo) para poder girar el cuerpo al escalar. " +
                             "Sin eso, el personaje se mueve por la pared pero no gira.", this);
        }

        if (Camera.main != null) cameraTransform = Camera.main.transform;
    }

    private void Update()
    {
        if (health != null && health.IsDead)
        {
            if (phase != Phase.None) StopClimbing();
            return;
        }

        // Algo externo canceló la escalada (por ejemplo un derribo).
        if (phase != Phase.None && !player.IsClimbing)
        {
            phase = Phase.None;
        }

        float dt = Time.deltaTime;
        canGrab = false;

        switch (phase)
        {
            case Phase.None: UpdateIdle(); break;
            case Phase.Attach: UpdateAttach(dt); break;
            case Phase.Climb: UpdateClimb(dt); break;
            case Phase.Mantle: UpdateMantle(dt); break;
        }

        ApplyBodyRoll(dt);
    }

    // ---------- Buscar y agarrarse ----------

    private void UpdateIdle()
    {
        if (player.IsRolling || player.IsDrinking || player.ActionLocked || player.IsKnockedDown) return;

        if (FindWall(out RaycastHit hit))
        {
            canGrab = true;
            if (GameInput.ClimbDown(climbKey)) StartAttach(hit);
        }
    }

    // Busca una pared escalable justo enfrente.
    private bool FindWall(out RaycastHit best)
    {
        best = default;

        Vector3 dir = transform.forward;
        dir.y = 0f;
        if (dir.sqrMagnitude < 0.001f) return false;
        dir.Normalize();

        Vector3 origin = transform.position + Vector3.up * grabHeight;
        int count = Physics.RaycastNonAlloc(origin, dir, hits, grabDistance, climbMask, QueryTriggerInteraction.Ignore);

        float bestDistance = float.MaxValue;
        bool found = false;
        float maxNormalY = Mathf.Sin(maxWallTilt * Mathf.Deg2Rad);

        for (int i = 0; i < count; i++)
        {
            RaycastHit h = hits[i];
            if (h.collider.transform.IsChildOf(transform)) continue;

            Climbable climbable = h.collider.GetComponentInParent<Climbable>();
            if (climbable == null || !climbable.CanClimb) continue;

            if (Mathf.Abs(h.normal.y) > maxNormalY) continue; // demasiado inclinada

            float needed = climbable.MinHeightOverride > 0f ? climbable.MinHeightOverride : minWallHeight;
            if (h.collider.bounds.max.y - transform.position.y < needed) continue; // muy baja

            if (h.distance < bestDistance)
            {
                bestDistance = h.distance;
                best = h;
                found = true;
            }
        }
        return found;
    }

    private void StartAttach(RaycastHit hit)
    {
        wallNormal = new Vector3(hit.normal.x, 0f, hit.normal.z).normalized;

        startPos = transform.position;
        startRot = transform.rotation;
        float startY = transform.position.y;
        if (TryGetGroundY(transform.position, out float gy)) startY = Mathf.Max(startY, gy + minHeightAboveGround);
        targetPos = new Vector3(hit.point.x, startY, hit.point.z) + wallNormal * holdDistance;
        phaseTimer = 0f;
        roll = 0f;
        rollTarget = 0f;

        phase = Phase.Attach;
        player.BeginClimb();
    }

    private void UpdateAttach(float dt)
    {
        phaseTimer += dt / Mathf.Max(attachTime, 0.01f);
        float k = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(phaseTimer));

        Vector3 wanted = Vector3.Lerp(startPos, targetPos, k);
        controller.Move(wanted - transform.position);

        // La animación de escalar empieza cuando ya subió casi todo: antes se ve la pose normal, sin hundirse.
        if (phaseTimer >= 0.7f) player.ClimbPoseReady = true;
        transform.rotation = Quaternion.Slerp(startRot, Quaternion.LookRotation(-wallNormal, Vector3.up), k);

        player.ClimbInput = 0f;
        rollTarget = 0f;
        if (phaseTimer >= 1f) phase = Phase.Climb;
    }

    // ---------- Moverse por la pared ----------

    private void UpdateClimb(float dt)
    {
        // Soltarse: Espacio / A, o la misma tecla de agarrar.
        if (GameInput.JumpDown(dropKey) || GameInput.ClimbDown(climbKey))
        {
            StopClimbing();
            return;
        }

        Vector3 chest = transform.position + Vector3.up * grabHeight;
        bool chestHit = ProbeWall(chest, out RaycastHit wallHit);
        bool headHit = ProbeWall(transform.position + Vector3.up * topCheckHeight, out RaycastHit unused);

        // La pared puede ser curva: se actualiza la dirección hacia afuera.
        if (chestHit) wallNormal = new Vector3(wallHit.normal.x, 0f, wallHit.normal.z).normalized;

        // Dirección del stick sobre la pared (derecha / arriba), relativa a la cámara.
        Vector2 stick = GameInput.Move;
        Vector3 right = Vector3.Cross(Vector3.up, -wallNormal);
        float side = 1f;
        if (cameraTransform != null && Vector3.Dot(cameraTransform.forward, -wallNormal) < -0.2f) side = -1f;

        Vector2 local = new Vector2(stick.x * side, stick.y);
        if (local.magnitude > 1f) local.Normalize();
        float amount = local.magnitude;
        if (amount < 0.15f) { local = Vector2.zero; amount = 0f; }

        Vector3 move = right * local.x + Vector3.up * local.y;

        // Llegó arriba: ya no hay pared a la altura de la cabeza y sigues subiendo.
        if (!headHit && local.y > 0.1f)
        {
            StartMantle();
            return;
        }

        // Llegó abajo: el piso queda cerca de los pies. No se baja más (se suelta).
        float minY = float.NegativeInfinity;
        if (TryGetGroundY(transform.position, out float groundY)) minY = groundY + minHeightAboveGround;

        if (local.y < -0.1f && (controller.isGrounded || transform.position.y <= minY + 0.03f))
        {
            StopClimbing();
            return;
        }

        // Borde lateral: si a un lado ya no hay pared, no sigues en esa dirección.
        Vector3 horizontal = new Vector3(move.x, 0f, move.z);
        if (horizontal.sqrMagnitude > 0.0001f && !ProbeWall(chest + horizontal.normalized * 0.4f, out RaycastHit unused2))
            move.x = move.z = 0f;

        Vector3 delta = move * climbSpeed * dt;

        // Se mantiene pegado a la pared a la distancia correcta.
        if (chestHit)
        {
            Vector3 wanted = wallHit.point + wallNormal * holdDistance;
            Vector3 fix = new Vector3(wanted.x - transform.position.x, 0f, wanted.z - transform.position.z);
            delta += fix * Mathf.Clamp01(dt * 10f);
        }

        // Nunca por debajo de la altura mínima sobre el piso (tampoco al moverte de lado hacia terreno más alto).
        if (transform.position.y + delta.y < minY)
            delta.y = Mathf.Min(minY - transform.position.y, climbSpeed * dt * 2f);

        controller.Move(delta);
        transform.rotation = Quaternion.Slerp(transform.rotation, Quaternion.LookRotation(-wallNormal, Vector3.up), Mathf.Clamp01(dt * 15f));

        player.ClimbInput = amount;
        if (amount > 0f) rollTarget = Mathf.Atan2(-local.x, local.y) * Mathf.Rad2Deg;
    }

    private readonly RaycastHit[] groundHits = new RaycastHit[16];

    // Altura del piso bajo Roach (cualquier collider que no sea él, sin triggers).
    private bool TryGetGroundY(Vector3 from, out float y)
    {
        y = 0f;
        Vector3 origin = from + Vector3.up * 1.0f;
        int count = Physics.RaycastNonAlloc(origin, Vector3.down, groundHits, 6f, ~0, QueryTriggerInteraction.Ignore);
        float best = float.NegativeInfinity;
        for (int i = 0; i < count; i++)
        {
            Transform t = groundHits[i].collider.transform;
            if (t.IsChildOf(transform)) continue;
            if (groundHits[i].point.y > best) best = groundHits[i].point.y;
        }
        if (best == float.NegativeInfinity) return false;
        y = best;
        return true;
    }

    // ¿Hay una pared escalable justo detrás de este punto (mirando hacia la pared)?
    private bool ProbeWall(Vector3 point, out RaycastHit best)
    {
        best = default;
        Vector3 origin = point + wallNormal * 0.6f;
        int count = Physics.RaycastNonAlloc(origin, -wallNormal, hits, 1.4f, climbMask, QueryTriggerInteraction.Ignore);

        float bestDistance = float.MaxValue;
        bool found = false;
        for (int i = 0; i < count; i++)
        {
            RaycastHit h = hits[i];
            if (h.collider.transform.IsChildOf(transform)) continue;
            Climbable c = h.collider.GetComponentInParent<Climbable>();
            if (c == null || !c.CanClimb) continue;
            if (h.distance < bestDistance)
            {
                bestDistance = h.distance;
                best = h;
                found = true;
            }
        }
        return found;
    }

    // ---------- Subir a la parte de arriba ----------

    private void StartMantle()
    {
        phase = Phase.Mantle;
        player.IsMantling = player.MantleClipAvailable;
        player.MantleAnimSpeed = Mathf.Max(0.1f, mantleSpeed);
        phaseTimer = 0f;
        startPos = transform.position;

        // Dónde queda el piso de arriba.
        Vector3 inward = -wallNormal * (holdDistance + mantleForward);
        float topY = startPos.y + 1.2f;
        Vector3 probe = new Vector3(startPos.x + inward.x, startPos.y + topCheckHeight + 1.5f, startPos.z + inward.z);
        if (Physics.Raycast(probe, Vector3.down, out RaycastHit top, 5f, climbMask, QueryTriggerInteraction.Ignore))
            topY = top.point.y;

        targetPos = new Vector3(startPos.x + inward.x, topY + mantleLandOffset, startPos.z + inward.z);
        rollTarget = 0f;
        player.ClimbInput = 1f;
    }

    private void UpdateMantle(float dt)
    {
        float t, up, forward;
        if (player.IsMantling)
        {
            // Con la animación: los tiempos salen de los frames del clip.
            float fps = Mathf.Max(1f, mantleClipFps);
            float speed = Mathf.Max(0.1f, mantleSpeed);
            phaseTimer += dt * speed;
            float frame = phaseTimer * fps;
            float endFrame = Mathf.Max(2f, mantleEndFrame);
            t = Mathf.Clamp01(frame / endFrame);

            // Primero sube y después avanza hacia adentro.
            up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(frame / Mathf.Max(1f, mantleUpEndFrame)));
            forward = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(mantleForwardStartFrame, Mathf.Max(mantleForwardStartFrame + 1, mantleEndFrame), frame));
        }
        else
        {
            phaseTimer += dt / Mathf.Max(mantleTime, 0.05f);
            t = Mathf.Clamp01(phaseTimer);

            // Primero sube y después avanza hacia adentro.
            up = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t / 0.6f));
            forward = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01((t - 0.4f) / 0.6f));
        }

        Vector3 wanted = new Vector3(
            Mathf.Lerp(startPos.x, targetPos.x, forward),
            Mathf.Lerp(startPos.y, targetPos.y, up),
            Mathf.Lerp(startPos.z, targetPos.z, forward));

        controller.Move(wanted - transform.position);
        rollTarget = 0f;
        player.ClimbInput = 1f;

        if (t >= 1f)
        {
            // Se pega al piso antes de soltar el control, para no quedar flotando.
            if (snapToGroundAtEnd) controller.Move(Vector3.down * 0.6f);
            StopClimbing();
        }
    }

    private void StopClimbing()
    {
        phase = Phase.None;
        rollTarget = 0f;
        player.ClimbInput = 0f;
        player.EndClimb();
    }

    // Después de que el Animator mueve los huesos: mueve el modelo para anular el vaivén lateral de la cadera.
    // Las extremidades siguen moviéndose igual respecto al cuerpo.
    private void LateUpdate()
    {
        // Al empezar la animación de subir, el clip puede traer el cuerpo más abajo que la pose de escalar.
        // Se mide la altura de la cadera (respecto a los pies) al escalar y se mantiene al empezar, soltándola poco a poco.
        if (hips != null && model != null)
        {
            float hipsRel = hips.position.y - transform.position.y;
            if (phase == Phase.Climb)
            {
                mantleHipsBaseline = hipsRel;
                hasMantleBaseline = true;
            }
            else if (phase == Phase.Mantle && keepHeightOnMantle && hasMantleBaseline && player.IsMantling)
            {
                float frame = phaseTimer * Mathf.Max(1f, mantleClipFps);
                float w = 1f - Mathf.SmoothStep(0f, 1f, frame / Mathf.Max(1f, keepHeightFrames));
                model.position -= Vector3.up * ((hipsRel - mantleHipsBaseline) * w);
            }
        }

        if (!cancelBodySway || hips == null || model == null) return;

        // Posición lateral de la cadera respecto al modelo, medida en el eje X del propio modelo (gira con el cuerpo).
        Vector3 axis = model.right;
        float d = Vector3.Dot(hips.position - model.position, axis);

        bool want = phase == Phase.Climb && player.ClimbPoseReady;

        // Mientras no escalas (de pie, agarrándote) se aprende dónde queda la cadera "centrada".
        if (!want && swayWeight <= 0f) { swayBaseline = d; swayActive = true; return; }

        swayWeight = Mathf.MoveTowards(swayWeight, want ? 1f : 0f, Time.deltaTime * 8f);
        if (!swayActive) return;

        // Se mueve el modelo lo necesario para que la cadera quede siempre en ese centro, quieto o en movimiento.
        float offset = d - swayBaseline;
        model.position -= axis * (offset * swayCancelAmount * swayWeight);
    }

    // ---------- Giro del cuerpo ----------

    // Gira el modelo sobre su propio eje hacia donde te mueves (cabeza arriba = subir, cabeza a un lado = moverse a ese lado).
    private void ApplyBodyRoll(float dt)
    {
        if (model == null) return;

        float target = phase == Phase.Climb ? rollTarget : 0f;
        roll = Mathf.MoveTowardsAngle(roll, target, bodyTurnSpeed * dt);

        float offsetTarget = (phase == Phase.Attach || phase == Phase.Climb) ? 1f : 0f;
        offsetBlend = Mathf.MoveTowards(offsetBlend, offsetTarget, dt / 0.15f);

        if (Mathf.Abs(roll) < 0.01f && phase == Phase.None && offsetBlend <= 0f && swayWeight <= 0f)
        {
            if (modelDirty)
            {
                model.localPosition = modelBasePos;
                model.localRotation = modelBaseRot;
                modelDirty = false;
            }
            return;
        }

        Quaternion r = Quaternion.AngleAxis(roll, Vector3.forward);
        Vector3 pivot = new Vector3(0f, bodyPivotHeight, 0f);
        model.localRotation = r * modelBaseRot;
        model.localPosition = modelBasePos + (pivot - r * pivot) + Vector3.forward * (modelWallOffset * offsetBlend);
        modelDirty = true;
    }

    // ---------- Aviso ----------

    private void OnGUI()
    {
        if (!showPrompt || !canGrab || phase != Phase.None) return;

        if (promptStyle == null)
        {
            promptStyle = new GUIStyle(GUI.skin.label)
            {
                alignment = TextAnchor.MiddleCenter,
                fontSize = 22,
                fontStyle = FontStyle.Bold
            };
        }

        string text = (GameInput.PadConnected ? "Y" : climbKey.ToString()) + "  Escalar";
        Rect rect = new Rect(0f, Screen.height * 0.72f, Screen.width, 40f);

        promptStyle.normal.textColor = new Color(0f, 0f, 0f, 0.8f);
        GUI.Label(new Rect(rect.x + 2f, rect.y + 2f, rect.width, rect.height), text, promptStyle);
        promptStyle.normal.textColor = Color.white;
        GUI.Label(rect, text, promptStyle);
    }
}