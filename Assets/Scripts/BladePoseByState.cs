using UnityEngine;

/// <summary>
/// Le da a la espada del Rat King una rotación distinta según lo que esté haciendo:
/// una al caminar / estar quieto, otra en el zarpazo, otra en el barrido, etc.
/// La espada cambia de una a otra con una transición suave.
///
/// Ponlo en el objeto raíz del Rat King y arrastra Weapon Pivot (el mismo Bone Blade Pivot de BossAI).
///
/// Cómo sacar los números de cada pose:
///  1) En Play, provoca ese estado (por ejemplo, deja que haga el zarpazo y pausa el juego en el momento del golpe).
///  2) Con Bone Blade Pivot seleccionado, mueve su Rotation en el Inspector hasta que la espada se vea bien.
///  3) Anota los tres números de Rotation. Al salir de Play se pierden, así que escríbelos en este componente.
///  También puedes usar el menú del componente (los tres puntitos) > "Imprimir rotación actual" para verlos en la Console.
/// </summary>
[DefaultExecutionOrder(900)] // antes que BladeGroundClamp, que corrige encima de esta pose
public class BladePoseByState : MonoBehaviour
{
    [System.Serializable]
    public struct StatePose
    {
        [Tooltip("Desmarcado = en este estado no se toca la espada (queda como la deja la animación o su posición de reposo).")]
        public bool enabled;
        [Tooltip("Rotación local del Bone Blade Pivot (los mismos tres números que ves en su Rotation).")]
        public Vector3 localEuler;
        [Tooltip("Marcado: además de la rotación, también fija la posición local del Bone Blade Pivot.")]
        public bool overridePosition;
        [Tooltip("Posición local del Bone Blade Pivot (los tres números de su Position).")]
        public Vector3 localPosition;
    }

    [Header("Referencias")]
    [SerializeField] private Transform weaponPivot;
    [SerializeField] private BossAI boss; // si lo dejas vacío usa el del mismo objeto

    [Header("Poses de la espada")]
    // La pose del zarpazo vive aquí en el código (no en el Inspector), así que siempre vale lo que dice esta línea.
    private static readonly Vector3 ZarpazoEuler = new Vector3(3.13f, 128.195f, -175.158f);
    private static readonly Vector3 BarridoEuler = new Vector3(-10.682f, 106.451f, -77.431f);
    private static readonly Vector3 CaminarEuler = new Vector3(15.116f, 133.27f, -104.755f);
    private static readonly Vector3 CaminarPos = new Vector3(0.177f, 0.274f, 0.1f);
    private static readonly Vector3 BarridoPos = new Vector3(0.301f, 0.18f, 0.218f);
    [SerializeField] private StatePose zarpazoSalto; // cualquier ataque con Animation State propio (el zarpazo con salto)
    [SerializeField] private StatePose stomp;
    [SerializeField] private StatePose charge;

    [Header("Pruebas")]
    [Tooltip("Escribe en la Console, cada 0.25 s mientras ataca, qué pose está usando y qué rotación tiene la espada en ese momento.")]
    [SerializeField] private bool debugLogs = false;
    private float nextLog;

    [Header("Transición")]
    [Tooltip("Qué tan rápido gira la espada de una pose a otra (grados por segundo).")]
    [SerializeField] private float blendSpeed = 720f;
    [Tooltip("Qué tan rápido se mueve la espada de una posición a otra (unidades por segundo). Más bajo = transición más suave y lenta.")]
    [SerializeField] private float positionBlendSpeed = 1.5f;

    private Vector3 restPosition;
    private Vector3 currentPos;
    private bool posDriving;
    private Quaternion restRotation = Quaternion.identity;
    private Quaternion current;
    private bool ready;

