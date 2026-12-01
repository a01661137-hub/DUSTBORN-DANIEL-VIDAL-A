using UnityEngine;

/// <summary>
/// Evita que la espada del Rat King atraviese el piso durante las animaciones (Zarpazo, Barrido...).
/// Si la punta queda por debajo del suelo, gira la espada desde el pivote lo justo para que la punta
/// se quede apoyada en el piso. Si la punta ya está por encima, no hace nada.
///
/// Ponlo en el objeto raíz del Rat King y arrastra los MISMOS dos objetos que tiene BossAI:
/// Weapon Pivot (Bone Blade Pivot) y Weapon Tip (Bone Blade Tip).
/// </summary>
[DefaultExecutionOrder(1000)] // después de que el Animator y los demás scripts muevan los huesos
public class BladeGroundClamp : MonoBehaviour
{
    [Header("Referencias (las mismas de BossAI)")]
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private Transform weaponTip;

    [Header("Suelo")]
    [Tooltip("Altura del piso = altura de los pies del Rat King + este valor. Sube un poco (0.02-0.05) para que la punta quede apoyada y no enterrada.")]
    [SerializeField] private float groundOffset = 0.02f;
    [Tooltip("Marcado: busca el piso real con un rayo hacia abajo desde la punta (recomendado). Desmarcado: usa la altura del objeto raíz del boss, que puede no ser la de sus pies.")]
    [SerializeField] private bool findGroundWithRay = true;
    [SerializeField] private LayerMask groundMask = ~0;

    [Header("Cuándo actúa")]
    [Tooltip("Marcado: solo corrige durante el Zarpazo y el Barrido (la embestida y el pisotón no se tocan). Necesita BossAI en el mismo objeto.")]
    [SerializeField] private bool onlyDuringSwingAttacks = true;
    [Tooltip("Marcado: también corrige cuando el boss está arrodillado tras un parry, derribado, levantándose o muerto. Desmarcado: en esos estados la espada no se toca.")]
    [SerializeField] private bool alsoWhenDown = true;
    [Tooltip("Escribe en la Console, cada 0.2 s mientras corrige, la altura de la punta y del piso. Úsalo si sigue atravesando.")]
    [SerializeField] private bool debugLogs = false;

    [Header("Ajuste")]
    [Tooltip("Máximo que puede girar la espada para evitar el piso (grados). Si la animación la hunde mucho más, corrige la animación.")]
    [SerializeField] private float maxCorrectionDegrees = 80f;
    [Tooltip("Qué tan rápido se suelta la corrección al subir la espada (grados por segundo). Bajar la corrección es instantáneo; soltarla es suave para que no dé tirones.")]
    [SerializeField] private float releaseSpeed = 360f;
    [Tooltip("Qué tan rápido sube la corrección (grados por segundo). Más alto = la punta nunca se hunde; más bajo = movimiento más suave. Si ves tirones, bájalo.")]
    [SerializeField] private float engageSpeed = 900f;

    private BossAI boss;
    private float nextLog;
    private float appliedAngle;
    private bool hasWritten;
    private Quaternion baseLocalRotation;    // la rotación ANTES de corregir
    private Quaternion writtenLocalRotation; // la rotación que dejé escrita

    private void Awake()
    {
        boss = GetComponent<BossAI>();
    }

    private bool ShouldAct()
    {
        if (!onlyDuringSwingAttacks || boss == null) return true;
        if (boss.IsAttacking) return true; // todos los ataques, incluida la embestida
        if (alsoWhenDown && (boss.IsStaggered || boss.IsKnockedBack || boss.IsGettingUp || boss.IsDead)) return true;
        return false;
    }

