using System.Collections.Generic;
using UnityEngine;

// Obrero del turno de noche que cuida la obra. Ronda con linterna y, desde la alarma, pisa donde pisó el jugador.
internal sealed class ObraGuardia
{
    const float Sight = 34, CrouchedSight = 16, HalfView = .64f; // coseno de 50°
    const int Solid = 1 | 1<<3 | 1<<8;
    static readonly int Speed = Animator.StringToHash("Speed");
    static readonly int Rate = Animator.StringToHash("LocomotionRate");
    static readonly int Grounded = Animator.StringToHash("Grounded");
    static readonly int Jump = Animator.StringToHash("Jump");

    public readonly Transform Root;
    readonly Animator animator;
    readonly Rostro face;
    readonly ObraReflector torch;
    readonly AudioSource voice;
    readonly List<Vector3> path = new();
    Vector3 from, to, hopStart, hopEnd, look;
    int step;
    float hop, hopTime, wait, nextLook, clock, seen;
    // Cuánto más alto es que Maikol: el paso, la linterna y la pose van con su cuerpo.
    readonly float size, voicePhase;
    bool startled;
    float slowUntil;

    public ObraGuardia(Animator source, Transform parent, AudioClip whistle, float phase)
    {
        Root = new GameObject("Obrero del turno de noche").transform;
        Root.SetParent(parent,false);
        animator = Object.Instantiate(source,Root);
        animator.transform.SetLocalPositionAndRotation(Vector3.zero,Quaternion.identity);
        animator.transform.localScale = source.transform.lossyScale;
        size = source.transform.lossyScale.y/ObraActor.PlayerScale;
        voicePhase = phase;
        animator.SetFloat(Rate,1/size);
        animator.SetBool(Grounded,true);
        face = animator.GetComponent<Rostro>();
        torch = new ObraReflector(parent);
        voice = Root.gameObject.AddComponent<AudioSource>();
        voice.clip = whistle;
        voice.spatialBlend = 1;
        voice.rolloffMode = AudioRolloffMode.Linear;
        voice.minDistance = 8;
        voice.maxDistance = 70;
        voice.playOnAwake = false;
        clock = phase;
    }

    Vector3 Eyes => Root.position + Vector3.up*2.55f;

    public void Watch(Transform a, Transform b)
    {
        from = a.position; to = b.position;
        Place(from,from+a.forward);
    }

    public void Show(bool on)
    {
        Root.gameObject.SetActive(on);
        if (!on) torch.Hide();
    }

    public void Place(Vector3 point, Vector3 facing)
    {
        Root.SetPositionAndRotation(point,Heading(facing-point,Root.rotation));
        hop = 0;
        animator.SetBool(Grounded,true);
        look = point + Root.forward*9;
    }

    static Quaternion Heading(Vector3 travel, Quaternion fallback)
    {
        travel.y = 0;
        return travel.sqrMagnitude > .001f ? Quaternion.LookRotation(travel) : fallback;
    }

    // Devuelve true cuando ya no hay duda de que vio al jugador.
    public bool Patrol(FPSController player, float dt)
    {
        clock += dt;
        bool visible = Sees(player);
        seen = Mathf.Clamp(seen + (visible ? dt : -dt),0,1);
        float moved = 0;
        if (visible)
            Root.rotation = Quaternion.RotateTowards(Root.rotation,
                Heading(player.transform.position-Root.position,Root.rotation),200*dt);
        else if ((wait -= dt) <= 0)
        {
            moved = Walk(to,1.7f,dt);
            if (moved <= 0) { (from,to) = (to,from); wait = 1.6f; }
        }
        Vector3 ahead = Quaternion.Euler(0,30*Mathf.Sin(clock*1.1f),0)*Root.forward;
        Light(visible ? player.transform.position : Root.position+ahead*11,seen*2,dt);
        Animate(moved/dt,dt);
        // Con holgura: en el borde de lo que alcanza a ver, la cara parpadeaba.
        startled = seen > (startled ? 0 : .1f);
        if (face) face.Poner(startled ? Rostro.Gesto.Sorpresa : Rostro.Gesto.Neutral);
        return seen > .35f;
    }

    bool Sees(FPSController player)
    {
        Vector3 ray = player.StealthEyePosition-Eyes;
        float distance = ray.magnitude;
        if (distance > (player.IsCrouched ? CrouchedSight : Sight)) return false;
        Vector3 flat = Vector3.ProjectOnPlane(ray,Vector3.up).normalized;
        return (distance < 3 || Vector3.Dot(Root.forward,flat) > HalfView) &&
            !Physics.Raycast(Eyes,ray/distance,distance-1,Solid,QueryTriggerInteraction.Ignore);
    }

    public void Whistle(float delay)
    {
        if (voice.clip) voice.PlayDelayed(delay);
    }

    // El camino conocido, y después cada huella nueva.
    public void Pursue(IEnumerable<Vector3> lead)
    {
        path.Clear();
        path.AddRange(lead);
        step = 0;
    }

    // Pisa la valla caída y pierde el paso.
    public void Stumble(float seconds) => slowUntil = Time.time+seconds;

    public void AddPrint(Vector3 point) => path.Add(point);

    // Reaparece sobre el camino, unos metros detrás del punto de control.
    public void Regroup(IReadOnlyList<Vector3> lane, float behind)
    {
        int i = lane.Count-1;
        Vector3 point = lane[i];
        while (i > 0)
        {
            float leg = Vector3.Distance(lane[i],lane[i-1]);
            point = Vector3.Lerp(lane[i],lane[i-1],behind/leg);
            if (behind <= leg) break;
            behind -= leg;
            i--;
        }
        path.Clear();
        for (int j=Mathf.Max(i,1); j<lane.Count; j++) path.Add(lane[j]);
        step = 0;
        slowUntil = 0;
        Place(point,path.Count > 0 ? path[0] : lane[lane.Count-1]);
    }

