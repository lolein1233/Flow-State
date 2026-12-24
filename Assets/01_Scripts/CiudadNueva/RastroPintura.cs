using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// El trazo y la plantilla comparten una malla. El último par de triángulos es el sello.
internal sealed class RastroPintura
{
    const int Steps = 150;
    const int Stamp = 2 * (Steps + 1);
    // Un pulso: se pinta hasta el objetivo y se borra desde los pies, todo en dos segundos. No vuelve hasta cumplir el plazo.
    const float Every = 30, Life = 2, Wipe = .35f;
    // Metros de camino que se pintan por delante del jugador: alcanza el tramo más largo, del mural a la avenida.
    const float Reach = 220;
    // Trepando bastan los próximos agarres.
    const float ClimbReach = 14;
    readonly GameObject root;
    readonly MeshRenderer renderer;
    readonly Mesh mesh;
    readonly Material ink;
    readonly Vector3[] vertices = new Vector3[Stamp + 4];
    readonly Vector3[] coords = new Vector3[Stamp + 4];
    static readonly int Flight = Shader.PropertyToID("_Flight");
    static readonly int StampOpacity = Shader.PropertyToID("_StampOpacity");
    static readonly int Residue = Shader.PropertyToID("_Residue");
    static readonly int Span = Shader.PropertyToID("_Span");
    static readonly int Fade = Shader.PropertyToID("_Fade");
    readonly List<Vector3> route = new List<Vector3>();
    Vector3 planFoot, planEnd;
    float planTime;
    bool arrives;
    Transform target;
    float started, duration;
    Vector3 strokeSide;
    public bool Visible => root && root.activeSelf;
    // Para lo que aparece y se borra junto con el rastro. Edad negativa: ahora no hay pulso.
    public float PulseAge => Visible && renderer.enabled ? Time.time-started : -1;
    public float PulseFade => Mathf.Clamp01((Time.time-started-Life+Wipe)/Wipe);

    public RastroPintura(Transform owner)
    {
        root = new GameObject("Guía · Aerosol en el aire", typeof(MeshFilter), typeof(MeshRenderer));
        root.layer = LayerMask.NameToLayer("Ignore Raycast");
        root.transform.SetParent(owner, false);
        renderer = root.GetComponent<MeshRenderer>();
        ink = new Material(Resources.Load<Shader>("UI/RastroPintura"));
        renderer.sharedMaterial = ink;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        renderer.lightProbeUsage = LightProbeUsage.Off;
        renderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
        mesh = new Mesh { name = "Estela y sello de Maikol" };
        mesh.MarkDynamic();

        var faces = new int[(Steps + 1) * 6];
        for (int j = 0; j <= Steps; ++j)
        {
            int i = 2*j, k = 6*j;
            // Saltar la unión entre la punta del trazo y las esquinas del sello.
            int v = j == Steps ? Stamp : i;
            faces[k] = v; faces[k+1] = v+1; faces[k+2] = v+2;
            faces[k+3] = v+1; faces[k+4] = v+3; faces[k+5] = v+2;
            coords[i] = new Vector3((float)j/Steps,-1,0);
            coords[i+1] = new Vector3((float)j/Steps,1,0);
        }
        coords[Stamp] = new Vector3(-2,-2,1);
        coords[Stamp+1] = new Vector3(2,-2,1);
        coords[Stamp+2] = new Vector3(-2,2,1);
        coords[Stamp+3] = new Vector3(2,2,1);
        mesh.vertices = vertices;
        mesh.SetUVs(0,coords);
        mesh.triangles = faces;
        root.GetComponent<MeshFilter>().sharedMesh = mesh;
    }

