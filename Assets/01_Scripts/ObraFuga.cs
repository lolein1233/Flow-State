using System.Collections.Generic;
using UnityEngine;

// Tras el cartel: bajar por donde se subió, toparse con los obreros del turno de noche antes del piso 3 y escapar por el andamio lateral.
public sealed partial class ObraMission
{
    [Header("Bajada y fuga")]
    [Tooltip("Hito de 'Interior' donde los guardias cortan la bajada.")]
    [SerializeField, Min(1)] int pisoVigilado = 24;
    [Tooltip("Ronda del primer guardia y puesto del segundo, sobre la losa vigilada.")]
    [SerializeField] Transform[] puestosGuardias;
    [Tooltip("La esquina antes del hueco al piso 3, mirando hacia los guardias.")]
    [SerializeField] Transform encuentro;
    [Tooltip("Donde el jugador retoma el control después del encuentro, mirando hacia el andamio.")]
    [SerializeField] Transform arranque;
    [Tooltip("Donde reaparece si lo pillan antes de saltar: frente a la salida al andamio y mirando hacia él.")]
    [SerializeField] Transform reaparece;
    [Tooltip("Por dónde entran los guardias hasta donde reaparece el jugador.")]
    [SerializeField] Transform[] entradaGuardias;
    [Tooltip("Tramo bajo de la baranda del cartel: la única bajada a pie desde la pasarela.")]
    [SerializeField] Transform bajadaCartel;
    [Tooltip("Tablones y rampas del andamio lateral, desde el salto hasta el patio.")]
    [SerializeField] Transform[] fugaAndamio;
    Bounds andamio;
    [Tooltip("Vallas del andamio: la que se salta cae detrás del jugador y hace tropezar a los guardias.")]
    [SerializeField] Collider[] vallas = System.Array.Empty<Collider>();

    readonly List<ObraGuardia> guards = new();
    readonly List<Vector3> prints = new();
    readonly List<Vector3> lane = new();
    AudioClip whistle;
    int checkpointLane;
    float alarmAt = float.NegativeInfinity, caughtAt = float.NegativeInfinity;
    bool caughtInside;
    const float Grace = 2.5f;

    bool CanEscape => fugaAndamio != null && fugaAndamio.Length > 1 && puestosGuardias != null && puestosGuardias.Length > 2 &&
        interior != null && pisoVigilado+1 < interior.Length && reaparece;
    float WatchedFloor => interior[pisoVigilado].target.position.y;
    float Feet => body.bounds.min.y;
    bool OnWalkway => bajadaCartel && Feet > bajadaCartel.position.y-1.2f;

    void BeginDescent()
    {
        ChangeStep(Step.Leave);
        atGroundAfterSign = !CanEscape;
        if (!CanEscape) { recovery = ladder; ResetToCheckpoint(); return; }
        routeIndex = interior.Length-2;
        prints.Clear();
        // El turno de día ya se fue: en los pisos altos sólo queda la pareja del turno de noche.
        for (int i=2; i<workers.Length; i++) workers[i].gameObject.SetActive(false);
        whistle = Whistle();
        for (int i=0; i<2; i++) guards.Add(new ObraGuardia(reparto.obreros[i],site,whistle,i*2.4f));
        guards[0].Watch(puestosGuardias[0],puestosGuardias[1]);
        guards[1].Watch(puestosGuardias[2],puestosGuardias[2]);
    }

    void LeaveYard()
    {
        if (player.IsGraffitiMode()) return;
        // También vale salir por la entrada: el rastro no devuelve a nadie al patio.
        if (!Follow(returnRoute,6) && !Near(approach[approach.Length-1],14) && !Near(district[district.Length-1],10)) return;
        recovery = returnRoute[returnRoute.Length-1];
        DismissGuards(true);
        ChangeStep(Step.Explore);
    }

    bool ducked;

