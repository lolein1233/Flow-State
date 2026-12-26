using System.Collections.Generic;
using UnityEngine;

// Los autos que circulan. Cada uno da vueltas por su ruta como un tren por su riel: sin física, por su derecha, frenando antes de doblar,
// con los semáforos de la ciudad y a distancia del de adelante. Si el jugador se cruza o se sube, espera.
// Las rutas doblan sólo a la derecha: así dos autos con la misma luz nunca se cruzan.
[DisallowMultipleComponent]
public sealed class TransitoCiudad : MonoBehaviour
{
    [SerializeField] Semaforos semaforos;
    [Tooltip("Cada hijo es un cruce. Su posición y escala marcan el rectángulo entre las líneas de detención.")]
    [SerializeField] Transform cruces;
    [Tooltip("Cada hijo es un paso de peatones: con el jugador adentro, los autos esperan en la orilla.")]
    [SerializeField] Transform pasos;
    [Tooltip("Cada hijo es una ruta cerrada, con 'Puntos' (las esquinas, en orden) y 'Autos' (parten desde donde están puestos).")]
    [SerializeField] Transform rutas;
    [SerializeField, Min(1)] float velocidad = 14.5f;
    [Tooltip("Metros de la curva en cada esquina.")]
    [SerializeField, Min(4)] float radio = 10;

    const float Arranque = 4.2f, Freno = 5, Frenazo = 30, Ejes = 3.1f;

    // Un punto por metro, con el suelo ya medido y la velocidad a la que se puede pasar.
    sealed class Ruta
    {
        public Vector3[] puntos;
        public float[] tope;
        public readonly List<(int cruce, float entra, float sale, bool esteOeste)> cruces = new();
        public float largo, paso;

        public Vector3 En(float s)
        {
            float k = Mathf.Repeat(s,largo)/paso;
            int i = (int)k;
            return Vector3.Lerp(puntos[i%puntos.Length],puntos[(i+1)%puntos.Length],k-i);
        }

        // Metros de a hasta b con signo, por el lado corto de la vuelta.
        public float Hasta(float a, float b) => Mathf.Repeat(b-a+largo*.5f,largo)-largo*.5f;
    }

    sealed class Auto
    {
        public Transform raiz;
        public Ruta ruta;
        public float s, v, largo, ancho, cabeceo;
        public int sigue;
        public bool dentro;
        public (int cruce, float entra, float sale, bool esteOeste) Cruce => ruta.cruces[sigue];
    }

    readonly List<Auto> autos = new();
    readonly List<Mesh> luces = new();
    Material vidrio;
    FPSController player;

    void Start()
    {
        var shader = Resources.Load<Shader>("UI/ObraGlow");
        if (shader) vidrio = new Material(shader);
        foreach (Transform t in rutas)
        {
            var ruta = Medir(Trazo(t.Find("Puntos")));
            foreach (Transform raiz in t.Find("Autos")) if (raiz.gameObject.activeSelf) Sumar(raiz,ruta);
        }
    }

    void OnDestroy()
    {
        foreach (var mesh in luces) Destroy(mesh);
        if (vidrio) Destroy(vidrio);
    }

    void Sumar(Transform raiz, Ruta ruta)
    {
        var cuerpo = raiz.GetComponentInChildren<MeshFilter>();
        // Las mallas vienen con el largo en X, el ancho en Y y el alto en Z.
        var medida = cuerpo.sharedMesh.bounds.size*cuerpo.transform.localScale.x;
        var auto = new Auto { raiz = raiz, ruta = ruta, largo = medida.x*.5f, ancho = medida.y*.5f };
        float cerca = float.MaxValue;
        for (int i=0; i<ruta.puntos.Length; i++)
        {
            float d = Vector3.ProjectOnPlane(ruta.puntos[i]-raiz.position,Vector3.up).sqrMagnitude;
            if (d < cerca) (cerca,auto.s) = (d,i*ruta.paso);
        }
        float falta = float.MaxValue;
        for (int i=0; i<ruta.cruces.Count; i++)
        {
            float d = Mathf.Repeat(ruta.cruces[i].sale+auto.largo-auto.s,ruta.largo);
            if (d < falta) (falta,auto.sigue) = (d,i);
        }
        autos.Add(auto);
        Colocar(auto);
        if (vidrio) Encender(auto,medida.z);
    }