    public void Draw(Camera view, Bounds player, Transform marker, Vector3 end, float scale, float stampOpacity, bool call,
                     Transform[] via = null, int from = 0, int to = 0, bool climb = false)
    {
        // El reloj sigue aunque la guía se oculte un momento: volver de escuchar o pintar no repite el pulso.
        float age = Time.time - started;
        bool pulse = target != marker || age >= Every || call && age >= Life-Wipe;
        // Pedido con el trazo a la vista: vuelve a golpear el sello y lo mantiene.
        if (!pulse && call && age >= duration) { started = Time.time-duration; age = duration; }
        if (pulse)
        {
            if (target != marker) route.Clear();
            target = marker;
            started = Time.time;
            age = 0;
            duration = Mathf.Lerp(.12f,.28f,Mathf.InverseLerp(3,90,Vector3.Distance(player.center,end)));
        }
        root.SetActive(true);
        float fade = (age-Life+Wipe)/Wipe;
        renderer.enabled = fade < 1;
        if (!renderer.enabled) return;
        ink.SetFloat(Fade,Mathf.Clamp01(fade));

        var eye = view.transform;
        Vector3 foot = climb ? player.center+Vector3.up : new Vector3(player.center.x,player.min.y+.14f,player.center.z);
        bool guided = RastroRuta.Available && Route(foot,end,via,from,to,climb);
        if (guided && (climb || !arrives)) end = route[route.Count-1] + Vector3.up*(climb ? 0 : .5f);
        // La mezcla es lineal: sin convertir, un blanco al 45 % se ve casi opaco de noche.
        ink.SetFloat(StampOpacity,Mathf.GammaToLinearSpace(stampOpacity));
        ink.SetFloat(Residue,.85f);
        ink.SetFloat(Span,guided ? route.Count*.5f/20 : 1);
        var delta = end - eye.position;
        float distance = delta.magnitude;
        if (distance < .55f) { Hide(); return; }
        Vector3 direction = delta / distance;
        float reach = Vector3.Distance(foot,end);

        // Cada pasada conserva su lado hasta llegar. Girar la cámara o cruzar
        // el eje del objetivo no invierte el trazo a mitad del recorrido.
        if (pulse)
        {
            float sign = Vector3.Dot(eye.right,end-foot) > .1f ? 1 : -1;
            strokeSide = Vector3.ProjectOnPlane(eye.right,Vector3.up).normalized * sign;
        }
        float uHead = age/duration;
        // La boquilla gana presión al salir y frena antes de estampar.
        if (uHead < 1) uHead = Mathf.Lerp(uHead,Mathf.SmoothStep(0,1,uHead),.49f);
        // Ya en el sello, la pintura se seca despacio para que el camino se pueda leer.
        else uHead = 1 + (uHead-1)*.2f;
        ink.SetVector(Flight, new Vector4(uHead,age-duration,Mathf.Max(0,age-duration),age));

        // El sello mira a cámara, pero su centro sigue el borde real del tablón
        // o queda a un radio sobre el suelo para que la mitad inferior no se entierre.
        float depth = Mathf.Max(.1f,Vector3.Dot(eye.forward,delta));
        float halfHeight = depth*Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad);
        float radius = Mathf.Clamp(halfHeight*.078f,.06f,3.6f)*Mathf.Lerp(1,scale,.55f);
        end += Vector3.up*(radius*1.06f) - direction*Mathf.Min(.24f,radius*.38f);
        var local = root.transform.worldToLocalMatrix;
        for (int j=Stamp; j<vertices.Length; ++j)
        {
            Vector3 corner = eye.right*coords[j].x + eye.up*coords[j].y;
            vertices[j] = local.MultiplyPoint3x4(end + radius*corner);
        }
        // El trazo termina en el mentón: la máscara es translúcida y no debe verse por dentro.
        if (guided) end -= eye.up*(radius*.9f);

