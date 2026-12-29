using TMPro;
using UnityEngine;
using Pose = ObraActor.Pose;

// En la esquina antes de bajar al piso 3: Maikol se topa con dos obreros del turno de noche, lo alumbran y sale corriendo hacia el andamio.
internal sealed partial class ObraSequence
{
    const float Spotted = 1.3f, Fright = 2.2f, Bolt = 2.9f, Behind = 4, MeetSeconds = 4.9f;
    // Desde la esquina, con z hacia la sala: puesto, vuelta de la esquina y por dónde salen a perseguirlo.
    static readonly Vector3[][] GuardRun = { new Vector3[] { new(1.6f,0,10), new(.7f,0,2), new(-3.4f,0,-1.9f) }, new Vector3[] { new(-.5f,0,9), new(-.9f,0,2.4f), new(-1.6f,0,.2f) } };
    readonly ObraActor[] sentries = new ObraActor[2];
    readonly ObraReflector[] beams = new ObraReflector[2];
    Vector3 cornerView;
    Quaternion cornerLook;
    Vector3 getaway;

    // Dónde queda cada guardia cuando el jugador retoma el control.
    public static Vector3 ChaseStart(Transform corner, int guard) => corner.TransformPoint(GuardRun[guard][2]);

    public void ShowEncounter(Transform corner, Transform control) =>
        StageChase(7,"Encuentro con los guardias",corner,control,"Obrero ",Cast.obreros[0],Cast.obreros[1]);

    // Maikol y los dos que lo van a perseguir. Sirve para la obra y para el callejón.
    void StageChase(int film, string title, Transform place, Transform control, string name, params Animator[] pair)
    {
        if (Playing) return;
        if (!screen) BuildOverlay();
        ending = film;
        official = secondShot = false;
        LockShot();
        Subtitle();

        stage = new GameObject(title).transform;
        stage.SetPositionAndRotation(place.position,place.rotation);
        getaway = stage.InverseTransformPoint(control.position);
        maikol = new ObraActor("Maikol",player.animator,stage);
        foreach (var skin in maikol.animator.GetComponentsInChildren<Renderer>(true)) skin.enabled = true;
        HidePlayer(true);
        for (int i = 0; i < 2; i++)
        {
            sentries[i] = Agent(name+(i+1),pair[i]);
            sentries[i].Show(true);
            beams[i] = new ObraReflector(stage);
        }
        // Termina donde va a quedar la cámara del juego, a la espalda de Maikol.
        cornerView = initialPosition;
        cornerLook = initialRotation;
        (initialPosition,initialRotation) = GameView(control.position,control.rotation);
        if (film == 7) Meet(0); else Hunt(0);
    }

    (Vector3, Quaternion) GameView(Vector3 ground, Quaternion facing)
    {
        // La misma altura a la que mira la cámara del juego.
        var look = ground+Vector3.up*(1.51f+player.cameraTargetOffset.y);
        var back = player.thirdPersonOffset+player.thirdPersonShoulderOffset;
        return (look+facing*back,Quaternion.LookRotation(facing*new Vector3(0,-back.y,-back.z)));
    }

    void HidePlayer(bool hide)
    {
        foreach (var skin in player.GetComponentsInChildren<Renderer>(true)) skin.forceRenderingOff = hide;
    }

