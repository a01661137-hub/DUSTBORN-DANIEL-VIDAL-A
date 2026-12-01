using System.Collections;
using UnityEngine;

/// <summary>
/// Tutorial de combate contra el Rat King. Ponlo en un objeto vacío de la escena (por ejemplo junto a TutorialIntro).
///
/// Secuencia:
///  1. El Rat King se queda quieto hasta que Roach llega a "Arrival Distance" (el beacon). Ahí la stamina vuelve a gastarse
///     y el Rat King hace el grito de la fase 2 (con la cámara cinemática) sin cambiar de fase. Luego pelea.
///  2. Primer ataque (el que sea): cámara lenta + "Mantén LB para alzar el escudo". Al levantar el escudo vuelve la velocidad normal.
///  3. Segundo ataque: cámara lenta + LB. Al levantar el escudo sigue la cámara lenta y sale "RT para el parry".
///     Si no logras el parry, se repite con el siguiente ataque hasta que salga.
///  4. Parry hecho: sin cámara lenta, "Presiona RB para atacar".
///  5. Después de pegarle: "Presiona el joystick derecho para fijar la cámara".
/// </summary>
public class TutorialCombat : MonoBehaviour
{
    [Header("Referencias (vacío = las busca solo)")]
    public BossAI boss;
    public Transform player;

    [Header("Llegada")]
    [Tooltip("Metros (planos) entre Roach y el Rat King para que empiece todo. Que sea parecido a donde se ve llegar al beacon.")]
    public float arrivalDistance = 22f;

    [Header("Cámara lenta")]
    [Range(0.05f, 1f)] public float slowScale = 0.15f;

    [Header("Textos ({LB} {RT} {RB} {R3} dibujan botones)")]
    public string guardText = "Mantén {LB} para alzar el escudo";
    public string parryText = "Presiona {RT} para hacer el parry";
    public string attackText = "Presiona {RB} para atacar";
    public string lockText = "Presiona el joystick derecho {R3} para fijar la cámara";
    [Tooltip("Segundos máximos que se muestra el aviso de fijar cámara.")]
    public float lockPromptTimeout = 15f;
    public string healText = "Presiona {X} para curarte";
    public string specialText = "Presiona {LT} para hacer la habilidad especial";

    [Header("Al recibir daño (primera vez)")]
    [Tooltip("Segundos (reales) máximos de cámara lenta al recibir el primer daño, esperando que presiones curar.")]
    public float damageSlowSeconds = 3f;
    [Tooltip("Segundos máximos que se muestra el aviso de curarse.")]
    public float healPromptSeconds = 10f;
    [Tooltip("Segundos máximos que se muestra el aviso de la habilidad especial.")]
    public float specialPromptSeconds = 12f;

    private bool attackStarted;
    private bool slowOn;
    private Coroutine run;
    private Health playerHealth;
    private PlayerShield shield;
    private bool overlayActive;     // un aviso de curar / habilidad especial tapa a los demás
    private bool damagedFlag;
    private bool damageHandled;
    private bool specialHandled;

    private void Awake()
    {
        if (boss == null) boss = FindFirstObjectByType<BossAI>();
        if (player == null)
        {
            PlayerController pc = FindFirstObjectByType<PlayerController>();
            if (pc != null) player = pc.transform;
        }
        if (player != null)
        {
            playerHealth = player.GetComponentInParent<Health>();
            shield = player.GetComponentInParent<PlayerShield>();
        }
        if (boss != null) boss.SetDormant(true);
    }

    private void OnEnable()
    {
        if (boss != null) boss.AttackWindupStarted += OnAttackStarted;
        if (playerHealth != null) playerHealth.Damaged += OnPlayerDamaged;
    }

    private void Start()
    {
        if (boss == null || player == null)
        {
            Debug.LogWarning("[TutorialCombat] Falta el boss o el jugador.", this);
            return;
        }
        run = StartCoroutine(Run());
    }

    private void OnDisable()
    {
        if (boss != null) boss.AttackWindupStarted -= OnAttackStarted;
        if (playerHealth != null) playerHealth.Damaged -= OnPlayerDamaged;
        Cleanup();
    }

    private void OnAttackStarted() { attackStarted = true; }
    private void OnPlayerDamaged(float amount) { damagedFlag = true; }

    private bool Dead => playerHealth != null && playerHealth.IsDead;

    private void SlowOn()
    {
        if (slowOn) return;
        slowOn = true;
        TutorialPrompt.EnterSlowMo(slowScale);
    }

    private void SlowOff()
    {
        if (!slowOn) return;
        slowOn = false;
        TutorialPrompt.ExitSlowMo();
    }

    private void Cleanup()
    {
        SlowOff();
        TutorialPrompt.Hide();
    }

