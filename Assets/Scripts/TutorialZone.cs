using UnityEngine;

public enum TutorialAction { MoveStick, LookStick, RunClick, Roll, Jump, Climb }

/// <summary>Detecta si el jugador hizo la acción de un tutorial (mando o teclado).</summary>
public static class TutorialInput
{
    /// <summary>Devuelve true cuando se cumplió. 'held' acumula tiempo para las acciones de mantener (sticks).</summary>
    public static bool Check(TutorialAction action, ref float held, float holdSeconds)
    {
        switch (action)
        {
            case TutorialAction.MoveStick:
                if (GameInput.Move.magnitude > 0.35f) held += Time.unscaledDeltaTime;
                return held >= holdSeconds;
            case TutorialAction.LookStick:
                bool looking = GameInput.LookStick.magnitude > 0.35f
                    || Mathf.Abs(Input.GetAxis("Mouse X")) + Mathf.Abs(Input.GetAxis("Mouse Y")) > 0.5f;
                if (looking) held += Time.unscaledDeltaTime;
                return held >= holdSeconds;
            case TutorialAction.RunClick:
                return GameInput.RunHeld || Input.GetKeyDown(KeyCode.LeftShift);
            case TutorialAction.Roll:
                return GameInput.RollDown(KeyCode.V);
            case TutorialAction.Jump:
                return GameInput.JumpDown(KeyCode.Space);
            case TutorialAction.Climb:
                return GameInput.ClimbDown(KeyCode.E);
        }
        return false;
    }
}

/// <summary>
/// Zona de tutorial. Ponla en un objeto con un BoxCollider (Is Trigger) ANTES del obstáculo.
/// Al entrar Roach: sale el texto y (si quieres) cámara lenta. Al hacer la acción: desaparece el texto y vuelve a velocidad normal.
/// Si Roach sale de la zona sin hacerla, también se quita todo.
/// </summary>
[RequireComponent(typeof(Collider))]
public class TutorialZone : MonoBehaviour
{
    [Tooltip("Acción que debe hacer el jugador.")]
    public TutorialAction action = TutorialAction.Jump;
    [Tooltip("Texto. Usa {A} {B} {Y} {X} {L} {R} {L3} {R3} para dibujar botones.")]
    public string message = "Presiona {A} para saltar";
    [Header("Cámara lenta")]
    public bool slowMotion = true;
    [Range(0.05f, 1f)] public float slowScale = 0.2f;
    [Header("Otros")]
    [Tooltip("Solo se activa una vez.")]
    public bool onlyOnce = true;
    [Tooltip("Segundos que debe mantener el stick (solo para acciones de stick).")]
    public float holdSeconds = 1f;

    private bool active;
    private bool done;
    private bool slowOn;
    private float held;

    private void Reset()
    {
        Collider c = GetComponent<Collider>();
        if (c != null) c.isTrigger = true;
    }

    private void OnTriggerEnter(Collider other)
    {
        if (active || (done && onlyOnce)) return;
        if (other.GetComponentInParent<PlayerController>() == null) return;

        active = true;
        held = 0f;
        TutorialPrompt.Show(message);
        if (slowMotion) { TutorialPrompt.EnterSlowMo(slowScale); slowOn = true; }
    }

    private void OnTriggerExit(Collider other)
    {
        if (!active) return;
        if (other.GetComponentInParent<PlayerController>() == null) return;
        Finish(false);
    }

    private void Update()
    {
        if (!active) return;
        if (Time.timeScale == 0f) return;
        if (TutorialInput.Check(action, ref held, holdSeconds)) Finish(true);
    }

    private void Finish(bool completed)
    {
        active = false;
        done = true;
        TutorialPrompt.Hide();
        if (slowOn) { TutorialPrompt.ExitSlowMo(); slowOn = false; }
    }

    private void OnDisable()
    {
        if (active) Finish(false);
    }

    private void OnDrawGizmos()
    {
        Collider c = GetComponent<Collider>();
        if (c == null) return;
        Gizmos.color = new Color(1f, 0.9f, 0.1f, 0.35f);
        Gizmos.matrix = transform.localToWorldMatrix;
        BoxCollider b = c as BoxCollider;
        if (b != null) Gizmos.DrawCube(b.center, b.size);
    }
}