    void MeetShot()
    {
        float t = time;
        Meet(t);
        dialogue.text = t < Spotted+.1f ? "" : t < Bolt ? "<color=#FF9B54>OBRERO</color>   ¡Oye, cabro! ¿Qué haces aquí?" : "<color=#FF9B54>OBRERO</color>   ¡Se arranca! ¡Agárralo!";
        GuardFaces(t);
        void Film(Vector3 from, Vector3 to, Vector3 look, float lens, float start, float end) =>
            Shot(Vector3.Lerp(On(from.x,from.y,from.z),On(to.x,to.y,to.z),Part(t,start,end)*motion),On(look.x,look.y,look.z),lens,0);
        if (t < Spotted)
        {
            // De la espalda del jugador a la esquina: ahí están los dos.
            float u = Ease(t/.9f);
            var eye = On(-2.6f,2.9f,-5.4f);
            camera.transform.SetPositionAndRotation(Vector3.Lerp(cornerView,eye,u),Quaternion.Slerp(cornerLook,Quaternion.LookRotation(On(.7f,1.7f,8)-eye),u));
            camera.fieldOfView = Mathf.Lerp(initialFov,46,u);
        }
        else if (t < Fright) Film(new(4,2.9f,13.4f),new(3.6f,2.8f,12.6f),new(.2f,1.8f,1),40,Spotted,Fright);
        else if (t < Bolt) Film(new(1.5f,2.5f,3.9f),new(1.3f,2.45f,3.3f),new(0,2.25f,0),42,Fright,Bolt);
        else if (t < Behind) Film(getaway*.93f+new Vector3(-1.2f,1.1f,-1.4f),getaway*.9f+new Vector3(-1.2f,1.3f,-1.4f),new(-2.2f,1.7f,-.9f),46,Bolt,Behind);
        else FollowRunner(Behind,MeetSeconds);
    }

    // Pegada a su espalda mientras corre, hasta entregar el control.
    void FollowRunner(float from, float to)
    {
        var (eye,look) = GameView(maikol.Root.position,Quaternion.LookRotation(stage.TransformDirection(getaway)));
        camera.transform.SetPositionAndRotation(eye,Quaternion.Slerp(look,initialRotation,Part(time,from,to)));
        camera.fieldOfView = initialFov;
    }

