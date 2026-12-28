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
    Vector3 canAxis;
    bool arrested;

    public void ShowArrest(Arresto where, Material spray, QuickGraffitiEntry[] book)
    {
        if (Playing) return;
        if (!screen) BuildOverlay();
        scene = where;
        ending = 5;
        official = secondShot = false;
        LockShot();
        Subtitle();

        // El suelo bajo la pieza es el origen: x hacia el este, z hacia afuera del muro.
        stage = new GameObject("Detención en el callejón").transform;
        var foot = scene.muro.position+scene.muro.forward*2;
        if (Physics.Raycast(foot,Vector3.down,out var floor,9,~0,QueryTriggerInteraction.Ignore)) foot = floor.point;
        stage.SetPositionAndRotation(foot-scene.muro.forward*2,Quaternion.LookRotation(scene.muro.forward));

        writer = new ObraActor("Grafitero de otra crew",Cast.grafitero,stage);
        grabber = Agent("Ciudad Clara 1",Cast.guardia);
        looter = Agent("Ciudad Clara 2",Cast.guardia);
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
        Perform();
    }

    ObraActor Agent(string name, Animator source)
    {
        var agent = new ObraActor(name,source,stage);
        agent.Show(false);
        return agent;
    }

    Vector3 On(float x, float y, float z) => stage.TransformPoint(x,y,z);
    static float Part(float t, float from, float to) => Mathf.Clamp01((t-from)/(to-from));

    void ArrestShot()
    {
        Perform();
        dialogue.text = time > Wide+.3f && time < Alert-.2f ? "Un grafitero de otra crew." :
            time > Alert && time < Impact ? "<color=#6FB7FF>CIUDAD CLARA</color>   ¡Quieto! ¡Suelta la lata!" :
            time > Pin && time < 11.3f ? "<color=#FFB43A>GRAFITERO</color>   ¡Suéltenme! ¡No hice nada!" :
            time > 11.4f && time < March ? "<color=#6FB7FF>CIUDAD CLARA</color>   Este muro ya tiene dueño." :
            time > March+.3f && time < Trunk-.3f ? "<color=#6FB7FF>CIUDAD CLARA</color>   Al auto. Camina." : "";
        ArrestFaces();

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
        else if (time < March) Film(On(5.4f,1.9f,3.9f),On(4.7f,1.6f,3.7f),On(.4f,1.35f,3.1f),54,Part(time,Pin,March));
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
        void Hold(Transform left, Transform right, float firm)
        {
            if (firm <= 0) return;
            grabber.GrabLeft(Vector3.Lerp(grabber.LeftHand.position,left.position,firm));
            grabber.GrabRight(Vector3.Lerp(grabber.RightHand.position,right.position,firm));
            grabber.Close(0,30*firm);
            grabber.Close(1,30*firm);
        }
        Hold(writer.LeftShoulder,writer.RightShoulder,Ease(Part(t,Impact+.12f,Impact+.42f))*(1-Ease(Part(t,8.75f,9.05f))));
        if (t < March) Hold(writer.LeftHand,writer.RightHand,Ease(Part(t,9.65f,10)));
        // Cada mirada sigue lo que pasa, por encima del cuerpo.
        if (grabber.Look && t > Alert) grabber.Look.Mirar(Vector3.Lerp(writer.Neck.position,looter.Neck.position,t < March ? Ease(Part(t,11.4f,11.75f)) : 0),.8f);
        if (looter.Look && t > Alert) looter.Look.Mirar(Vector3.Lerp(writer.Neck.position,pack.position,Ease(Part(t,10.35f,10.6f))*(1-Ease(Part(t,12.3f,12.7f)))),.75f);
        int beat = t < March ? 0 : t < Trunk ? 3 : 4;
        grabber.Settle(beat > 0 ? beat : t < Impact+.1f ? 0 : t < 9.4f ? 1 : 2);
        looter.Settle(beat > 0 ? beat : t < Impact+.35f ? 0 : t < 9.6f ? 1 : 2);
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
        var up = stand; up.left = new(-.44f,2.06f,.38f); up.right = new(.44f,2.02f,.38f); up.bend = -7; up.hips = new(0,1.24f,-.06f); up.leftFoot.z = .16f; up.rightFoot.z = -.2f;
        const float Startle = Alert+.2f, Turn = Alert+.55f;
        if (t < Turn)
        {
            // De cara al muro: la mano sigue la pasada de la lata y el cuerpo entero la acompaña.
            writer.Place(On(.35f,0,1.05f),Yaw(180));
            var nozzle = piece ? piece.SweepWorldPoint() : On(0,2.2f,0);
            var reach = stage.InverseTransformPoint(nozzle);
            var can = new Vector3(Mathf.Clamp(reach.x,.1f,1.25f),Mathf.Clamp(reach.y,1.75f,2.75f),.52f);
            Pose Paint(float at)
            {
                float sway = Mathf.Sin(at*2.1f), low = 1-Mathf.InverseLerp(1.75f,2.75f,can.y), across = can.x-.68f;
                var paint = stand;
                paint.hips += new Vector3(-.16f*across+.05f*sway,-.03f-.13f*low+.012f*Mathf.Sin(at*4.2f),.03f);
                paint.bend = 4+9*low; paint.twist = -11*across+6*sway; paint.nod = -12+10*low;
                paint.leftFoot = new(-.22f,.24f,-.12f); paint.rightFoot = new(.22f,.24f,.2f);
                paint.right = new(.4f,1.42f+.04f*sway,.2f);
                // Se echa atrás a mirar cómo va quedando.
                var admire = paint; admire.hips.z -= .16f; admire.bend = -7; admire.nod = -4; admire.right = new(.36f,1.36f,.06f);
                // La luz lo pilla: se encoge con la lata en la mano.
                var hunch = stand; hunch.hips = new(0,1.13f,.02f); hunch.bend = 24; hunch.nod = 12; hunch.leftFoot = paint.leftFoot; hunch.rightFoot = paint.rightFoot; hunch.right = new(.3f,1.66f,.36f); hunch.left = new(-.3f,1.78f,.4f); hunch.grip = 40;
                return ObraActor.Track(at,(0,paint),(4.3f,paint),(4.62f,admire),(5.05f,admire),(5.35f,paint),(Startle-.04f,paint),(Startle+.16f,hunch));
            }
            writer.Act(Paint,t);
            float busy = 1-Ease(Part(t,Startle,Startle+.16f));
            writer.GrabLeft(Vector3.Lerp(writer.LeftHand.position,On(can.x,can.y,can.z),busy));
            writer.Close(0,48);
            if (writer.Look) writer.Look.Mirar(nozzle,.8f*busy);
        }
        else if (t < Impact+.2f)
        {
            // Lo encandilan: se da vuelta con las manos en alto, tapándose la luz, y retrocede.
            Pose Blinded(float at)
            {
                var shield = up; shield.left = new(-.1f,2.12f,.46f); shield.right = new(.5f,1.9f,.36f); shield.bend = 8; shield.hips.y = 1.17f; shield.twist = -16;
                var shaken = up; float fear = Mathf.Sin(at*24); shaken.left.y += .016f*fear; shaken.right.y -= .016f*fear; shaken.hips.y += .01f*fear;
                var brace = shaken; brace.hips = new(0,1.1f,-.24f); brace.bend = -16; brace.left = new(-.3f,1.95f,.55f); brace.right = new(.3f,1.95f,.55f);
                return ObraActor.Track(at,(Turn-.05f,shield),(Turn+.32f,shield),(Turn+.62f,shaken),(Impact-.1f,shaken),(Impact+.14f,brace));
            }
            writer.Place(On(.35f,0,1.05f),Yaw(Mathf.Lerp(180,292,Ease(Part(t,Turn-.02f,Alert+1)))));
            writer.Act(Blinded,t);
        }
        else if (t < Throw)
        {
            // El golpe contra el muro: rebota, y después forcejea aplastado.
            float u = Part(t,Impact+.2f,Impact+.42f);
            Pose Pressed(float at)
            {
                var hit = up; hit.left = new(-.56f,2.26f,.4f); hit.right = new(.54f,2.06f,.4f); hit.bend = 17; hit.nod = -34; hit.hips = new(0,1.14f,.2f); hit.leftFoot.z = -.1f; hit.rightFoot.z = -.34f;
                var held = hit; held.bend = 9; held.nod = -22; held.hips = new(0,1.21f,.1f);
                float squirm = Mathf.Sin(at*11);
                held.hips += new Vector3(.045f*squirm,.02f*Mathf.Sin(at*17),0); held.twist = 11*squirm; held.left.y += .05f*squirm; held.right.y -= .05f*squirm; held.grip = 25;
                return ObraActor.Track(at,(Impact+.16f,up),(Impact+.42f,hit),(Impact+.66f,held),(Throw+.01f,held));
            }
            writer.Place(On(Mathf.Lerp(.35f,.8f,Ease(u)),0,Mathf.Lerp(1.05f,.72f,Ease(u))),Yaw(Mathf.Lerp(292,180,Ease(u))));
            writer.Act(Pressed,t);
        }
        else if (t < March)
        {
            // Giro, vuelo corto y caída de boca hacia el callejón.
            float spin = Ease(Part(t,Throw,8.85f));
            writer.Place(On(Mathf.Lerp(.8f,.6f,spin),0,Mathf.Lerp(.72f,2,spin)),Yaw(Mathf.Lerp(180,14,spin)));
            Pose Fall(float at)
            {
                var thrown = stand; thrown.bend = 38; thrown.twist = -18; thrown.nod = -20; thrown.hips = new(0,1.2f,.18f); thrown.left = new(-.72f,1.8f,.6f); thrown.right = new(.62f,2.04f,.7f); thrown.leftFoot = new(-.16f,.24f,.4f); thrown.rightFoot = new(.24f,.5f,-.55f); thrown.grip = -8;
                var down = new Pose { hips = new(0,.3f,.5f), turn = new(86,0,0), bend = -8, nod = -30, left = new(-.62f,.12f,1.45f), right = new(.66f,.12f,1.5f), leftFoot = new(-.2f,.13f,-.52f), rightFoot = new(.26f,.13f,-.48f) };
                // Los pies siguen de largo y vuelven a caer.
                var bounce = down; bounce.hips.y = .43f; bounce.bend = -16; bounce.leftFoot.y = .62f; bounce.rightFoot.y = .5f; bounce.left.z = 1.3f; bounce.right.z = 1.36f;
                var pinned = down; pinned.left = new(-.1f,.62f,.78f); pinned.right = new(.1f,.62f,.78f); pinned.bend = -3; pinned.nod = -18; pinned.grip = 45;
                // Le llevan los brazos a la espalda por los costados.
                var sweep = down; sweep.left = new(-.98f,.3f,.86f); sweep.right = new(.98f,.3f,.9f); sweep.grip = 30;
                // Patalea a tirones, cada vez con menos fuerza, y al final se rinde.
                float will = 1-.75f*Part(at,10.8f,12.3f), kick = Mathf.Sin(at*9.5f)*will, heave = Mathf.Max(0,Mathf.Sin(at*4.1f))*will;
                pinned.turn.z = 8*kick; pinned.bend -= 9*heave; pinned.hips.y += .05f*heave;
                pinned.leftFoot.y += .5f*Mathf.Max(0,kick); pinned.rightFoot.y += .5f*Mathf.Max(0,-kick); pinned.leftFoot.z += .12f*Mathf.Max(0,kick); pinned.rightFoot.z += .12f*Mathf.Max(0,-kick);
                return ObraActor.Track(at,(Throw,stand),(8.72f,thrown),(9.12f,down),(9.27f,bounce),(9.48f,down),(9.55f,down),(9.86f,sweep),(10.34f,pinned),(March+.1f,pinned));
            }
            if (t < 9.6f) writer.Take(Fall(t)); else writer.Act(Fall,t);
            // En el suelo da vuelta la cara hacia la cámara: ahí se le ve la expresión.
            if (writer.Look) writer.Look.Mirar(On(5.4f,1.9f,3.9f),.9f*Ease(Part(t,9.3f,9.8f)));
        }
        else if (t < Trunk) WalkAway(writer,t,0,-.15f);
        else ToTrunk(writer,t,0,0,true);
        writer.Settle(t < Turn ? 0 : t < Impact+.2f ? 1 : t < Throw ? 2 : t < March ? 3 : t < Trunk ? 4 : 5);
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
            // Los últimos pasos los da agachado y con los brazos por delante.
            float dive = Ease(Part(t,Impact-.4f,Impact+.05f));
            grabber.Lean(12+15*dive,-10*dive);
            var body = grabber.Root;
            grabber.GrabLeft(Vector3.Lerp(grabber.LeftHand.position,body.TransformPoint(-.3f,1.7f,.8f),dive));
            grabber.GrabRight(Vector3.Lerp(grabber.RightHand.position,body.TransformPoint(.3f,1.8f,.8f),dive));
        }
        else if (t < 9.4f)
        {
            float u = Ease(Part(t,Impact+.1f,Impact+.42f)), pull = Ease(Part(t,Throw+.06f,8.9f));
            grabber.Place(On(Mathf.Lerp(Mathf.Lerp(-.05f,.95f,u),-.35f,pull),0,Mathf.Lerp(1.75f,1.55f,u)+.55f*pull),Yaw(Mathf.Lerp(Mathf.Lerp(107,180,u),62,pull)));
            Pose Shove(float at)
            {
                var slam = stand; slam.bend = 27; slam.hips = new(0,1.08f,.26f); slam.leftFoot = new(-.22f,.24f,.42f); slam.rightFoot = new(.22f,.24f,-.55f); slam.left = new(-.25f,1.75f,.7f); slam.right = new(.25f,1.75f,.7f); slam.grip = 40;
                var push = slam; push.bend = 15; push.hips = new(.03f*Mathf.Sin(at*10),1.17f+.02f*Mathf.Sin(at*13),.12f); push.twist = 5*Mathf.Sin(at*10);
                // Junta fuerza hacia el muro antes de voltearlo.
                var wind = push; wind.twist = -20; wind.bend = 20; wind.hips = new(-.05f,1.1f,.2f);
                var heave = push; heave.twist = 44; heave.bend = 34; heave.hips = new(.06f,1.02f,.02f); heave.left = new(-.1f,1.2f,.85f); heave.right = new(.5f,1.25f,.75f); heave.leftFoot = new(-.34f,.24f,.3f); heave.rightFoot = new(.34f,.24f,-.42f);
                var after = heave; after.twist = 16; after.bend = 26; after.hips.y = 1.1f; after.left = new(-.4f,1.1f,.55f); after.right = new(.42f,1.1f,.5f);
                return ObraActor.Track(at,(Impact+.1f,push),(Impact+.36f,slam),(Impact+.62f,push),(Throw-.2f,push),(Throw+.02f,wind),(8.82f,heave),(9.2f,after),(9.45f,after));
            }
            grabber.Act(Shove,t);
        }
        else if (t < March)
        {
            // Se deja caer con la rodilla en la espalda y lo aguanta con el peso.
            float u = Part(t,9.4f,9.72f);
            grabber.Place(On(Mathf.Lerp(-.35f,.02f,Ease(u)),0,Mathf.Lerp(2.1f,2.75f,Ease(u))),Yaw(Mathf.Lerp(62,86,Ease(u))));
            Pose Kneel(float at)
            {
                var bent = stand; bent.bend = 26; bent.hips.y = 1.1f; bent.left = new(-.2f,1,.6f); bent.right = new(.2f,1,.6f); bent.grip = 40;
                var knee = new Pose { hips = new(0,.93f,-.08f), bend = 42, nod = -14, left = new(-.1f,.8f,.6f), right = new(.15f,.8f,.6f), leftFoot = new(-.3f,.24f,.3f), rightFoot = new(.24f,.2f,-.62f), grip = 45 };
                var land = knee; land.hips.y = .82f; land.bend = 52;
                float will = 1-.75f*Part(at,10.8f,12.3f), ride = Mathf.Max(0,Mathf.Sin(at*4.1f-.35f))*will;
                knee.hips.y += .06f*ride; knee.bend += 5*ride; knee.twist = 5*Mathf.Sin(at*9.5f-.4f)*will;
                return ObraActor.Track(at,(9.38f,bent),(9.76f,land),(10.05f,knee),(March+.1f,knee));
            }
            grabber.Act(Kneel,t);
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
            looter.Lean(Mathf.Lerp(10,-6,Part(t,Impact,Impact+.35f)),0);
        }
        else if (t < 9.6f)
        {
            // Llega frenando y alumbra desde un costado, siguiéndolos con la luz.
            looter.Place(On(-1.9f,0,3.3f),Yaw(128));
            Pose Aim(float at)
            {
                var skid = stand; skid.hips = new(0,1.12f,-.16f); skid.bend = -8; skid.leftFoot = new(-.22f,.24f,.42f); skid.rightFoot = new(.22f,.24f,-.3f); skid.right = new(.34f,1.8f,.5f); skid.left = new(-.6f,1.6f,.2f);
                var aim = stand; aim.right = new(.2f,1.95f,.62f); aim.left = new(-.24f,1.62f,.45f); aim.bend = 7; aim.hips = new(.03f*Mathf.Sin(at*2.6f),1.25f+.01f*Mathf.Sin(at*5),.04f); aim.leftFoot = new(-.22f,.24f,.28f); aim.rightFoot = new(.22f,.24f,-.16f); aim.grip = 24;
                // Da un salto cuando el otro cae al suelo.
                var flinch = aim; flinch.hips = new(0,1.16f,-.1f); flinch.bend = -4; flinch.left = new(-.5f,1.75f,.4f);
                return ObraActor.Track(at,(Impact+.3f,skid),(Impact+.75f,aim),(8.95f,aim),(9.18f,flinch),(9.55f,aim),(9.7f,aim));
            }
            looter.Act(Aim,t);
        }
        else if (t < March)
        {
            // Rodea, le arranca la mochila de un tirón, la da vuelta y la sacude.
            float walk = Ease(Part(t,9.6f,10.1f));
            looter.Place(On(Mathf.Lerp(-1.9f,.75f,walk),0,Mathf.Lerp(3.3f,4.35f,walk)+.5f*Mathf.Sin(Mathf.PI*walk)),Yaw(Mathf.Lerp(128,186,walk)));
            Pose Empty(float at)
            {
                // Los pasos del rodeo: un pie y después el otro.
                float stride = Part(at,9.6f,10.1f), lift = Mathf.Sin(stride*Mathf.PI*3);
                var step = stand; step.bend = 12; step.hips.y = 1.24f+.03f*Mathf.Abs(lift); step.leftFoot = new(-.18f,.24f+.2f*Mathf.Max(0,lift),.24f*Mathf.Cos(stride*Mathf.PI*3)); step.rightFoot = new(.18f,.24f+.2f*Mathf.Max(0,-lift),-.24f*Mathf.Cos(stride*Mathf.PI*3)); step.left = new(-.4f,1.35f,.2f-.25f*lift); step.right = new(.4f,1.35f,.2f+.25f*lift);
                var stoop = stand; stoop.bend = 58; stoop.hips = new(0,1.05f,-.14f); stoop.left = new(-.16f,.75f,.8f); stoop.right = new(.16f,.75f,.8f); stoop.leftFoot = new(-.24f,.24f,.22f); stoop.rightFoot = new(.24f,.24f,-.24f); stoop.grip = 48;
                var tug = stoop; tug.hips = new(0,.98f,-.26f); tug.bend = 46; tug.left.y = .9f; tug.right.y = .9f;
                var lifted = stand; lifted.left = new(-.2f,1.92f,.56f); lifted.right = new(.2f,1.92f,.56f); lifted.bend = -8; lifted.hips.y = 1.29f; lifted.grip = 48;
                var shake = stand; shake.left = new(-.2f,1.7f,.62f); shake.right = new(.2f,1.7f,.62f); shake.bend = 9; shake.nod = 18; shake.hips.y = 1.25f; shake.leftFoot = new(-.24f,.24f,.16f); shake.rightFoot = new(.24f,.24f,-.12f); shake.grip = 48;
                float jerk = Mathf.Sin(at*15)*Part(at,11.05f,11.2f)*(1-Part(at,12.1f,12.4f));
                shake.left.y += .12f*jerk; shake.right.y += .12f*jerk; shake.bend -= 4*jerk; shake.hips.y -= .025f*jerk;
                // Vacía: la deja colgar de una mano y mira al del suelo.
                var done = stand; done.right = new(.46f,1.3f,.22f); done.left = new(-.4f,1.34f,.12f); done.bend = 6; done.nod = 14; done.hips.x = .05f;
                return ObraActor.Track(at,(9.6f,step),(10.05f,step),(10.36f,stoop),(10.52f,tug),(10.86f,lifted),(11.08f,shake),(12.45f,shake),(12.85f,done),(March+.1f,done));
            }
            looter.Act(Empty,t);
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
        if (actor != writer) actor.Lean(5+2*Mathf.Sin(t*4.6f),0);
        else Resist(t);
    }

    void ToTrunk(ObraActor actor, float t, float aside, float behind, bool prisoner)
    {
        const float pace = 2.2f, arrive = 17.35f;
        float left = Mathf.Max(0,pace*(arrive-t));
        var end = stage.InverseTransformPoint(scene.maletero.position);
        // Lo doblan sobre el maletero: cae de golpe, rebota y queda ahí.
        float bend = Ease(Part(t,arrive,arrive+.24f))-.14f*Mathf.Sin(Mathf.PI*Part(t,arrive+.24f,arrive+.55f));
        actor.Place(On(end.x+1.2f+left+behind-.2f*bend,0,end.z-aside),Yaw(270));
        actor.Walk(left > 0 ? pace : 0);
        actor.Lean(prisoner ? 88*bend : Mathf.Lerp(6,34,bend),prisoner ? -30*bend : -8*bend);
        if (!prisoner) return;
        if (left > 0) Resist(t); else Hands();
    }

    // Camina a la fuerza: se echa atrás, lo empujan y tropieza.
    void Resist(float t)
    {
        float shove = Mathf.Exp(-3.2f*Mathf.Repeat(t-March,1.45f)), pull = Mathf.Sin(t*2.17f);
        writer.Lean(13+20*shove+3*Mathf.Sin(t*6.3f),18-26*shove);
        writer.Twist(13*pull,20*Mathf.Sin(t*2.17f+.7f),5*Mathf.Sin(t*4.3f));
        Hands();
    }

    // Las manos atrás, juntas.
    void Hands()
    {
        var back = writer.Back.position-writer.Root.forward*.36f-Vector3.up*.52f;
        writer.GrabLeft(back-writer.Root.right*.05f);
        writer.GrabRight(back+writer.Root.right*.05f);
        writer.Close(0,45);
        writer.Close(1,45);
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
        if (t < 10.42f)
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

    // En el callejón quedan la pieza a medias y las latas.
    void FinishArrest()
    {
        // Al salir de la escena a mitad de película ya no queda nada que ordenar.
        if (ending != 5 || !stage) return;
        arrested = true;
        Props(Witness);
        foreach (var can in cans) can.SetParent(null,true);
        cans.Clear();
        arrested = false;
        piece = null;
        foreach (var torch in torches) torch?.Dispose();
        if (stage) Object.Destroy(stage.gameObject);
    }
}