    // La baranda del final de la pasarela cuelga a la altura de la cabeza: al ir hacia ella se agacha solo, y del otro lado se endereza.
    void DuckUnderRail()
    {
        var off = player.transform.position-bajadaCartel.position;
        float ahead = Vector3.Dot(off,bajadaCartel.forward);
        bool under = OnWalkway && ahead > -1.7f && ahead < 1.1f && Mathf.Abs(Vector3.Dot(off,bajadaCartel.right)) < 7 &&
            (ducked || Vector3.Dot(player.transform.forward,bajadaCartel.forward) > .4f);
        if (under && !player.IsCrouched) ducked = player.TrySetCrouched(true);
        else if (!under && ducked) ducked = !player.TrySetCrouched(false);
    }

    void Descend()
    {
        if (atGroundAfterSign) { LeaveYard(); return; }
        if (bajadaCartel) DuckUnderRail();
        // Las esquinas sólo guían: también vale saltarse un tramo hacia abajo.
        for (int i=pisoVigilado; i<=routeIndex; i++)
        {
            if (!Near(interior[i].target,i == pisoVigilado ? 6.5f : 3.2f)) continue;
            var stop = interior[i];
            if (!stop.platform && body.isGrounded && Mathf.Abs(recovery.position.y-stop.target.position.y) > 3) recovery = stop.target;
            // En el piso vigilado la meta es el hueco que baja al piso 3.
            routeIndex = Mathf.Max(pisoVigilado-1,i-1);
            break;
        }
        if (Feet > WatchedFloor+6) return;
        LeavePrint();
        bool seen = false;
        foreach (var guard in guards) seen |= guard.Patrol(player,Time.deltaTime);
        bool floor = Feet > WatchedFloor-1;
        if (floor && encuentro && arranque && (PlanarDistance(encuentro) < 4.2f || seen && PlanarDistance(encuentro) < 14))
        {
            // En el aire se espera a que pise.
            if (body.isGrounded && !player.IsParkouring()) MeetGuards();
            return;
        }
        // Quien se va por otro lado también da la alarma.
        bool left = Feet < WatchedFloor-1.4f || player.transform.position.z < fugaAndamio[0].position.z+2.6f;
        if (seen || left) RaiseAlarm();
    }

    void MeetGuards()
    {
        if (player.IsGraffitiMode()) player.ExitGraffitiMode();
        foreach (var guard in guards) guard.Show(false);
        sequence.ShowEncounter(encuentro,arranque);
    }

    // Lo que sigue a la película: él ya corre y ellos doblan la esquina.
    void RunFromGuards()
    {
        player.ResumeRunning(arranque);
        fallPeak = player.transform.position.y;
        prints.Clear();
        for (int i=0; i<guards.Count; i++)
        {
            guards[i].Show(true);
            guards[i].Place(ObraSequence.ChaseStart(encuentro,i),arranque.position);
        }
        RaiseAlarm(true);
    }

    void RaiseAlarm(bool inSight = false)
    {
        if (player.IsGraffitiMode()) player.ExitGraffitiMode();
        ChangeStep(Step.Evade);
        alarmAt = Time.time;
        recovery = reaparece;
        lane.Clear();
        foreach (var stop in entradaGuardias) lane.Add(stop.position);
        lane.Add(reaparece.position);
        // El guardia llega hasta la última esquina conocida y desde ahí sigue las huellas.
        int nearest = 0;
        for (int i=1; i<prints.Count; i++)
            if ((prints[i]-lane[lane.Count-1]).sqrMagnitude < (prints[nearest]-lane[lane.Count-1]).sqrMagnitude) nearest = i;
        // Si ya lo tienen a la vista, lo siguen directo.
        var lead = inSight ? new List<Vector3>() : new List<Vector3>(lane);
        for (int i=nearest; i<prints.Count; i++) lead.Add(prints[i]);
        for (int i=0; i<guards.Count; i++)
        {
            guards[i].Pursue(lead);
            if (!inSight) guards[i].Whistle(.55f*i);
        }
        checkpointLane = lane.Count;
        foreach (var stop in fugaAndamio) lane.Add(stop.position);
    }

