using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Pose = ObraActor.Pose;

// Cierre del tutorial: Feña y Toño invitan a Maikol, él mira la ciudad desde la baranda y todo se va a negro.
internal sealed partial class ObraSequence
{
    [System.Serializable]
    public sealed class Invitacion
    {
        [Tooltip("En el piso de la pasarela del último cartel, al centro del panel y mirando hacia la calle.")]
        public Transform escenario;
        public Transform fena;
        [Tooltip("A dónde vuelan los orbes: cada punto va pegado a un muro, con el eje azul hacia afuera.")]
        public Transform[] orbes = new Transform[0];
        [Tooltip("Por dónde pasa la cámara en el paneo, en orden. También manda hacia dónde mira.")]
        public Parada[] paneo = new Parada[0];
    }

    [System.Serializable]
    public struct Parada
    {
        public Transform punto;
        [Tooltip("Segundos desde que empieza el paneo.")]
        public float segundo;
    }

    const float SitCut = 24.4f, PanCut = 28.6f, InviteFade = 43.6f, InviteSeconds = 45.8f;
    // Baranda: altura del pasamanos y distancia al panel.
    const float RailTop = 2.22f, RailOut = 3.38f;
    static readonly (float at, string who, string says)[] Talking =
    {
        (2.5f,"<color=#FF6B5E>FEÑA</color>   ","¡Maikol! Te veníamos siguiendo."),
        (5.2f,"<color=#6FB7FF>TOÑO</color>   ","Desde la obra. Vimos cada pieza que dejaste."),
        (8.3f,"<color=#FF6B5E>FEÑA</color>   ","Y estos tres, en una sola noche. Quedamos locos."),
        (11.5f,"<color=#6FB7FF>TOÑO</color>   ","Esa mano no se ve todos los días."),
        (14.2f,"<color=#FF6B5E>FEÑA</color>   ","Hay una reunión. Va la gente que más sabe de graffiti en la ciudad."),
        (17.8f,"<color=#6FB7FF>TOÑO</color>   ","Y las crews más famosas. Te las presentamos."),
        (20.6f,"<color=#FF6B5E>FEÑA</color>   ","¿Vienes con nosotros?"),
        (22.5f,"<color=#6DFFCD>MAIKOL</color>   ","Vamos."),
        (24,"","")
    };
    Invitacion invite;
    ObraActor maikol, fena, tono;
    RastroCiudad orbs;
    FarolesNocturnos lamps;
    float lampReach;
    Light moon;
    public bool ShowsCity => ending == 6 && time > PanCut;

    public void ShowInvitation(Invitacion where, Transform lector)
    {
        if (Playing) return;
        if (!screen) BuildOverlay();
        invite = where;
        ending = 6;
        official = paused = secondShot = false;
        LockShot();
        dialogue = Label(screen,0,-486,1550,76,print,39,Color.white);
        dialogue.fontStyle = FontStyles.Bold;
        dialogue.outlineWidth = .25f;
        dialogue.outlineColor = Color.black;
        dialogue.text = "";
        shutter.transform.SetAsLastSibling();
        bgm = GameObject.Find("Audio Source")?.GetComponent<AudioSource>();
        if (bgm) oldVolume = bgm.volume;

        // x a lo largo de la pasarela, z hacia la calle.
        stage = new GameObject("Invitación en la azotea").transform;
        stage.SetPositionAndRotation(where.escenario.position,where.escenario.rotation);
        maikol = new ObraActor("Maikol",player.animator,stage);
        foreach (var skin in maikol.animator.GetComponentsInChildren<Renderer>(true)) skin.enabled = true;
        fena = new ObraActor("Feña",where.fena.GetComponentInChildren<Animator>(true),stage);
        tono = new ObraActor("Toño",lector.GetComponentInChildren<Animator>(true),stage);
        tono.Remove("Diario");
        // En la película actúa el doble: el jugador de verdad espera sin verse.
        foreach (var skin in player.GetComponentsInChildren<Renderer>(true)) skin.forceRenderingOff = true;
        Lamp(new Vector3(1.5f,5.2f,6),new Color(1,.86f,.7f),95);
        Lamp(new Vector3(-4.5f,4.6f,4.4f),new Color(.55f,.75f,1),60);
        Act();
    }

    void Lamp(Vector3 at, Color color, float power)
    {
        var lamp = new GameObject("Luz de la película").AddComponent<Light>();
        lamp.transform.SetParent(stage,false);
        lamp.transform.localPosition = at;
        lamp.type = LightType.Point;
        lamp.range = 13;
        lamp.color = color;
        lamp.intensity = power;
    }

    float InviteBlack() => Mathf.Max(1-Ease((time-.1f)/.5f),Ease((time-InviteFade)/1.8f),
        // Un parpadeo entre la charla y la baranda: pasó un rato.
        1-Ease((Mathf.Abs(time-SitCut)-.12f)/.45f));