    // Focos blancos y rojos: halos, no luces de verdad.
    void Encender(Auto auto, float alto)
    {
        var focos = new List<(Vector3, Color, float)>();
        for (int lado=-1; lado<2; lado+=2)
        {
            focos.Add((auto.raiz.TransformPoint(lado*auto.ancho*.64f,alto*.45f,auto.largo+.2f),new Color(1,.86f,.62f),1.2f));
            focos.Add((auto.raiz.TransformPoint(lado*auto.ancho*.66f,alto*.45f,-auto.largo-.2f),new Color(1,.07f,.04f),.85f));
        }
        var mesh = ObraMission.GlowMesh(auto.raiz,focos,.8f);
        luces.Add(mesh);
        var halo = new GameObject("Focos",typeof(MeshFilter),typeof(MeshRenderer));
        halo.transform.SetParent(auto.raiz,false);
        halo.GetComponent<MeshFilter>().sharedMesh = mesh;
        var renderer = halo.GetComponent<MeshRenderer>();
        renderer.sharedMaterial = vidrio;
        renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
    }

    void Update()
    {
        float dt = Time.deltaTime;
        if (dt <= 0) return;
        if (!player) player = FindFirstObjectByType<FPSController>();
        foreach (var auto in autos) Avanzar(auto,dt);
    }

    void Avanzar(Auto auto, float dt)
    {
        var ruta = auto.ruta;
        // Lo que recorre frenando suave y un poco más.
        float vista = auto.v*auto.v/(2*Freno)+8;
        float libre = vista;
        foreach (var otro in autos)
            if (otro != auto && (otro.raiz.position-auto.raiz.position).sqrMagnitude < (vista+16)*(vista+16))
                libre = Mathf.Min(libre,Hueco(auto,otro.raiz.position,otro.raiz.rotation,otro.ancho,otro.largo,vista)-.7f);
        if (ruta.cruces.Count > 0) libre = Mathf.Min(libre,Ceder(auto,vista));
        bool tocado = false;
        if (player) libre = Mathf.Min(libre,Esperar(auto,vista,out tocado));
        libre = Mathf.Max(0,libre);

        float tope = ruta.tope[(int)(auto.s/ruta.paso)%ruta.tope.Length];
        float quiere = tocado ? 0 : Mathf.Min(tope,Mathf.Sqrt(2*Freno*libre));
        // Si algo aparece encima, frena lo que haga falta.
        float cambio = quiere > auto.v ? Arranque : tocado ? Frenazo : Mathf.Clamp(auto.v*auto.v/(2*Mathf.Max(libre,.01f)),Freno*1.4f,Frenazo);
        float antes = auto.v;
        auto.v = Mathf.MoveTowards(antes,quiere,cambio*dt);
        auto.cabeceo = Mathf.Lerp(auto.cabeceo,Mathf.Clamp((antes-auto.v)/dt*.12f,-.5f,.9f),1-Mathf.Exp(-6*dt));
        if (auto.v <= 0 && auto.cabeceo < .01f && auto.cabeceo > -.01f) return;
        auto.s = Mathf.Repeat(auto.s+Mathf.Min(auto.v*dt,libre),ruta.largo);
        Colocar(auto);
    }

    // Los dos ejes van sobre el camino; el cuerpo queda entre ellos, también en las curvas y en los puentes.
    void Colocar(Auto auto)
    {
        Vector3 delante = auto.ruta.En(auto.s+Ejes), detras = auto.ruta.En(auto.s-Ejes);
        auto.raiz.SetPositionAndRotation((delante+detras)*.5f,Quaternion.LookRotation(delante-detras)*Quaternion.Euler(auto.cabeceo,0,0));
    }

    // Metros que puede avanzar por su camino antes de topar con algo de ese medio ancho y medio largo.
    static float Hueco(Auto auto, Vector3 centro, Quaternion giro, float ancho, float largo, float vista)
    {
        float margen = auto.ancho+.35f;
        giro = Quaternion.Inverse(giro);
        bool Topa(float d)
        {
            var p = giro*(auto.ruta.En(auto.s+auto.largo+d)-centro);
            return Mathf.Abs(p.x) < ancho+margen && Mathf.Abs(p.z) < largo+margen;
        }
        for (float d=0; d<vista; d++)
        {
            if (!Topa(d)) continue;
            if (d == 0) return 0;
            float bien = d-1, mal = d;
            for (int i=0; i<6; i++)
                if (Topa((bien+mal)*.5f)) mal = (bien+mal)*.5f; else bien = (bien+mal)*.5f;
            return bien;
        }
        return float.MaxValue;
    }

