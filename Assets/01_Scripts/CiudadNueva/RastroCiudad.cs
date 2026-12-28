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

    // Cada punto dice hacia dónde mira su muro. Varios parten de una vez; después cada marca se alcanza desde una vecina ya pintada.
    // La última llega a los 'seconds' segundos. 'direct' es lo que cuesta salir del origen: a la mitad cruzan varios a la vez y no uno solo.
    public RastroCiudad(IReadOnlyList<(Vector3 at, Vector3 way)> from, IEnumerable<(Vector3 at, Vector3 way)> marks, float seconds, float direct)
    {
        root = new GameObject("Rastro de la ciudad");
        ink = new Material(Resources.Load<Shader>("UI/RastroPintura"));
        ink.SetFloat(Plain,1);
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

        var left = new List<(Vector3 at, Vector3 way)>(marks);
        while (left.Count > 0)
        {
            // Los negativos son los orígenes.
            int next = 0, parent = -1;
            float best = float.MaxValue;
            for (int i = 0; i < left.Count; i++)
                for (int k = -from.Count; k < hops.Count; k++)
                {
                    float far = Vector3.Distance(left[i].at,k < 0 ? from[~k].at : hops[k].d);
                    far = k < 0 ? far*direct : far+.8f*(hops[k].leaves+hops[k].lasts);
                    if (far < best) { best = far; next = i; parent = k; }
                }
            var mark = left[next];
            var (start, way) = parent < 0 ? from[~parent] : (hops[parent].d,hops[parent].normal);
            best = Vector3.Distance(mark.at,start);
            left.RemoveAt(next);
            var hop = new Hop { a = start, d = mark.at, normal = mark.way, length = best, turn = Random.Range(6f,22f)*(Random.value < .5f ? -1 : 1) };
            hop.b = hop.a+way*(best*.35f)+Vector3.up*Mathf.Min(best*.3f,34);
            hop.c = hop.d+mark.way*(best*.45f)+Vector3.up*(best*.12f);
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

    // dry: cuánto se ha secado el trazo, de 0 a 1. Las máscaras quedan.
    public void Draw(Camera view, float time, float dry)
    {
        ink.SetFloat(Residue,.9f*(1-dry));
        var eye = view.transform.position;
        foreach (var hop in hops)
        {
            float age = time-hop.leaves, head = age/hop.lasts;
            hop.line.enabled = age > 0;
            hop.orb.SetActive(age > 0 && head < 1.04f);
            if (age <= 0) continue;
            hop.orb.transform.position = At(hop,Mathf.Min(head,1));
            var across = Vector3.right;
            // Seco ya no se ve: sobra recalcularlo.
            for (int j = 0; dry < 1 && j <= Steps; j++)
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