    void InviteShot()
    {
        if (bgm) bgm.volume = oldVolume*(1-.6f*Ease(time/1.5f)+.6f*Ease((time-SitCut)/2))*(1-Ease((time-InviteFade)/2));
        string line = "";
        foreach (var (at, who, says) in Talking) if (time >= at) line = who+says;
        dialogue.text = line;
        Act();
        void Film(Vector3 from, Vector3 to, Vector3 look, float lens, float start, float end) =>
            Shot(Vector3.Lerp(On(from.x,from.y,from.z),On(to.x,to.y,to.z),Part(time,start,end)*motion),On(look.x,look.y,look.z),lens,0);
        if (time < 4.2f) Film(new(7.2f,4.4f,7.6f),new(6,4,7),new(-1.3f,2,1.4f),42,0,4.2f);
        else if (time < 8.3f) Film(new(2.5f,3,2.9f),new(2.2f,2.9f,2.8f),new(-1.8f,2.35f,1.7f),40,4.2f,8.3f);
        else if (time < 11.5f) Film(new(4.1f,3.7f,7),new(3.5f,3.5f,6.6f),new(-.5f,2.5f,1),42,8.3f,11.5f);
        else if (time < 14.2f) Film(new(-2.5f,2.8f,1.75f),new(-2.2f,2.75f,1.75f),new(.7f,2.35f,1.7f),38,11.5f,14.2f);
        else if (time < 20.6f) Film(new(2,2.85f,2.9f),new(1.5f,2.75f,2.75f),new(-1.8f,2.4f,1.75f),37,14.2f,20.6f);
        else if (time < SitCut) Film(new(3.1f,3.1f,6.3f),new(2.6f,2.95f,5.7f),new(-.55f,2.1f,1.5f),42,20.6f,SitCut);
        else if (time < PanCut) Film(new(5.9f,3.5f,7.9f),new(5.1f,3.3f,7.1f),new(2.4f,2.75f,3.3f),38,SitCut,PanCut);
        else CityShot();
    }

    // Luna suave, sólo en las tomas de la ciudad: sin ella los edificios se pierden en la noche.
    void MoonLight(Transform parent, float yaw)
    {
        moon = new GameObject("Luna de la película").AddComponent<Light>();
        moon.transform.SetParent(parent,false);
        moon.transform.rotation = Quaternion.Euler(38,yaw,0);
        moon.type = LightType.Directional;
        moon.color = new Color(.62f,.72f,1);
        moon.shadows = LightShadows.None;
    }

    // De la espalda de Maikol cruza rápido el Mapocho y se queda al otro lado, mientras los orbes lo van marcando.
    void CityShot()
    {
        if (orbs == null)
        {
            orbs = new RastroCiudad(On(2.4f,RailTop+.9f,RailOut+.6f),invite.orbes,InviteFade-PanCut-3);
            lamps = Object.FindFirstObjectByType<FarolesNocturnos>();
            if (lamps) { lampReach = lamps.Alcance; lamps.Alcance = 330; }
            MoonLight(stage,250);
        }
        float t = time-PanCut;
        moon.intensity = .9f*Ease(t/3);
        var stops = invite.paneo;
        int i = 0;
        while (i < stops.Length-2 && t > stops[i+1].segundo) i++;
        // Curva continua por las paradas, aunque unas duren más que otras. Posición y mirada siguen la misma.
        float span = stops[i+1].segundo-stops[i].segundo, k = Mathf.Clamp01((t-stops[i].segundo)/span), k2 = k*k, k3 = k2*k;
        Vector3 Curve(System.Func<Transform,Vector3> of)
        {
            Vector3 Slope(int n)
            {
                int p = Mathf.Max(n-1,0), q = Mathf.Min(n+1,stops.Length-1);
                if (n == 0) return Vector3.zero;
                // Junto a un tramo lento, el rápido no puede tirar tanto que la cámara retroceda.
                float limit = float.MaxValue;
                for (int j = p; j < q; j++) limit = Mathf.Min(limit,2*(of(stops[j+1].punto)-of(stops[j].punto)).magnitude/(stops[j+1].segundo-stops[j].segundo));
                return Vector3.ClampMagnitude((of(stops[q].punto)-of(stops[p].punto))/(stops[q].segundo-stops[p].segundo),limit);
            }
            return (2*k3-3*k2+1)*of(stops[i].punto)+(k3-2*k2+k)*span*Slope(i)+(3*k2-2*k3)*of(stops[i+1].punto)+(k3-k2)*span*Slope(i+1);
        }
        camera.transform.SetPositionAndRotation(Curve(p => p.position),Quaternion.LookRotation(Curve(p => p.forward)));
        camera.fieldOfView = 58;
        orbs.Draw(camera,time-PanCut-.5f);
    }