        // Sale de la suela. La primera tangente es horizontal y la segunda
        // levanta la pintura, dejando una pequeña curva antes de tocar el sello.
        float shoe = Mathf.Min(player.extents.x,player.extents.z)*.43f;
        Vector3 start = foot + strokeSide*shoe;
        Vector3 floor = Vector3.ProjectOnPlane(end-start,Vector3.up);
        float swing = Mathf.Clamp(.65f + reach*.17f, .8f, 2.15f);
        Vector3 bend = start + Vector3.ClampMagnitude(floor*.21f,2.7f)
                     + strokeSide*swing + Vector3.up*.05f;
        float rise = Mathf.Clamp01((end.y-foot.y-1.5f)*.5f);
        float arch = Mathf.Lerp(Mathf.Clamp(reach*.31f,.76f,2.1f),.08f,rise);
        Vector3 finish = end - floor*.29f + Vector3.up*arch + strokeSide*swing*.51f;
        var across = eye.right;
        for (int j = 0; j <= Steps; ++j)
        {
            float u = (float)j / Steps;
            float t = Mathf.Lerp(u,u*u,Mathf.Clamp01(distance/35)*.72f), s = 1-t;
            Vector3 pos = s*s*s*start + 3*s*s*t*bend + 3*s*t*t*finish + t*t*t*end;
            Vector3 tangent = s*s*(bend-start) + 2*s*t*(finish-bend) + t*t*(end-finish);
            if (guided)
            {
                // Mismo trazo, tendido sobre el camino en vez de la curva directa.
                float along = u*(route.Count-1);
                pos = OnRoute(along,start,end,climb);
                tangent = OnRoute(along+.6f,start,end,climb) - OnRoute(along-.6f,start,end,climb);
            }
            Vector3 normal = Vector3.Cross(pos-eye.position,tangent);
            if (normal.sqrMagnitude > .00001f)
                across = normal.normalized * (Vector3.Dot(across,normal) < 0 ? -1 : 1);
            float width = Mathf.Clamp((pos-eye.position).magnitude*.079f,.108f,1.48f);
            // Ceñido al paso para que los bordes no se metan en las paredes.
            if (guided) width = Mathf.Min(width*(climb ? 1.6f : 1),climb ? .9f : .62f);
            width *= Mathf.Lerp(1,scale,t)*Mathf.Lerp(.48f,1f,Mathf.SmoothStep(0,1,u*5));
            pos += Vector3.up * (.11f*Mathf.Sin(11*u-age*2.8f)*s*t*4);
            int k = 2*j;
            vertices[k] = local.MultiplyPoint3x4(pos - width*across);
            vertices[k+1] = local.MultiplyPoint3x4(pos + width*across);
        }
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
    }

    bool Route(Vector3 foot, Vector3 end, Transform[] via, int from, int to, bool climb)
    {
        bool same = route.Count > 1;
        if (same && Time.time-planTime < .5f && (foot-planFoot).sqrMagnitude < (via == null ? .12f : 1.4f) && (end-planEnd).sqrMagnitude < .01f) return true;
        // En pleno salto puede no haber suelo cerca: sirve el último camino.
        if (!(climb ? RastroRuta.Climb(foot,via,from,to,ClimbReach,route) : via == null ? RastroRuta.Trace(foot,end,Reach,route,out arrives) :
            RastroRuta.Trace(foot,via,from,to,end,Reach,route,out arrives))) { if (!same) route.Clear(); return route.Count > 1; }
        planFoot = foot; planEnd = end; planTime = Time.time;
        return true;
    }

    Vector3 OnRoute(float along, Vector3 start, Vector3 end, bool climb)
    {
        int last = route.Count-1;
        along = Mathf.Clamp(along,0,last);
        int i = Mathf.Min((int)along,last-1);
        Vector3 pos = Vector3.Lerp(route[i],route[i+1],along-i);
        if (!climb) pos.y += Mathf.Lerp(.1f,.7f,along/5) * (arrives ? Mathf.Clamp01((last-along)/5) : 1);
        // Los extremos siguen al pie y al sello aunque el camino se recalcule a saltos.
        pos += (start-route[0]) * Mathf.Clamp01(1-along/4);
        return Vector3.Lerp(pos,end,Mathf.SmoothStep(0,1,1-(last-along)/3));
    }

    // Deja sólo la máscara: el trazo se recoge en un punto.
    public void HideStroke()
    {
        if (!Visible || !renderer.enabled) return;
        for (int j = 1; j < Stamp; j++) vertices[j] = vertices[0];
        mesh.vertices = vertices;
    }

    public void Hide()
    {
        if (Visible) root.SetActive(false);
    }

    public void Dispose()
    {
        Object.Destroy(ink);
        Object.Destroy(mesh);
        if (root) Object.Destroy(root);
    }
}
