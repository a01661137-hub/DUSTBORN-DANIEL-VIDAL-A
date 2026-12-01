using UnityEngine;

/// <summary>
/// Cada golpe que recibe Roach le sale sangre del pecho: hemolinfa de cucaracha, amarillo anaranjada.
/// Usa el mismo efecto de sangre del Rat King (HitSplatter), con otro color y sin pelitos.
/// Ponlo en ROACH (el mismo objeto que tiene Health).
/// </summary>
[RequireComponent(typeof(Health))]
public class PlayerHitBlood : MonoBehaviour
{
    [SerializeField] private bool effectEnabled = true;
    [Tooltip("1 = como la sangre del Rat King. Sube para más chorro.")]
    [SerializeField, Range(0.2f, 3f)] private float intensity = 1.2f;
    [Tooltip("Color de la hemolinfa.")]
    [SerializeField] private Color bloodColor = new Color(0.95f, 0.65f, 0.08f, 1f);
    [Tooltip("Daño de un golpe 'normal': los golpes más fuertes sueltan más sangre.")]
    [SerializeField] private float referenceDamage = 25f;
    [Tooltip("Qué tanto cambia la cantidad según el daño. 0 = todos los golpes sueltan lo mismo.")]
    [SerializeField, Range(0f, 1f)] private float damageInfluence = 0.6f;
    [Tooltip("Altura del pecho sobre los pies de Roach (metros). Ajústala si la sangre sale muy arriba o muy abajo.")]
    [SerializeField] private float chestHeight = 1.0f;
    [Tooltip("Qué tanto sale hacia atrás (lejos del golpe) en vez de hacia arriba. 1 = todo hacia atrás.")]
    [SerializeField, Range(0f, 1f)] private float backwardAmount = 0.7f;

    private Health health;
    private BossAI boss;

    private void Awake()
    {
        health = GetComponent<Health>();
    }

    private void OnEnable()
    {
        if (health == null) health = GetComponent<Health>();
        health.Damaged += OnDamaged;
    }

    private void OnDisable()
    {
        if (health != null) health.Damaged -= OnDamaged;
    }

    private void OnDamaged(float amount)
    {
        if (!effectEnabled) return;
        if (boss == null) boss = FindFirstObjectByType<BossAI>();

        // La sangre sale del lado contrario al golpe (hacia atrás de Roach respecto al boss) y un poco hacia arriba.
        Vector3 away = -transform.forward;
        if (boss != null)
        {
            away = transform.position - boss.transform.position;
            away.y = 0f;
            away = away.sqrMagnitude > 0.001f ? away.normalized : -transform.forward;
        }
        Vector3 dir = (away * backwardAmount + Vector3.up * (1f - backwardAmount * 0.5f) * 0.6f).normalized;

        Vector3 point = transform.position + Vector3.up * chestHeight - away * 0.15f;

        float k = Mathf.Lerp(1f, Mathf.Clamp(amount / Mathf.Max(1f, referenceDamage), 0.6f, 1.8f), damageInfluence);
        HitSplatter.Spawn(point, dir, intensity * k, bloodColor, bloodColor, 0f);
    }
}
