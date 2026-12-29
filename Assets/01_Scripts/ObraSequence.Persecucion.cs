using UnityEngine;
using Gesto = Rostro.Gesto;
using Pose = ObraActor.Pose;

// Al caer al callejón: los dos de Ciudad Clara recién cerraron el maletero, lo oyen, lo alumbran y salen detrás de él. Termina corriendo hacia la subida.
internal sealed partial class ObraSequence
{
    const float Touch = .36f, Noise = 1.5f, Glare = 2.8f, Flee = 3.4f, Above = 5.1f, HandOff = 6.5f, ChaseSeconds = 7.5f;
    const float Lead = 9.5f;

    // Dónde quedan ellos cuando el jugador retoma el control.
    public static Vector3 HuntStart(Transform control, int agent) => control.TransformPoint(agent == 0 ? -1.1f : 1.2f,0,-Lead-3*agent);

    public void ShowChase(Transform landing, Transform control) =>
        StageChase(8,"Persecución en el callejón",landing,control,"Ciudad Clara ",Cast.guardia,Cast.guardia);

    void HuntShot()
    {
        const string clara = "<color=#6FB7FF>CIUDAD CLARA</color>   ";
        float t = time;
        Hunt(t);
        dialogue.text = t < Noise+.4f ? "" : t < Flee ? clara+"¡Ahí hay otro! ¡Quieto!" : t < Above ? clara+"¡Que no se escape!" :
            t < HandOff ? "<color=#6DFFCD>MAIKOL</color>   ¡Por arriba!" : clara+"¡Se va a trepar! ¡Agárralo!";
        for (int i = 0; i < 2; i++)
            Face(sentries[i].Face,i == (t < Flee ? 1 : 0) ? "CIUDAD CLARA" : "-",t < Noise ? Gesto.Neutral : t < Noise+.4f ? Gesto.Sorpresa : Gesto.Enojo);

        // El golpe de la caída, el del foco en la cara y el trote de la cámara al correr.
        float hit = Mathf.Exp(-9*Mathf.Max(0,t-Touch))*(t > Touch ? .07f : 0)+Mathf.Exp(-9*Mathf.Max(0,t-Glare))*(t > Glare ? .05f : 0), trot = t > Flee && t < Above ? .035f : 0;
        var jolt = motion*(new Vector3(Mathf.Sin(t*83),Mathf.Sin(t*71),0)*hit+new Vector3(Mathf.Sin(t*11),Mathf.Abs(Mathf.Sin(t*11)),0)*trot);
        void Film(Vector3 from, Vector3 to, Vector3 look, float lens, float start, float end) =>
            Shot(On(0,0,0)+stage.TransformVector(Vector3.Lerp(from,to,Part(t,start,end)*motion)+jolt),stage.TransformPoint(look+jolt),lens,0);
        // En primer plano cae Maikol; al fondo, ellos todavía le dan la espalda.
        if (t < Noise) Film(new(1.95f,.6f,4.7f),new(1.55f,.75f,4.1f),new(-.15f,1.2f,-1.5f),45,0,Noise);
        else if (t < Glare) Film(new(2.2f,1.9f,-17.6f),new(1.9f,1.95f,-18.9f),new(.2f,1.75f,-24),Mathf.Lerp(46,36,Ease(Part(t,Noise+.1f,Noise+.45f))),Noise,Glare);
        else if (t < Flee) Film(new(1.15f,1.75f,3.5f),new(.9f,1.8f,3),new(0,1.85f,0),42,Glare,Flee);
        else if (t < Above)
        {
            // Delante de él, con las dos linternas encima.
            var run = stage.InverseTransformPoint(maikol.Root.position);
            float u = Ease(Part(t,Flee,Above));
            Film(run+new Vector3(-.1f,1.2f,5),run+new Vector3(-.5f,1.35f,4.3f),run+new Vector3(.2f,1.6f,-1.5f),Mathf.Lerp(46,52,u),Flee,Above);
        }
        else if (t < HandOff)
        {
            // Lo que él ve: del basurero a los bordes por los que se sube.
            float u = Ease(Part(t,Above+.15f,HandOff-.25f));
            Film(new(1.1f,1.5f,40),new(1.5f,1.7f,41.5f),Vector3.Lerp(new(5.7f,2.2f,49.4f),new(7,10.5f,53),u),50,Above,HandOff);
        }
        else FollowRunner(HandOff,ChaseSeconds);
    }

