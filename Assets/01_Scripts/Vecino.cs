using UnityEngine;

// Gente de la calle: se queda en su lugar, va y vuelve caminando hasta su destino, o da vueltas si el destino tiene más puntos dentro. Si el jugador se le cruza, espera.
[DisallowMultipleComponent, RequireComponent(typeof(Animator))]
public sealed class Vecino : MonoBehaviour
{
    static readonly int Speed = Animator.StringToHash("Speed");
    static readonly int Rate = Animator.StringToHash("LocomotionRate");
    static readonly int Grounded = Animator.StringToHash("Grounded");

    [Tooltip("Hasta dónde camina. Vacío: se queda donde está. Sus hijos son los puntos siguientes de una vuelta que termina donde empezó.")]
    [SerializeField] Transform destino;
    [SerializeField, Min(.3f)] float paso = 1.45f;
    [Tooltip("Segundos que descansa en cada punto.")]
    [SerializeField, Min(0)] float pausa = 7;

    static FPSController player;
    Animator animator;
    Vector3[] points;
    int next = 1;
    float wait;

    void Awake()
    {
        animator = GetComponent<Animator>();
        animator.SetFloat(Rate,.62f*paso*ObraActor.PlayerScale/transform.lossyScale.y);
        animator.SetBool(Grounded,true);
        // Que dos personas quietas no respiren a la vez.
        animator.Play("Idle",0,Mathf.Repeat(transform.position.x*.37f+transform.position.z*.61f,1));
        if (!destino) return;
        points = new Vector3[destino.childCount+2];
        points[0] = transform.position;
        points[1] = destino.position;
        for (int i = 2; i < points.Length; i++) points[i] = destino.GetChild(i-2).position;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        float moved = destino && (wait -= dt) <= 0 ? Walk(dt) : 0;
        animator.SetFloat(Speed,moved/dt,.12f,dt);
    }

    float Walk(float dt)
    {
        var travel = Vector3.ProjectOnPlane(points[next]-transform.position,Vector3.up);
        float left = travel.magnitude;
        if (left < .06f)
        {
            next = (next+1)%points.Length;
            wait = pausa;
            return 0;
        }
        var heading = Quaternion.LookRotation(travel);
        transform.rotation = Quaternion.RotateTowards(transform.rotation,heading,200*dt);
        if (Quaternion.Angle(transform.rotation,heading) > 35 || PlayerAhead()) return 0;
        float moved = Mathf.Min(left,paso*dt);
        var point = transform.position+travel*(moved/left);
        if (Physics.Raycast(point+Vector3.up,Vector3.down,out var floor,2,1 | 1<<3 | 1<<8,QueryTriggerInteraction.Ignore)) point.y = Mathf.Lerp(point.y,floor.point.y,12*dt);
        transform.position = point;
        return moved;
    }

    bool PlayerAhead()
    {
        if (!player) player = FindFirstObjectByType<FPSController>();
        if (!player) return false;
        var gap = Vector3.ProjectOnPlane(player.transform.position-transform.position,Vector3.up);
        return gap.sqrMagnitude < 4 && Vector3.Dot(gap,transform.forward) > 0;
    }
}
