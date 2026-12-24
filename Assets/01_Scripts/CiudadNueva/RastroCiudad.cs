using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// El rastro de toda la ciudad a la vez: orbes que saltan de marca en marca y dejan su máscara en cada muro.
internal sealed class RastroCiudad
{
    const int Steps = 48, Stamp = 2*(Steps+1);
    static readonly int Flight = Shader.PropertyToID("_Flight"), Span = Shader.PropertyToID("_Span"), Plain = Shader.PropertyToID("_Plain"),
        Residue = Shader.PropertyToID("_Residue"), StampOpacity = Shader.PropertyToID("_StampOpacity");

    sealed class Hop
    {
        public Vector3 a, b, c, d, normal;
        public float leaves, lasts, length, turn;
        public readonly Vector3[] vertices = new Vector3[Stamp+4];
        public Mesh mesh;
        public MeshRenderer line;
        public GameObject orb;
    }

    readonly GameObject root;
    readonly List<Hop> hops = new();
    readonly Vector3[] coords = new Vector3[Stamp+4];
    readonly MaterialPropertyBlock block = new();
    readonly Material ink, light;
    readonly Mesh glow;

    // Varios parten de una vez; después cada marca se alcanza desde una vecina ya pintada. La última llega a los 'seconds' segundos.
    public RastroCiudad(Vector3 from, Transform[] marks, float seconds)
    {
        root = new GameObject("Rastro de la ciudad");
        ink = new Material(Resources.Load<Shader>("UI/RastroPintura"));
        ink.SetFloat(Plain,1);
        ink.SetFloat(Residue,.9f);
        ink.SetFloat(StampOpacity,.95f);
        light = new Material(Resources.Load<Shader>("UI/ObraGlow"));
        glow = ObraMission.GlowMesh(root.transform,new List<(Vector3, Color, float)> { (Vector3.zero,new Color(.25f,1,.8f),6.5f) },2.2f);
        var faces = new int[(Steps+1)*6];
        for (int j = 0; j <= Steps; j++)
        {
            int k = 6*j, v = j == Steps ? Stamp : 2*j;
            faces[k] = v; faces[k+1] = v+1; faces[k+2] = v+2;
            faces[k+3] = v+1; faces[k+4] = v+3; faces[k+5] = v+2;
            coords[2*j] = new Vector3(j/(float)Steps,-1,0);
            coords[2*j+1] = new Vector3(j/(float)Steps,1,0);
        }
        for (int i = 0; i < 4; i++) coords[Stamp+i] = new Vector3(i%2 == 0 ? -2 : 2,i < 2 ? -2 : 2,1);

        var left = new List<Transform>(marks);
        while (left.Count > 0)
        {
            int next = 0, parent = -1;
            float best = float.MaxValue;
            for (int i = 0; i < left.Count; i++)
                for (int k = -1; k < hops.Count; k++)
                {
                    float far = Vector3.Distance(left[i].position,k < 0 ? from : hops[k].d);
                    // Salir directo cuesta la mitad: así cruzan varios a la vez y no uno solo.
                    far = k < 0 ? far*.5f : far+.8f*(hops[k].leaves+hops[k].lasts);
                    if (far < best) { best = far; next = i; parent = k; }
                }
            var mark = left[next];
            best = Vector3.Distance(mark.position,parent < 0 ? from : hops[parent].d);
            left.RemoveAt(next);
            var hop = new Hop { a = parent < 0 ? from : hops[parent].d, d = mark.position+mark.forward*.5f, normal = mark.forward, length = best, turn = Random.Range(6f,22f)*(Random.value < .5f ? -1 : 1) };
            var start = parent < 0 ? Vector3.zero : hops[parent].normal;
            hop.b = hop.a+start*(best*.35f)+Vector3.up*Mathf.Min(best*.3f,34);
            hop.c = hop.d+mark.forward*(best*.45f)+Vector3.up*(best*.12f);
            hop.leaves = parent < 0 ? 0 : hops[parent].leaves+hops[parent].lasts;
            // Los tramos largos van más rápido: cruzar el río no puede tomar media película.
            hop.lasts = 6+Mathf.Pow(best,.8f);
            hops.Add(hop);
        }
        float end = 1;
        foreach (var hop in hops) end = Mathf.Max(end,hop.leaves+hop.lasts);
        foreach (var hop in hops)
        {
            hop.leaves *= seconds/end;
            hop.lasts *= seconds/end;
            hop.mesh = new Mesh { vertices = hop.vertices };
            hop.mesh.SetUVs(0,coords);
            hop.mesh.triangles = faces;
            hop.line = Show("Trazo",hop.mesh,ink);
            hop.orb = Show("Orbe",glow,light).gameObject;
            hop.line.enabled = false;
            hop.orb.SetActive(false);
        }
    }

    MeshRenderer Show(string name, Mesh mesh, Material material)
    {
        var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        go.transform.SetParent(root.transform,false);
        go.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    static Vector3 At(Hop hop, float t)
    {
        float s = 1-t;
        return s*s*s*hop.a+3*s*s*t*hop.b+3*s*t*t*hop.c+t*t*t*hop.d;
    }

    public void Draw(Camera view, float time)
    {
        var eye = view.transform.position;
        foreach (var hop in hops)
        {
            float age = time-hop.leaves, head = age/hop.lasts;
            hop.line.enabled = age > 0;
            hop.orb.SetActive(age > 0 && head < 1.04f);
            if (age <= 0) continue;
            hop.orb.transform.position = At(hop,Mathf.Min(head,1));
            var across = Vector3.right;
            for (int j = 0; j <= Steps; j++)
            {
                float u = j/(float)Steps;
                var pos = At(hop,u);
                var normal = Vector3.Cross(pos-eye,At(hop,u+.01f)-pos);
                if (normal.sqrMagnitude > .00001f) across = normal.normalized*(Vector3.Dot(across,normal) < 0 ? -1 : 1);
                // Se ve igual de fino de cerca que de lejos.
                float width = Mathf.Clamp(Vector3.Distance(pos,eye)*.021f,.1f,3.6f);
                hop.vertices[2*j] = pos-width*across;
                hop.vertices[2*j+1] = pos+width*across;
            }
            float radius = Mathf.Clamp(Vector3.Distance(hop.d,eye)*.026f,1.7f,4.2f);
            var turn = Quaternion.AngleAxis(hop.turn,hop.normal);
            Vector3 right = turn*Vector3.Cross(hop.normal,Vector3.up).normalized, up = turn*Vector3.up;
            for (int i = Stamp; i < Stamp+4; i++) hop.vertices[i] = hop.d+radius*(right*coords[i].x+up*coords[i].y);
            hop.mesh.vertices = hop.vertices;
            hop.mesh.RecalculateBounds();
            block.SetVector(Flight,new Vector4(head < 1 ? head : 1+(head-1)*.2f,age-hop.lasts,Mathf.Max(0,age-hop.lasts),age));
            block.SetFloat(Span,hop.length/20);
            hop.line.SetPropertyBlock(block);
        }
    }

    public void Dispose()
    {
        foreach (var hop in hops) Object.Destroy(hop.mesh);
        Object.Destroy(ink);
        Object.Destroy(light);
        Object.Destroy(glow);
        if (root) Object.Destroy(root);
    }
}
