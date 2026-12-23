using System.Collections.Generic;
using UnityEngine;

// Tras el cartel: bajar por donde se subió, ser visto en el piso 4 y escapar por el andamio lateral.
public sealed partial class ObraMission
{
    [Header("Bajada y fuga")]
    [Tooltip("Hito de 'Interior' donde los guardias cortan la bajada.")]
    [SerializeField, Min(1)] int pisoVigilado = 24;
    [Tooltip("Ronda del primer guardia y puesto del segundo, sobre la losa vigilada.")]
    [SerializeField] Transform[] puestosGuardias;
    [Tooltip("Tramo bajo de la baranda del cartel: la única bajada a pie desde la pasarela.")]
    [SerializeField] Transform bajadaCartel;
    [Tooltip("Tablones y rampas del andamio lateral, desde el salto hasta el patio.")]
    [SerializeField] Transform[] fugaAndamio;

    readonly List<ObraGuardia> guards = new();
    readonly List<Vector3> prints = new();
    readonly List<Vector3> lane = new();
    AudioClip whistle;
    Material uniform;
    int checkpointLane;
    float alarmAt = float.NegativeInfinity, caughtAt = float.NegativeInfinity;
    bool caughtInside;
    const float Grace = 2.5f;

    bool CanEscape => fugaAndamio != null && fugaAndamio.Length > 1 && puestosGuardias != null && puestosGuardias.Length > 2 &&
        interior != null && pisoVigilado+1 < interior.Length;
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
        // El turno de día ya se fue: en los pisos altos sólo quedan los guardias.
        for (int i=2; i<workers.Length; i++) workers[i].gameObject.SetActive(false);
        whistle = Whistle();
        uniform = new Material(Shader.Find("Universal Render Pipeline/Lit")) { color = new Color32(24,34,66,255) };
        for (int i=0; i<2; i++) guards.Add(new ObraGuardia(workers[0],site,uniform,whistle,i*2.4f));
        guards[0].Watch(puestosGuardias[0],puestosGuardias[1]);
        guards[1].Watch(puestosGuardias[2],puestosGuardias[2]);
    }

    void LeaveYard()
    {
        if (player.IsGraffitiMode()) return;
        if (!Follow(returnRoute,6) && !Near(district[0],10) && !Near(district[district.Length-1],10)) return;
        recovery = returnRoute[returnRoute.Length-1];
        DismissGuards(true);
        ChangeStep(Step.Explore);
    }

    void Descend()
    {
        if (atGroundAfterSign) { LeaveYard(); return; }
        // Las esquinas sólo guían: también vale saltarse un tramo hacia abajo.
        for (int i=pisoVigilado; i<=routeIndex; i++)
        {
            if (!Near(interior[i].target,3.2f)) continue;
            var stop = interior[i];
            if (!stop.platform && body.isGrounded && Mathf.Abs(recovery.position.y-stop.target.position.y) > 3) recovery = stop.target;
            routeIndex = Mathf.Max(pisoVigilado,i-1);
            break;
        }
        if (Feet > WatchedFloor+6) return;
        LeavePrint();
        bool seen = false;
        foreach (var guard in guards) seen |= guard.Patrol(player,Time.deltaTime);
        // La losa entre los guardias y el hueco de la bajada siempre queda alumbrada.
        var spot = player.transform.position;
        var middle = puestosGuardias[1].position;
        bool crossed = Feet > WatchedFloor-1 && Mathf.Abs(spot.z-middle.z) < 5 && spot.x > middle.x-4;
        bool left = Feet < WatchedFloor-1.4f || spot.z < fugaAndamio[0].position.z+2.6f;
        if (seen || crossed || left) RaiseAlarm();
    }

    void RaiseAlarm()
    {
        if (player.IsGraffitiMode()) player.ExitGraffitiMode();
        ChangeStep(Step.Evade);
        alarmAt = Time.time;
        recovery = interior[pisoVigilado].target;
        lane.Clear();
        for (int i=Mathf.Max(0,pisoVigilado-3); i<=pisoVigilado; i++) lane.Add(interior[i].target.position);
        // El guardia llega hasta la última esquina conocida y desde ahí sigue las huellas.
        int nearest = 0;
        for (int i=1; i<prints.Count; i++)
            if ((prints[i]-lane[lane.Count-1]).sqrMagnitude < (prints[nearest]-lane[lane.Count-1]).sqrMagnitude) nearest = i;
        var lead = new List<Vector3>(lane);
        for (int i=nearest; i<prints.Count; i++) lead.Add(prints[i]);
        for (int i=0; i<guards.Count; i++)
        {
            guards[i].Pursue(lead);
            guards[i].Whistle(.55f*i);
        }
        foreach (var stop in fugaAndamio) lane.Add(stop.position);
        checkpointLane = pisoVigilado-Mathf.Max(0,pisoVigilado-3)+1;
    }

    void Evade()
    {
        if (atGroundAfterSign) { LeaveYard(); return; }
        LeavePrint();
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
        if (CurrentStep != Step.Evade || atGroundAfterSign || guards.Count == 0) return;
        caughtAt = Time.time;
        prints.Clear();
        routeIndex = Mathf.Max(0,checkpointLane-(lane.Count-fugaAndamio.Length));
        var known = lane.GetRange(0,checkpointLane);
        for (int i=0; i<guards.Count; i++) guards[i].Regroup(known,16+5*i);
    }

    void LeavePrint()
    {
        if (!body.isGrounded || player.IsParkouring() || player.IsClimbing()) return;
        var foot = body.bounds.center;
        foot.y = Feet;
        if (prints.Count > 0 && (prints[prints.Count-1]-foot).sqrMagnitude < .25f) return;
        prints.Add(foot);
        if (CurrentStep == Step.Evade)
            foreach (var guard in guards) guard.AddPrint(foot);
    }

    void DismissGuards(bool resume)
    {
        foreach (var guard in guards) guard.Dispose();
        guards.Clear();
        if (whistle) Destroy(whistle);
        if (uniform) Destroy(uniform);
        if (!resume) return;
        for (int i=2; i<workers.Length; i++) workers[i].gameObject.SetActive(true);
    }

    Transform EscapeMarker => atGroundAfterSign ? returnRoute[routeIndex] :
        CurrentStep == Step.Leave ? OnWalkway ? bajadaCartel : interior[routeIndex].target : fugaAndamio[routeIndex];

    void ShowDescent(bool painting)
    {
        if (atGroundAfterSign)
            sticker.Show(CurrentStep == Step.Evade ? "LOS PERDISTE" : "MARCA LISTA","Sal de la obra","Sigue el rastro");
        else if (CurrentStep == Step.Leave)
        {
            bool near = Feet < WatchedFloor+6;
            sticker.Show("MARCA LISTA",near ? "Sal sin hacer ruido" : "Baja por donde subiste",
                painting ? "[ESC]   Guarda la lata" : near ? "Hay linternas en el piso" :
                OnWalkway ? "[ESPACIO]   Salta la baranda" : interior[routeIndex].target.name);
        }
        else if (Time.time-caughtAt < Grace)
            sticker.Show("TE PILLARON",caughtInside ? "Abajo hay más guardias" : "Vuelve a intentarlo","Baja por el andamio");
        else if (Time.time-alarmAt < 2.5f)
            sticker.Show("TE VIERON","¡Los guardias!","Corre al andamio");
        else
            sticker.Show("A LA FUGA",routeIndex == 0 ? "Salta al andamio" : "Escapa por el andamio",
                routeIndex == 0 ? "[SHIFT] + [ESPACIO]" : fugaAndamio[routeIndex].name);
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