    // Los avisos del flujo principal se callan mientras hay un aviso de curar / habilidad especial.
    private void ShowP(string t) { if (!overlayActive) TutorialPrompt.Show(t); }
    private void HideP() { if (!overlayActive) TutorialPrompt.Hide(); }

    private float FlatDistance()
    {
        Vector3 d = player.position - boss.transform.position;
        d.y = 0f;
        return d.magnitude;
    }

    private IEnumerator WaitAttackStart()
    {
        attackStarted = false;
        while (!attackStarted)
        {
            if (Dead) yield break;
            yield return null;
        }
    }

    private bool GuardHeld => GameInput.GuardHeld(KeyCode.Mouse1);

    private IEnumerator Run()
    {
        // 1) Llegada al beacon: stamina normal y grito.
        while (FlatDistance() > arrivalDistance)
        {
            if (Dead) yield break;
            yield return null;
        }
        TutorialPrompt.FreeStamina = false;
        foreach (Beacon b in FindObjectsByType<Beacon>(FindObjectsSortMode.None)) b.Dismiss();
        boss.BeginTutorialEncounter();
        yield return null;
        while (boss.IsPhaseChanging) yield return null;
        StartCoroutine(Watcher());

        // 2) Primer ataque: escudo.
        yield return WaitAttackStart();
        if (Dead) { Cleanup(); yield break; }
        SlowOn();
        ShowP(guardText);
        while (boss.IsAttacking && !boss.IsHitboxActive && !GuardHeld && !Dead) yield return null;
        SlowOff();
        HideP();
        while (boss.IsAttacking && !Dead) yield return null;

        // 3) Segundo ataque: escudo y parry (se repite hasta lograr el parry).
        bool parried = false;
        while (!parried)
        {
            yield return WaitAttackStart();
            if (Dead) { Cleanup(); yield break; }

            SlowOn();
            ShowP(guardText);
            while (boss.IsAttacking && !boss.IsHitboxActive && !GuardHeld && !Dead) yield return null;

            if (boss.IsAttacking && !boss.IsHitboxActive && !Dead)
            {
                ShowP(parryText);
                // La cámara lenta se quita en el momento en que el golpe llega (con o sin parry).
                while (boss.IsAttacking && !boss.IsHitboxActive && !Dead) yield return null;
            }

            SlowOff();
            HideP();
            // Se espera a que termine el golpe: si el parry salió, el jefe queda aturdido; si no, vuelve a atacar y se repite el aviso.
            while (boss.IsAttacking && !Dead) yield return null;
            yield return null;
            if (boss.IsStaggered) parried = true;
        }

        // 4) Parry hecho: a golpear, sin cámara lenta.
        ShowP(attackText);
        while (boss.IsStaggered && !GameInput.AttackDown && !Dead) yield return null;
        HideP();
        yield return new WaitForSeconds(1f);

        // 5) Fijar la cámara.
        ShowP(lockText);
        float t = 0f;
        while (t < lockPromptTimeout && !GameInput.LockOnDown(KeyCode.Q) && !Dead)
        {
            t += Time.deltaTime;
            yield return null;
        }
        HideP();
    }

    // Corre en paralelo: primer daño recibido (curarse) y racha de 3 parries (habilidad especial).
    private IEnumerator Watcher()
    {
        while (!Dead && (!damageHandled || !specialHandled))
        {
            // Primer daño: cámara lenta + "Presiona X para curarte".
            if (!damageHandled && damagedFlag && !Dead)
            {
                damageHandled = true;
                overlayActive = true;
                TutorialPrompt.Show(healText);
                bool healSlow = true;
                TutorialPrompt.EnterSlowMo(slowScale);
                float t = 0f;
                float maxT = Mathf.Max(damageSlowSeconds, healPromptSeconds);
                while (t < maxT && !Dead)
                {
                    t += Time.unscaledDeltaTime;
                    if (GameInput.HealDown(KeyCode.X)) break;
                    if (healSlow && t >= damageSlowSeconds) { TutorialPrompt.ExitSlowMo(); healSlow = false; }
                    yield return null;
                }
                if (healSlow) TutorialPrompt.ExitSlowMo();
                overlayActive = false;
                TutorialPrompt.Hide();
            }

            // Tercer parry seguido: "Presiona LT para hacer la habilidad especial".
            if (!specialHandled && shield != null && shield.SpecialUnlocked && shield.ParryStreak > 0 && !overlayActive)
            {
                specialHandled = true;
                overlayActive = true;
                TutorialPrompt.Show(specialText);
                float t = 0f;
                while (t < specialPromptSeconds && !Dead && shield.SpecialUnlocked)
                {
                    t += Time.unscaledDeltaTime;
                    if (GameInput.SpecialDown(KeyCode.G)) break;
                    yield return null;
                }
                overlayActive = false;
                TutorialPrompt.Hide();
            }
            yield return null;
        }
    }
}