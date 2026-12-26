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

    public void ShowEncounter(Transform corner, Transform control, AudioClip alarm)
    {
        if (Playing) return;
        if (!screen) BuildOverlay();
        whistle = alarm;
        ending = 7;
        official = paused = secondShot = false;
        beats = 0;
        LockShot();
        dialogue = Label(screen,0,-486,1550,76,print,39,Color.white);
        dialogue.fontStyle = FontStyles.Bold;
        dialogue.outlineWidth = .25f;
        dialogue.outlineColor = Color.black;
        dialogue.text = "";

        stage = new GameObject("Encuentro con los guardias").transform;
        stage.SetPositionAndRotation(corner.position,corner.rotation);
        getaway = stage.InverseTransformPoint(control.position);
        maikol = new ObraActor("Maikol",player.animator,stage);
        foreach (var skin in maikol.animator.GetComponentsInChildren<Renderer>(true)) skin.enabled = true;
        HidePlayer(true);
        for (int i = 0; i < 2; i++)
        {
            sentries[i] = Agent("Obrero "+(i+1),Cast.obreros[i]);
            sentries[i].Show(true);
            beams[i] = new ObraReflector(stage);
        }
        // Termina donde va a quedar la cámara del juego, a la espalda de Maikol.
        cornerView = initialPosition;
        cornerLook = initialRotation;
        (initialPosition,initialRotation) = GameView(control.position,control.rotation);
        Meet(0);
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
        if (beats == 0 && t > Spotted+.12f) { beats = 1; if (whistle) sound.PlayOneShot(whistle,.55f); }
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
        else
        {
            // Pegada a su espalda mientras corre, hasta entregar el control.
            var (eye,look) = GameView(maikol.Root.position,Quaternion.LookRotation(stage.TransformDirection(getaway)));
            camera.transform.SetPositionAndRotation(eye,Quaternion.Slerp(look,initialRotation,Part(t,Behind,MeetSeconds)));
            camera.fieldOfView = initialFov;
        }
    }

    // Todo depende sólo del reloj de la película: se puede pausar o saltar.
    void Meet(float t)
    {
        if (t < Spotted)
        {
            float u = Part(t,0,Spotted);
            var from = new Vector3(-4.4f,0,-1.6f);
            maikol.Place(On(from.x*(1-u),0,from.z*(1-u)),Yaw(Mathf.Lerp(Mathf.Atan2(-from.x,-from.z)*Mathf.Rad2Deg,8,Ease(u*2-1))));
            maikol.Walk(3.4f);
            maikol.Lean(8,2);
        }
        else if (t < Bolt)
        {
            // Frena en seco, se echa atrás y busca por dónde salir.
            float shock = Part(t,Spotted+.05f,Spotted+.3f), turn = Ease(Part(t,Bolt-.35f,Bolt));
            var stand = Pose.Stand;
            var startled = stand; startled.hips = new(0,1.12f,-.2f); startled.bend = -9; startled.nod = -4; startled.left = new(-.62f,1.72f,.5f); startled.right = new(.58f,1.85f,.42f);
            startled.leftFoot = new(-.24f,.24f,.42f); startled.rightFoot = new(.24f,.24f,-.44f);
            var ready = startled; ready.hips = new(0,1,-.05f); ready.bend = 20; ready.twist = -34; ready.left = new(-.6f,1.35f,-.25f); ready.right = new(.35f,1.5f,.6f);
            maikol.Place(On(0,0,0),Yaw(Mathf.Lerp(8,-62,turn)));
            maikol.Take(shock < 1 ? Pose.Lerp(stand,startled,shock) : Pose.Lerp(startled,ready,Part(t,Bolt-.45f,Bolt)));
        }
        else
        {
            // Acelera los primeros pasos y ya va a toda carrera cuando se retoma el control.
            float length = getaway.magnitude, left = player.sprintSpeed*(MeetSeconds-t), u = Mathf.Clamp01(1-left/length);
            u = Mathf.Max(u,.09f*Ease(Part(t,Bolt,Bolt+.45f)));
            maikol.Place(On(getaway.x*u,0,getaway.z*u),Yaw(Mathf.Atan2(getaway.x,getaway.z)*Mathf.Rad2Deg));
            maikol.Walk(player.sprintSpeed);
            maikol.Lean(16,-9);
        }

        for (int i = 0; i < 2; i++)
        {
            var guard = sentries[i];
            var run = GuardRun[i];
            float seen = Ease(Part(t,Spotted-.1f*i,Spotted+.25f)), side = i == 0 ? 1 : -1;
            if (t < Bolt+.15f*i)
            {
                // Conversando con la linterna baja; al verlo, los dos lo alumbran y uno lo señala.
                guard.Place(On(run[0].x,0,run[0].z),Yaw(Mathf.Lerp(180+58*side,180+7*side,seen)));
                var rest = Pose.Stand; rest.right = new(.42f,1.5f,.42f); rest.hips.y += .015f*Mathf.Sin(t*3+i);
                var alert = Pose.Stand; alert.hips = new(0,1.2f,.1f); alert.bend = 10; alert.right = new(.3f,1.95f,.62f); alert.leftFoot = new(-.2f,.24f,.36f); alert.rightFoot = new(.2f,.24f,-.34f);
                alert.left = i == 0 ? new(-.18f,2.05f,.95f) : new(-.5f,1.7f,.35f);
                guard.Take(Pose.Lerp(rest,alert,seen));
            }
            else
            {
                float u = Part(t,Bolt+.15f*i,MeetSeconds), first = Vector3.Distance(run[0],run[1]), all = first+Vector3.Distance(run[1],run[2]), gone = all*Mathf.Lerp(.36f,1,u);
                bool near = gone < first;
                var spot = near ? Vector3.Lerp(run[0],run[1],gone/first) : Vector3.Lerp(run[1],run[2],(gone-first)/(all-first));
                var way = near ? run[1]-run[0] : run[2]-run[1];
                guard.Place(On(spot.x,0,spot.z),Yaw(Mathf.Atan2(way.x,way.z)*Mathf.Rad2Deg));
                guard.Walk(6.5f);
                guard.Lean(12,0);
            }
            var goal = Vector3.Lerp(guard.Root.position+guard.Root.forward*2.6f,maikol.Root.position+Vector3.up*1.4f,seen);
            beams[i].Illuminate(guard.RightHand.position,goal,seen,Mathf.Lerp(.7f,1.5f,seen),2);
        }
    }

    void FinishEncounter()
    {
        if (ending != 7) return;
        HidePlayer(false);
        foreach (var beam in beams) beam?.Dispose();
        if (stage) Object.Destroy(stage.gameObject);
    }
}
