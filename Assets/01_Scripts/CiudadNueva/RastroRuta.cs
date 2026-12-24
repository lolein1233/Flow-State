using System.Collections.Generic;
using UnityEngine;
using UnityEngine.AI;

// Caminos a pie de la escena para el rastro de aerosol: rodea paredes y sube por donde se trepa.
// Si se mueven edificios, andamios o barreras: menú del componente > Recalcular caminos.
[DisallowMultipleComponent]
public sealed partial class RastroRuta : MonoBehaviour
{
    [System.Serializable]
    struct Salto { public Vector3 desde, hasta; public bool soloIda; }

    [SerializeField] NavMeshData malla;
    [Tooltip("Trepadas y saltos que unen dos zonas caminables.")]
    [SerializeField] Salto[] saltos = new Salto[0];

    const int Solid = 1 | 1 << 2 | 1 << 3 | 1 << 8;
    // Zonas caminables que el rastro prefiere no usar.
    const int Evitar = 3;
    const float Spacing = .5f, Fillet = 1.1f, WideFillet = 9;
    static RastroRuta active;
    static readonly List<Vector3> corners = new();
    static readonly List<Vector3> soft = new();
    static readonly List<Vector3> spare = new();
    static readonly List<Vector3> leg = new();
    static readonly Vector3[] buffer = new Vector3[256];
    readonly List<NavMeshLinkInstance> links = new();
    NavMeshDataInstance mesh;
    NavMeshPath path;

    public static bool Available => active;

    void OnEnable()
    {
        if (!malla) return;
        path ??= new NavMeshPath();
        NavMesh.SetAreaCost(Evitar, 4);
        mesh = NavMesh.AddNavMeshData(malla);
        foreach (var salto in saltos) Connect(salto);
        active = this;
    }

    void Connect(Salto salto) => links.Add(NavMesh.AddLink(new NavMeshLinkData
    {
        startPosition = salto.desde, endPosition = salto.hasta, width = 0, costModifier = -1, bidirectional = !salto.soloIda
    }));

    void OnDisable()
    {
        foreach (var link in links) NavMesh.RemoveLink(link);
        links.Clear();
        mesh.Remove();
        if (active == this) active = null;
    }

    // Puntos sobre el suelo cada medio metro, hasta 'reach' metros. El último es el objetivo si el camino cabe entero.
    public static bool Trace(Vector3 foot, Vector3 target, float reach, List<Vector3> route, out bool arrives)
    {
        arrives = false;
        if (!active) return false;
        float enough = Vector3.Distance(foot, target)*1.25f+2;
        bool planned = active.Plan(foot, target);
        // Entre cajas y pretiles manda el salto directo cuando la malla sólo ofrece un gran rodeo.
        if ((!planned || Length(corners) > enough) && Direct(foot, target, route)) return arrives = true;
        if (!planned) return false;
        Round();
        arrives = Follow(target, reach, route);
        // Lo dibujado puede trepar por encima de lo planeado: se compara otra vez.
        if (Length(route) > enough && Direct(foot, target, spare)) { route.Clear(); route.AddRange(spare); arrives = true; }
        return route.Count > 1;
    }

    // Pasa por los puntos from..to de 'via' y termina en el objetivo: circuitos donde el camino más corto no es el que se juega.
    public static bool Trace(Vector3 foot, Transform[] via, int from, int to, Vector3 target, float reach, List<Vector3> route, out bool arrives)
    {
        arrives = false;
        route.Clear();
        for (int i = from; i <= to; i++)
        {
            if (!Trace(foot, i == to ? target : via[i].position, reach, leg, out arrives)) return route.Count > 1;
            route.AddRange(leg);
            reach -= Length(leg);
            if (!arrives || reach <= 0) { arrives &= i == to; break; }
            foot = leg[leg.Count-1];
        }
        return route.Count > 1;
    }

    // Trepando no hay suelo que seguir: la línea va de agarre en agarre, por fuera del muro, y dobla las esquinas sin cortarlas.
    public static bool Climb(Vector3 from, Transform[] grips, int next, int last, float reach, List<Vector3> route)
    {
        corners.Clear();
        corners.Add(from);
        var side = Facing(from);
        for (int i = next; i <= last && reach > 0; i++)
        {
            var way = Facing(grips[i].position);
            Vector3 a = corners[corners.Count-1], b = grips[i].position+way*.3f;
            if (Mathf.Abs(Vector3.Dot(side, way)) < .5f) corners.Add(a+way*Vector3.Dot(b-a, way));
            corners.Add(b);
            reach -= Vector3.Distance(a, b);
            side = way;
        }
        Round(false);
        route.Clear();
        float walked = 0, step = 0;
        for (int i = 1; i < soft.Count; i++)
        {
            float length = Vector3.Distance(soft[i-1], soft[i]);
            for (; step <= walked+length && length > 0; step += Spacing) route.Add(Vector3.Lerp(soft[i-1], soft[i], (step-walked)/length));
            walked += length;
        }
        route.Add(soft[soft.Count-1]);
        return route.Count > 1;
    }

