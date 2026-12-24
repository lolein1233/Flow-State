using UnityEngine;

// Mismo volumen y huella de luz para las patrullas de la calle y las de la obra.
internal sealed class ObraReflector
{
    readonly Material beamInk;
    readonly Mesh cone;
    readonly Transform beam;
    readonly Light lamp;
    readonly bool walls;

    // walls: el haz se corta en las paredes y la luz da sombra. Sólo para focos fijos, con la cabeza libre.
    public ObraReflector(Transform parent = null, bool walls = false)
    {
        this.walls = walls;
        beam = new GameObject("Ciudad Clara · Barrido").transform;
        beam.SetParent(parent,false);
        cone = new Mesh { name="Haz del reflector" };
        beam.gameObject.AddComponent<MeshFilter>().sharedMesh = cone;
        beamInk = new Material(Resources.Load<Shader>("UI/ObraBeam"));
        var renderer = beam.gameObject.AddComponent<MeshRenderer>();
        renderer.sharedMaterial = beamInk;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        lamp = beam.gameObject.AddComponent<Light>();
        lamp.type = LightType.Spot;
        lamp.range = 52;
        if (walls) { lamp.shadows = LightShadows.Soft; lamp.shadowNearPlane = .4f; }
        beam.gameObject.SetActive(false);
    }

    public void Hide()
    {
        if (beam && beam.gameObject.activeSelf) beam.gameObject.SetActive(false);
    }

    const int Sides = 32;
    readonly Vector3[] vertices = new Vector3[2*Sides+2];

    public void Illuminate(Vector3 origin, Vector3 target, float danger, float radius, float gain = 4f)
    {
        if (!beam.gameObject.activeSelf)
            beam.gameObject.SetActive(true);
        var axis = target - origin;
        beam.SetPositionAndRotation(origin,Quaternion.LookRotation(axis));
        lamp.spotAngle = 2*Mathf.Atan(radius/axis.magnitude)*Mathf.Rad2Deg;
        lamp.range = axis.magnitude + radius;
        lamp.intensity = axis.sqrMagnitude * gain;
        lamp.color = beamInk.color = Color.Lerp(new Color(1,.88f,.48f),new Color(1,.08f,.035f),danger);
        vertices[1] = beam.InverseTransformPoint(Foot(Reach(origin,target),target));
        for (int i=0;i<Sides;i++)
        {
            float angle = i * (Mathf.PI*2/Sides);
            var point = target + radius*new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            var rim = Reach(origin,point);
            vertices[2+i] = beam.InverseTransformPoint(rim);
            vertices[2+Sides+i] = beam.InverseTransformPoint(Foot(rim,target));
        }
        cone.vertices = vertices;
        if (cone.subMeshCount == 0 || cone.GetIndexCount(0) == 0)
        {
            var uv = new Vector2[vertices.Length];
            var triangles = new int[Sides*6];
            uv[1] = Vector2.right;
            for (int i=0;i<Sides;i++)
            {
                int a = 2+i, b = 2+(i+1)%Sides;
                uv[a] = Vector2.up;
                uv[a+Sides] = Vector2.one;
                triangles[i*6] = 0;
                triangles[i*6+1] = a;
                triangles[i*6+2] = b;
                triangles[i*6+3] = 1;
                triangles[i*6+4] = b+Sides;
                triangles[i*6+5] = a+Sides;
            }
            cone.uv = uv;
            cone.triangles = triangles;
        }
        cone.RecalculateBounds();
    }

    // Al pie de donde llegó, sobre el piso alumbrado.
    static Vector3 Foot(Vector3 reached, Vector3 floor) => new(reached.x,floor.y,reached.z);

    Vector3 Reach(Vector3 from, Vector3 to) => walls && Wall(from,to+Vector3.up*.3f,out var face) ? face : to;

    // La primera pared entre dos puntos. Cajas, barreras y materiales sueltos no cuentan: ahí basta la sombra.
    internal static bool Wall(Vector3 from, Vector3 to, out Vector3 face)
    {
        face = to;
        for (int i = 0; i < 4; i++)
        {
            if (!Physics.Linecast(from,to,out var hit,1 | 1 << 3,QueryTriggerInteraction.Ignore)) return false;
            face = hit.point;
            if (hit.collider.bounds.size.y > 4 && Mathf.Abs(hit.normal.y) < .5f && hit.collider is not CharacterController) return true;
            from = hit.point+(to-from).normalized*.05f;
        }
        return false;
    }

    public void Dispose()
    {
        if (beam) Object.Destroy(beam.gameObject);
        Object.Destroy(cone);
        Object.Destroy(beamInk);
    }
}
