using UnityEngine;

/// <summary>
/// Sacudida del torso y la cabeza del Rat King cada vez que lo golpean, estilo jefe de Elden Ring.
/// Se suma ENCIMA de la animación: no interrumpe ataques ni cambia su estado, y se repite con cada golpe.
/// Las piernas no se tocan, así que los pies no se deslizan.
///
/// Ponlo en el Rat King (el mismo objeto que BossAI y Health). Si su modelo es Humanoid, encuentra solo
/// la columna, el cuello y la cabeza. Si no, arrastra esos huesos a "Bones" (de abajo hacia arriba).
/// </summary>
[DefaultExecutionOrder(1100)] // después del Animator y de BladeGroundClamp
public class RatKingHitFlinch : MonoBehaviour
{
    [Header("Huesos que se sacuden")]
    [Tooltip("Vacío = usa columna, pecho, cuello y cabeza del Humanoid. Si el modelo no es Humanoid, arrastra aquí los huesos del torso y la cabeza (de abajo hacia arriba).")]
    [SerializeField] private Transform[] bones;

    [Header("Fuerza de la sacudida (grados en el pico)")]
    [Tooltip("Cuánto se echa hacia atrás el torso al recibir un golpe.")]
    [SerializeField] private float pitchDegrees = 7f;
    [Tooltip("Cuánto se ladea hacia un costado (al azar a cada golpe).")]
    [SerializeField] private float rollDegrees = 4f;
    [Tooltip("Cuánto gira el torso sobre sí mismo (al azar a cada golpe).")]
    [SerializeField] private float twistDegrees = 5f;
    [Tooltip("Sube para que la sacudida sea más fuerte con los golpes de más daño. 0 = todos los golpes sacuden igual.")]
    [SerializeField, Range(0f, 1f)] private float damageInfluence = 0.5f;
    [Tooltip("Daño que se considera un golpe 'normal' (el que produce la sacudida base).")]
    [SerializeField] private float referenceDamage = 25f;

    [Header("Cómo se mueve")]
    [Tooltip("Vibraciones por segundo. Más alto = más nerviosa.")]
    [SerializeField] private float frequency = 6f;
    [Tooltip("0.1 = vibra varias veces antes de calmarse. 0.5 = una sola sacudida suave.")]
    [SerializeField, Range(0.05f, 1f)] private float dampingRatio = 0.22f;
    [Tooltip("Máximo que se puede inclinar en total aunque lo golpees muchas veces seguidas (grados).")]
    [SerializeField] private float maxAngle = 22f;
    [Tooltip("Marcado: la sacudida también ocurre mientras está arrodillado, derribado o levantándose.")]
    [SerializeField] private bool alsoWhenDown = true;

    private Health health;
    private BossAI boss;
    private Animator animator;

    [Header("Piernas (todo el cuerpo se sacude)")]
    [Tooltip("Marcado: la cadera y las rodillas también reaccionan al golpe, para que se sacuda el cuerpo entero.")]
    [SerializeField] private bool shakeLegs = true;
    [Tooltip("Cuánto de la sacudida toma la cadera (el resto lo toman columna y cabeza). Más alto = se mueve más el cuerpo entero.")]
    [SerializeField, Range(0f, 0.6f)] private float hipsShare = 0.25f;
    [Tooltip("0 = los muslos siguen a la cadera (los pies pueden deslizarse). 1 = los muslos se quedan quietos y los pies bien plantados.")]
    [SerializeField, Range(0f, 1f)] private float footLock = 0.7f;
    [Tooltip("Cuánto se doblan las rodillas con cada sacudida (grados por grado de inclinación). 0 = sin rodillas.")]
    [SerializeField] private float kneeBend = 2.5f;

    private Transform[] upperLegs = new Transform[0];
    private Transform[] lowerLegs = new Transform[0];
    private Transform[] boneList = new Transform[0];
    private float[] boneWeight = new float[0];

    private Vector3 angle;     // x = hacia atrás/adelante, y = giro, z = ladeo
    private Vector3 velocity;

    private void Awake()
    {
        health = GetComponent<Health>();
        boss = GetComponent<BossAI>();
        animator = GetComponentInChildren<Animator>();
        BuildBoneList();
    }

    private void OnEnable()
    {
        if (health == null) health = GetComponent<Health>();
        if (health != null) health.Damaged += OnDamaged;
    }

    private void OnDisable()
    {
        if (health != null) health.Damaged -= OnDamaged;
        angle = Vector3.zero;
        velocity = Vector3.zero;
    }