    // Todo depende sólo del reloj de la película: se puede pausar o saltar.
    void Act()
    {
        float t = time;
        bool sitting = t >= SitCut;
        fena.Show(!sitting);
        tono.Show(!sitting);
        if (sitting) { Sit(t); return; }
        Arrive(fena,t,0,new(-7,1.2f),new(-1.15f,1.05f),98);
        Arrive(tono,t,.55f,new(-7.3f,2.2f),new(-1.75f,2.5f),108);
        // Mira su pieza hasta que lo llaman.
        maikol.Place(On(.65f,0,1.7f),Yaw(Mathf.Lerp(188,262,Ease(Part(t,2.7f,3.5f)))));
        maikol.Walk(0);
        // Asiente cuando le hablan de su mano y cuando acepta.
        maikol.Lean(2,9*Mathf.Sin(Mathf.PI*2*Part(t,12.6f,13.8f))+9*Mathf.Sin(Mathf.PI*2*Part(t,22.5f,23.3f)));

        Gesture(fena,t,2.6f,5,new(.45f,1.75f,.75f));
        Gesture(fena,t,8.5f,11.2f,new(.95f,2.5f,.35f));
        Gesture(fena,t,14.4f,17.5f,new(.5f,1.7f,.8f));
        Gesture(tono,t,5.4f,8.1f,new(-.6f,1.8f,.7f));
        Gesture(tono,t,11.7f,14,new(-.4f,1.65f,.8f));
        Gesture(tono,t,18,20.4f,new(-.75f,2.05f,.55f));
        // Choque de puños.
        float bump = Ease(Part(t,22.5f,23))*(1-Ease(Part(t,23.6f,24)));
        if (bump > 0)
        {
            var middle = On(-.25f,1.72f,1.36f);
            fena.GrabRight(Vector3.Lerp(fena.RightHand.position,middle-stage.right*.07f,bump));
            maikol.GrabRight(Vector3.Lerp(maikol.RightHand.position,middle+stage.right*.07f,bump));
        }
    }

    void Arrive(ObraActor actor, float t, float wait, Vector2 from, Vector2 to, float yaw)
    {
        const float pace = 2;
        float length = Vector2.Distance(from,to), walked = Mathf.Clamp(pace*(t-wait),0,length);
        var spot = Vector2.Lerp(from,to,walked/length);
        float arrived = Ease(Part(t,wait+length/pace-.2f,wait+length/pace+.4f));
        var way = to-from;
        actor.Place(On(spot.x,0,spot.y),Yaw(Mathf.Lerp(Mathf.Atan2(way.x,way.y)*Mathf.Rad2Deg,yaw,arrived)));
        actor.Walk(walked < length ? pace : 0);
        actor.Lean(3*arrived,0);
    }

    // Una mano acompaña lo que dice: la del lado del punto, que va en metros desde sus pies.
    static void Gesture(ObraActor actor, float t, float from, float to, Vector3 hand)
    {
        float weight = Ease(Part(t,from,from+.45f))*(1-Ease(Part(t,to-.5f,to)));
        if (weight <= 0) return;
        hand += new Vector3(.07f*Mathf.Sin(t*3.1f),.09f*Mathf.Sin(t*4.7f),.05f*Mathf.Sin(t*3.9f));
        var point = actor.Root.TransformPoint(hand);
        if (hand.x < 0) actor.GrabLeft(Vector3.Lerp(actor.LeftHand.position,point,weight));
        else actor.GrabRight(Vector3.Lerp(actor.RightHand.position,point,weight));
    }

    void Sit(float t)
    {
        maikol.Place(On(2.4f,0,RailOut),Yaw(0));
        float swing = Mathf.Sin(t*1.7f), breath = Mathf.Sin(t*1.3f);
        maikol.Take(new Pose { hips = new(0,RailTop+.17f,-.02f), bend = 14+breath, nod = -4+2*breath, twist = 5*Mathf.Sin(t*.6f),
            left = new(-.46f,RailTop+.1f,-.02f), right = new(.46f,RailTop+.1f,-.02f),
            leftFoot = new(-.2f,RailTop-.42f,.52f+.1f*swing), rightFoot = new(.2f,RailTop-.42f,.52f-.1f*swing) });
    }

    // Queda en negro hasta que se cambie de escena.
    void FinishInvitation()
    {
        // Al salir de la escena la pantalla puede haberse ido antes.
        if (shutter) shutter.color = Color.black;
        if (dialogue) dialogue.text = "";
        if (bgm) bgm.volume = 0;
        if (lamps) lamps.Alcance = lampReach;
        lamps = null;
        if (stage) stage.gameObject.SetActive(false);
        orbs?.Dispose();
        orbs = null;
    }
}
