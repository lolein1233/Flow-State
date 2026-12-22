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
    public Transform[] palancas;
    public MeshRenderer[] pilotos;
    public Material apagado;
    public Transform[] tendederos;
    public Transform departamento;

    [Header("Mirador y cancha")]
    public Transform acceso, mirador, bajada, cancha, conversacion;
    public Transform lector, patinador, radio;
    public RawImage diario;
}
