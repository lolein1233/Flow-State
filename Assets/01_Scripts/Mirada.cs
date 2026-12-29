using UnityEngine;

// Cuello y cabeza que miran un punto, por encima de la animación. La usan las películas y la gente de la calle.
[DisallowMultipleComponent]
public sealed class Mirada : MonoBehaviour
{
    // Hasta dónde gira una cabeza sin que el cuerpo la acompañe: a los lados, hacia arriba y hacia abajo. Más abajo el mentón entra al pecho.
    const float Reach = 60, Up = 28, Down = 9, GiveUp = 105;
    // Lo que pone el cuello. El resto lo pone la cabeza, así giran los dos y ninguno se quiebra.
    const float NeckTurn = .45f, NeckNod = .4f;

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
    Quaternion neckHeld, headHeld;

    public Vector3 Ojos => cabeza.position+Vector3.up*.2f;

    void LateUpdate()
    {
        // En pausa nadie reescribe los huesos: se sostiene el giro, sin sumarle otro.
        if (Time.deltaTime <= 0)
        {
            if (weight > 0) (cuello.localRotation,cabeza.localRotation) = (neckHeld,headHeld);
            return;
        }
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
        (neckHeld,headHeld) = (cuello.localRotation,cabeza.localRotation);
    }

    // Una sola vez por cuadro y después de la pose: el giro se suma a lo que ya traía la cabeza.
    public void Mirar(Vector3 target, float amount)
    {
        var way = target-Ojos;
        float side = Vector3.Angle(transform.forward,Vector3.ProjectOnPlane(way,transform.up));
        // Lo que queda a la espalda no se mira: girar la cabeza entera sería de búho.
        amount *= 1-Mathf.InverseLerp(Reach+15,GiveUp,side);
        if (amount <= 0) return;
        // Todo visto desde el cuerpo: a los lados se gira sobre la vertical y arriba o abajo se asiente. Por el camino más corto la cabeza se ladeaba.
        var body = transform.rotation;
        var axes = Quaternion.LookRotation(frente,Vector3.up);
        var face = Quaternion.Inverse(body)*cabeza.rotation*axes;
        var (yaw,pitch) = Angles(face*Vector3.forward);
        var (goalYaw,goalPitch) = Angles(Quaternion.Inverse(body)*way);
        float turn = (Mathf.Clamp(goalYaw,-Reach,Reach)-yaw)*amount, nod = (Mathf.Clamp(goalPitch,-Down,Up)-pitch)*amount;
        float roll = Mathf.DeltaAngle(0,(Quaternion.Inverse(Quaternion.Euler(-pitch,yaw,0))*face).eulerAngles.z);
        // El que mira a alguien endereza la cabeza, aunque la animación la traiga ladeada.
        roll *= 1-amount;
        cuello.rotation = body*Quaternion.AngleAxis(turn*NeckTurn,Vector3.up)*Quaternion.AngleAxis(-nod*NeckNod,Quaternion.Euler(0,yaw,0)*Vector3.right)*Quaternion.Inverse(body)*cuello.rotation;
        cabeza.rotation = body*Quaternion.Euler(-(pitch+nod),yaw+turn,roll)*Quaternion.Inverse(axes);
    }

    // Grados hacia la derecha y hacia arriba.
    static (float, float) Angles(Vector3 way) =>
        (Mathf.Atan2(way.x,way.z)*Mathf.Rad2Deg,Mathf.Asin(Mathf.Clamp(way.normalized.y,-1,1))*Mathf.Rad2Deg);
}
