using System.Collections.Generic;
using TMPro;
using UnityEngine;
using Pose = ObraActor.Pose;

// Desde el techo del auto rojo: Ciudad Clara sorprende a un grafitero de otra crew, lo reduce y se lo lleva.
internal sealed partial class ObraSequence
{
    // Lo que la escena pone para esta película.
    [System.Serializable]
    public sealed class Arresto
    {
        [Tooltip("En el muro sin ladrillos, al centro de la pieza y mirando hacia el callejón.")]
        public Transform muro;
        [Tooltip("Sobre el maletero del auto azul.")]
        public Transform maletero;
        [Tooltip("Se copian para el otro grafitero.")]
        public Transform lata, mochila;
        public AudioClip golpeLata;
        [Tooltip("Qué graffiti del blackbook está pintando.")]
        [Min(0)] public int graffiti = 3;
    }

    const float ArrestSeconds = 20.4f;
    const float Wide = 2.9f, Alert = 5.8f, Impact = 7.2f, Throw = 8.4f, Pin = 9.7f, March = 13, Trunk = 16.6f, Witness = 18.6f;
    static readonly Vector3[] CanRest = { new(1.9f,.1f,1.7f), new(2,.1f,4.7f), new(2.7f,.1f,3.4f), new(1.5f,.1f,5.4f) };
    Arresto scene;
    Transform stage, pack;
    ObraActor writer, grabber, looter;
    readonly List<Transform> cans = new();
    readonly ObraReflector[] torches = new ObraReflector[2];
    QuickGraffitiPiece piece;
    AudioClip thud, whistle;
    Vector3 canAxis;
    int beats;
    bool arrested;

    public void ShowArrest(Arresto where, Transform lector, Material uniform, AudioClip alarm, Material spray, QuickGraffitiEntry[] book)
    {
        if (Playing) return;
        if (!screen) BuildOverlay();
        scene = where;
        whistle = alarm;
        ending = 5;
        official = paused = secondShot = false;
        beats = 0;
        LockShot();
        dialogue = Label(screen,0,-486,1550,76,print,39,Color.white);
        dialogue.fontStyle = FontStyles.Bold;
        dialogue.outlineWidth = .25f;
        dialogue.outlineColor = Color.black;
        dialogue.text = "";
        bgm = GameObject.Find("Audio Source")?.GetComponent<AudioSource>();
        if (bgm) oldVolume = bgm.volume;

        // El suelo bajo la pieza es el origen: x hacia el este, z hacia afuera del muro.
        stage = new GameObject("Detención en el callejón").transform;
        var foot = scene.muro.position+scene.muro.forward*2;
        if (Physics.Raycast(foot,Vector3.down,out var floor,9,~0,QueryTriggerInteraction.Ignore)) foot = floor.point;
        stage.SetPositionAndRotation(foot-scene.muro.forward*2,Quaternion.LookRotation(scene.muro.forward));

        writer = new ObraActor("Grafitero de otra crew",lector.GetComponentInChildren<Animator>(true),stage);
        writer.Remove("Diario");
        writer.Dye("Lucho",new Color(1,.66f,.1f));
        writer.Dye("PANTALON",new Color(.34f,.3f,.27f));
        writer.Paint("casco",Finish(new Color32(196,44,38,255)));
        grabber = Agent("Ciudad Clara 1",uniform);
        looter = Agent("Ciudad Clara 2",uniform);
        for (int i = 0; i < torches.Length; i++) torches[i] = new ObraReflector(stage);

        pack = Object.Instantiate(scene.mochila,stage);
        foreach (var part in pack.GetComponentsInChildren<Transform>(true))
            if (part && (part.name.StartsWith("Modelo") || part.name.StartsWith("Spray"))) Object.Destroy(part.gameObject);
        foreach (var solid in pack.GetComponentsInChildren<Collider>(true)) Object.Destroy(solid);
        pack.localScale = scene.mochila.lossyScale*.62f;
        // Más clara que la de Maikol: de noche una mochila negra no se ve.
        var canvas = Finish(new Color32(176,72,52,255));
        foreach (var part in pack.GetComponentsInChildren<MeshRenderer>(true))
            part.sharedMaterials = System.Array.ConvertAll(part.sharedMaterials,_ => canvas);
        pack.gameObject.SetActive(true);
        for (int i = 0; i < CanRest.Length; i++)
        {
            var can = Object.Instantiate(scene.lata,stage);
            can.name = "Lata del callejón";
            can.localScale = scene.lata.lossyScale;
            can.gameObject.SetActive(i == 0);
            foreach (var solid in can.GetComponentsInChildren<Collider>(true)) Object.Destroy(solid);
            cans.Add(can);
        }
        // El eje largo del modelo, para que ruede acostada.
        var tin = scene.lata.GetComponentInChildren<MeshFilter>(true);
        var size = Vector3.Scale(tin.sharedMesh.bounds.size,tin.transform.lossyScale);
        canAxis = Mathf.Abs(size.x) > Mathf.Max(Mathf.Abs(size.y),Mathf.Abs(size.z)) ? Vector3.right : Mathf.Abs(size.y) > Mathf.Abs(size.z) ? Vector3.up : Vector3.forward;
        canAxis = scene.lata.InverseTransformDirection(tin.transform.TransformDirection(canAxis));

        if (book != null && book.Length > 0 && Physics.Raycast(scene.muro.position+scene.muro.forward,-scene.muro.forward,out var wallHit,3,~0,QueryTriggerInteraction.Ignore))
        {
            var entry = book[Mathf.Min(scene.graffiti,book.Length-1)];
            piece = new GameObject("Pieza inconclusa").AddComponent<QuickGraffitiPiece>();
            piece.Initialize(entry,spray,wallHit,false,Mathf.Min(5.2f/entry.Size.x,3.1f/entry.Size.y));
            piece.Advance(entry.paintSeconds*.52f);
        }
        thud = MakeThud();
        Perform();
    }

