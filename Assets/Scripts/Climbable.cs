using UnityEngine;

/// <summary>
/// Ponlo en cualquier objeto (muro, roca, edificio, árbol...) para que Roach pueda escalarlo.
/// El objeto necesita un Collider. Roach solo se agarra si la pared es lo bastante alta y recta
/// (eso se ajusta en el componente PlayerClimb de Roach).
/// </summary>
public class Climbable : MonoBehaviour
{
    [Tooltip("Desmárcalo para que ese objeto deje de poder escalarse sin quitar el componente.")]
    [SerializeField] private bool canClimb = true;

    [Tooltip("Altura mínima de esta pared (metros, desde los pies de Roach hasta la parte de arriba). 0 = usar el valor general de PlayerClimb.")]
    [SerializeField, Min(0f)] private float minHeightOverride = 0f;

    public bool CanClimb => canClimb;
    public float MinHeightOverride => minHeightOverride;
}