    private void Awake()
    {
        if (boss == null) boss = GetComponent<BossAI>();

        // Si no arrastraste Weapon Pivot, lo busca solo por su nombre.
        if (weaponPivot == null)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == "Bone Blade Pivot") { weaponPivot = t; break; }
        }

        if (weaponPivot == null)
            Debug.LogWarning("[BladePoseByState] No encontré Weapon Pivot. Arrastra Bone Blade Pivot a ese campo del componente.", this);
        else if (boss == null)
            Debug.LogWarning("[BladePoseByState] No encontré BossAI en este objeto. Pon este componente en el objeto raíz Rat King.", this);
        else
            Debug.Log("[BladePoseByState] Listo. Weapon Pivot = '" + weaponPivot.name + "'.", this);

        if (weaponPivot != null)
        {
            restRotation = weaponPivot.localRotation;
            restPosition = weaponPivot.localPosition;
            current = restRotation;
            ready = true;
        }
    }

    private bool driving; // ya estoy moviendo la espada (hay que dejarla bien al terminar)

    private void LateUpdate()
    {
        if (!ready || weaponPivot == null) return;

        // Aturdido (de rodillas tras el parry): la espada la mueve la animación, no esta pose.
        if (boss != null && (boss.IsStaggered || boss.IsKnockedBack || boss.IsGettingUp || boss.IsDead || boss.IsPhaseChanging))
        {
            driving = false;
            posDriving = false;
            return;
        }

        StatePose pose = ChoosePose();

        Quaternion target;
        if (pose.enabled) target = Quaternion.Euler(pose.localEuler);
        else if (driving) target = restRotation;   // esta pose no está activada: vuelve a la posición de reposo
        else return;                               // y si nunca la moví, no toco nada

        if (!driving) current = weaponPivot.localRotation;
        driving = true;

        current = Quaternion.RotateTowards(current, target, blendSpeed * Time.deltaTime);
        weaponPivot.localRotation = current;

        // Posición (solo si la pose la pide). Al salir, la espada vuelve despacio a su posición de reposo.
        if (pose.enabled && pose.overridePosition)
        {
            if (!posDriving) { currentPos = weaponPivot.localPosition; posDriving = true; }
            currentPos = Vector3.MoveTowards(currentPos, pose.localPosition, positionBlendSpeed * Time.deltaTime);
            weaponPivot.localPosition = currentPos;
        }
        else if (posDriving)
        {
            currentPos = Vector3.MoveTowards(currentPos, restPosition, positionBlendSpeed * Time.deltaTime);
            weaponPivot.localPosition = currentPos;
            if ((currentPos - restPosition).sqrMagnitude < 0.000001f) posDriving = false;
        }

        if (debugLogs && Time.time >= nextLog)
        {
            nextLog = Time.time + 0.25f;
            Vector3 e = weaponPivot.localEulerAngles;
            Debug.Log("[BladePoseByState] pose " + (pose.enabled ? "activa " + pose.localEuler.ToString("F1") : "desactivada")
                      + "  |  rotación escrita " + e.ToString("F1"), this);
        }

        if (!pose.enabled && !posDriving && Quaternion.Angle(current, restRotation) < 0.05f) driving = false;
    }

    // Elige la pose según el ataque en curso.
    private StatePose ChoosePose()
    {
        bool inAttack = boss != null && boss.IsAttacking;
        if (!inAttack) return IdlePose();

        if (!string.IsNullOrEmpty(boss.CurrentAttackAnimState)) return zarpazoSalto;

        switch (boss.CurrentAttackShape)
        {
            case AttackShape.TipSphere: return new StatePose { enabled = true, localEuler = ZarpazoEuler };
            case AttackShape.Fan: return new StatePose { enabled = true, localEuler = BarridoEuler, overridePosition = true, localPosition = BarridoPos };
            case AttackShape.Ring: return stomp;
            case AttackShape.Charge: return charge;
        }
        return IdlePose();
    }

    // Caminando o quieto (cuando no ataca).
    private static StatePose IdlePose()
    {
        return new StatePose { enabled = true, localEuler = CaminarEuler, overridePosition = true, localPosition = CaminarPos };
    }

    [ContextMenu("Imprimir rotación actual")]
    private void PrintCurrentRotation()
    {
        if (weaponPivot == null) { Debug.Log("[BladePoseByState] Falta arrastrar Weapon Pivot.", this); return; }
        Vector3 e = weaponPivot.localEulerAngles;
        Debug.Log("[BladePoseByState] rotación local actual de la espada: (" + e.x.ToString("F1") + ", " + e.y.ToString("F1") + ", " + e.z.ToString("F1") + ")", this);
    }
}