    // Todo depende sólo del reloj de la película: se puede pausar o saltar.
    void Meet(float t)
    {
        if (t < Spotted)
        {
            // Llega al trote y al asomarse ya viene frenando.
            const float pace = 4.3f, brake = .55f;
            float u = Part(t,0,Spotted), slow = Mathf.Max(0,t-(Spotted-brake));
            var from = new Vector3(-4.4f,0,-1.6f);
            float left = Mathf.Max(0,pace*(Spotted-t)-pace*.5f*brake+pace*slow*slow/(2*brake))/from.magnitude;
            maikol.Place(On(from.x*left,0,from.z*left),Yaw(Mathf.Lerp(Mathf.Atan2(-from.x,-from.z)*Mathf.Rad2Deg,8,Ease(u*2-1))));
            maikol.Walk(Mathf.Lerp(pace,.6f,slow/brake));
            maikol.Lean(Mathf.Lerp(9,-3,slow/brake),2);
            maikol.Twist(0,14*Ease(Part(t,.7f,1.1f)));
        }
        else if (t < Bolt)
        {
            // Se encoge del susto, salta hacia atrás con los brazos abiertos, busca por dónde salir y toma impulso.
            Pose Shock(float at)
            {
                var stop = Pose.Stand; stop.hips = new(0,1.24f,.08f); stop.bend = 8; stop.leftFoot = new(-.19f,.24f,.3f); stop.rightFoot = new(.2f,.24f,-.24f); stop.left = new(-.42f,1.32f,-.16f); stop.right = new(.4f,1.4f,.38f);
                var duck = stop; duck.hips = new(0,1.04f,-.02f); duck.bend = 25; duck.nod = 6; duck.left = new(-.3f,1.5f,.42f); duck.right = new(.3f,1.56f,.44f); duck.grip = 40;
                var fling = stop; fling.hips = new(0,1.2f,-.33f); fling.bend = -15; fling.nod = -10; fling.left = new(-.84f,1.86f,.2f); fling.right = new(.8f,2.04f,.16f); fling.leftFoot = new(-.27f,.24f,.36f); fling.rightFoot = new(.27f,.24f,-.6f); fling.grip = -10;
                var brace = fling; brace.hips = new(0,1.1f,-.2f); brace.bend = 3; brace.nod = -2; brace.left = new(-.56f,1.56f,.46f); brace.right = new(.52f,1.68f,.46f); brace.grip = 14;
                var coil = brace; coil.hips = new(0,.98f,-.12f); coil.bend = 30; coil.twist = 22; coil.nod = -14; coil.left = new(-.4f,1.35f,.5f); coil.right = new(.55f,1.25f,-.3f); coil.grip = 45;
                var push = coil; push.hips = new(0,1.06f,.14f); push.bend = 26; push.twist = -26; push.left = new(-.5f,1.3f,-.42f); push.right = new(.34f,1.56f,.62f); push.leftFoot = new(-.2f,.24f,.42f); push.rightFoot = new(.24f,.24f,-.5f);
                // Respira agitado mientras lo alumbran.
                float breath = Mathf.Sin(at*13)*Part(at,Spotted+.5f,Spotted+.8f);
                brace.hips.y += .018f*breath; brace.bend += 2.2f*breath; brace.left.y += .03f*breath; brace.right.y += .03f*breath;
                return ObraActor.Track(at,(Spotted,stop),(Spotted+.14f,duck),(Spotted+.36f,fling),(Spotted+.66f,brace),(Bolt-.4f,brace),(Bolt-.16f,coil),(Bolt+.02f,push));
            }
            maikol.Place(On(0,0,0),Yaw(Mathf.Lerp(8,-62,Ease(Part(t,Bolt-.32f,Bolt)))));
            maikol.Act(Shock,t);
            // De un guardia al otro, y después a la salida.
            maikol.Twist(0,-16*Ease(Part(t,Fright-.2f,Fright+.05f))+40*Ease(Part(t,Fright+.12f,Fright+.27f))-66*Ease(Part(t,Fright+.32f,Fright+.48f)));
        }
        else
        {
            // Acelera los primeros pasos y ya va a toda carrera cuando se retoma el control.
            float length = getaway.magnitude, left = player.sprintSpeed*(MeetSeconds-t), u = Mathf.Clamp01(1-left/length);
            u = Mathf.Max(u,.09f*Ease(Part(t,Bolt,Bolt+.45f)));
            float drive = 1-Ease(Part(t,Bolt,Bolt+.8f));
            maikol.Place(On(getaway.x*u,0,getaway.z*u),Yaw(Mathf.Atan2(getaway.x,getaway.z)*Mathf.Rad2Deg));
            maikol.Walk(player.sprintSpeed);
            maikol.Lean(16+16*drive,-9-10*drive);
            // Mira una vez por sobre el hombro.
            maikol.Twist(0,48*Ease(Part(t,3.15f,3.35f))*(1-Ease(Part(t,3.6f,3.8f))));
        }
        maikol.Settle(t < Spotted ? 0 : t < Bolt ? 1 : 2);

        for (int i = 0; i < 2; i++)
        {
            var guard = sentries[i];
            var run = GuardRun[i];
            float seen = Ease(Part(t,Spotted-.1f*i,Spotted+.25f)), side = i == 0 ? 1 : -1;
            if (t < Bolt+.15f*i)
            {
                // Conversando con la linterna baja; al verlo saltan, lo alumbran y uno lo señala.
                guard.Place(On(run[0].x,0,run[0].z),Yaw(Mathf.Lerp(180+58*side,180+7*side,seen)));
                float late = Spotted-.1f*i;
                int who = i;
                guard.Act(at => Sentry(who,at,Spotted,Bolt+.15f*who),t);
                if (i == 0) guard.Close(0,58*seen,true);
                // Primero gira la cabeza.
                if (guard.Look) guard.Look.Mirar(Vector3.Lerp(sentries[1-i].Root.position+Vector3.up*2.5f,maikol.Root.position+Vector3.up*2,Ease(Part(t,late-.1f,late+.16f))),.85f);
            }
            else
            {
                float u = Part(t,Bolt+.15f*i,MeetSeconds), first = Vector3.Distance(run[0],run[1]), all = first+Vector3.Distance(run[1],run[2]), gone = all*Mathf.Lerp(.36f,1,u);
                bool near = gone < first;
                var spot = near ? Vector3.Lerp(run[0],run[1],gone/first) : Vector3.Lerp(run[1],run[2],(gone-first)/(all-first));
                var way = near ? run[1]-run[0] : run[2]-run[1];
                guard.Place(On(spot.x,0,spot.z),Yaw(Mathf.Atan2(way.x,way.z)*Mathf.Rad2Deg));
                guard.Walk(6.5f);
                guard.Lean(12+13*(1-Ease(Part(t,Bolt+.15f*i,Bolt+.8f))),-6);
                // El de adelante estira la mano para agarrarlo.
                if (i == 0) guard.GrabLeft(Vector3.Lerp(guard.LeftHand.position,guard.Root.TransformPoint(-.15f,1.75f,.95f),.75f*Ease(Part(t,Bolt+.25f,Bolt+.6f))));
            }
            guard.Settle(t < Bolt+.15f*i ? 0 : 1);
            // En la última toma corren entre la cámara y Maikol.
            guard.Show(t < Behind);
            var goal = Vector3.Lerp(guard.Root.position+guard.Root.forward*2.6f,maikol.Root.position+Vector3.up*1.4f,seen);
            beams[i].Illuminate(guard.RightHand.position,goal,seen,Mathf.Lerp(.7f,1.5f,seen),2);
        }
    }

