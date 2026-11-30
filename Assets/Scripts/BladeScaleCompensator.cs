using UnityEngine;

/// <summary>
/// Agranda al Rat King SIN agrandar su espada.
///
/// La espada (Bone Blade Pivot) cuelga de la mano, así que si subes la Scale del Rat King, la espada crece con él.
/// Este script le pone a la espada la escala contraria para que conserve el tamaño que tenía.
///
/// Uso (con el juego DETENIDO):
///  1) Pon este componente en el objeto raíz Rat King y arrastra Bone Blade Pivot a Blade Objects.
///  2) Con el Rat King en su tamaño ORIGINAL (Scale 1), abre el menú del componente (tres puntitos)
///     y elige "Guardar el tamaño actual de la espada". Se guarda el tamaño real que tiene ahora.
///  3) Sube la Scale del Rat King (por ejemplo a 2). La espada se queda en su tamaño de siempre.
///
/// Funciona aunque agrandes el objeto raíz o el modelo (Rat King Mod) o el esqueleto.
/// </summary>
[ExecuteAlways] // también corrige en el editor (sin Play) al cambiar la Scale
[DefaultExecutionOrder(950)] // después de BladePoseByState (900) y antes de BladeGroundClamp (1000)
public class BladeScaleCompensator : MonoBehaviour
{
    [Tooltip("La espada: arrastra Bone Blade Pivot.")]
    [SerializeField] private Transform[] bladeObjects;
    [Tooltip("1 = la espada conserva exactamente su tamaño guardado. 1.3 = 30% más grande, etc.")]
    [SerializeField] private float swordSizeMultiplier = 1f;
    [Tooltip("Tamaño real (en el mundo) que tenía cada espada cuando la guardaste. Se llena solo con 'Guardar el tamaño actual de la espada'.")]
    [SerializeField] private Vector3[] savedWorldScales;

    private void Awake()
    {
        if (bladeObjects == null || bladeObjects.Length == 0)
        {
            foreach (Transform t in GetComponentsInChildren<Transform>(true))
                if (t.name == "Bone Blade Pivot") { bladeObjects = new[] { t }; break; }
        }

        if (bladeObjects == null || bladeObjects.Length == 0)
            Debug.LogWarning("[BladeScaleCompensator] No encontré la espada. Arrastra Bone Blade Pivot a Blade Objects.", this);
        else if (savedWorldScales == null || savedWorldScales.Length != bladeObjects.Length)
            Debug.LogWarning("[BladeScaleCompensator] Falta guardar el tamaño de la espada: con el Rat King en su tamaño original, " +
                             "menú del componente > 'Guardar el tamaño actual de la espada'.", this);
    }

    private void LateUpdate()
    {
        if (bladeObjects == null || savedWorldScales == null || savedWorldScales.Length != bladeObjects.Length) return;

        for (int i = 0; i < bladeObjects.Length; i++)
        {
            Transform blade = bladeObjects[i];
            if (blade == null || blade.parent == null) continue;

            Vector3 p = blade.parent.lossyScale;
            Vector3 want = savedWorldScales[i] * swordSizeMultiplier;
            blade.localScale = new Vector3(
                Mathf.Abs(p.x) > 0.0001f ? want.x / p.x : want.x,
                Mathf.Abs(p.y) > 0.0001f ? want.y / p.y : want.y,
                Mathf.Abs(p.z) > 0.0001f ? want.z / p.z : want.z);
        }
    }

    [ContextMenu("Guardar el tamaño actual de la espada")]
    private void SaveCurrentSize()
    {
        if (bladeObjects == null || bladeObjects.Length == 0)
        {
            Debug.LogWarning("[BladeScaleCompensator] Primero arrastra Bone Blade Pivot a Blade Objects.", this);
            return;
        }

        savedWorldScales = new Vector3[bladeObjects.Length];
        for (int i = 0; i < bladeObjects.Length; i++)
            if (bladeObjects[i] != null) savedWorldScales[i] = bladeObjects[i].lossyScale;

        Debug.Log("[BladeScaleCompensator] Tamaño guardado: " + savedWorldScales[0].ToString("F3") +
                  ". Ahora puedes subir la Scale del Rat King.", this);
#if UNITY_EDITOR
        UnityEditor.EditorUtility.SetDirty(this);
#endif
    }
}