    // Todo depende sólo del reloj de la película: se puede pausar o saltar.
    void Hunt(float t)
    {
        float heading = Mathf.Atan2(getaway.x,getaway.z)*Mathf.Rad2Deg, gone;
        if (t < Flee)
        {
            gone = 0;
            float drop = Mathf.Clamp01(t/Touch);
            float yaw = t < Noise ? Mathf.Lerp(90,40,Ease(Part(t,.75f,1.3f))) : Mathf.Lerp(186,360+heading,Ease(Part(t,Glare+.26f,Flee)));
            maikol.Place(On(-1.5f*(1-drop),2.4f*(1-drop*drop),0),Yaw(yaw));
            maikol.Act(t < Noise ? Fall : Dazzle,t);
            // Se incorpora y mira para los dos lados: todavía cree que está solo.
            if (t < Noise) maikol.Twist(0,-34*Ease(Part(t,.85f,1.05f))+62*Ease(Part(t,1.15f,1.4f)));
        }
        else
        {
            float u = Part(t,Flee,Above);
            gone = t < Above ? 9*(.4f*u*u+.6f*u) : getaway.z-player.sprintSpeed*(ChaseSeconds-t);
            float drive = 1-Ease(Part(t,Flee,Flee+.7f));
            maikol.Place(On(getaway.x*gone/getaway.z,0,gone),Yaw(heading));
            maikol.Walk(player.sprintSpeed);
            maikol.Lean(15+16*drive,-8-10*drive);
            // Mira una vez por sobre el hombro.
            maikol.Twist(0,-58*Ease(Part(t,Flee+.55f,Flee+.75f))*(1-Ease(Part(t,Flee+1.05f,Flee+1.25f))));
        }
        maikol.Settle(t < Noise ? 0 : t < Flee ? 1 : 2);

        for (int i = 0; i < 2; i++)
        {
            var agent = sentries[i];
            float go = Glare-.3f+.15f*i, seen = Ease(Part(t,Noise+.12f-.1f*i,Noise+.42f));
            if (t < go)
            {
                // Uno termina de cerrar el maletero; el otro lo espera con la linterna baja.
                agent.Place(i == 0 ? On(-.55f,0,-24.1f) : On(1.15f,0,-23.3f),Yaw(i == 0 ? Mathf.Lerp(182,356,seen) : Mathf.Lerp(238,366,seen)));
                int who = i;
                agent.Act(at => Sentry(who,at,Noise+.12f,go),t);
                if (i == 0)
                {
                    float shut = Mathf.Sin(Mathf.PI*Part(t,.5f,1.1f)), on = 1-seen;
                    agent.GrabLeft(Vector3.Lerp(agent.LeftHand.position,On(-.3f,1.3f+.25f*shut,-24.75f),on));
                    agent.GrabRight(Vector3.Lerp(agent.RightHand.position,On(-.8f,1.3f+.25f*shut,-24.75f),on));
                }
                if (agent.Look) agent.Look.Mirar(Vector3.Lerp(i == 0 ? On(-.6f,1.2f,-26) : sentries[0].Neck.position,maikol.Root.position+Vector3.up*2,Ease(Part(t,Noise,Noise+.2f))),.85f);
            }
            else
            {
                float u = Part(t,go,Flee), start = i == 0 ? -24.1f : -23.3f;
                // En la carrera se ven a los dos lados de él y cada vez más cerca.
                bool behind = t >= Flee;
                float at = behind ? gone-Mathf.Lerp(8.5f,4.8f,Part(t,Flee,Above))-1.7f*i : Mathf.Lerp(start,-13-2*i,u*u*.5f+u*.5f);
                agent.Place(On(i == 0 ? behind ? -1.2f : Mathf.Lerp(-.55f,.1f,u) : behind ? 2.5f : Mathf.Lerp(1.15f,2.3f,u),0,at),Yaw(2));
                agent.Walk(7.2f);
                agent.Lean(13+13*(1-Ease(Part(t,go,go+.6f))),-6);
                if (i == 0) agent.GrabLeft(Vector3.Lerp(agent.LeftHand.position,agent.Root.TransformPoint(-.15f,1.75f,.95f),.75f*Ease(Part(t,Flee,Flee+.4f))));
            }
            agent.Settle(t < go ? 0 : 1);
            // En las últimas tomas quedan detrás de la cámara; sus luces siguen encima de él.
            agent.Show(t < Above);
            var goal = Vector3.Lerp(agent.Root.position+agent.Root.forward*2.6f,maikol.Root.position+Vector3.up*.05f,seen);
            beams[i].Illuminate(agent.RightHand.position,goal,seen,Mathf.Lerp(.7f,1.5f,seen),2);
        }
    }

