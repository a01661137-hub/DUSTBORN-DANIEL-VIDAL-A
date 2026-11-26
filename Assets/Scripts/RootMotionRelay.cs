using UnityEngine;

/// <summary>
/// Pasa el desplazamiento que trae una animación (Root Motion) al CharacterController de ROACH,
/// pero solo en el derribo del Zarpazo. En todo lo demás el movimiento sigue siendo del código.
/// Ponlo en el MODELO de Roach (el hijo que tiene el Animator), no en el objeto raíz.
/// </summary>
[RequireComponent(typeof(Animator))]
public class RootMotionRelay : MonoBehaviour
{
    private Animator animator;
    private PlayerController player;
    private CharacterController controller;

    private void Awake()
    {
        animator = GetComponent<Animator>();
        player = GetComponentInParent<PlayerController>();
        controller = GetComponentInParent<CharacterController>();
    }

    // Unity llama esto en cada actualización del Animator, en el mismo objeto que lo tiene.
    private void OnAnimatorMove()
    {
        if (player == null || controller == null || !controller.enabled) return;
        if (!player.UsesClipMotion) return;

        Vector3 delta = animator.deltaPosition;
        delta.y = 0f; // la gravedad la maneja PlayerController
        if (delta.sqrMagnitude > 0f) controller.Move(delta * player.ClipMotionScale);
    }
}