    ObraActor Agent(string name, Material uniform)
    {
        var agent = new ObraActor(name,model.GetComponentInChildren<Animator>(true),stage);
        ObraGuardia.Dress(agent.animator,uniform);
        agent.Show(false);
        return agent;
    }

    Vector3 On(float x, float y, float z) => stage.TransformPoint(x,y,z);
    static float Part(float t, float from, float to) => Mathf.Clamp01((t-from)/(to-from));

    void ArrestShot()
    {
        if (bgm) bgm.volume = oldVolume*(1-.7f*Ease(time/1.5f)+.7f*Ease((time-Witness)/1.6f));
        Perform();
        Sounds();
        dialogue.text = time > Wide+.3f && time < Alert-.2f ? "Un grafitero de otra crew." :
            time > Alert && time < Impact ? "<color=#6FB7FF>CIUDAD CLARA</color>   ¡Quieto! ¡Suelta la lata!" :
            time > Pin && time < 11.3f ? "<color=#FFB43A>GRAFITERO</color>   ¡Suéltenme! ¡No hice nada!" :
            time > 11.4f && time < March ? "<color=#6FB7FF>CIUDAD CLARA</color>   Este muro ya tiene dueño." :
            time > March+.3f && time < Trunk-.3f ? "<color=#6FB7FF>CIUDAD CLARA</color>   Al auto. Camina." : "";

        float shake = motion*.09f*Mathf.Max(0,1-Mathf.Abs(time-9.15f)/.28f);
        var jolt = new Vector3(Mathf.Sin(time*91),Mathf.Sin(time*77),0)*shake;
        void Film(Vector3 from, Vector3 to, Vector3 look, float lens, float u) => Shot(Vector3.Lerp(from,to,u*motion)+jolt,look+jolt,lens,0);
        if (time < Wide)
        {
            // Del jugador, por encima del muro de ladrillo.
            float u = Ease(time/Wide);
            var top = On(1.8f,10.6f,17);
            var eye = Vector3.Lerp(Vector3.Lerp(initialPosition,top,u),Vector3.Lerp(top,On(2.8f,6.8f,9.6f),u),u);
            camera.transform.SetPositionAndRotation(eye,Quaternion.Slerp(initialRotation,Quaternion.LookRotation(On(.2f,1.7f,.6f)-eye),Ease(time/1.1f)));
            camera.fieldOfView = Mathf.Lerp(initialFov,40,u);
        }
        else if (time < Alert) Film(On(4.3f,1.7f,3.6f),On(3.5f,1.9f,3.3f),On(.1f,2.1f,.2f),46,Part(time,Wide,Alert));
        else if (time < Impact) Film(On(-9.5f,2.5f,6.6f),On(-8.3f,2.3f,6.1f),On(-.4f,1.6f,1.2f),44,Part(time,Alert,Impact));
        else if (time < Throw) Film(On(4.1f,2.1f,3.7f),On(3.6f,2,3.5f),On(.4f,1.7f,.9f),42,Part(time,Impact,Throw));
        else if (time < Pin) Film(On(4.4f,.6f,5.4f),On(4.2f,.55f,5.2f),On(.5f,1,2.3f),48,Part(time,Throw,Pin));
        else if (time < March) Film(On(5.4f,1.9f,3.9f),On(4.7f,1.6f,3.7f),On(.4f,1,3.1f),48,Part(time,Pin,March));
        else if (time < Trunk) Film(On(3.6f,.75f,3.1f),On(3.2f,.8f,3.2f),On(-7,1.6f,5),40,Part(time,March,Trunk));
        else if (time < Witness)
        {
            var car = scene.maletero.position;
            Film(car+stage.TransformVector(3.9f,1.3f,-5.4f),car+stage.TransformVector(3.3f,1.1f,-5),car+Vector3.up*.1f+stage.right*.9f,42,Part(time,Trunk,Witness));
        }
        else
        {
            // Lo vio todo desde el techo. La cámara vuelve a su espalda.
            var face = player.transform.position+Vector3.up*.75f;
            float home = Ease((time-Witness-1.05f)/.75f);
            if (time < Witness+1.05f) Film(On(1.6f,6.9f,11.4f),On(1.4f,6.8f,11.9f),face,34,Part(time,Witness,Witness+1.05f));
            else
            {
                var back = Vector3.Lerp(On(3.5f,8.6f,15),initialPosition,home);
                camera.transform.SetPositionAndRotation(back,Quaternion.Slerp(Quaternion.LookRotation(face-back),initialRotation,home));
                camera.fieldOfView = Mathf.Lerp(44,initialFov,home);
            }
        }
    }