    // Metros libres hasta el jugador. Tocado: está pegado al auto o encima.
    float Esperar(Auto auto, float vista, out bool tocado)
    {
        var pos = player.transform.position;
        var p = auto.raiz.InverseTransformPoint(pos);
        // Quien cruza por la pasarela no molesta.
        bool cerca = p.y > -2 && p.y < 8 && p.sqrMagnitude < (vista+16)*(vista+16);
        tocado = cerca && Mathf.Abs(p.x) < auto.ancho+1.1f && Mathf.Abs(p.z) < auto.largo+1.1f;
        return cerca ? Hueco(auto,pos,Quaternion.identity,.8f,.8f,vista)-1.2f : float.MaxValue;
    }

    // Metros hasta la línea de detención. Para entrar necesita verde y que no quede nadie de la otra calle adentro;
    // el cruce se aparta justo antes del punto en que ya no alcanzaría a frenar.
    float Ceder(Auto auto, float vista)
    {
        var cruce = auto.Cruce;
        float linea = auto.ruta.Hasta(auto.s+auto.largo,cruce.entra);
        if (auto.dentro)
        {
            bool salio = auto.ruta.Hasta(auto.s-auto.largo,cruce.sale) < 0;
            if (salio) auto.sigue = (auto.sigue+1)%auto.ruta.cruces.Count;
            // Si algo lo detuvo antes de la línea, suelta el cruce y lo vuelve a pedir.
            auto.dentro = !salio && (linea <= 0 || auto.v > .1f);
            return float.MaxValue;
        }
        if (linea > vista) return float.MaxValue;
        bool puede = cruce.cruce < cruces.childCount ? semaforos.Verde(cruce.esteOeste) && !Ocupado(cruce.cruce,cruce.esteOeste) :
            !player || !Dentro(cruce.cruce,player.transform.position);
        if (!puede) return linea;
        auto.dentro = linea < auto.v*auto.v/(2*Freno)+1.5f;
        return float.MaxValue;
    }

    bool Ocupado(int cruce, bool esteOeste)
    {
        foreach (var otro in autos)
            if (otro.dentro && otro.Cruce.cruce == cruce && otro.Cruce.esteOeste != esteOeste) return true;
        return false;
    }

    // El camino visto desde arriba: rectas entre los puntos y curvas en las esquinas.
    List<Vector3> Trazo(Transform puntos)
    {
        var camino = new List<Vector3>();
        int n = puntos.childCount;
        for (int i=0; i<n; i++)
        {
            Vector3 b = puntos.GetChild(i).position, antes = puntos.GetChild((i+n-1)%n).position-b, luego = puntos.GetChild((i+1)%n).position-b;
            Vector3 u = antes.normalized, w = luego.normalized;
            float medio = Vector3.Angle(u,w)*.5f*Mathf.Deg2Rad;
            float corte = Mathf.Min(radio/Mathf.Tan(medio),.48f*Mathf.Min(antes.magnitude,luego.magnitude));
            var centro = b+(u+w).normalized*(corte/Mathf.Cos(medio));
            for (int k=0; k<=16; k++) camino.Add(centro+Vector3.Slerp(b+u*corte-centro,b+w*corte-centro,k/16f));
        }
        return camino;
    }