    void Evade()
    {
        if (atGroundAfterSign) { LeaveYard(); return; }
        LeavePrint();
        DropFences();
        bool caught = false;
        bool hold = Time.time-alarmAt < 1.1f || Time.time-caughtAt < Grace;
        float lowest = fugaAndamio[fugaAndamio.Length-1].position.y+6;
        var feet = body.bounds.center;
        feet.y = Feet;
        // En fila: si el segundo alcanza al primero, lo deja pasar.
        for (int i=0; i<guards.Count; i++)
            caught |= guards[i].Chase(player,feet,lowest,hold ||
                i > 0 && (guards[i].Root.position-guards[0].Root.position).sqrMagnitude < 5.3f,Time.deltaTime);

        bool inside = concrete && Feet < WatchedFloor-17 && player.transform.position.z > concrete.bounds.min.z+1 &&
            concrete.bounds.Contains(player.transform.position);
        if ((caught || inside) && body.isGrounded && !player.IsParkouring() && !player.IsClimbing())
        {
            spotted = true;
            caughtInside = inside;
            if (player.IsGraffitiMode()) player.ExitGraffitiMode();
            caughtAt = Time.time;
            ResetToCheckpoint();
            return;
        }

        if (Feet < ladder.position.y+2 && !inside && body.isGrounded)
        {
            atGroundAfterSign = true;
            routeIndex = 0;
            recovery = ladder;
            return;
        }
        int before = routeIndex;
        Follow(fugaAndamio,2.4f);
        // Un punto de control por nivel del andamio.
        for (int i=before; i<routeIndex; i++)
            if (body.isGrounded && recovery.position.y-fugaAndamio[i].position.y > 5)
            {
                recovery = fugaAndamio[i];
                checkpointLane = lane.Count-fugaAndamio.Length+i+1;
            }
    }

    // Toda vuelta al punto de control devuelve también a los guardias, con ventaja para el jugador.
    void RegroupGuards()
    {
        if (CurrentStep == Step.Alley || CurrentStep == Step.Ledge) { RegroupHunt(); return; }
        if (CurrentStep != Step.Evade || atGroundAfterSign || guards.Count == 0) return;
        caughtAt = Time.time;
        prints.Clear();
        RaiseFences();
        routeIndex = Mathf.Max(0,checkpointLane-(lane.Count-fugaAndamio.Length));
        var known = lane.GetRange(0,checkpointLane);
        for (int i=0; i<guards.Count; i++) guards[i].Regroup(known,16+5*i);
    }

    // Una valla volteada: de dónde salió, hacia dónde cae y a quién ya hizo tropezar.
    sealed class Caida { public Collider fence; public Vector3 home, foot, axis; public Quaternion rest; public float at = -1; public int tripped; }
    readonly List<Caida> drops = new();
    const float DropSeconds = .42f;

    void DropFences()
    {
        if (drops.Count == 0)
            foreach (var fence in vallas)
                if (fence) drops.Add(new Caida { fence = fence, home = fence.transform.position, rest = fence.transform.rotation });
        foreach (var drop in drops)
        {
            var box = drop.fence.bounds;
            if (drop.at < 0)
            {
                var past = Vector3.ProjectOnPlane(body.bounds.center-box.center,Vector3.up);
                // Saltándola se marca; ya del otro lado, cae hacia los que vienen.
                if ((player.IsParkouring() || !body.isGrounded) && past.magnitude < 1.5f && Mathf.Abs(Feet-box.min.y) < 3) drop.foot = Vector3.one;
                else if (drop.foot != Vector3.zero && !player.IsParkouring() && past.magnitude > 1.2f)
                {
                    drop.at = Time.time;
                    drop.foot = new Vector3(box.center.x,box.min.y,box.center.z);
                    drop.axis = Vector3.Cross(Vector3.up,-past.normalized);
                    drop.tripped = 0;
                    drop.fence.enabled = false;
                }
                continue;
            }
            float t = Mathf.Clamp01((Time.time-drop.at)/DropSeconds), after = Time.time-drop.at-DropSeconds;
            float angle = 86*t*t-(after > 0 ? 7*Mathf.Exp(-9*after)*Mathf.Abs(Mathf.Sin(after*16)) : 0);
            var turn = Quaternion.AngleAxis(angle,drop.axis);
            drop.fence.transform.SetPositionAndRotation(drop.foot+turn*(drop.home-drop.foot),turn*drop.rest);
            for (int i=0; i<guards.Count; i++)
                if ((drop.tripped & 1<<i) == 0 && (guards[i].Root.position-drop.foot).sqrMagnitude < 4)
                {
                    drop.tripped |= 1<<i;
                    guards[i].Stumble(.9f);
                }
        }
    }