    // Todo depende sólo del reloj de la película: se puede pausar, saltar o repetir.
    void Perform()
    {
        float t = time;
        Writer(t);
        Grabber(t);
        Looter(t);
        // El primero lo agarra: sus manos van donde están los hombros o las muñecas del otro.
        if (t > Impact+.25f && t < 8.95f) { grabber.GrabLeft(writer.LeftShoulder.position); grabber.GrabRight(writer.RightShoulder.position); }
        else if (t > 9.75f && t < March) { grabber.GrabLeft(writer.LeftHand.position); grabber.GrabRight(writer.RightHand.position); }
        Props(t);
        for (int i = 0; i < torches.Length; i++)
        {
            // El primero apaga al llegar: necesita las dos manos.
            if (t < Alert || t > (i == 0 ? Impact : March)) { torches[i].Hide(); continue; }
            var from = (i == 0 ? grabber : looter).RightHand.position;
            if (t > 9.6f) { torches[i].Hide(); continue; }
            torches[i].Illuminate(from,writer.Root.position+Vector3.up*.05f,0,1.5f,1.6f);
        }
    }

    void Writer(float t)
    {
        var stand = Pose.Stand;
        var up = stand; up.left = new(-.42f,2.05f,.4f); up.right = new(.42f,2.05f,.4f); up.bend = -6;
        if (t < Alert+.55f)
        {
            // De cara al muro: la mano sigue la pasada de la lata.
            writer.Place(On(.35f,0,1.05f),Yaw(180));
            var paint = stand;
            float sway = Mathf.Sin(t*2.1f);
            paint.hips += new Vector3(.06f*sway,-.05f+.02f*Mathf.Sin(t*3.3f),0);
            paint.bend = 7; paint.twist = 9*sway; paint.nod = -8;
            paint.leftFoot.z = -.14f; paint.rightFoot.z = .16f;
            paint.right = new(.34f,1.36f,.12f);
            writer.Take(paint);
            var nozzle = piece ? piece.SweepWorldPoint() : On(0,2.2f,0);
            var reach = stage.InverseTransformPoint(nozzle);
            writer.GrabLeft(On(Mathf.Clamp(reach.x,.1f,1.25f),Mathf.Clamp(reach.y,1.75f,2.75f),.52f));
        }
        else if (t < Impact+.2f)
        {
            // Lo encandilan: se da vuelta con las manos en alto.
            float u = Part(t,Alert+.55f,Alert+1);
            writer.Place(On(.35f,0,1.05f),Yaw(Mathf.Lerp(180,292,Ease(u))));
            writer.Take(Pose.Lerp(stand,up,u));
        }
        else if (t < Throw)
        {
            // Contra el muro.
            float u = Part(t,Impact+.2f,Impact+.5f);
            var pressed = up; pressed.left = new(-.5f,2.2f,.42f); pressed.right = new(.5f,2,.42f); pressed.bend = 10; pressed.nod = -24; pressed.hips.z = .12f;
            pressed.hips.y -= .05f+.03f*Mathf.Sin(t*19); pressed.twist = 7*Mathf.Sin(t*13)*u;
            writer.Place(On(Mathf.Lerp(.35f,.8f,Ease(u)),0,Mathf.Lerp(1.05f,.72f,Ease(u))),Yaw(Mathf.Lerp(292,180,Ease(u))));
            writer.Take(Pose.Lerp(up,pressed,u));
        }
        else if (t < March)
        {
            // Giro, vuelo corto y caída de boca hacia el callejón.
            float spin = Ease(Part(t,Throw,8.85f)), fall = Part(t,8.6f,9.15f);
            writer.Place(On(Mathf.Lerp(.8f,.6f,spin),0,Mathf.Lerp(.72f,2,spin)),Yaw(Mathf.Lerp(180,14,spin)));
            var thrown = stand; thrown.bend = 34; thrown.hips = new(0,1.18f,.15f); thrown.left = new(-.6f,1.75f,.7f); thrown.right = new(.55f,1.95f,.75f); thrown.rightFoot = new(.2f,.42f,-.5f);
            var down = new Pose { hips = new(0,.3f,.5f), turn = new(86,0,0), bend = -8, nod = -28, left = new(-.62f,.12f,1.45f), right = new(.66f,.12f,1.5f), leftFoot = new(-.2f,.13f,-.52f), rightFoot = new(.26f,.13f,-.48f) };
            var pinned = down; pinned.left = new(-.1f,.62f,.78f); pinned.right = new(.1f,.62f,.78f); pinned.bend = -3; pinned.nod = -18;
            float fight = Mathf.Sin(t*11)*(1-.6f*Part(t,11,12.4f));
            down.hips.y += .14f*Mathf.Sin(Mathf.PI*Part(t,9.15f,9.42f));
            pinned.turn.z = 6*fight; pinned.leftFoot.y += .22f*Mathf.Max(0,fight); pinned.rightFoot.y += .22f*Mathf.Max(0,-fight);
            var pose = fall < 1 ? Pose.Lerp(Pose.Lerp(stand,thrown,Part(t,Throw,8.75f)),down,fall*fall) : Pose.Lerp(down,pinned,Part(t,9.6f,9.95f));
            writer.Take(pose);
        }
        else if (t < Trunk) WalkAway(writer,t,0,-.15f);
        else ToTrunk(writer,t,0,0,true);
    }

