using UnityEngine;

/// <summary>
/// Caída larga: si Roach lleva más de 1.5 segundos en el aire sin tocar el piso, entra en "FreeFall" (cuerpo recto,
/// moviendo brazos y piernas) y al aterrizar hace la rodada "LandRoll". La rodada avanza con el propio clip
/// (no se puede controlar) y al terminar vuelves a tener el mando para caminar o correr.
/// Ponlo en ROACH junto a PlayerController. Los estados del Animator se llaman FreeFall y LandRoll (Base Layer).
/// </summary>
[RequireComponent(typeof(PlayerController), typeof(CharacterController))]
public class PlayerFall : MonoBehaviour
{
    [Header("Caída libre")]
    [Tooltip("Segundos en el aire (saltando o cayendo de una orilla) antes de entrar en la animación de caída.")]
    [SerializeField] private float airTimeToFreeFall = 1.5f;
    [Tooltip("Velocidad de la animación de caída. 1 = normal, 0.7 = 30% más lenta.")]
    [SerializeField, Min(0.1f)] private float freeFallAnimSpeed = 0.7f;

    [Header("Rodada al aterrizar")]
    [Tooltip("Marcado: si caíste en caída libre, al tocar el piso haces la rodada.")]
    [SerializeField] private bool landRollEnabled = true;
    [Tooltip("Frames del clip LandRoll (ya recortado).")]
    [SerializeField] private int landRollClipFrames = 105;
    [SerializeField] private float landRollClipFps = 60f;
    [Tooltip("Frame en que recuperas el control (puedes caminar o correr). 0 = al terminar el clip. Pon uno menor que Land Roll Clip Frames para recuperar el mando antes de que acabe la animación.")]
    [SerializeField] private int landRollControlFrame = 0;
    [Tooltip("Metros extra que avanza la rodada hacia adelante, sumados al desplazamiento del clip (empieza rápido y frena). 0 = solo el del clip. Sube este valor si rueda poco; Land Roll Motion Scale también cambia cuánto avanza.")]
    [SerializeField, Min(0f)] private float landRollExtraDistance = 0f;
    [Tooltip("Velocidad de la rodada y de su avance. 1 = normal, 1.25 = 25% más rápida.")]
    [SerializeField, Min(0.1f)] private float landRollSpeed = 1f;
    [Tooltip("Multiplica el avance que trae el clip. 1 = como viene, 0.5 = la mitad de lejos.")]
    [SerializeField, Min(0f)] private float landRollMotionScale = 1f;

    private PlayerController player;
    private CharacterController controller;
    private Health health;
    private float airTime;
    private float rollTimer;
    private float rollDuration;

    private void Awake()
    {
        player = GetComponent<PlayerController>();
        controller = GetComponent<CharacterController>();
        health = GetComponent<Health>();
    }

    private void Update()
    {
        // Muerto, derribado, escalando o en el ataque especial: se cancela todo.
        if ((health != null && health.IsDead) || player.IsKnockedDown || player.IsClimbing || player.IsSpecialAttacking)
        {
            Cancel();
            return;
        }

        // Rodando al aterrizar.
        if (player.IsLandRolling)
        {
            // Avance extra por código: empieza rápido y va frenando, y suma landRollExtraDistance metros en total.
            if (landRollExtraDistance > 0f && rollDuration > 0.01f)
            {
                float t = Mathf.Clamp01(1f - rollTimer / rollDuration);
                float speed = 2f * landRollExtraDistance / rollDuration * (1f - t);
                Vector3 fwd = transform.forward; fwd.y = 0f;
                controller.Move(fwd.normalized * speed * Time.deltaTime);
            }

            rollTimer -= Time.deltaTime;
            if (rollTimer <= 0f) player.EndLandRoll();
            return;
        }

        if (controller.isGrounded)
        {
            if (player.IsFreeFalling)
            {
                player.IsFreeFalling = false;
                if (landRollEnabled && player.LandRollAvailable) StartRoll();
            }
            airTime = 0f;
            return;
        }

        airTime += Time.deltaTime;
        if (!player.IsFreeFalling && airTime >= airTimeToFreeFall)
        {
            player.IsFreeFalling = true;
            player.FreeFallAnimSpeed = freeFallAnimSpeed;
        }
    }

    private void StartRoll()
    {
        int controlFrame = landRollControlFrame > 0 ? Mathf.Min(landRollControlFrame, landRollClipFrames) : landRollClipFrames;
        float duration = Mathf.Max(0.1f, controlFrame / Mathf.Max(1f, landRollClipFps) / landRollSpeed);
        rollTimer = duration;
        rollDuration = duration;
        player.BeginLandRoll(landRollSpeed, landRollMotionScale);
    }

    private void Cancel()
    {
        airTime = 0f;
        rollTimer = 0f;
        player.IsFreeFalling = false;
        if (player.IsLandRolling) player.EndLandRoll();
    }

    private void OnDisable()
    {
        if (player != null) { player.IsFreeFalling = false; if (player.IsLandRolling) player.EndLandRoll(); }
    }
}