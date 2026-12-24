using System.Collections.Generic;
using UnityEngine;

// Un borde del que el jugador se cuelga y por el que se desliza.
// El objeto va al centro del canto, con el eje azul hacia afuera del edificio. Se puede mover, estirar o duplicar.
[DisallowMultipleComponent]
public sealed class Cornisa : MonoBehaviour
{
    [Tooltip("Metros de borde, repartidos a ambos lados del objeto.")]
    [SerializeField, Min(1)] float largo = 6;
    [Tooltip("La franja pintada. Late cuando el jugador anda cerca, para que se note que de ahí se cuelga.")]
    [SerializeField] Renderer canto;
    [Tooltip("Nadie se para encima: sólo se cruza colgado.")]
    [SerializeField] bool sinCima;
    [Tooltip("Separación de las manos desde el centro. En una tubería van juntas.")]
    [SerializeField, Range(.08f,.42f)] float manos = .42f;
    [Tooltip("Metros de piso entre el canto y el muro. Con piso, el jugador se para y avanza pegado a la pared. Cero: sólo colgado.")]
    [SerializeField, Min(0)] float piso;
    [Tooltip("El cartel que se pinta desde aquí.")]
    [SerializeField] Collider cartel;
    static readonly List<Cornisa> active = new();
    static readonly int Emission = Shader.PropertyToID("_EmissionColor");
    static MaterialPropertyBlock glow;
    bool lit;

    internal static IReadOnlyList<Cornisa> All => active;
    internal bool NoTop => sinCima;
    internal float Hands => manos;
    internal Collider Board => cartel;
    internal bool Standable => piso > 0;
    // Del canto al centro del cuerpo, con la espalda apenas afuera del muro.
    internal float Inset => Mathf.Max(.12f,piso-.32f);
    internal float Half => largo*.5f;
    internal Vector3 Outward => transform.forward;
    internal Vector3 Axis => transform.right;
    internal float Height => transform.position.y;

    void OnEnable() => active.Add(this);
    void OnDisable() => active.Remove(this);

    void LateUpdate()
    {
        var view = Camera.main;
        if (!canto || !view) return;
        float near = Mathf.InverseLerp(30,14,Vector3.Distance(view.transform.position,transform.position));
        if (near <= 0) { if (lit) canto.SetPropertyBlock(null); lit = false; return; }
        lit = true;
        glow ??= new MaterialPropertyBlock();
        glow.SetColor(Emission,canto.sharedMaterial.GetColor(Emission)*(1+near*(.6f+.6f*Mathf.Sin(Time.time*4))));
        canto.SetPropertyBlock(glow);
    }

    internal Vector3 Edge(float at) => transform.position+Axis*at;
    // Dónde queda un punto a lo largo del borde, sin salirse. El margen deja sitio para las dos manos.
    internal float Along(Vector3 point, float margin = .45f) =>
        Mathf.Clamp(Vector3.Dot(point-transform.position,Axis),-Mathf.Max(0,Half-margin),Mathf.Max(0,Half-margin));

    void OnDrawGizmos()
    {
        Gizmos.color = new Color(1,.8f,.1f);
        Gizmos.DrawLine(Edge(-Half),Edge(Half));
        Gizmos.DrawRay(transform.position,Outward*.8f);
    }
}
