using UnityEngine;

// La cámara sólo ve dentro de su haz y con línea de visión: basta con los pies, el pecho o la cabeza. Pararse en la luz siempre cuenta.
// El soporte y los dos extremos del barrido se colocan en la escena.
internal sealed class ObraVigilancia
{
    const float Radius = 4.7f;
    // Cuánto lo mira antes de decidirse a seguirlo, y a qué paso lo sigue: 20 % más que los 3,4 de siempre.
    const float Doubt = .4f, Pursuit = 4.08f;
    readonly Transform pivot;
    readonly ObraReflector beam;
    readonly Vector3 centre, sweep;
    readonly float speed, reachSqr;
    float clock, peak;
    Vector3 spot;
    public float Exposure { get; private set; }
    // Te alcanzó a ver y te perdió, sin llegar a atraparte.
    public bool Eluded { get; private set; }

    public ObraVigilancia(Transform parent, Transform housing, Material glass, Material indicator,
        Vector3 head, Vector3 start, Vector3 end, float phase, Vector3? mount = null)
    {
        centre = (start+end)*.5f;
        sweep = Vector3.ProjectOnPlane(end-start,Vector3.up)*.5f;
        speed = 4.2f / Mathf.Max(3,sweep.magnitude);
        reachSqr = (sweep.magnitude+Radius+4)*(sweep.magnitude+Radius+4);
        clock = phase;
        // Cuelga del techo; a cielo abierto, de un muro o un poste si la escena lo indica, o de un mástil.
        var anchor = mount ?? (Physics.Raycast(head+Vector3.up*.5f,Vector3.up,out var hit,3,~0,QueryTriggerInteraction.Ignore) ? hit.point
            : Physics.Raycast(head,Vector3.down,out hit,14,~0,QueryTriggerInteraction.Ignore) ? hit.point : head+Vector3.up);
        pivot = new GameObject("Ciudad Clara · Cámara interior").transform;
        pivot.SetParent(parent,false);
        pivot.position = head;
        var mesh = housing.GetComponent<MeshFilter>().sharedMesh;
        var steel = housing.GetComponent<MeshRenderer>().sharedMaterial;
        Transform Part(string id, Transform anchor, Vector3 local, Vector3 size, Material finish)
        {
            var obj = new GameObject(id,typeof(MeshFilter),typeof(MeshRenderer));
            obj.transform.SetParent(anchor,false);
            obj.transform.localPosition=local;
            obj.transform.localScale=size;
            obj.GetComponent<MeshFilter>().sharedMesh=mesh;
            obj.GetComponent<MeshRenderer>().sharedMaterial=finish;
            return obj.transform;
        }
        Part("Soporte",parent,parent.InverseTransformPoint((head+anchor)*.5f),new Vector3(.19f,Vector3.Distance(anchor,head),.19f),steel).rotation=
            Quaternion.FromToRotation(Vector3.up,anchor-head);
        Part("Carcasa",pivot,Vector3.zero,new Vector3(1.16f,.84f,1.54f),steel);
        Part("Visera",pivot,new Vector3(0,.44f,.24f),new Vector3(1.28f,.11f,1.62f),steel);
        Part("Óptica",pivot,Vector3.forward*.79f,new Vector3(1.03f,.69f,.17f),glass);
        Part("Piloto",pivot,new Vector3(.35f,.17f,.89f),new Vector3(.16f,.12f,.07f),indicator);
        beam=new ObraReflector(parent,true);
        spot=Sweep();
        Aim();
    }

    // Gira como una cámara: ángulo parejo desde la cabeza, con una pausa en cada extremo, que es la ventana para cruzar.
    Vector3 Sweep()
    {
        var eye=pivot.position;
        var floor=centre+Vector3.up*.075f;
        var ray=Vector3.Slerp(floor-sweep-eye,floor+sweep-eye,.5f+.5f*Mathf.Clamp(Mathf.Sin(clock)*1.15f,-1,1));
        return eye+ray*((floor.y-eye.y)/ray.y);
    }

    void Aim() => pivot.rotation=Quaternion.LookRotation(spot-pivot.position);

    public void Reset()
    {
        Exposure=peak=0;
        Eluded=false;
        beam.Hide();
    }

    public float Tick(FPSController player, Bounds bounds, float dt, bool grace)
    {
        // El ritmo sigue aunque el jugador esté lejos: así dos cámaras vecinas no pierden su desfase.
        clock+=dt*speed;
        Vector3 delta=bounds.center-centre;
        if(delta.y<-.3f || delta.y>8.3f || delta.sqrMagnitude>40*40)
        {
            Reset();
            return 0;
        }
        var eye=pivot.position;
        var floor=centre+Vector3.up*.075f;
        var goal=Sweep();
        bool near=!grace && delta.sqrMagnitude<reachSqr;
        Vector3 feet=bounds.center+Vector3.down*(bounds.extents.y-.15f), head=bounds.center+Vector3.up*(bounds.extents.y-.3f);
        bool seesFeet=near && Sees(feet), seesChest=near && Sees(bounds.center), seesHead=near && Sees(head);
        bool visible=seesFeet || seesChest || seesHead;
        bool Sees(Vector3 point) => !Physics.Linecast(eye,point,out var obstruction,~0,QueryTriggerInteraction.Ignore)
            || obstruction.collider.GetComponentInParent<FPSController>()==player;
        // Primero duda y se queda fija; sólo si sigues en el foco empieza a seguirte.
        if(Exposure>0 && visible && Exposure<Doubt) goal=spot;
        else if(Exposure>0 && visible)
        {
            // Apuntar al suelo detrás del torso, sin mover el foco a través de paredes.
            float t=(eye.y-floor.y)/Mathf.Max(1,eye.y-bounds.center.y);
            var pursuit=eye+(bounds.center-eye)*t;
            // Contra una pared, el punto se queda de este lado.
            if(ObraReflector.Wall(bounds.center,pursuit,out var face)) pursuit=new Vector3(face.x,floor.y,face.z);
            goal=Vector3.Lerp(goal,floor+Vector3.ClampMagnitude(pursuit-floor,10),Mathf.Clamp01(Exposure*5));
        }
        spot=Vector3.MoveTowards(spot,goal,dt*(Exposure<=0 ? 5.6f : visible ? Pursuit : 3.4f));
        Aim();
        var axis=spot-eye;
        bool Inside(Vector3 point)
        {
            float depth=(point.y-eye.y)/axis.y, reach=Radius*depth+.38f;
            return depth>0 && depth<1.1f && (point-(eye+axis*depth)).sqrMagnitude < reach*reach;
        }
        // De refilón, con sólo los pies o la cabeza en la luz, tarda más en reconocerte.
        bool full=seesChest && Inside(bounds.center), lit=full || seesFeet && Inside(feet) || seesHead && Inside(head);
        Exposure=Mathf.Clamp01(Exposure+dt*(lit ? (player.IsCrouched ? .22f : .38f)*(full ? 1 : .5f) : -.79f));
        peak=Mathf.Max(peak,Exposure);
        Eluded=peak>.3f && Exposure<=0;
        if(Exposure<=0) peak=0;
        beam.Illuminate(eye+pivot.forward*.9f,spot,Exposure,Radius,1.6f);
        return Exposure;
    }

    public void Dispose() => beam.Dispose();
}
