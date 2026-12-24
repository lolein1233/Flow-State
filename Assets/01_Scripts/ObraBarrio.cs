using UnityEngine;
using UnityEngine.UI;

// Referencias de la escena. Los nombres de los objetos se pueden cambiar libremente.
[DisallowMultipleComponent]
public sealed class ObraBarrio : MonoBehaviour
{
    [Header("Huida por el Ocre")]
    public Transform[] recorrido;
    public Collider[] muros;
    public Transform[] reflectores;
    [Tooltip("Puntos de la subida por las cornisas, entre el toldo y el balcón alto. Vacío: se sigue por los toldos.")]
    public Transform[] cornisas = System.Array.Empty<Transform>();

    [Header("Mirador y cancha")]
    public Transform acceso, mirador, bajada, cancha, conversacion;
    [Tooltip("Desde dónde se mira la Torre Pardel cuando entregan el papel. El eje azul apunta a la torre. Vacío: no se muestra.")]
    public Transform vistaTorre;
    public Transform lector, patinador, radio;
    public RawImage diario;
}
