using UnityEngine;

// Mismo volumen y huella de luz para las patrullas de la calle y las de la obra.
internal sealed class ObraReflector
{
    readonly Material beamInk;
    readonly Mesh cone;
    readonly Transform beam;
    readonly Light lamp;

    public ObraReflector(Transform parent = null)
    {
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
        vertices[1] = beam.InverseTransformPoint(target);
        for (int i=0;i<Sides;i++)
        {
            float angle = i * (Mathf.PI*2/Sides);
            var point = target + radius*new Vector3(Mathf.Cos(angle),0,Mathf.Sin(angle));
            vertices[2+i] = vertices[2+Sides+i] = beam.InverseTransformPoint(point);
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

    public void Dispose()
    {
        if (beam) Object.Destroy(beam.gameObject);
        Object.Destroy(cone);
        Object.Destroy(beamInk);
    }
}