    Ruta Medir(List<Vector3> camino)
    {
        var ruta = new Ruta();
        for (int i=0; i<camino.Count; i++) ruta.largo += Vector3.Distance(camino[i],camino[(i+1)%camino.Count]);
        int n = Mathf.RoundToInt(ruta.largo);
        ruta.paso = ruta.largo/n;
        ruta.puntos = new Vector3[n];
        ruta.tope = new float[n];
        float suelo = camino[0].y, hecho = 0;
        for (int i=0, k=0; i<n; i++)
        {
            float tramo;
            while (hecho+(tramo = Vector3.Distance(camino[k],camino[(k+1)%camino.Count])) < i*ruta.paso) { hecho += tramo; k++; }
            var p = Vector3.Lerp(camino[k],camino[(k+1)%camino.Count],(i*ruta.paso-hecho)/Mathf.Max(tramo,.001f));
            // Se mide desde apenas más arriba que el metro anterior: sube los puentes sin confundirse con pasarelas ni con los autos.
            p.y = suelo+1.2f;
            if (Physics.Raycast(p,Vector3.down,out var piso,4,1 | 1<<3 | 1<<8,QueryTriggerInteraction.Ignore)) suelo = piso.point.y;
            p.y = suelo;
            ruta.puntos[i] = p;
        }
        for (int i=0; i<n; i++)
        {
            Vector3 a = ruta.puntos[(i+n-3)%n], b = ruta.puntos[i], c = ruta.puntos[(i+3)%n];
            a.y = b.y = c.y = 0;
            float giro = Vector3.Angle(b-a,c-b)*Mathf.Deg2Rad;
            ruta.tope[i] = Mathf.Min(velocidad,Mathf.Sqrt(3.6f*3*ruta.paso/Mathf.Max(giro,.001f)));
        }
        // Hacia atrás dos vueltas, para que venga frenando desde antes de la esquina.
        for (int i=2*n; i>0; i--)
            ruta.tope[(i-1)%n] = Mathf.Min(ruta.tope[(i-1)%n],Mathf.Sqrt(ruta.tope[i%n]*ruta.tope[i%n]+2*Freno*.7f*ruta.paso));
        for (int c=0; c<cruces.childCount+pasos.childCount; c++)
            for (int i=0; i<n; i++)
            {
                if (Dentro(c,ruta.puntos[(i+n-1)%n]) || !Dentro(c,ruta.puntos[i])) continue;
                int fin = i;
                while (Dentro(c,ruta.puntos[fin%n])) fin++;
                var rumbo = ruta.puntos[i]-ruta.puntos[(i+n-1)%n];
                ruta.cruces.Add((c,(i-1)*ruta.paso,fin*ruta.paso,Mathf.Abs(rumbo.x) > Mathf.Abs(rumbo.z)));
            }
        ruta.cruces.Sort((a,b) => a.entra.CompareTo(b.entra));
        return ruta;
    }

    bool Dentro(int cruce, Vector3 p)
    {
        var t = cruce < cruces.childCount ? cruces.GetChild(cruce) : pasos.GetChild(cruce-cruces.childCount);
        var d = p-t.position;
        return Mathf.Abs(d.x) < t.localScale.x*.5f && Mathf.Abs(d.z) < t.localScale.z*.5f;
    }

#if UNITY_EDITOR
    // Con cualquier parte del tránsito seleccionada se ven las rutas, sus puntos y los cruces.
    void OnDrawGizmos()
    {
        var elegido = UnityEditor.Selection.activeTransform;
        if (!elegido || !elegido.IsChildOf(transform) || !rutas || !cruces || !pasos) return;
        Gizmos.color = Color.white;
        foreach (var grupo in new[] { cruces, pasos })
            foreach (Transform t in grupo) Gizmos.DrawWireCube(t.position+Vector3.up,new Vector3(t.localScale.x,1,t.localScale.z));
        for (int r=0; r<rutas.childCount; r++)
        {
            Gizmos.color = Color.HSVToRGB((float)r/rutas.childCount,.8f,1);
            var puntos = rutas.GetChild(r).Find("Puntos");
            if (!puntos || puntos.childCount < 3) continue;
            foreach (Transform p in puntos) Gizmos.DrawSphere(p.position+Vector3.up,1.2f);
            var camino = Trazo(puntos);
            for (int i=0; i<camino.Count; i++)
            {
                Vector3 a = camino[i]+Vector3.up, b = camino[(i+1)%camino.Count]+Vector3.up, medio = (a+b)*.5f, rumbo = (b-a).normalized;
                Gizmos.DrawLine(a,b);
                if ((b-a).sqrMagnitude < 400) continue;
                // Flecha del sentido en cada recta larga.
                Gizmos.DrawLine(medio,medio+Quaternion.Euler(0,150,0)*rumbo*4);
                Gizmos.DrawLine(medio,medio+Quaternion.Euler(0,-150,0)*rumbo*4);
            }
        }
    }
#endif
}
