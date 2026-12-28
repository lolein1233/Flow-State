using UnityEngine;

// Muralla invisible que se puede atravesar: al cruzarla hacia el eje azul sale el aviso de la demo. Se mueve, se gira y se estira como cualquier objeto.
public sealed class MurallaDemo : MonoBehaviour
{
    [SerializeField] string titulo = "AQUÍ TERMINA LA DEMO";
    [SerializeField, TextArea(3,8)] string mensaje;
    FPSController player;
    bool? beyond;

    // Sin colisión de verdad: así no la tocan la cámara, los saltos ni la pintura.
    void LateUpdate()
    {
        if (!player && !(player = FindFirstObjectByType<FPSController>())) return;
        var at = transform.InverseTransformPoint(player.transform.position);
        bool now = at.z > -.5f;
        // De vuelta a la mitad que sí se juega no avisa; si se cruza otra vez, sí.
        bool entered = beyond == false && now && Mathf.Abs(at.x) < .5f && Mathf.Abs(at.y) < .5f;
        beyond = now;
        if (entered && player.canMove) AvisoDemo.Show(titulo,mensaje);
    }

    void OnDrawGizmos()
    {
        Gizmos.matrix = transform.localToWorldMatrix;
        Gizmos.color = new Color(.3f,1,.83f,.12f);
        Gizmos.DrawCube(Vector3.zero,Vector3.one);
        Gizmos.color = new Color(.3f,1,.83f,.8f);
        Gizmos.DrawWireCube(Vector3.zero,Vector3.one);
    }
}
