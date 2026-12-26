using System.Collections.Generic;
using UnityEngine;

// Pintura líquida que se dibuja alrededor de lo recogido, trazo por trazo, y se queda orbitándolo sin parar.
// Cada recorrido va enrollado en un anillo invisible en torno al objeto: al girar, lo que estaba delante pasa por detrás y vuelve por el otro lado.
// No depende del modelo: es la profundidad la que decide qué tapa a qué. El volumen, el brillo y los saltos los pone el shader.
internal sealed class FichaTrazo
{
    // Ancho del anillo en medias alturas de pantalla, igual que en el shader; pasos a lo largo y caras del tubo.
    const float Wide = .82f, Sample = .016f;
    const int Sides = 8;
    // Los recorridos están calcados del dibujo original; esto los acomoda entre el texto y las teclas.
    const float Scale = .86f, DrawnAt = -.33f;
    static readonly int Beat = Shader.PropertyToID("_Beat"), Leave = Shader.PropertyToID("_Leave"), Motion = Shader.PropertyToID("_Motion"), FitId = Shader.PropertyToID("_Fit"), Spin = Shader.PropertyToID("_Spin"), AroundId = Shader.PropertyToID("_Around"), StretchId = Shader.PropertyToID("_Stretch");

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
        // La vuelta por la espalda del objeto: cierra el anillo, y es la que queda delante cuando va por la mitad.
        new(.95f,1.55f,
            P(.93f,-.27f,.01f,1), P(.8f,-.2f,.05f,1), P(.6f,-.24f,.07f,1), P(.36f,-.32f,.05f,1), P(.1f,-.3f,.045f,1), P(-.16f,-.2f,.05f,1), P(-.42f,-.16f,.075f,1),
            P(-.66f,-.22f,.05f,1), P(-.84f,-.28f,.04f,1), P(-.93f,-.31f,.006f,1))
    };

    // Los que se repiten por la espalda: a media vuelta quedan delante, y el dibujo tiene que ser igual de rico.
    static readonly int[] Again = { 0, 1, 5, 6, 7 };

    // La malla es siempre la misma: se arma una vez.
    static Mesh drawing;
    readonly GameObject ribbon;
    readonly Material paint;
    readonly Camera view;
    // gone: cuánto se recogió el que envuelve algo en su sitio.
    float clock, last, gone = 1;

    // Con cámara va pegado a la pantalla, en la ficha (Show). Sin cámara envuelve algo en su sitio, en la calle o en la mochila (Around).
    public FichaTrazo(BackpackItem util, Camera view = null)
    {
        var shader = Resources.Load<Shader>("Graffiti/FichaTrazo");
        if (!shader || !shader.isSupported) return;
        this.view = view;
        paint = new Material(shader);
        if (util == BackpackItem.Rodillo) Tint(new(96,8,58,255),new(226,30,98,255),new(255,104,150,255),new(255,236,240,255));
        else Tint(new(3,48,60,255),new(8,150,112,255),new(48,232,176,255),new(240,255,248,255));
        if (view) paint.SetColor("_Bounce",ObraFicha.Tone(util));
        ribbon = new GameObject(view ? "Trazo de la ficha" : "Líquido · "+util,typeof(MeshFilter),typeof(MeshRenderer));
        if (view) ribbon.layer = view.gameObject.layer;
        else ribbon.SetActive(false);
        if (!drawing) drawing = Build();
        ribbon.GetComponent<MeshFilter>().sharedMesh = drawing;
        var renderer = ribbon.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = paint;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        renderer.receiveShadows = false;
    }

    // Sombra, cuerpo, lado iluminado y brillo; el papel de la ficha se refleja por debajo.
    public void Tint(Color32 edge, Color32 main, Color32 lit, Color32 shine)
    {
        if (!paint) return;
        paint.SetColor("_Edge",edge);
        paint.SetColor("_Main",main);
        paint.SetColor("_Lit",lit);
        paint.SetColor("_Shine",shine);
        // Sin papel detrás se refleja a sí misma.
        if (!view) paint.SetColor("_Bounce",main);
    }

    static Mesh Build()
    {
        var at = new List<Vector3>();
        var along = new List<Vector4>();
        var when = new List<Vector4>();
        var next = new List<Vector3>();
        var faces = new List<int>();
        var path = new List<Vector4>();
        var spray = new List<(Vector3, float)>();
        var dice = new System.Random(7);
        float Any(float from, float to) => Mathf.Lerp(from,to,(float)dice.NextDouble());

        // Una bolita de pintura. fly: ángulo, altura y hacia la cámara.
        void Drop(Vector3 from, float size, float born, float life, Vector3 fly)
        {
            const int around = 8, rings = 5;
            int first = at.Count;
            float seed = Any(0,1);
            for (int i = 0; i <= rings; i++)
                for (int j = 0; j <= around; j++)
                {
                    at.Add(from);
                    along.Add(new Vector4(j*Mathf.PI*2/around,(i/(float)rings-.5f)*Mathf.PI,size,-1));
                    when.Add(new Vector4(0,life,seed,born));
                    next.Add(fly);
                }
            for (int i = 0; i < rings; i++)
                for (int j = 0; j < around; j++)
                {
                    int k = first+i*(around+1)+j;
                    faces.AddRange(new[] { k,k+1,k+around+1,k+1,k+around+2,k+around+1 });
                }
        }

        for (int n = 0; n < Lines.Length+Again.Length; n++)
        {
            bool again = n >= Lines.Length;
            var line = Lines[again ? Again[n-Lines.Length] : n];
            float later = again ? .35f : 0, begins = line.from+later, ends = line.to+later;
            Trace(line.points,path);
            if (again) for (int i = 0; i < path.Count; i++) path[i] = new Vector4(path[i].x,path[i].y+.05f,path[i].z,1);
            spray.Clear();
            float whole = 0, s = 0, seed = Mathf.Repeat(n*.381f,1), spatter = .05f;
            for (int i = 1; i < path.Count; i++) whole += Vector2.Distance(path[i-1],path[i]);
            for (int i = 0; i < path.Count; i++)
            {
                if (i > 0) s += Vector2.Distance(path[i-1],path[i]);
                Vector3 here = OnRing(path[i]), way = OnRing(path[Mathf.Min(i+1,path.Count-1)])-OnRing(path[Mathf.Max(i-1,0)]);
                // La mano frena al final: el mismo cálculo que en el shader, al revés.
                float born = Mathf.Lerp(begins,ends,1-Mathf.Sqrt(1-Mathf.Clamp01(s/whole)));
                // De frente se vio más grande de lo que es, por estar más cerca.
                float girth = path[i].z*Nearness(here.x,here.z);
                int first = at.Count;
                for (int j = 0; j <= Sides; j++)
                {
                    at.Add(here);
                    next.Add(way.normalized);
                    along.Add(new Vector4(s,j*Mathf.PI*2/Sides,girth,whole));
                    when.Add(new Vector4(begins,ends,seed,born));
                    if (i == 0 || j == Sides) continue;
                    int k = first+j, back = k-Sides-1;
                    faces.AddRange(new[] { back,k,back+1,back+1,k,k+1 });
                }
                // Salpica al pasar.
                if (s < spatter || ends-begins > 1) continue;
                spatter = s+Any(.05f,.16f);
                spray.Add((here,born));
            }
            // Después del tubo: sus anillos tienen que quedar seguidos en la malla.
            foreach (var (here, born) in spray) Drop(here,Any(.005f,.017f),born,Any(.55f,1.1f),new Vector3(Any(-.35f,.35f),Any(-.05f,.34f),Any(.05f,.5f)));
        }
        // Las que no caen: siguen al anillo.
        for (int i = 0; i < 12; i++) Drop(new Vector3(i*Mathf.PI/6+Any(-.2f,.2f),Any(-.34f,.3f),Any(.9f,1.02f)),Any(.007f,.02f),Any(.7f,1.8f),99,new Vector3(0,Any(-.06f,.06f),.3f));

        var mesh = new Mesh { name = "Trazo de la ficha", vertices = at.ToArray(), triangles = faces.ToArray(), bounds = new Bounds(Vector3.zero,Vector3.one*100000) };
        mesh.SetUVs(0,along);
        mesh.SetUVs(1,when);
        mesh.SetUVs(2,next);
        return mesh;
    }

    // De la pantalla al anillo: ángulo, altura y radio, corregidos para que de frente se vea igual que el dibujo.
    static Vector3 OnRing(Vector4 p)
    {
        bool behind = p.w > .5f;
        // La vuelta de atrás va más cerrada.
        float radius = behind ? .9f : 1, turn = Mathf.Asin(Mathf.Clamp(p.x/Wide,-.98f,.98f));
        if (behind) turn = Mathf.PI-turn;
        return new Vector3(turn,p.y*Nearness(turn,radius),radius);
    }

    // Cuánto se encoge algo para que al pasar por delante se vea del tamaño en que se dibujó.
    static float Nearness(float turn, float radius) => 1-Mathf.Abs(Mathf.Cos(turn))*.41f*radius;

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
        for (int i = 0; i < path.Count; i++) path[i] = new Vector4(path[i].x*Scale,(path[i].y-DrawnAt)*Scale,path[i].z*Scale*.5f,path[i].w);
    }

    public void Show(float time, float end, float motion)
    {
        if (!ribbon) return;
        // Antes del golpe todavía no hay papel que pintar.
        if (time < 0) { last = time; ribbon.SetActive(false); return; }
        // Reloj propio: cerrar antes de tiempo adelanta la ficha, pero no completa de golpe un trazo a medias.
        if (!ribbon.activeSelf) ribbon.SetActive(true);
        clock += Mathf.Clamp(time-last,0,.1f);
        last = time;
        paint.SetFloat(FitId,ObraFicha.Fit(view));
        Pose((time-end+.3f)/.28f,motion);
    }

    // Lo que está por tomarse: se pinta a su alrededor cuando el jugador se acerca y se recoge si se aleja.
    public void Around(Camera from, Bounds box, Vector3 player, bool free)
    {
        const float reach = 9;
        var way = from.transform.position-box.center;
        way.y = 0;
        float size = Mathf.Max(box.extents.x,box.extents.z,box.extents.y)*1.55f;
        // Abraza al objeto por la mitad, sin hundirse en el piso.
        var centre = new Vector3(box.center.x,Mathf.Max(box.center.y-size*.12f,box.min.y+size*.33f),box.center.z);
        Around(centre,size,Quaternion.LookRotation(way.sqrMagnitude > .01f ? way : Vector3.forward),1.9f,free && Vector3.ProjectOnPlane(player-box.center,Vector3.up).magnitude < reach,Time.deltaTime);
    }

    // size: metros por cada media altura del dibujo. facing: su +z mira a la cámara. fat: cuánto engorda el trazo.
    // stretch: para rodear algo que no es redondo, estira el recorrido y no el trazo.
    public void Around(Vector3 centre, float size, Quaternion facing, float fat, bool near, float dt, Vector4? stretch = null)
    {
        if (!ribbon) return;
        if (near && !ribbon.activeSelf)
        {
            clock = gone = 0;
            ribbon.SetActive(true);
        }
        gone = Mathf.MoveTowards(gone,near ? 0 : 1,dt/.45f);
        if (gone >= 1) { ribbon.SetActive(false); return; }
        clock += dt;
        ribbon.transform.SetPositionAndRotation(centre,facing);
        ribbon.transform.localScale = Vector3.one*size;
        paint.SetVector(StretchId,stretch ?? new Vector4(1,1,1,0));
        paint.SetFloat(AroundId,fat);
        Pose(gone,Mathf.Clamp01(PlayerPrefs.GetFloat("FS.Menu.Motion",1)));
    }

    // Lo que ocupa un objeto con todas sus partes.
    public static Bounds Box(Transform thing)
    {
        var parts = thing.GetComponentsInChildren<Renderer>();
        var box = parts.Length > 0 ? parts[0].bounds : new Bounds(thing.position,Vector3.one*.3f);
        foreach (var part in parts) box.Encapsulate(part.bounds);
        return box;
    }

    void Pose(float leave, float motion)
    {
        paint.SetFloat(Beat,clock);
        paint.SetFloat(Leave,Mathf.SmoothStep(0,1,leave));
        paint.SetFloat(Motion,motion);
        // Llega girando con el envión del golpe, frena mientras se dibuja y después toma vuelo y no para.
        float cruise = Mathf.Max(0,clock-1.1f), gained = cruise < 1.4f ? cruise*cruise/2.8f : cruise-.7f;
        paint.SetFloat(Spin,motion*(.8f*gained-1.5f*Mathf.Exp(-2.4f*clock)));
    }

    public void Hide()
    {
        if (ribbon) ribbon.SetActive(false);
    }

    public void Dispose()
    {
        if (paint) Object.Destroy(paint);
        if (ribbon) Object.Destroy(ribbon);
    }
}