    // Hacia dónde mira el muro del borde más cercano.
    static Vector3 Facing(Vector3 point)
    {
        Vector3 way = default;
        float best = float.MaxValue;
        foreach (var edge in Cornisa.All)
        {
            float distance = (edge.Edge(edge.Along(point))-point).sqrMagnitude;
            if (distance >= best) continue;
            best = distance;
            way = edge.Outward;
        }
        return way;
    }

    static float Length(List<Vector3> line)
    {
        float length = 0;
        for (int i = 1; i < line.Count; i++) length += Vector3.Distance(line[i-1], line[i]);
        return length;
    }

    // Línea recta que sólo pasa por encima de cosas saltables o marcadas para trepar.
    static bool Direct(Vector3 foot, Vector3 target, List<Vector3> route)
    {
        if ((target-foot).sqrMagnitude > 18*18) return false;
        if (Steep(foot, target)) return false;
        // Recto o, si algo suelto lo tapa, corriéndose un paso hacia un lado.
        var ahead = Vector3.ProjectOnPlane(target-foot, Vector3.up).normalized;
        for (int i = 0; i < 5; i++)
        {
            float aside = (i+1)/2 * (i%2 == 0 ? -1.1f : 1.1f);
            soft.Clear();
            soft.Add(foot);
            if (i > 0) soft.Add(foot + ahead*.8f + Vector3.Cross(Vector3.up, ahead)*aside);
            soft.Add(target);
            if (Follow(target, 40, route) && Clear(route)) return true;
        }
        return false;
    }

    static bool Clear(List<Vector3> route)
    {
        for (int i = 1; i < route.Count; i++)
        {
            float rise = route[i].y-route[i-1].y;
            if (rise < -7 || rise > 2.7f || Physics.Linecast(route[i-1]+Vector3.up*.6f, route[i]+Vector3.up*.6f, Solid, QueryTriggerInteraction.Ignore)) return false;
            if (rise > 1.3f && !Physics.CheckSphere(route[i], .5f, 1 << 8, QueryTriggerInteraction.Ignore)) return false;
        }
        return true;
    }

    static bool Ground(Vector3 point, float below, out Vector3 floor)
    {
        bool hit = Physics.Raycast(point, Vector3.down, out var info, below, Solid, QueryTriggerInteraction.Ignore);
        floor = hit ? info.point : point;
        return hit;
    }

    bool Plan(Vector3 foot, Vector3 target)
    {
        corners.Clear();
        corners.Add(foot);
        // En los agarres, bajo el objetivo: la última subida es directa.
        if (Vector3.ProjectOnPlane(target-foot, Vector3.up).sqrMagnitude < 2.6f) { corners.Add(target); return true; }
        // Algunos hitos quedan un poco bajo la losa.
        Ground(target+Vector3.up, 12, out var end);
        if (!NavMesh.SamplePosition(end, out var goal, 3, NavMesh.AllAreas)) return false;
        Ground(foot+Vector3.up*.4f, 8, out var floor);
        bool found = NavMesh.SamplePosition(floor, out var from, 1.6f, NavMesh.AllAreas) && Leg(from.position, goal.position);
        if (found && path.status == NavMeshPathStatus.PathComplete) { Append(); corners.Add(end); return true; }

        // Encima de un obstáculo suelto: primero hay que bajar por el borde más conveniente.
        float best = float.MaxValue;
        Vector3 edge = default, landing = default;
        for (int i = 0; i < 16; i++)
        {
            var side = foot + Quaternion.Euler(0, i*45, 0) * Vector3.forward * (i < 8 ? 1.6f : 3);
            if (Physics.Linecast(foot+Vector3.up*.9f, side+Vector3.up*.9f, Solid, QueryTriggerInteraction.Ignore) ||
                !Ground(side+Vector3.up*.9f, 8, out var drop) ||
                !NavMesh.SamplePosition(drop, out var spot, .7f, NavMesh.AllAreas) ||
                !Leg(spot.position, goal.position) || path.status != NavMeshPathStatus.PathComplete) continue;
            float length = (side-foot).magnitude + Length();
            if (length >= best) continue;
            best = length;
            edge = new Vector3(spot.position.x, foot.y, spot.position.z);
            landing = spot.position;
        }
        if (best < float.MaxValue)
        {
            corners.Add(edge);
            Leg(landing, goal.position);
            Append();
            corners.Add(end);
            return true;
        }
        if (!found || !Leg(from.position, goal.position)) return false;
        Append();
        return corners.Count > 2;
    }