    private void LateUpdate()
    {
        if (weaponPivot == null || weaponTip == null) return;

        // Si el Animator NO movió este hueso en este fotograma (no tiene curvas en el clip),
        // la rotación que dejé la vez pasada sigue ahí. Se deshace primero; si no, la corrección
        // se sumaría fotograma tras fotograma y la espada se quedaría descolocada.
        if (hasWritten && Quaternion.Angle(weaponPivot.localRotation, writtenLocalRotation) < 0.01f)
            weaponPivot.localRotation = baseLocalRotation;
        hasWritten = false;

        // Fuera de los ataques no se toca la espada.
        if (!ShouldAct()) { appliedAngle = 0f; return; }

        Vector3 pivot = weaponPivot.position;
        Vector3 v = weaponTip.position - pivot;
        float groundY = GetGroundY(weaponTip.position) + groundOffset;

        float needed = AngleNeeded(pivot, v, groundY);

        // La corrección sube y se suelta con velocidad limitada para que no haya tirones.
        if (needed >= appliedAngle) appliedAngle = Mathf.MoveTowards(appliedAngle, needed, engageSpeed * Time.deltaTime);
        else appliedAngle = Mathf.MoveTowards(appliedAngle, needed, releaseSpeed * Time.deltaTime);

        if (debugLogs && Time.time >= nextLog)
        {
            nextLog = Time.time + 0.2f;
            Debug.Log("[BladeGroundClamp] punta Y=" + weaponTip.position.y.ToString("F3") + "  piso Y=" + groundY.ToString("F3")
                      + "  pivote Y=" + pivot.y.ToString("F3") + "  necesita=" + needed.ToString("F1") + "°  aplicado=" + appliedAngle.ToString("F1") + "°", this);
        }

        if (appliedAngle <= 0.01f) return;

        Vector3 axis = Vector3.Cross(v, Vector3.up);
        if (axis.sqrMagnitude < 0.0001f) return;
        axis.Normalize();

        // Gira el hueso de la hoja alrededor del pivote (la espada completa se levanta).
        baseLocalRotation = weaponPivot.localRotation;
        weaponPivot.rotation = Quaternion.AngleAxis(appliedAngle, axis) * weaponPivot.rotation;
        writtenLocalRotation = weaponPivot.localRotation;
        hasWritten = true;
    }

    private void OnDisable()
    {
        if (hasWritten && weaponPivot != null) weaponPivot.localRotation = baseLocalRotation;
        hasWritten = false;
        appliedAngle = 0f;
    }

    // Grados que hay que girar la hoja hacia arriba para que la punta no quede bajo el piso.
    private float AngleNeeded(Vector3 pivot, Vector3 v, float groundY)
    {
        if (pivot.y + v.y >= groundY) return 0f; // la punta ya está sobre el piso
        if (pivot.y < groundY) return 0f;        // hasta la mano está bajo el piso: no se puede arreglar girando

        Vector3 axis = Vector3.Cross(v, Vector3.up);
        if (axis.sqrMagnitude < 0.0001f) return 0f;
        axis.Normalize();

        for (float a = 1f; a <= maxCorrectionDegrees; a += 1f)
        {
            Vector3 rotated = Quaternion.AngleAxis(a, axis) * v;
            if (pivot.y + rotated.y >= groundY) return a;
        }
        return maxCorrectionDegrees;
    }

    private readonly RaycastHit[] rayHits = new RaycastHit[16];
    private float lastGroundY;
    private bool hasGroundY;

    private float GetGroundY(Vector3 nearPoint)
    {
        if (findGroundWithRay)
        {
            // El rayo sale desde bien arriba (así encuentra el piso aunque la punta ya esté hundida) y baja.
            float startY = Mathf.Max(nearPoint.y, transform.position.y) + 10f;
            Vector3 origin = new Vector3(nearPoint.x, startY, nearPoint.z);
            int count = Physics.RaycastNonAlloc(origin, Vector3.down, rayHits, 200f, groundMask, QueryTriggerInteraction.Ignore);

            float best = float.NegativeInfinity;
            for (int i = 0; i < count; i++)
            {
                Transform t = rayHits[i].transform;
                if (t.IsChildOf(transform)) continue;              // el propio boss
                if (t.GetComponentInParent<Health>() != null) continue; // el jugador u otros personajes
                if (rayHits[i].point.y > best) best = rayHits[i].point.y;
            }

            if (best > float.NegativeInfinity) { lastGroundY = best; hasGroundY = true; return best; }
            if (hasGroundY) return lastGroundY;
        }
        return transform.position.y;
    }
}