    void Grabber(float t)
    {
        grabber.Show(t >= Alert && t < Witness);
        if (t < Alert) return;
        var stand = Pose.Stand;
        if (t < Impact+.1f)
        {
            // Llega corriendo y no frena.
            float u = Part(t,Alert,Impact+.1f);
            grabber.Place(On(Mathf.Lerp(-10.6f,-.05f,u),0,Mathf.Lerp(5,1.75f,u)),Yaw(253));
            grabber.Root.rotation = Quaternion.LookRotation(stage.TransformDirection(10.5f,0,-3.2f));
            grabber.Walk(7.5f);
            grabber.Lean(12,0);
        }
        else if (t < 9.4f)
        {
            float u = Ease(Part(t,Impact+.1f,Impact+.45f)), pull = Ease(Part(t,Throw,8.9f));
            grabber.Place(On(Mathf.Lerp(Mathf.Lerp(-.05f,.95f,u),-.35f,pull),0,Mathf.Lerp(1.75f,1.55f,u)+.55f*pull),Yaw(Mathf.Lerp(Mathf.Lerp(107,180,u),62,pull)));
            var push = stand; push.bend = 16; push.hips = new(0,1.2f,.1f); push.leftFoot = new(-.2f,.24f,.35f); push.rightFoot = new(.2f,.24f,-.42f); push.left = new(-.25f,1.8f,.65f); push.right = new(.25f,1.8f,.65f);
            var heave = push; heave.twist = 38; heave.bend = 30; heave.hips.y = 1.08f; heave.left = new(-.1f,1.2f,.85f); heave.right = new(.5f,1.25f,.75f);
            grabber.Take(Pose.Lerp(push,heave,pull));
        }
        else if (t < March)
        {
            // La rodilla en la espalda.
            float u = Part(t,9.4f,9.8f);
            grabber.Place(On(Mathf.Lerp(-.35f,.02f,Ease(u)),0,Mathf.Lerp(2.1f,2.75f,Ease(u))),Yaw(Mathf.Lerp(62,86,Ease(u))));
            var knee = new Pose { hips = new(0,.93f,-.08f), bend = 42, nod = -14, left = new(-.1f,.8f,.6f), right = new(.15f,.8f,.6f), leftFoot = new(-.3f,.24f,.3f), rightFoot = new(.24f,.2f,-.62f) };
            var bent = stand; bent.bend = 40; bent.hips.y = 1.1f; bent.left = new(-.2f,1,.6f); bent.right = new(.2f,1,.6f);
            grabber.Take(Pose.Lerp(bent,knee,u));
        }
        else if (t < Trunk) { WalkAway(grabber,t,.72f,.25f); grabber.GrabRight(writer.LeftShoulder.position); }
        else { ToTrunk(grabber,t,.2f,.85f,false); grabber.GrabRight(writer.Back.position); }
    }