    bool Leg(Vector3 from, Vector3 to) => NavMesh.CalculatePath(from, to, NavMesh.AllAreas, path) && path.status != NavMeshPathStatus.PathInvalid;

    float Length()
    {
        int count = path.GetCornersNonAlloc(buffer);
        float length = 0;
        for (int i = 1; i < count; i++) length += Vector3.Distance(buffer[i-1], buffer[i]);
        return length;
    }

    void Append()
    {
        int count = path.GetCornersNonAlloc(buffer);
        for (int i = 0; i < count; i++)
        {
            var a = corners[corners.Count-1];
            var b = buffer[i];
            // Una trepada sube pegada al borde y recién arriba entra en la plataforma.
            if (Mathf.Abs(b.y-a.y) > 1.2f && Steep(a, b))
            {
                var low = a.y < b.y ? a : b;
                corners.Add(new Vector3(low.x, Mathf.Max(a.y, b.y), low.z));
            }
            if ((b-a).sqrMagnitude > .04f) corners.Add(b);
        }
    }

    static bool Steep(Vector3 a, Vector3 b) => Mathf.Abs(b.y-a.y) > Vector3.ProjectOnPlane(b-a, Vector3.up).magnitude;

    static void Round(bool walking = true)
    {
        soft.Clear();
        soft.Add(corners[0]);
        for (int i = 1; i < corners.Count-1; i++)
        {
            Vector3 p = corners[i], back = corners[i-1]-p, next = corners[i+1]-p;
            // La curva más amplia cuyo atajo también se pueda caminar; cerrada junto a paredes y bordes.
            Vector3 a, b;
            float fillet = !walking || Steep(corners[i-1], p) || Steep(p, corners[i+1]) ? Fillet : WideFillet;
            while (true)
            {
                a = p + Vector3.ClampMagnitude(back*.45f, fillet);
                b = p + Vector3.ClampMagnitude(next*.45f, fillet);
                if (fillet <= Fillet || !NavMesh.Raycast(a, b, out _, NavMesh.AllAreas)) break;
                fillet = Mathf.Max(Fillet, fillet*.7f);
            }
            for (int k = 0; k <= 8; k++)
            {
                float t = k*.125f;
                soft.Add(Vector3.Lerp(Vector3.Lerp(a, p, t), Vector3.Lerp(p, b, t), t));
            }
        }
        soft.Add(corners[corners.Count-1]);
    }

    static bool Follow(Vector3 target, float reach, List<Vector3> route)
    {
        route.Clear();
        route.Add(soft[0]);
        float walked = 0, next = Spacing, y = soft[0].y;
        for (int i = 1; i < soft.Count; i++)
        {
            Vector3 a = soft[i-1], b = soft[i];
            float length = Vector3.Distance(a, b);
            bool climb = Steep(a, b);
            for (; next <= walked+length; next += Spacing)
            {
                if (next > reach) return false;
                var p = Vector3.Lerp(a, b, (next-walked)/length);
                if (climb) y = p.y;
                else
                {
                    // Sigue veredas, rampas y peldaños, y pasa por encima de lo que se salta.
                    var last = route[route.Count-1];
                    float lift = Physics.Linecast(last+Vector3.up*.6f, new Vector3(p.x, y+.6f, p.z), Solid, QueryTriggerInteraction.Ignore) ? 3.2f : 1.1f;
                    if (Ground(new Vector3(p.x, y+lift, p.z), lift+1.6f, out var floor) && floor.y < p.y+2.7f) y = floor.y;
                    else y = p.y;
                    // Escalón alto: vertical por fuera, sin cortar la esquina del obstáculo.
                    if (y-last.y > .8f) route.Add(new Vector3(last.x, y, last.z));
                    else if (last.y-y > .8f) route.Add(new Vector3(p.x, last.y, p.z));
                }
                route.Add(new Vector3(p.x, y, p.z));
            }
            walked += length;
        }
        // El tramo final sube hasta el objetivo, que flota o está en lo alto.
        for (var last = route[route.Count-1]; (target-last).sqrMagnitude > .3f; )
        {
            if (next > reach) return false;
            last = Vector3.MoveTowards(last, target, Spacing);
            route.Add(last);
            next += Spacing;
        }
        route.Add(target);
        return true;
    }
}