    // Tranquilo con la linterna baja; en seen se sobresalta, alumbra y grita, y en go se agacha para salir corriendo.
    static Pose Sentry(int i, float at, float seen, float go)
    {
        float late = seen-.1f*i, phase = i*2.3f, sway = Mathf.Sin(at*2.2f+phase);
        var rest = Pose.Stand; rest.hips += new Vector3(.055f*sway,-.015f+.012f*Mathf.Sin(at*4.4f+phase),0); rest.twist = 5*sway; rest.right = new(.42f,1.42f,.42f); rest.nod = 3+4*Mathf.Sin(at*5.1f+phase);
        // Uno cuenta algo con la mano; el otro escucha con la suya en la cintura.
        rest.left = i == 0 ? new(-.34f+.06f*Mathf.Sin(at*4.7f),1.62f+.1f*Mathf.Sin(at*7.3f),.5f) : new(-.4f,1.34f,.1f);
        var jolt = rest; jolt.hips = new(0,1.21f,-.12f); jolt.bend = -9; jolt.nod = -7; jolt.right = new(.4f,1.66f,.4f); jolt.left = new(-.46f,1.72f,.34f);
        var alert = Pose.Stand; alert.hips = new(0,1.16f,.2f); alert.bend = 15; alert.nod = -8; alert.right = new(.3f,1.95f,.62f); alert.leftFoot = new(-.22f,.24f,.46f); alert.rightFoot = new(.22f,.24f,-.36f); alert.grip = 20;
        alert.left = i == 0 ? new(-.16f,2.04f,1) : new(-.56f,1.6f,.5f); alert.twist = i == 0 ? 14 : -6;
        // Cada grito le sacude el cuerpo.
        float shout = Mathf.Max(0,Mathf.Sin((at-seen)*8.5f))*Part(at,late+.4f,late+.6f);
        var hold = alert; hold.hips = new(0,1.2f,.12f); hold.bend = 9+4*shout; hold.left.y -= .05f*shout; hold.left.z -= .08f;
        var crouch = hold; crouch.hips = new(0,1.04f,.02f); crouch.bend = 27; crouch.left = new(-.46f,1.36f,.36f); crouch.right = new(.42f,1.5f,.5f);
        return ObraActor.Track(at,(late-.1f,rest),(late+.1f,jolt),(late+.36f,alert),(late+.6f,hold),(go-.24f,hold),(go,crouch));
    }

    void FinishEncounter()
    {
        if (ending < 7) return;
        HidePlayer(false);
        foreach (var beam in beams) beam?.Dispose();
        if (stage) Object.Destroy(stage.gameObject);
    }
}