    void Looter(float t)
    {
        looter.Show(t >= Alert && t < Witness);
        if (t < Alert) return;
        var stand = Pose.Stand;
        if (t < Impact+.35f)
        {
            float u = Part(t,Alert,Impact+.35f);
            looter.Place(On(Mathf.Lerp(-13,-1.9f,u),0,Mathf.Lerp(6.2f,3.3f,u)),0);
            looter.Root.rotation = Quaternion.LookRotation(stage.TransformDirection(11.1f,0,-2.9f));
            looter.Walk(7);
            looter.Lean(10,0);
        }
        else if (t < 9.6f)
        {
            // Alumbra desde un costado.
            looter.Place(On(-1.9f,0,3.3f),Yaw(128));
            var aim = stand; aim.right = new(.2f,1.95f,.62f); aim.left = new(-.3f,1.5f,.35f); aim.bend = 6; aim.leftFoot = new(-.22f,.24f,.25f);
            looter.Take(aim);
        }
        else if (t < March)
        {
            // Rodea, le arranca la mochila y la vacía.
            float walk = Ease(Part(t,9.6f,10.1f));
            looter.Place(On(Mathf.Lerp(-1.9f,.75f,walk),0,Mathf.Lerp(3.3f,4.35f,walk)+.5f*Mathf.Sin(Mathf.PI*walk)),Yaw(Mathf.Lerp(128,186,walk)));
            var stoop = stand; stoop.bend = 58; stoop.hips = new(0,1.08f,-.12f); stoop.left = new(-.16f,.75f,.8f); stoop.right = new(.16f,.75f,.8f); stoop.leftFoot = new(-.24f,.24f,.2f); stoop.rightFoot = new(.24f,.24f,-.2f);
            var shake = stand; shake.left = new(-.2f,1.72f,.62f); shake.right = new(.2f,1.72f,.62f); shake.bend = 8; shake.nod = 16;
            float jerk = Mathf.Sin(t*17)*Part(t,11.05f,11.2f)*(1-Part(t,12.2f,12.4f));
            shake.left.y += .09f*jerk; shake.right.y += .09f*jerk;
            looter.Take(t < 10.55f ? Pose.Lerp(stand,stoop,Part(t,10,10.4f)) : Pose.Lerp(stoop,shake,Part(t,10.6f,11)));
        }
        else if (t < Trunk) { WalkAway(looter,t,-.72f,.3f); looter.GrabLeft(writer.RightShoulder.position); }
        else { ToTrunk(looter,t,-.8f,.35f,false); looter.GrabLeft(writer.RightShoulder.position); }
    }

