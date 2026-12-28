using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;

// DEJA TU HUELLA escrito por el aura con una sola línea: baja de un muro, entra por la avenida, forma las letras sin levantarse y remata en una flecha.
internal sealed class RastroLetras
{
    // En metros: alto de la mayúscula, cada cuánto se dobla la cinta y el largo que el sombreador cuenta como 1.
    const float Tall = 61, Step = 1.5f, Unit = 90;
    // Medio ancho de la cinta respecto de la mitad de la pantalla, para que desde el cielo siga fina. De cerca manda el de metros, y así tiene perspectiva.
    const float Thick = .017f, Near = .6f;
    static readonly int Flight = Shader.PropertyToID("_Flight"), Span = Shader.PropertyToID("_Span"), Residue = Shader.PropertyToID("_Residue"), Body = Shader.PropertyToID("_Body");

    // Letra de tag, en mayúsculas y con esquinas. Cada fila es una letra: dónde empieza y los puntos (x,y) por los que pasa la línea, con alto 1 y sin inclinar.
    const float Slant = .16f;
    static readonly float[][] DejaTu =
    {
        new[] { 0, -.06f,-.04f, .02f,1.14f, .5f,1.02f, .84f,.66f, .74f,.24f, .4f,-.02f, .06f,-.06f },
        new[] { 1.05f, .55f,-.14f, 0,.02f, .02f,.5f, .46f,.56f, .04f,.6f, 0,1, .55f,1.12f },
        new[] { 1.8f, 0,.9f, .72f,1.16f, .62f,.1f, .38f,-.5f, -.06f,-.2f },
        new[] { 2.75f, 0,0, .44f,1.2f, .62f,.36f, -.02f,.32f, .64f,.26f, .78f,-.06f },
        new[] { 4.05f, .34f,-.05f, .42f,.95f, -.08f,.82f, .92f,1.02f },
        new[] { 5, .06f,.72f, .16f,1, .06f,.28f, .3f,.03f, .6f,.24f, .78f,1.22f, .74f,.02f }
    };
    static readonly float[][] Huella =
    {
        new[] { 0, .02f,1.26f, -.06f,-.12f, .02f,.52f, .64f,.6f, .62f,-.08f, .72f,1.14f },
        new[] { .95f, -.04f,.8f, .1f,1.1f, 0,.2f, .24f,-.08f, .52f,.2f, .68f,1.04f },
        new[] { 1.95f, .62f,1.14f, 0,.98f, .02f,.54f, .48f,.6f, .02f,.48f, -.02f,0, .5f,-.04f },
        new[] { 2.62f, .08f,1.08f, 0,-.04f, .62f,.1f },
        new[] { 3.22f, .12f,.98f, -.02f,-.06f, .62f,0 },
        new[] { 4.08f, .6f,1.24f, .88f,-.22f, .02f,.36f, 1.14f,.46f }
    };
    // En segundos: llega por la avenida, escribe DEJA TU, vuelve por sobre los techos, escribe HUELLA y remata en la flecha.
    public const float FirstStarts = 2.5f, FirstEnds = 15, SecondStarts = 22, SecondEnds = 34, Ends = 36.5f;
    static readonly float[] Until = { FirstStarts, FirstEnds, SecondStarts, SecondEnds, Ends };

    readonly GameObject root, orb;
    readonly List<Vector3> path = new();
    readonly List<float> when = new();
    readonly Vector3[] vertices, coords;
    readonly float[] nib;
    readonly MaterialPropertyBlock block = new();
    readonly Material ink, light;
    readonly Mesh glow, mesh;
    readonly MeshRenderer line;

    // Los hijos de cada renglón son los puntos por donde llega la línea hasta su primera letra; el último renglón no tiene letras, sólo la salida.
    public RastroLetras(Transform[] rows)
    {
        var stops = new List<Vector3>();
        var legs = new List<int>();
        for (int i = 0; i < rows.Length; i++)
        {
            legs.Add(stops.Count);
            foreach (Transform point in rows[i]) stops.Add(point.position);
            if (i+1 == rows.Length) break;
            legs.Add(stops.Count);
            foreach (var letter in i == 0 ? DejaTu : Huella)
                for (int k = 1; k < letter.Length; k += 2) stops.Add(rows[i].position+Tall*(rows[i].right*(letter[0]+letter[k]+Slant*letter[k+1])+rows[i].forward*letter[k+1]));
        }
        float starts = 0;
        for (int leg = 0; leg < legs.Count; leg++)
        {
            int first = path.Count, last = leg+1 < legs.Count ? legs[leg+1] : stops.Count-1;
            for (int i = legs[leg]; i < last; i++) Bend(stops,i);
            if (leg+1 == legs.Count) path.Add(stops[last]);
            // Cada parte a pulso parejo, para que la cámara la pueda seguir.
            float walked = 0;
            for (int j = first; j < path.Count; j++)
            {
                if (j > 0) walked += Vector3.Distance(path[j-1],path[j]);
                when.Add(walked);
            }
            for (int j = first; j < path.Count; j++) when[j] = Mathf.Lerp(starts,Until[leg],when[j]/walked);
            starts = Until[leg];
        }

        root = new GameObject("Deja tu huella");
        ink = new Material(Resources.Load<Shader>("UI/RastroPintura"));
        ink.SetFloat(Residue,1);
        ink.SetFloat(Body,1);
        // Grano más largo que en los muros: desde el cielo, el otro se ve como un borde roto.
        ink.SetFloat(Span,Unit/45);
        light = new Material(Resources.Load<Shader>("UI/ObraGlow"));
        glow = ObraMission.GlowMesh(root.transform,new List<(Vector3, Color, float)> { (Vector3.zero,new Color(.25f,1,.8f),9) },2.2f);
        // Como un plumón biselado: el trazo engorda o adelgaza según hacia dónde va.
        nib = new float[path.Count];
        for (int j = 0; j < nib.Length; j++) nib[j] = .7f+.7f*Mathf.Abs(Vector3.Dot(Along(j).normalized,new Vector3(.6f,0,.8f)));
        vertices = new Vector3[2*path.Count];
        coords = new Vector3[vertices.Length];
        var faces = new int[6*(path.Count-1)];
        float along = 0;
        for (int j = 0; j < path.Count; j++)
        {
            if (j > 0) along += Vector3.Distance(path[j-1],path[j])/Unit;
            coords[2*j] = new Vector3(along,-1,0);
            coords[2*j+1] = new Vector3(along,1,0);
            if (j+1 == path.Count) break;
            int k = 6*j, v = 2*j;
            faces[k] = v; faces[k+1] = v+1; faces[k+2] = v+2;
            faces[k+3] = v+1; faces[k+4] = v+3; faces[k+5] = v+2;
        }
        mesh = new Mesh { vertices = vertices };
        mesh.SetUVs(0,coords);
        mesh.triangles = faces;
        line = Show("Trazo",mesh,ink);
        line.enabled = false;
        orb = Show("Orbe",glow,light).gameObject;
        orb.SetActive(false);
    }

