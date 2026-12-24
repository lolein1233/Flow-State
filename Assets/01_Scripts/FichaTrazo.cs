using System.Collections.Generic;
using UnityEngine;

// Pintura líquida que se dibuja alrededor de lo recogido, trazo por trazo, y se queda girando a su alrededor.
// Cada recorrido va enrollado en un anillo invisible en torno al objeto: al girar, lo que estaba delante pasa por detrás.
// No depende del modelo: es la profundidad la que decide qué tapa a qué.
internal sealed class FichaTrazo
{
    // Radios del anillo en medias alturas de pantalla: a lo ancho, y hacia la cámara.
    const float Wide = .95f, Deep = .68f, Sample = .011f;
    // Los recorridos están calcados del dibujo original; esto los acomoda entre el texto y las teclas.
    const float Scale = .92f, Drop = -.29f, DrawnAt = -.33f;
    static readonly int Beat = Shader.PropertyToID("_Beat"), Leave = Shader.PropertyToID("_Leave"), Reduced = Shader.PropertyToID("_Reduced"), FitId = Shader.PropertyToID("_Fit"), Spin = Shader.PropertyToID("_Spin");

    // Un recorrido: puntos (x, y, ancho, 1 si parte por la cara de atrás) en medias alturas de pantalla, y los segundos en que se pinta.
    readonly struct Line
    {
        public readonly float from, to;
        public readonly Vector4[] points;
        public Line(float from, float to, params Vector4[] points) { this.from = from; this.to = to; this.points = points; }
    }