    // De a tres por el callejón, hacia el auto azul.
    void WalkAway(ObraActor actor, float t, float aside, float behind)
    {
        const float pace = 2.3f;
        actor.Place(On(-1.6f-pace*(t-March)+behind,0,4.4f-aside),Yaw(270));
        actor.Walk(pace);
        Cuff(actor,actor == writer);
    }

    void ToTrunk(ObraActor actor, float t, float aside, float behind, bool prisoner)
    {
        const float pace = 2.2f, arrive = 17.35f;
        float left = Mathf.Max(0,pace*(arrive-t));
        var end = stage.InverseTransformPoint(scene.maletero.position);
        actor.Place(On(end.x+1.2f+left+behind,0,end.z-aside),Yaw(270));
        actor.Walk(left > 0 ? pace : 0);
        Cuff(actor,prisoner);
        // Lo doblan sobre el maletero.
        if (left <= 0) actor.Lean((prisoner ? 58 : 24)*Ease(Part(t,arrive,arrive+.3f)),0);
        if (prisoner) Hands();
    }

    void Cuff(ObraActor actor, bool prisoner)
    {
        if (!prisoner) return;
        actor.Lean(20+3*Mathf.Sin(time*5),26);
        Hands();
    }

    // Las manos atrás, juntas.
    void Hands()
    {
        var back = writer.Back.position-writer.Root.forward*.36f-Vector3.up*.52f;
        writer.GrabLeft(back-writer.Root.right*.05f);
        writer.GrabRight(back+writer.Root.right*.05f);
    }

    float Yaw(float local) => stage.eulerAngles.y+local;

