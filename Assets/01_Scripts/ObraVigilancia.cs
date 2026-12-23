using UnityEngine;

// La cámara sólo ve dentro de su haz y con línea de visión al torso.
// El soporte y los dos extremos del barrido se colocan en la escena.
internal sealed class ObraVigilancia
{
    const float Radius = 3.15f;
    readonly Transform pivot;
    readonly ObraReflector beam;
    readonly Vector3 centre, sweep;
    readonly float speed, reachSqr;
    float clock;
    Vector3 spot;
    public float Exposure { get; private set; }

    public ObraVigilancia(Transform parent, Transform housing, Material glass, Material indicator,
        Vector3 head, Vector3 start, Vector3 end, float phase)
    {
        centre = (start+end)*.5f;
        sweep = Vector3.ProjectOnPlane(end-start,Vector3.up)*.5f;
        speed = 4.2f / Mathf.Max(3,sweep.magnitude);
        reachSqr = (sweep.magnitude+Radius+2.5f)*(sweep.magnitude+Radius+2.5f);
        clock = phase;
        // Cuelga del techo; a cielo abierto se apoya en un mástil.
        var anchor = Physics.Raycast(head+Vector3.up*.5f,Vector3.up,out var hit,3,~0,QueryTriggerInteraction.Ignore) ? hit.point
            : Physics.Raycast(head,Vector3.down,out hit,14,~0,QueryTriggerInteraction.Ignore) ? hit.point : head+Vector3.up;
        pivot = new GameObject("Ciudad Clara · Cámara interior").transform;
        pivot.SetParent(parent,false);
        pivot.position = head;
        var mesh = housing.GetComponent<MeshFilter>().sharedMesh;
        var steel = housing.GetComponent<MeshRenderer>().sharedMaterial;
        void Part(string id, Transform anchor, Vector3 local, Vector3 size, Material finish)
        {
            var obj = new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(anchor,false);
            obj.transform.localPosition=local;
            obj.transform.localScale=size;
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial=finish;
        }
        Part("Soporte",parent,parent.InverseTransformPoint((head+anchor)*.5f),new Vector3(.19f,Mathf.Abs(anchor.y-head.y),.19f),steel);
        Part("Carcasa",pivot,Vector3.zero,new Vector3(1.16f,.84f,1.54f),steel);
        Part("Visera",pivot,new Vector3(0,.44f,.24f),new Vector3(1.28f,.11f,1.62f),steel);
        Part("Óptica",pivot,Vector3.forward*.79f,new Vector3(1.03f,.69f,.17f),glass);
        Part("Piloto",pivot,new Vector3(.35f,.17f,.89f),new Vector3(.16f,.12f,.07f),indicator);
        beam=new ObraReflector(parent);
        spot=centre;
        Aim();
    }

    void Aim() => pivot.rotation=Quaternion.LookRotation(spot-pivot.position);

    public void Reset()
    {
        Exposure=0;
        beam.Hide();
    }

    public float Tick(FPSController player, Bounds bounds, float dt, bool grace)
    {
        Vector3 delta=bounds.center-centre;
        if(delta.y<-.3f || delta.y>8.3f || delta.sqrMagnitude>32*32)
        {
            Reset();
            return 0;
        }
        clock+=dt*speed;
        var eye=pivot.position;
        var floor=centre+Vector3.up*.075f;
        var goal=floor+sweep*Mathf.Sin(clock);
        bool visible=!grace && delta.sqrMagnitude<reachSqr &&
            (!Physics.Linecast(eye,bounds.center,out var obstruction,~0,QueryTriggerInteraction.Ignore)
             || obstruction.collider.GetComponentInParent<FPSController>()==player);
        if(Exposure>0 && visible)
        {
            // Apuntar al suelo detrás del torso, sin mover el foco a través de paredes.
            float t=(eye.y-floor.y)/Mathf.Max(1,eye.y-bounds.center.y);
            var pursuit=eye+(bounds.center-eye)*t;
            goal=Vector3.Lerp(goal,floor+Vector3.ClampMagnitude(pursuit-floor,10),Mathf.Clamp01(Exposure*5));
        }
        spot=Vector3.MoveTowards(spot,goal,dt*(Exposure>0 ? 3.9f : 5.6f));
        Aim();
        var axis=spot-eye;
        float depth=(bounds.center.y-eye.y)/axis.y;
        float reach=Radius*depth+.38f;
        bool lit=visible && depth>0 && depth<1.1f &&
            (bounds.center-(eye+axis*depth)).sqrMagnitude < reach*reach;
        Exposure=Mathf.Clamp01(Exposure+dt*(lit ? (player.IsCrouched ? .29f : .51f) : -.79f));
        beam.Illuminate(eye+pivot.forward*.9f,spot,Exposure,Radius,1.6f);
        return Exposure;
    }

    public void Dispose() => beam.Dispose();
}