    static Vector4 P(float x, float y, float width, float behind = 0) => new(x,y,width,behind);
    static readonly Line[] Lines =
    {
        // La pasada grande por debajo y el gancho derecho.
        new(.3f,1,
            P(-.93f,-.3f,.004f), P(-.85f,-.33f,.056f), P(-.69f,-.35f,.043f), P(-.54f,-.39f,.052f), P(-.44f,-.42f,.086f), P(-.36f,-.44f,.052f), P(-.26f,-.51f,.047f),
            P(-.16f,-.6f,.047f), P(-.06f,-.68f,.047f), P(.04f,-.71f,.047f), P(.17f,-.73f,.052f), P(.29f,-.73f,.06f), P(.36f,-.7f,.052f), P(.37f,-.66f,.039f),
            P(.34f,-.61f,.039f), P(.39f,-.56f,.039f), P(.5f,-.51f,.03f), P(.59f,-.45f,.026f), P(.66f,-.41f,.034f), P(.77f,-.39f,.039f), P(.87f,-.36f,.052f),
            P(.94f,-.32f,.073f), P(.91f,-.24f,.069f), P(.86f,-.16f,.047f), P(.8f,-.09f,.03f), P(.73f,-.05f,.004f)),
        // Lazo izquierdo de afuera.
        new(.65f,1.13f,
            P(-.69f,-.29f,.004f), P(-.62f,-.29f,.03f), P(-.59f,-.23f,.039f), P(-.61f,-.15f,.039f), P(-.65f,-.07f,.047f), P(-.68f,0,.06f), P(-.64f,.04f,.047f),
            P(-.57f,-.01f,.052f), P(-.49f,-.1f,.06f), P(-.42f,-.18f,.06f), P(-.36f,-.26f,.047f), P(-.3f,-.33f,.065f), P(-.22f,-.4f,.009f)),
        // Hoja suelta.
        new(.72f,.91f,
            P(-.69f,-.25f,.004f), P(-.76f,-.23f,.06f), P(-.83f,-.21f,.004f)),
        // Lazo izquierdo de adentro.
        new(.81f,1.26f,
            P(-.69f,-.28f,.004f), P(-.63f,-.32f,.026f), P(-.56f,-.33f,.039f), P(-.54f,-.27f,.039f), P(-.55f,-.19f,.047f), P(-.57f,-.13f,.052f), P(-.51f,-.19f,.03f),
            P(-.44f,-.27f,.026f), P(-.36f,-.34f,.03f), P(-.28f,-.4f,.034f), P(-.2f,-.44f,.047f), P(-.15f,-.48f,.022f)),
        // Mancha.
        new(.88f,1.13f,
            P(-.49f,-.24f,.034f), P(-.45f,-.32f,.06f), P(-.43f,-.4f,.103f), P(-.41f,-.46f,.065f), P(-.37f,-.42f,.004f)),
        // Vetas de arriba, que vuelven por la panza.
        new(1,1.64f,
            P(-.05f,-.14f,.017f), P(.03f,-.13f,.03f), P(.14f,-.1f,.043f), P(.22f,-.06f,.052f), P(.29f,-.1f,.052f), P(.36f,-.15f,.047f), P(.44f,-.16f,.026f),
            P(.52f,-.11f,.03f), P(.6f,-.1f,.039f), P(.68f,-.15f,.034f), P(.75f,-.19f,.039f), P(.78f,-.24f,.056f), P(.74f,-.28f,.039f), P(.69f,-.25f,.034f),
            P(.59f,-.24f,.03f), P(.52f,-.26f,.034f), P(.49f,-.31f,.039f), P(.55f,-.35f,.03f), P(.6f,-.38f,.047f), P(.55f,-.42f,.043f), P(.48f,-.44f,.047f),
            P(.4f,-.51f,.034f), P(.29f,-.55f,.039f), P(.17f,-.58f,.039f), P(.06f,-.61f,.086f), P(-.02f,-.61f,.056f), P(-.1f,-.58f,.039f), P(-.2f,-.5f,.009f)),
        // Lazo cerrado sobre la cara.
        new(1.2f,1.71f,
            P(-.19f,-.39f,.017f), P(-.14f,-.44f,.026f), P(-.06f,-.49f,.026f), P(.03f,-.53f,.026f), P(.12f,-.54f,.026f), P(.19f,-.51f,.047f), P(.18f,-.45f,.052f),
            P(.1f,-.41f,.034f), P(.04f,-.37f,.039f), P(0,-.31f,.056f), P(.01f,-.24f,.047f), P(.06f,-.2f,.034f), P(.14f,-.21f,.034f), P(.2f,-.22f,.026f),
            P(.29f,-.2f,.026f), P(.37f,-.21f,.022f), P(.43f,-.25f,.039f), P(.4f,-.3f,.039f), P(.34f,-.35f,.039f), P(.33f,-.38f,.026f), P(.4f,-.37f,.026f),
            P(.46f,-.39f,.039f), P(.41f,-.45f,.034f), P(.35f,-.48f,.026f), P(.31f,-.5f,.004f)),
        // Latigazo hacia arriba.
        new(1.42f,1.96f,
            P(-.35f,-.24f,.017f), P(-.3f,-.25f,.026f), P(-.24f,-.33f,.022f), P(-.16f,-.39f,.026f), P(-.09f,-.44f,.026f), P(-.01f,-.46f,.03f), P(.05f,-.44f,.034f),
            P(0,-.41f,.034f), P(-.07f,-.38f,.034f), P(-.14f,-.31f,.039f), P(-.16f,-.24f,.03f), P(-.18f,-.13f,.022f), P(-.18f,-.05f,.03f), P(-.13f,.04f,.052f),
            P(-.09f,.13f,.039f), P(-.08f,.18f,.026f), P(-.04f,.22f,.022f), P(.01f,.26f,.004f)),
        // Gota que se suelta.
        new(1.93f,2.12f,
            P(.04f,.29f,.009f), P(.07f,.31f,.047f), P(.11f,.33f,.013f)),
        // Chorreo.
        new(1.8f,4.4f,
            P(.2f,-.74f,.02f), P(.2f,-.82f,.013f), P(.2f,-.88f,.032f), P(.2f,-.9f,.006f)),
        // Chorreo.
        new(3,6.2f,
            P(-.41f,-.46f,.02f), P(-.41f,-.54f,.013f), P(-.41f,-.6f,.03f), P(-.41f,-.62f,.006f)),
        // La vuelta por la espalda del objeto: cierra el anillo entre el gancho derecho y los lazos de la izquierda.
        new(.95f,1.55f,
            P(.93f,-.27f,.01f,1), P(.8f,-.2f,.05f,1), P(.6f,-.24f,.06f,1), P(.36f,-.32f,.05f,1), P(.1f,-.3f,.045f,1), P(-.16f,-.2f,.05f,1), P(-.42f,-.16f,.06f,1),
            P(-.66f,-.22f,.05f,1), P(-.84f,-.28f,.04f,1), P(-.93f,-.31f,.006f,1)),
        new(1.3f,1.9f,
            P(.62f,-.42f,.008f,1), P(.42f,-.5f,.045f,1), P(.16f,-.47f,.05f,1), P(-.04f,-.38f,.04f,1), P(.02f,-.3f,.03f,1), P(.18f,-.34f,.035f,1), P(.12f,-.48f,.05f,1),
            P(-.18f,-.56f,.055f,1), P(-.5f,-.5f,.045f,1), P(-.72f,-.38f,.008f,1))
    };

    readonly GameObject ribbon;
    readonly Material paint;
    readonly Camera view;
    float clock, last;