    // Curva por todos los puntos, medida por la distancia entre ellos para que las vueltas cerradas no se enreden. Donde dobla fuerte, esquina.
    void Bend(List<Vector3> stops, int i)
    {
        bool Soft(int n) => n > 0 && n+1 < stops.Count && Vector3.Angle(stops[n]-stops[n-1],stops[n+1]-stops[n]) < 48;
        Vector3 b = stops[i], c = stops[i+1], a = Soft(i) ? stops[i-1] : 2*b-c, d = Soft(i+1) ? stops[i+2] : 2*c-b;
        float u = Mathf.Sqrt(Vector3.Distance(a,b)), v = u+Mathf.Sqrt(Vector3.Distance(b,c)), w = v+Mathf.Sqrt(Vector3.Distance(c,d));
        int steps = Mathf.CeilToInt(Vector3.Distance(b,c)/Step);
        for (int j = 0; j < steps; j++)
        {
            float t = Mathf.Lerp(u,v,j/(float)steps);
            Vector3 p = Vector3.LerpUnclamped(a,b,t/u), q = Vector3.LerpUnclamped(b,c,(t-u)/(v-u)), r = Vector3.LerpUnclamped(c,d,(t-v)/(w-v));
            path.Add(Vector3.Lerp(Vector3.LerpUnclamped(p,q,t/v),Vector3.LerpUnclamped(q,r,(t-u)/(w-u)),(t-u)/(v-u)));
        }
    }

    MeshRenderer Show(string name, Mesh shape, Material material)
    {
        var go = new GameObject(name,typeof(MeshFilter),typeof(MeshRenderer));
        go.transform.SetParent(root.transform,false);
        go.GetComponent<MeshFilter>().sharedMesh = shape;
        var renderer = go.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = material;
        renderer.shadowCastingMode = ShadowCastingMode.Off;
        renderer.receiveShadows = false;
        return renderer;
    }

    Vector3 Along(int j) => path[Mathf.Min(j+1,path.Count-1)]-path[Mathf.Max(j-1,0)];

    // Entre qué puntos va la punta de la línea.
    (int from, float blend) Tip(float time)
    {
        int next = when.BinarySearch(time);
        next = Mathf.Clamp(next < 0 ? ~next : next,1,when.Count-1);
        return (next-1,Mathf.InverseLerp(when[next-1],when[next],time));
    }

    public Vector3 Pen(float time)
    {
        var (from, blend) = Tip(time);
        return Vector3.Lerp(path[from],path[from+1],blend);
    }

    // Por dónde anda la punta alrededor de ese segundo, sin el vaivén de las letras.
    public Vector3 Mean(float time, float around)
    {
        var sum = Vector3.zero;
        for (int n = -8; n <= 8; n++) sum += Pen(time+around*n/8);
        return sum/17;
    }

    public void Draw(Camera view, float time)
    {
        line.enabled = time > 0;
        orb.SetActive(time > 0 && time < Ends);
        if (time <= 0) return;
        orb.transform.position = Pen(time);
        var eye = view.transform.position;
        float thick = Mathf.Tan(view.fieldOfView*.5f*Mathf.Deg2Rad)*Thick;
        for (int j = 0; j < path.Count; j++)
        {
            var sight = path[j]-eye;
            var side = Vector3.Cross(sight,Along(j)).normalized*(nib[j]*Mathf.Max(Near,sight.magnitude*thick));
            vertices[2*j] = path[j]-side;
            vertices[2*j+1] = path[j]+side;
        }
        mesh.vertices = vertices;
        mesh.RecalculateBounds();
        var (from, blend) = Tip(time);
        block.SetVector(Flight,new Vector4(Mathf.Lerp(coords[2*from].x,coords[2*from+2].x,blend),-1,0,time));
        line.SetPropertyBlock(block);
    }

    public void Dispose()
    {
        Object.Destroy(mesh);
        Object.Destroy(ink);
        Object.Destroy(light);
        Object.Destroy(glow);
        if (root) Object.Destroy(root);
    }
}