    // Viene cayendo del muro, amortigua con una mano en el suelo y se para.
    static Pose Fall(float at)
    {
        var fly = Pose.Stand; fly.air = true; fly.hips = new(0,1.3f,0); fly.bend = 14; fly.leftFoot = new(-.22f,.62f,.3f); fly.rightFoot = new(.22f,.42f,-.12f); fly.left = new(-.82f,1.95f,.18f); fly.right = new(.82f,2.05f,.1f); fly.grip = -8;
        var land = Pose.Stand; land.hips = new(0,.6f,-.12f); land.bend = 52; land.nod = -26; land.leftFoot = new(-.26f,.24f,.32f); land.rightFoot = new(.27f,.24f,-.36f); land.right = new(.3f,.2f,.62f); land.left = new(-.92f,1.5f,.05f); land.grip = 10;
        var low = land; low.hips.y = .7f; low.bend = 44; low.left = new(-.66f,1.2f,.2f);
        var up = Pose.Stand; up.hips = new(0,1.19f,.02f); up.bend = 14; up.nod = -4; up.leftFoot = new(-.21f,.24f,.24f); up.rightFoot = new(.21f,.24f,-.24f); up.left = new(-.46f,1.32f,.24f); up.right = new(.46f,1.36f,.3f); up.grip = 24;
        return ObraActor.Track(at,(0,fly),(Touch-.04f,fly),(Touch+.12f,land),(Touch+.36f,low),(1.1f,up),(Noise,up));
    }

    // La luz le pega en la cara: se cubre, retrocede, junta fuerza y sale.
    static Pose Dazzle(float at)
    {
        var shield = Pose.Stand; shield.hips = new(0,1.12f,-.12f); shield.bend = -6; shield.twist = -14; shield.left = new(-.06f,2.12f,.48f); shield.right = new(.6f,1.62f,.34f); shield.leftFoot = new(-.22f,.24f,.3f); shield.rightFoot = new(.24f,.24f,-.34f);
        var back = shield; back.hips = new(0,1.05f,-.3f); back.bend = -13; back.left = new(-.14f,2.16f,.42f); back.right = new(.8f,1.8f,.2f); back.grip = -8;
        var coil = Pose.Stand; coil.hips = new(0,.95f,-.1f); coil.bend = 32; coil.twist = 22; coil.nod = -14; coil.left = new(-.4f,1.3f,.5f); coil.right = new(.68f,1.36f,-.12f); coil.leftFoot = new(-.22f,.24f,.34f); coil.rightFoot = new(.24f,.24f,-.42f); coil.grip = 45;
        var push = coil; push.hips = new(0,1.05f,.15f); push.bend = 27; push.twist = -26; push.left = new(-.5f,1.3f,-.42f); push.right = new(.34f,1.56f,.62f);
        return ObraActor.Track(at,(Glare,shield),(Glare+.16f,back),(Glare+.28f,back),(Flee-.14f,coil),(Flee+.02f,push));
    }
}