    public FichaTrazo(BackpackItem util, Camera view)
    {
        var shader = Resources.Load<Shader>("Graffiti/FichaTrazo");
        if (!shader || !shader.isSupported) return;
        this.view = view;
        paint = new Material(shader);
        void Tint(string name, Color32 tone) => paint.SetColor(name,tone);
        bool pencils = util == BackpackItem.Plumon, roller = util == BackpackItem.Rodillo;
        Tint("_Main",pencils ? new(23,160,126,255) : roller ? new(244,46,112,255) : new(78,234,196,255));
        Tint("_Edge",roller ? new(122,15,60,255) : new(11,79,69,255));
        Tint("_Shine",pencils ? new(78,234,196,255) : roller ? new(255,170,198,255) : new(232,255,247,255));
        ribbon = new GameObject("Trazo de la ficha",typeof(MeshFilter),typeof(MeshRenderer)) { layer = view.gameObject.layer };
        ribbon.GetComponent<MeshFilter>().sharedMesh = Build();
        var renderer = ribbon.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = paint;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    static Mesh Build()
    {
        var at = new List<Vector3>();
        var along = new List<Vector4>();
        var when = new List<Vector4>();
        var next = new List<Vector4>();
        var faces = new List<int>();
        var path = new List<Vector4>();
        foreach (var line in Lines)
        {
            Trace(line.points,path);
            float whole = 0;
            for (int i = 1; i < path.Count; i++) whole += Vector2.Distance(path[i-1],path[i]);
            float s = 0;
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0) s += Vector2.Distance(path[i-1],path[i]);
                Vector3 here = OnRing(path[i]), way = OnRing(path[Mathf.Min(i+1,path.Count-1)])-OnRing(path[Mathf.Max(i-1,0)]);
                if (i > 0)
                {
                    int k = at.Count;
                    faces.AddRange(new[] { k-2,k-1,k,k-1,k+1,k });
                }
                for (int side = -1; side <= 1; side += 2)
                {
                    at.Add(here);
                    next.Add(way.normalized);
                    along.Add(new Vector4(s,side,path[i].z,whole));
                    // El ancho va en la pantalla de partida: lo que está más cerca se dibujó más fino para compensar.
                    when.Add(new Vector4(1-here.z*.62f,0,line.from,line.to));
                }
            }
        }
        var mesh = new Mesh { name = "Trazo de la ficha", vertices = at.ToArray(), triangles = faces.ToArray(), bounds = new Bounds(Vector3.zero,Vector3.one*100000) };
        mesh.SetUVs(0,along);
        mesh.SetUVs(1,when);
        mesh.SetUVs(2,next);
        return mesh;
    }

    // De la pantalla al anillo: x e y se corrigen por la distancia, para que de frente se vea igual que el dibujo.
    static Vector3 OnRing(Vector4 p)
    {
        // La vuelta de atrás va más cerrada: al girar no debe salirse hacia los textos.
        if (p.w > .5f) p.x *= .8f;
        float turn = Mathf.Sqrt(Mathf.Max(0,1-p.x*p.x/(Wide*Wide)));
        float z = p.w > .5f ? -turn*Deep*.8f : turn*Deep;
        // Medias alturas a la distancia del objeto; .62 es cuánto pesa una de ellas en esa distancia.
        float near = 1-z*.62f;
        return new Vector3(p.x*near,(p.y-Drop)*near,z);
    }

    // Curva suave por todos los puntos, a pasos parejos.
    static void Trace(Vector4[] points, List<Vector4> path)
    {
        path.Clear();
        Vector4 At(int i) => points[Mathf.Clamp(i,0,points.Length-1)];
        for (int i = 0; i < points.Length-1; i++)
        {
            Vector4 a = At(i-1), b = At(i), c = At(i+1), d = At(i+2);
            int steps = Mathf.Max(2,Mathf.CeilToInt(Vector2.Distance(b,c)/Sample));
            for (int k = 0; k < steps; k++)
            {
                float t = k/(float)steps;
                var p = .5f*(2*b+(c-a)*t+(2*a-5*b+4*c-d)*t*t+(3*b-a-3*c+d)*t*t*t);
                p.z = Mathf.Lerp(b.z,c.z,Mathf.SmoothStep(0,1,t));
                p.w = b.w;
                path.Add(p);
            }
        }
        path.Add(points[^1]);
        for (int i = 0; i < path.Count; i++) path[i] = new Vector4(path[i].x*Scale,Drop+(path[i].y-DrawnAt)*Scale,path[i].z*Scale*.5f,path[i].w);
    }

    public void Show(float time, float end, float motion)
    {
        if (!ribbon) return;
        if (!ribbon.activeSelf) ribbon.SetActive(true);
        // Reloj propio: cerrar antes de tiempo adelanta la ficha, pero no completa de golpe un trazo a medias.
        clock += Mathf.Clamp(time-last,0,.1f);
        last = time;
        paint.SetFloat(Beat,clock);
        paint.SetFloat(Leave,Mathf.SmoothStep(0,1,(time-end+.3f)/.28f));
        paint.SetFloat(Reduced,1-motion);
        paint.SetFloat(FitId,ObraFicha.Fit(view));
        // Va y viene alrededor del objeto. Al dibujarse está de frente; después toma vuelo.
        float swing = motion*Mathf.SmoothStep(0,1,(clock-1.5f)/1.4f);
        paint.SetFloat(Spin,swing*.62f*Mathf.Sin((clock-1.5f)*.85f));
    }

    public void Hide()
    {
        if (ribbon) ribbon.SetActive(false);
    }

    public void Dispose()
    {
        if (paint) Object.Destroy(paint);
        if (!ribbon) return;
        Object.Destroy(ribbon.GetComponent<MeshFilter>().sharedMesh);
        Object.Destroy(ribbon);
    }
}