    void RaiseFences()
    {
        foreach (var drop in drops)
        {
            drop.fence.transform.SetPositionAndRotation(drop.home,drop.rest);
            drop.fence.enabled = true;
            drop.at = -1;
            drop.foot = Vector3.zero;
        }
    }

    void LeavePrint()
    {
        if (!body.isGrounded || player.IsParkouring() || player.IsClimbing()) return;
        var foot = body.bounds.center;
        foot.y = Feet;
        if (prints.Count > 0 && (prints[prints.Count-1]-foot).sqrMagnitude < .25f) return;
        prints.Add(foot);
        if (CurrentStep != Step.Leave)
            foreach (var guard in guards) guard.AddPrint(foot);
    }

    void DismissGuards(bool resume)
    {
        foreach (var guard in guards) guard.Dispose();
        guards.Clear();
        if (whistle) Destroy(whistle);
        if (!resume) return;
        for (int i=2; i<workers.Length; i++) workers[i].gameObject.SetActive(true);
    }

    Transform EscapeMarker => atGroundAfterSign ? returnRoute[routeIndex] :
        CurrentStep == Step.Leave ? OnWalkway ? bajadaCartel : interior[routeIndex].target : fugaAndamio[LevelEnd(routeIndex)];

    // La máscara marca el pie de la próxima rampa; los saltos de en medio sólo dan forma al rastro.
    int LevelEnd(int from)
    {
        int end = from;
        while (end < fugaAndamio.Length-1 && fugaAndamio[from].position.y-fugaAndamio[end].position.y < 4) end++;
        return end;
    }

    void ShowDescent(bool painting)
    {
        if (atGroundAfterSign)
            sticker.Show("A LA SALIDA","Ve al portón derecho",TrailHint);
        else if (CurrentStep == Step.Leave)
        {
            bool near = Feet < WatchedFloor+6, duck = OnWalkway && PlanarDistance(bajadaCartel) < 6;
            sticker.Show("A LA SALIDA",near ? "Baja al piso 3" : duck ? "Pasa bajo la baranda" : "Sigue el rastro",
                painting ? SaveHint : TrailHint);
        }
        else if (Time.time-caughtAt < Grace)
            sticker.Show("TE PILLARON",caughtInside ? "Baja por fuera" : "Prueba de nuevo","");
        else if (Time.time-alarmAt < 2.5f)
            sticker.Show("TE VIERON","¡Al andamio!","[SHIFT]   Corre");
        else
            sticker.Show("A LA FUGA",routeIndex == 0 ? "Salta al andamio" : "Baja al patio",
                routeIndex == 0 ? "[SHIFT] + [ESPACIO]" : "[ESPACIO]   Salta");
    }

    // Dos pitazos cortos con trino, sin sumar un archivo de audio.
    static AudioClip Whistle()
    {
        const int rate = 22050;
        var samples = new float[(int)(rate*.95f)];
        for (int i=0; i<samples.Length; i++)
        {
            float t = i/(float)rate;
            float local = t < .32f ? t/.32f : t < .42f ? 0 : (t-.42f)/.53f;
            float level = Mathf.Sin(Mathf.PI*Mathf.Clamp01(local));
            samples[i] = .42f*Mathf.Sqrt(Mathf.Max(0,level))*Mathf.Sin(2*Mathf.PI*2650*t+2.6f*Mathf.Sin(2*Mathf.PI*38*t));
        }
        var clip = AudioClip.Create("Silbato de guardia",samples.Length,1,rate,false);
        clip.SetData(samples,0);
        return clip;
    }
}
