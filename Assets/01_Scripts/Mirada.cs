using UnityEngine;

// Cuello y cabeza que miran un punto, por encima de la animación. La usan las películas y la gente de la calle.
[DisallowMultipleComponent]
public sealed class Mirada : MonoBehaviour
{
    // Hasta dónde gira una cabeza sin que el cuerpo la acompañe.
    const float Reach = 62, GiveUp = 105;

    [SerializeField] Transform cuello, cabeza;
    [Tooltip("Hacia dónde mira la cara, visto desde el hueso de la cabeza.")]
    [SerializeField] Vector3 frente = Vector3.forward;
    [Tooltip("A quién mira mientras espera en la escena. Vacío: a nadie.")]
    [SerializeField] Transform objetivo;
    [Tooltip("Si el jugador pasa a menos de estos metros, lo mira a él. Cero: no le presta atención.")]
    [SerializeField, Min(0)] float atencion;

    static FPSController player;
    Vector3 point;
    float weight;

    public Vector3 Ojos => cabeza.position+Vector3.up*.2f;

    void LateUpdate()
    {
        Vector3? target = null;
        if (objetivo) target = objetivo.TryGetComponent<Mirada>(out var other) ? other.Ojos : objetivo.position;
        if (atencion > 0)
        {
            if (!player) player = FindFirstObjectByType<FPSController>();
            if (player && (player.transform.position-transform.position).sqrMagnitude < atencion*atencion) target = player.StealthEyePosition;
        }
        weight = Mathf.MoveTowards(weight,target.HasValue ? .85f : 0,Time.deltaTime*2);
        if (weight <= 0) return;
        if (target.HasValue) point = point == default ? target.Value : Vector3.Lerp(point,target.Value,1-Mathf.Exp(-6*Time.deltaTime));
        Mirar(point,Mathf.SmoothStep(0,1,weight));
    }

    // Una sola vez por cuadro y después de la pose: el giro se suma a lo que ya traía la cabeza.
    public void Mirar(Vector3 target, float amount)
    {
        var way = target-Ojos;
        float side = Vector3.Angle(transform.forward,Vector3.ProjectOnPlane(way,transform.up));
        // Lo que queda a la espalda no se mira: girar la cabeza entera sería de búho.
        amount *= 1-Mathf.InverseLerp(Reach+15,GiveUp,side);
        if (amount <= 0) return;
        var turn = Quaternion.FromToRotation(cabeza.rotation*frente,way);
        turn.ToAngleAxis(out float angle,out var axis);
        if (angle > 180) { angle = 360-angle; axis = -axis; }
        angle = Mathf.Min(angle,Reach)*amount;
        cuello.rotation = Quaternion.AngleAxis(angle*.4f,axis)*cuello.rotation;
        cabeza.rotation = Quaternion.AngleAxis(angle*.6f,axis)*cabeza.rotation;
    }
}