    private void BuildBoneList()
    {
        var list = new System.Collections.Generic.List<Transform>();
        var weights = new System.Collections.Generic.List<float>();

        if (bones != null && bones.Length > 0)
        {
            // Manual: cada hueso aporta una parte; como cada uno hereda el giro del anterior, entre todos suman el 100%.
            int count = 0;
            foreach (Transform b in bones) if (b != null) count++;
            foreach (Transform b in bones)
            {
                if (b == null) continue;
                list.Add(b);
                weights.Add(1f / Mathf.Max(1, count));
            }
        }
        else if (animator != null && animator.isHuman)
        {
            // Cada hueso hereda el giro del anterior, así que estos pesos se suman: en total el 100%.
            if (shakeLegs) AddHumanBone(list, weights, HumanBodyBones.Hips, hipsShare);
            AddHumanBone(list, weights, HumanBodyBones.Spine, 0.15f);
            AddHumanBone(list, weights, HumanBodyBones.Chest, 0.2f);
            AddHumanBone(list, weights, HumanBodyBones.UpperChest, 0.2f);
            AddHumanBone(list, weights, HumanBodyBones.Neck, 0.2f);
            AddHumanBone(list, weights, HumanBodyBones.Head, 0.25f);

            // Si falta algún hueso (por ejemplo UpperChest), se reparte para que el total siga siendo 100%.
            float sum = 0f;
            foreach (float w in weights) sum += w;
            if (sum > 0.01f) for (int i = 0; i < weights.Count; i++) weights[i] /= sum;
        }

        boneList = list.ToArray();
        boneWeight = weights.ToArray();

        if (shakeLegs && animator != null && animator.isHuman)
        {
            upperLegs = new[] { animator.GetBoneTransform(HumanBodyBones.LeftUpperLeg), animator.GetBoneTransform(HumanBodyBones.RightUpperLeg) };
            lowerLegs = new[] { animator.GetBoneTransform(HumanBodyBones.LeftLowerLeg), animator.GetBoneTransform(HumanBodyBones.RightLowerLeg) };
        }

        if (boneList.Length == 0)
            Debug.LogWarning("[RatKingHitFlinch] No encontré huesos. El modelo no es Humanoid: arrastra el torso y la cabeza al campo 'Bones'.", this);
    }

    private void AddHumanBone(System.Collections.Generic.List<Transform> list, System.Collections.Generic.List<float> weights, HumanBodyBones id, float w)
    {
        Transform t = animator.GetBoneTransform(id);
        if (t == null) return;
        list.Add(t);
        weights.Add(w);
    }

    private void OnDamaged(float amount)
    {
        if (health != null && health.IsDead) return;
        if (!alsoWhenDown && boss != null && (boss.IsStaggered || boss.IsKnockedBack || boss.IsGettingUp)) return;

        // La fuerza depende un poco del daño.
        float k = Mathf.Lerp(1f, Mathf.Clamp(amount / Mathf.Max(1f, referenceDamage), 0.6f, 1.8f), damageInfluence);

        float omega = 2f * Mathf.PI * Mathf.Max(0.5f, frequency);
        // Con un resorte poco amortiguado, la velocidad inicial = pico * omega.
        Vector3 peak = new Vector3(
            -pitchDegrees,
            Random.Range(-twistDegrees, twistDegrees),
            Random.Range(-rollDegrees, rollDegrees)) * k;

        velocity += peak * omega;
        ClampAngle();
    }

    private void ClampAngle()
    {
        angle = Vector3.ClampMagnitude(angle, maxAngle);
    }

    private void LateUpdate()
    {
        if (boneList.Length == 0) return;
        if (health != null && health.IsDead) { angle = Vector3.zero; velocity = Vector3.zero; return; }

        // Resorte amortiguado (en pasos pequeños para que sea estable).
        float omega = 2f * Mathf.PI * Mathf.Max(0.5f, frequency);
        float dt = Time.deltaTime;
        int steps = Mathf.Max(1, Mathf.CeilToInt(dt / 0.008f));
        float h = dt / steps;
        for (int i = 0; i < steps; i++)
        {
            Vector3 acc = -omega * omega * angle - 2f * dampingRatio * omega * velocity;
            velocity += acc * h;
            angle += velocity * h;
        }
        ClampAngle();

        if (angle.sqrMagnitude < 0.0004f && velocity.sqrMagnitude < 0.01f) return; // quieto: no se toca nada

        // La inclinación se aplica en ejes del cuerpo del jefe (hacia atrás = su espalda), no del hueso.
        Quaternion bodyRot = transform.rotation;
        for (int i = 0; i < boneList.Length; i++)
        {
            Quaternion offset = Quaternion.Euler(angle * boneWeight[i]);
            Quaternion world = bodyRot * offset * Quaternion.Inverse(bodyRot);
            boneList[i].rotation = world * boneList[i].rotation;
        }

        if (!shakeLegs) return;

        // Los muslos compensan parte del giro de la cadera para que los pies no patinen.
        if (footLock > 0f && boneList.Length > 0 && boneList[0] == (animator != null ? animator.GetBoneTransform(HumanBodyBones.Hips) : null))
        {
            Quaternion hipOffset = Quaternion.Euler(angle * boneWeight[0]);
            Quaternion undo = Quaternion.Slerp(Quaternion.identity, Quaternion.Inverse(hipOffset), footLock);
            Quaternion undoWorld = bodyRot * undo * Quaternion.Inverse(bodyRot);
            foreach (Transform t in upperLegs) if (t != null) t.rotation = undoWorld * t.rotation;
        }

        // Las rodillas se doblan con cada sacudida (siempre hacia el lado natural).
        if (kneeBend > 0f)
        {
            float flex = Mathf.Min(45f, (Mathf.Abs(angle.x) + Mathf.Abs(angle.z) * 0.5f) * kneeBend);
            Quaternion kneeWorld = bodyRot * Quaternion.Euler(flex, 0f, 0f) * Quaternion.Inverse(bodyRot);
            foreach (Transform t in lowerLegs) if (t != null) t.rotation = kneeWorld * t.rotation;
        }
    }
}