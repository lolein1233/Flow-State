using UnityEngine;
using UnityEngine.Rendering;

// El trazo y la plantilla comparten una malla. El último par de triángulos es el sello.
internal sealed class RastroPintura
{
    const int Steps = 72;
    const int Stamp = 2 * (Steps + 1);
    const float Rest = 1.25f;
    readonly GameObject root;
    readonly Mesh mesh;
    readonly Material ink;
    readonly Vector3[] vertices = new Vector3[Stamp + 4];
    readonly Vector3[] coords = new Vector3[Stamp + 4];
    static readonly int Flight = Shader.PropertyToID("_Flight");
    Transform target;
    float age, duration, previousCycle;
    Vector3 strokeSide;
    public bool Visible => root && root.activeSelf;

    public RastroPintura(Transform owner)
    {
        root = new GameObject("Guía · Aerosol en el aire", typeof(MeshFilter), typeof(MeshRenderer));
        root.layer = LayerMask.NameToLayer("Ignore Raycast");
        root.transform.SetParent(owner, false);
        var renderer = root.GetComponent<MeshRenderer>();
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

    public void Draw(Camera view, Bounds player, Transform marker, Vector3 end, float scale)
    {
        var eye = view.transform;
        var delta = end - eye.position;
        float distance = delta.magnitude;
        if (distance < .55f) { Hide(); return; }
        Vector3 direction = delta / distance;
        Vector3 foot = new Vector3(player.center.x,player.min.y+.14f,player.center.z);
        float reach = Vector3.Distance(foot,end);
        if (!Visible || target != marker)
        {
            target = marker;
            age = 0;
            duration = Mathf.Lerp(.65f,1.12f,Mathf.InverseLerp(3,27,reach));
            root.SetActive(true);
        }

        // Cada pasada conserva su lado hasta llegar. Girar la cámara o cruzar
        // el eje del objetivo no invierte el trazo a mitad del recorrido.
        float cycle = Mathf.Repeat(age,duration+Rest);
        if (age == 0 || cycle < previousCycle)
        {
            float sign = Vector3.Dot(eye.right,end-foot) > .1f ? 1 : -1;
            strokeSide = Vector3.ProjectOnPlane(eye.right,Vector3.up).normalized * sign;
        }
        previousCycle = cycle;
        float impact = Mathf.Repeat(cycle-duration,duration+Rest);
        float uHead = cycle/duration;
        // La boquilla gana presión al salir y frena antes de estampar.
        if (uHead < 1) uHead = Mathf.Lerp(uHead,Mathf.SmoothStep(0,1,uHead),.49f);
        ink.SetVector(Flight, new Vector4(uHead,age-duration,impact,age));
        age += Time.deltaTime;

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

        // Sale de la suela. La primera tangente es horizontal y la segunda
        // levanta la pintura, dejando una pequeña curva antes de tocar el sello.
        float shoe = Mathf.Min(player.extents.x,player.extents.z)*.43f;
        Vector3 start = foot + strokeSide*shoe;
        Vector3 floor = Vector3.ProjectOnPlane(end-start,Vector3.up);
        float swing = Mathf.Clamp(.65f + reach*.17f, .8f, 2.15f);
        Vector3 bend = start + Vector3.ClampMagnitude(floor*.21f,2.7f)
                     + strokeSide*swing + Vector3.up*.05f;
        float climb = Mathf.Clamp01((end.y-foot.y-1.5f)*.5f);
        float arch = Mathf.Lerp(Mathf.Clamp(reach*.31f,.76f,2.1f),.08f,climb);
        Vector3 finish = end - floor*.29f + Vector3.up*arch + strokeSide*swing*.51f;
        var across = eye.right;
        for (int j = 0; j <= Steps; ++j)
        {
            float u = (float)j / Steps;
            float t = Mathf.Lerp(u,u*u,Mathf.Clamp01(distance/35)*.72f), s = 1-t;
            Vector3 pos = s*s*s*start + 3*s*s*t*bend + 3*s*t*t*finish + t*t*t*end;
            Vector3 tangent = s*s*(bend-start) + 2*s*t*(finish-bend) + t*t*(end-finish);
            Vector3 normal = Vector3.Cross(pos-eye.position,tangent);
            if (normal.sqrMagnitude > .00001f)
                across = normal.normalized * (Vector3.Dot(across,normal) < 0 ? -1 : 1);
            float width = Mathf.Clamp((pos-eye.position).magnitude*.079f,.108f,1.48f);
            width *= Mathf.Lerp(1,scale,t)*Mathf.Lerp(.48f,1f,Mathf.SmoothStep(0,1,u*5));
            pos += Vector3.up * (.11f*Mathf.Sin(11*u-age*2.8f)*s*t*4);
            int k = 2*j;
            vertices[k] = local.MultiplyPoint3x4(pos - width*across);
            vertices[k+1] = local.MultiplyPoint3x4(pos + width*across);
        }
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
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