    void Props(float t)
    {
        if (piece && t < Alert+.4f) piece.Advance(Time.deltaTime*piece.Entry.paintSeconds*.055f);
        // La primera lata se le cae al darse vuelta; las otras salen de la mochila.
        for (int i = 0; i < cans.Count; i++)
        {
            float leaves = i == 0 ? Alert+.75f : 11.05f+.33f*i;
            bool shown = i == 0 || t > leaves || arrested;
            if (cans[i].gameObject.activeSelf != shown) cans[i].gameObject.SetActive(shown);
            if (!shown) continue;
            if (t < leaves && !arrested)
            {
                var hand = writer.LeftHand;
                cans[i].SetPositionAndRotation(hand.position+(hand.position-writer.LeftShoulder.position).normalized*.13f,Quaternion.FromToRotation(canAxis,Vector3.up));
                continue;
            }
            float u = arrested ? 9 : t-leaves;
            var from = i == 0 ? On(-.2f,2,1.5f) : On(.9f,1.5f,3.7f);
            var rest = On(CanRest[i].x,CanRest[i].y,CanRest[i].z);
            float drop = Mathf.Sqrt(2*(from.y-rest.y)/9.8f), roll = 1-Mathf.Exp(-2.2f*u);
            var spot = Vector3.Lerp(from,rest,roll);
            spot.y = u < drop ? from.y-4.9f*u*u : rest.y+.22f*Mathf.Abs(Mathf.Sin((u-drop)*9))*Mathf.Exp(-5*(u-drop));
            // Cae dando vueltas y termina acostada, rodando sobre su costado.
            var lie = stage.rotation*Quaternion.Euler(0,25+70*i,0)*Vector3.forward;
            var axis = Vector3.Slerp(Vector3.up,lie,Mathf.Clamp01(u/drop));
            cans[i].SetPositionAndRotation(spot,Quaternion.AngleAxis(640*roll,axis)*Quaternion.FromToRotation(canAxis,axis));
        }
        // En la espalda hasta que se la quitan.
        if (t < 10.45f)
        {
            var back = writer.Back;
            var facing = Vector3.Cross(writer.RightShoulder.position-writer.LeftShoulder.position,Spine(writer)).normalized;
            pack.SetPositionAndRotation(back.position-facing*.34f-Spine(writer)*.42f,Quaternion.LookRotation(-facing,Spine(writer))*PackTurn);
        }
        else
        {
            var grip = (looter.LeftHand.position+looter.RightHand.position)*.5f;
            float over = Ease(Part(t,10.7f,11.05f))*(1-Ease(Part(t,12.4f,12.8f)));
            var ahead = looter.Root.forward;
            var hang = t < March ? grip+ahead*.1f : looter.RightHand.position;
            var turn = Quaternion.AngleAxis(172*over,ahead)*Quaternion.LookRotation(ahead)*PackTurn;
            pack.SetPositionAndRotation(hang-(turn*Quaternion.Inverse(PackTurn)*Vector3.up)*.72f,turn);
        }
    }

    static Vector3 Spine(ObraActor actor) => ((actor.LeftShoulder.position+actor.RightShoulder.position)*.5f-actor.Back.position+Vector3.up*.001f).normalized;
    // El modelo de la mochila viene con el eje Z hacia arriba.
    static readonly Quaternion PackTurn = Quaternion.Euler(-90,0,0);

    void Sounds()
    {
        void At(int beat, float when, AudioClip clip, float volume)
        {
            if (beats != beat || time < when) return;
            beats++;
            if (clip) sound.PlayOneShot(clip,volume);
        }
        At(0,.9f,hiss,.4f);
        At(1,3.4f,hiss,.42f);
        At(2,Alert,whistle,.5f);
        At(3,Alert+1.35f,scene.golpeLata,.55f);
        At(4,Impact+.3f,thud,.6f);
        At(5,9.12f,thud,1);
        At(6,11.8f,scene.golpeLata,.5f);
        At(7,12.2f,scene.golpeLata,.4f);
        At(8,17.6f,thud,.7f);
    }

    static AudioClip MakeThud()
    {
        const int hz = 22050;
        var samples = new float[hz/2];
        var rng = new System.Random(7);
        for (int i = 0; i < samples.Length; i++)
        {
            float t = i/(float)hz;
            samples[i] = .8f*Mathf.Sin(2*Mathf.PI*(46*t+7*(1-Mathf.Exp(-24*t))))*Mathf.Exp(-11*t)+.35f*((float)rng.NextDouble()-.5f)*Mathf.Exp(-38*t);
        }
        var clip = AudioClip.Create("Golpe seco",samples.Length,1,hz,false);
        clip.SetData(samples,0);
        return clip;
    }

    // En el callejón quedan la pieza a medias y las latas.
    void FinishArrest()
    {
        if (ending != 5) return;
        arrested = true;
        Props(Witness);
        foreach (var can in cans) can.SetParent(null,true);
        cans.Clear();
        arrested = false;
        piece = null;
        foreach (var torch in torches) torch?.Dispose();
        if (stage) Object.Destroy(stage.gameObject);
        if (thud) Object.Destroy(thud);
        if (bgm) bgm.volume = oldVolume;
    }
}
