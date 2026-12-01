using UnityEngine;

/// <summary>
/// Balancea un grupito de pasto (o arbusto) con el viento, desde su base.
/// Ponlo en el objeto del pasto. El pivote del objeto debe estar en la base (abajo), si no se inclina desde el centro.
/// Todos los pastos con este script comparten el mismo viento; cada uno va con un pequeño desfase según dónde está.
/// </summary>
public class VientoPasto : MonoBehaviour
{
    [Header("Viento (el mismo para todos)")]
    [Tooltip("Hacia dónde sopla el viento (grados, 0 = hacia +Z).")]
    [SerializeField] private float windDirection = 45f;
    [Tooltip("Cuánto se inclina con el viento (grados).")]
    [SerializeField] private float strength = 6f;
    [Tooltip("Qué tan rápido va el viento. Más alto = más movimiento.")]
    [SerializeField] private float speed = 1.2f;

    [Header("Detalle")]
    [Tooltip("Pequeño temblor extra, más rápido, para que no se vea tan mecánico (grados).")]
    [SerializeField] private float flutter = 1.5f;
    [SerializeField] private float flutterSpeed = 3.5f;
    [Tooltip("Qué tanto cambia el viento de un lugar a otro: bajo = todos se mueven juntos, alto = más desordenado.")]
    [SerializeField] private float spatialScale = 0.15f;

    private Quaternion baseRotation;
    private float seed;

    private void Awake()
    {
        baseRotation = transform.localRotation;
        seed = Random.value * 100f;
    }

    private void LateUpdate()
    {
        Vector3 p = transform.position;
        float t = Time.time * speed;

        // Ráfaga lenta que depende de la posición (olas de viento que cruzan el campo).
        float gust = Mathf.PerlinNoise(p.x * spatialScale + t, p.z * spatialScale + t * 0.7f);
        float lean = (gust - 0.3f) * strength;

        // Temblor rápido propio de este grupito.
        float tremble = (Mathf.PerlinNoise(seed + Time.time * flutterSpeed, seed) - 0.5f) * 2f * flutter;

        // Se inclina hacia donde sopla (eje perpendicular a esa dirección, en espacio del mundo).
        Quaternion wind = Quaternion.Euler(0f, windDirection, 0f);
        Vector3 axis = wind * Vector3.right;
        Quaternion tilt = Quaternion.AngleAxis(lean + tremble, axis);

        Quaternion parentRotation = transform.parent != null ? transform.parent.rotation : Quaternion.identity;
        transform.rotation = tilt * parentRotation * baseRotation;
    }
}