    // Se queda en el último nivel del andamio: abajo ya es la calle.
    public bool Chase(FPSController player, Vector3 feet, float lowest, bool hold, float dt)
    {
        Light(player.transform.position,1,dt);
        // Grita a ratos mientras corre, cada uno a su tiempo.
        float shout = Mathf.Repeat(Time.time+voicePhase,2.6f);
        if (face && shout < 1.1f) face.Hablar(Rostro.Gesto.Enojo,Time.time);
        else if (face) face.Poner(Rostro.Gesto.Enojo);
        float moved = 0;
        if (hop > 0)
        {
            hop -= dt;
            float t = 1-Mathf.Clamp01(hop/hopTime);
            var point = Vector3.Lerp(hopStart,hopEnd,t);
            point.y += Mathf.Sin(t*Mathf.PI)*(.5f+Mathf.Max(0,hopEnd.y-hopStart.y)*.5f);
            Root.position = point;
            if (hop <= 0) animator.SetBool(Grounded,true);
        }
        else if (hold || step >= path.Count || path[step].y < lowest)
            Root.rotation = Quaternion.RotateTowards(Root.rotation,
                Heading(player.transform.position-Root.position,Root.rotation),300*dt);
        else
        {
            if (Time.time >= nextLook)
            {
                nextLook = Time.time+.2f;
                for (int i=path.Count-1, tries=0; i>step && tries<24; i-=2, tries++)
                    if (CanWalk(Root.position,path[i])) { step = i; break; }
            }
            Vector3 gap = path[step]-Root.position;
            float flat = new Vector2(gap.x,gap.z).magnitude;
            // Trota si va encima, corre si se queda atrás: alcanza al que camina, no al que corre.
            float pace = Mathf.Lerp(4.8f,7.2f,Mathf.InverseLerp(5,22,Vector3.Distance(Root.position,feet)));
            if (Time.time < slowUntil) pace *= .35f;
            if (flat < 7 && (Mathf.Abs(gap.y) > .9f || flat > 1.6f && !CanWalk(Root.position,path[step])))
                Leap(path[step]);
            else moved = Walk(path[step],pace,dt);
            if (hop <= 0 && flat-moved < .12f) step++;
        }
        Animate(moved/dt,dt);
        Vector3 reach = feet-Root.position;
        return !hold && Mathf.Abs(reach.y) < 2 && new Vector2(reach.x,reach.z).sqrMagnitude < 2.56f;
    }

    void Leap(Vector3 end)
    {
        hopStart = Root.position;
        hopEnd = end;
        hop = hopTime = .42f+.07f*Vector3.Distance(hopStart,end);
        Root.rotation = Heading(end-hopStart,Root.rotation);
        animator.SetBool(Grounded,false);
        animator.SetTrigger(Jump);
    }

    float Walk(Vector3 goal, float pace, float dt)
    {
        Vector3 travel = Vector3.ProjectOnPlane(goal-Root.position,Vector3.up);
        float left = travel.magnitude;
        if (left < .1f) return 0;
        float moved = Mathf.Min(left,pace*dt);
        var point = Vector3.Lerp(Root.position,goal,moved/left);
        if (Physics.Raycast(point+Vector3.up*1.1f,Vector3.down,out var floor,2,Solid,QueryTriggerInteraction.Ignore) && floor.normal.y > .6f)
            point.y = Mathf.Lerp(Root.position.y,floor.point.y,14*dt);
        Root.position = point;
        Root.rotation = Quaternion.RotateTowards(Root.rotation,Heading(travel,Root.rotation),420*dt);
        return moved;
    }

    static bool CanWalk(Vector3 a, Vector3 b)
    {
        Vector3 ray = b-a;
        float length = new Vector2(ray.x,ray.z).magnitude;
        if (length > 16 || Mathf.Abs(ray.y) > Mathf.Max(.6f,length*.55f)) return false;
        if (length < .2f) return true;
        if (Physics.CapsuleCast(a+Vector3.up*1.15f,a+Vector3.up*2.3f,.42f,ray/ray.magnitude,ray.magnitude,Solid,QueryTriggerInteraction.Ignore)) return false;
        for (float d=.7f; d<length; d+=.7f)
        {
            var point = Vector3.Lerp(a,b,d/length);
            if (!Physics.Raycast(point+Vector3.up,Vector3.down,1.7f,Solid,QueryTriggerInteraction.Ignore)) return false;
        }
        return true;
    }

    void Animate(float speed, float dt) => animator.SetFloat(Speed,speed,.1f,dt);

    void Light(Vector3 target, float danger, float dt)
    {
        look = Vector3.Lerp(look,target,1-Mathf.Exp(-7*dt));
        var hand = Root.position+(Vector3.up*1.9f+Root.forward*.55f+Root.right*.38f)*size;
        var axis = look-hand;
        // El haz nunca se encoge hasta el puño ni atraviesa la losa.
        if (axis.magnitude < 3) axis = (axis.sqrMagnitude > .01f ? axis.normalized : Root.forward)*3;
        if (Physics.Raycast(hand,axis.normalized,out var hit,axis.magnitude,Solid,QueryTriggerInteraction.Ignore) && hit.distance > 1.5f)
            axis = axis.normalized*hit.distance;
        torch.Illuminate(hand,hand+axis,Mathf.Clamp01(danger),Mathf.Clamp(axis.magnitude*.16f,.6f,1.9f),2.2f);
    }

    public void Dispose()
    {
        torch.Dispose();
        if (Root) Object.Destroy(Root.gameObject);
    }
}
