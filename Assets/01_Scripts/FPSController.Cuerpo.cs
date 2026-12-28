using FlowState.BodyFlow;
using UnityEngine;
using Pose = ObraActor.Pose;

// El cuerpo de Maikol después del Animator: se inclina al correr, frena, y dibuja sus poses de salto y cornisa.
// Las medidas son metros reales desde el suelo, mirando hacia +z.
public partial class FPSController
{
    struct Key { public float at; public Pose pose; }

    static Key K(float at, float hx, float hy, float hz, float tx, float ty, float tz, float bend, float twist, float nod,
        float lx, float ly, float lz, float rx, float ry, float rz, float a, float b, float c, float d, float e, float f) => new() { at = at, pose = new Pose {
            hips = new(hx,hy,hz), turn = new(tx,ty,tz), bend = bend, twist = twist, nod = nod, left = new(lx,ly,lz), right = new(rx,ry,rz),
            leftFoot = new(a,b,c), rightFoot = new(d,e,f), grip = 16, air = true } };

    //  t    cadera           giro        flex tor cab   mano izquierda   mano derecha     pie izquierdo    pie derecho
    // En el salto los brazos van libres: grados desde el hombro (adelante, hacia afuera, codo), para que la mano dibuje un arco y no una recta.
    static Key[] Free(params Key[] keys)
    {
        for (int i = 0; i < keys.Length; i++) keys[i].pose.free = true;
        return keys;
    }

    // En carrera, el brazo contrario a la pierna tira hacia arriba, los dos se abren en lo alto y bajan cambiados.
    static readonly Key[] Stride = Free(
        K(0,   0,1.26f,.05f,   8,0,0,      18,16,-18, 40,8,85,          -58,10,62,       -.14f,.14f,-.62f,.16f,.8f,.42f),
        K(.14f,0,1.38f,.03f,   6,0,0,      4,20,-10,  98,28,62,         -56,38,42,       -.15f,.34f,-.86f,.16f,.84f,.64f),
        K(.34f,0,1.36f,0,      6,0,0,      8,14,-10,  108,52,42,        -30,68,30,       -.15f,.7f,-.76f, .16f,.68f,.8f),
        K(.54f,0,1.34f,0,      3,0,0,      14,2,-8,   72,72,32,         20,76,30,        -.15f,.76f,-.54f,.16f,.54f,.8f),
        K(.76f,0,1.3f,0,       0,0,0,      16,-10,0,  18,58,40,         56,58,38,        -.15f,.58f,-.36f,.16f,.34f,.6f),
        K(1,   0,1.1f,-.02f,   0,0,0,      26,-14,-14,-32,22,60,        48,26,58,        -.15f,.5f,-.48f, .16f,.24f,.34f));
    // Quieto: se carga con los brazos atrás, los lanza desde los hombros al estirarse, recoge las rodillas, los abre para el equilibrio y busca el suelo.
    static readonly Key[] Hop = Free(
        K(0,   0,1.02f,-.1f,   0,0,0,      38,0,-30,  -58,14,18,        -54,16,20,       -.17f,.2f,.02f,  .17f,.2f,-.02f),
        K(.06f,0,1.18f,-.04f,  0,0,0,      22,0,-22,  8,14,34,          2,15,34,         -.16f,.08f,-.02f,.17f,.06f,-.06f),
        K(.17f,0,1.38f,.03f,   -4,0,0,     -10,0,-12, 96,34,42,         86,36,46,        -.14f,.3f,-.16f, .15f,.24f,-.24f),
        K(.34f,0,1.36f,0,      2,0,0,      12,5,-8,   108,52,36,        98,54,40,        -.18f,.78f,.16f, .18f,.64f,-.04f),
        K(.56f,0,1.34f,0,      2,0,0,      20,3,2,    76,76,24,         66,78,28,        -.2f,.68f,.2f,   .19f,.58f,.04f),
        K(.76f,0,1.34f,0,      0,0,0,      10,0,10,   30,80,22,         24,80,26,        -.18f,.36f,.18f, .18f,.3f,.08f),
        K(.92f,0,1.26f,-.02f,  0,0,0,      18,0,2,    22,64,32,         16,66,34,        -.18f,.24f,.1f,  .18f,.24f,.02f),
        K(1,   0,1.14f,-.05f,  0,0,0,      28,0,-10,  30,38,50,         24,40,52,        -.18f,.24f,.06f, .18f,.24f,0));
    // Cayendo de más arriba: los brazos abiertos aletean para no irse de lado y las piernas esperan el suelo.
    static readonly Pose Drop = Free(K(0, 0,1.32f,0, 4,0,0, 12,0,8, 40,64,34, 34,66,38, -.2f,.46f,.24f, .2f,.32f,-.2f))[0].pose;
    // Cornisa: canto a 2,80 m de los pies y muro a 66 cm.
    static readonly Key Hang = K(0, 0,1.55f,.2f, 0,0,0, 18,0,-22, -.42f,2.85f,.61f, .42f,2.85f,.61f, -.16f,.58f,.3f, .18f,.76f,.3f);
    static readonly Key[] UpHop = { Hang,
        K(.18f,0,1.38f,.12f,   0,0,0,      26,0,-36,  -.42f,2.85f,.61f, .42f,2.85f,.61f, -.18f,.56f,.3f,  .2f,.72f,.3f),
        K(.4f, 0,1.46f,.18f,   0,0,0,      16,0,-38,  -.42f,2.85f,.61f, .42f,2.85f,.61f, -.17f,.46f,.28f, .2f,.84f,.26f),
        K(.62f,0,1.46f,.2f,    0,0,0,      6,8,-30,   -.34f,2.5f,.5f,   .3f,2.72f,.52f,  -.16f,.46f,.12f, .18f,.7f,.24f),
        K(.82f,0,1.62f,.22f,   0,0,0,      12,0,-26,  -.42f,2.93f,.6f,  .42f,2.93f,.6f,  -.16f,.64f,.26f, .18f,.82f,.28f),
        Last(Hang) };
    static readonly Key[] FromGround = {
        K(0,   0,1.02f,-.1f,   0,0,0,      38,0,-30,  -.42f,1.2f,-.52f, .43f,1.16f,-.52f,-.17f,.2f,.02f,  .17f,.2f,-.02f),
        K(.24f,0,1.2f,0,       0,0,0,      20,0,-26,  -.4f,1.7f,.62f,   .4f,1.66f,.6f,   -.16f,.08f,-.02f,.17f,.06f,-.06f), UpHop[3], UpHop[4], Last(Hang) };
    // De un muro a otro: se encoge, empuja con las piernas, se abre al girar y llega con las manos por delante.
    static readonly Key[] WallLeap = {
        K(0,   0,1.18f,.2f,    0,0,0,      26,0,-18,  -.4f,2.1f,.5f,    .4f,2.05f,.5f,   -.18f,.44f,.4f,  .2f,.6f,.4f),
        K(.16f,0,1.3f,.02f,    -8,0,0,     4,20,-10,  -.7f,2,.1f,       .74f,1.9f,.05f,  -.18f,.4f,.36f,  .2f,.52f,.36f),
        K(.44f,0,1.36f,0,      4,0,8,      18,10,-6,  -.84f,2,.02f,     .8f,2.15f,.1f,   -.2f,.8f,.02f,   .22f,.62f,-.2f),
        K(.74f,0,1.36f,-.04f,  -4,0,0,     6,0,-14,   -.44f,2.4f,.5f,   .44f,2.35f,.5f,  -.22f,.66f,.4f,  .24f,.5f,.34f),
        K(1,   0,1.24f,.2f,    0,0,0,      18,0,-22,  -.36f,2.34f,.58f, .36f,2.2f,.58f,  -.18f,.42f,.42f, .18f,.6f,.42f) };
    // El golpe de caer de pie, sin moverse: rodillas y brazos se lo tragan.
    static readonly Pose Absorb = K(0, 0,.94f,-.1f, 0,0,0, 34,0,-20, -.62f,1.24f,.4f, .62f,1.2f,.38f, -.2f,.15f,.05f, .2f,.15f,-.02f).pose;
    static readonly Pose Skid = K(0, 0,1.12f,-.18f, -6,-16,0, 12,10,-6, -.55f,1.5f,.15f, .6f,1.45f,.12f, -.18f,.26f,-.34f, .17f,.24f,.52f).pose;

    static Key Last(Key key) => new() { at = 1, pose = key.pose };

    // Curva continua por las poses, sin detenerse en ninguna.
    static Pose Along(Key[] keys, float t)
    {
        int i = 0;
        while (i < keys.Length-2 && t > keys[i+1].at) i++;
        Key b = keys[i], c = keys[i+1];
        Key a = i > 0 ? keys[i-1] : new Key { at = 2*b.at-c.at, pose = b.pose }, d = i+2 < keys.Length ? keys[i+2] : new Key { at = 2*c.at-b.at, pose = c.pose };
        t = Mathf.Clamp(t,b.at,c.at);
        Pose Between(Pose p, float from, Pose q, float to) => Pose.Mix(p,q,(t-from)/(to-from));
        Pose ab = Between(a.pose,a.at,b.pose,b.at), bc = Between(b.pose,b.at,c.pose,c.at), cd = Between(c.pose,c.at,d.pose,d.at);
        return Between(Between(ab,a.at,bc,c.at),b.at,Between(bc,b.at,cd,d.at),c.at);
    }

    enum Act { Ground, Hang, Stand, Paint, Vault, TopOut, Climb, Roll, Leap, Fall, Crouch, Other }

    ObraActor figure;
    ObraActor.Reel hangReel, shimmyReel, hopReel, hopUpReel, overReel, vaultReel, climbReel;
    Act lastAct;
    bool driving;

    // El Animator acaba de quedar en su pose de reposo.
    void CreateFigure()
    {
        if (!animator || !animator.isActiveAndEnabled || !animator.runtimeAnimatorController || figure != null) return;
        var root = new GameObject("Medida real del cuerpo").transform;
        root.SetParent(transform,false);
        root.localScale = Vector3.one/Mathf.Max(.001f,transform.lossyScale.y);
        root.SetPositionAndRotation(new Vector3(transform.position.x,GetControllerBottomY(),transform.position.z),transform.rotation);
        figure = new ObraActor(animator,root);
        var clips = bodyFlow ? bodyFlow.Profile : null;
        if (!clips) return;
        hangReel = figure.Load(clips.hang);
        shimmyReel = figure.Load(clips.shimmyRight);
        hopReel = figure.Load(clips.hopLeft);
        hopUpReel = figure.Load(clips.hopUp);
        overReel = figure.Load(clips.climbOver);
        vaultReel = figure.Load(clips.vault);
        climbReel = figure.Load(clips.climbUp);
    }

    void PoseBody(float dt)
    {
        if (figure == null || !animator) return;
        if (!animator.isActiveAndEnabled || skating) { figure.Forget(); return; }
        // En pausa el Animator puede no reescribir los huesos: se repite la misma pose, sin acumular.
        if (dt <= 0) { figure.Hold(); if (lastAct == Act.Vault) ClearVault(); return; }
        figure.Root.SetPositionAndRotation(new Vector3(transform.position.x,GetControllerBottomY(),transform.position.z),Quaternion.Euler(0,transform.eulerAngles.y,0));
        // El Animator acaba de devolver el antebrazo a su sitio original.
        figure.Elbows();
        MeasureRun(dt);
        MeasureFall(dt);

        Act act = Act.Ground;
        if (ledge)
        {
            act = PaintingOnLedge ? Act.Paint : ledgeStanding || ledgeMoving && ledgeMove.stand ? Act.Stand : Act.Hang;
            PoseOnLedge(dt);
        }
        else if (isParkouring && bodyFlowTraversal.Action == BodyFlowAction.Vault) { act = Act.Vault; PoseVault(); }
        else if (isParkouring && bodyFlowTraversal.Action == BodyFlowAction.TopOut) { act = Act.TopOut; PoseClimbOver(); }
        else if (isParkouring) { act = Act.Other; figure.Blend(Along(WallLeap,bodyFlowTraversal.Progress),1); }
        else if (isClimbing) { act = Act.Climb; PoseClimb(dt); }
        else if (isAirRolling) act = Act.Roll;
        else if (leaping) { act = Act.Leap; PoseLeap(); }
        else if (!stableGrounded && airborneAnimationTime > minimumFallingAirTime) { act = Act.Fall; figure.Blend(Falling(),1); }
        else if (IsCrouched)
        {
            // La espalda menos doblada y la vista al frente.
            act = Act.Crouch;
            figure.Lean(-12,-30);
        }
        else PoseRun(dt);
        if (act is Act.Ground or Act.Crouch) TakeImpact(act);
        // El salto entra casi de golpe: si se funde despacio, la carga de las piernas no se alcanza a ver. Arriba de un borde termina agachado: se endereza con calma.
        figure.Settle((int)act,act == Act.Leap ? .05f : act == Act.Vault ? .1f : lastAct == Act.TopOut ? .34f : .15f,dt);
        if (act == Act.Vault) ClearVault();
        lastAct = act;
    }

    // ---- Peso: un muelle amortiguado que recibe golpes y vuelve a cero.
    float impact, impactSpeed;
    bool aloft;

    static void Spring(ref float at, ref float speed, float goal, float hertz, float damping, float dt)
    {
        float w = hertz*2*Mathf.PI;
        for (dt = Mathf.Min(dt,.1f); dt > 0; dt -= .02f)
        {
            float slice = Mathf.Min(dt,.02f);
            speed += ((goal-at)*w-2*damping*speed)*w*slice;
            at += speed*slice;
        }
    }

    void MeasureFall(float dt)
    {
        bool flying = !stableGrounded && !ledge && !isClimbing && !isParkouring;
        if (aloft && !flying && stableGrounded) impactSpeed = Mathf.Clamp(-lastAirborneVerticalSpeed*.5f,0,5);
        aloft = flying;
        if (stableGrounded) leaping = false;
        Spring(ref impact,ref impactSpeed,0,2,.6f,dt);
    }

    void TakeImpact(Act act)
    {
        if (Mathf.Abs(impact) < .004f) return;
        float still = act == Act.Ground ? 1-Mathf.InverseLerp(.5f,3,currentPlanarSpeed) : 0, down = Mathf.Clamp01(impact/.17f);
        if (still > 0) figure.Blend(Absorb,SmoothStep01(down)*still);
        // En movimiento el golpe se va en el paso: baja menos y el torso sigue de largo.
        figure.Sink(impact*(act == Act.Crouch ? .4f : .6f*(1-still)),impact*60*(1-still));
    }

    // ---- Correr: el cuerpo entero se ladea en las curvas y el torso va adelante de la velocidad.
    float runLean, runBank, runYaw, runSpeed, surgeAt = -999, skidAt = -999;
    bool skidMirrored;

    // Positivo: el pie izquierdo va adelante.
    float LeftAhead => Vector3.Dot(figure.leftLeg[2].position-figure.rightLeg[2].position,transform.forward);

    void MeasureRun(float dt)
    {
        float yaw = transform.eulerAngles.y, turning = Mathf.DeltaAngle(runYaw,yaw)/dt*Mathf.Deg2Rad, speed = currentPlanarSpeed;
        if (speed > runSpeed+3*dt && runSpeed < walkSpeed*.6f && driving) surgeAt = Time.time;
        bool running = stableGrounded && !isClimbing && !isParkouring && !IsCrouched && !graffitiMode;
        if (running && !driving && speed > 6 && Time.time-skidAt > .5f) { skidAt = Time.time; skidMirrored = LeftAhead > 0; }
        float lean = !running ? 0 : speed < 5 ? .8f*speed : Mathf.Lerp(4,12,(speed-5)/3.5f);
        if (running && Time.time-surgeAt < .18f) lean += 8;
        float blend = 1-Mathf.Exp(-dt/.09f);
        runLean = Mathf.Lerp(runLean,lean,blend);
        runBank = Mathf.Lerp(runBank,running ? -Mathf.Clamp(.55f*speed*turning,-12,12) : 0,blend);
        runYaw = yaw;
        runSpeed = speed;
    }

    void PoseRun(float dt)
    {
        // El hombro contrario al pie que va adelante, un poco más marcado que en el clip.
        float swing = Mathf.Clamp(LeftAhead/.9f,-1,1)*7*Mathf.InverseLerp(3,8,currentPlanarSpeed);
        figure.Tilt(runLean*.35f,runBank);
        figure.Lean(runLean*.65f,-runLean*.7f);
        figure.Twist(swing,-swing-runBank*.6f);
        float t = Time.time-skidAt, skid = driving ? 0 : Mathf.Min(t/.1f,(.46f-t)/.22f);
        if (skid > 0) figure.Blend(skidMirrored ? Skid.Mirrored() : Skid,SmoothStep01(skid));
    }

    // ---- Saltos
    bool leaping, leapMirrored;
    float leapStride;

    void BeginLeap()
    {
        if (figure == null) return;
        leaping = true;
        leapStride = Mathf.InverseLerp(2,5,currentPlanarSpeed);
        // La pierna que ya va adelante es la que sube.
        leapMirrored = LeftAhead > 0;
    }

    void PoseLeap()
    {
        // El reloj del salto es la velocidad vertical: arriba es la mitad, sea cual sea la altura.
        float t = .5f-verticalVelocity/(2*Mathf.Sqrt(jumpHeight*-2*gravity));
        var pose = Pose.Mix(Along(Hop,t),Along(Stride,t),leapStride);
        if (leapMirrored) pose = pose.Mirrored();
        // Si la caída sigue de largo, los brazos se abren y aletean.
        figure.Blend(Pose.Mix(pose,Falling(),SmoothStep01(Mathf.InverseLerp(1,1.4f,t))),1);
    }

    static Pose Falling()
    {
        var pose = Drop;
        float beat = Time.time*7;
        pose.left += new Vector3(20*Mathf.Sin(beat),9*Mathf.Cos(beat),0);
        pose.right += new Vector3(20*Mathf.Sin(beat+2.4f),9*Mathf.Cos(beat+2.4f),0);
        pose.twist = 5*Mathf.Sin(beat+1.2f);
        pose.leftFoot.z += .07f*Mathf.Sin(beat*.6f);
        pose.rightFoot.z -= .07f*Mathf.Sin(beat*.6f);
        return pose;
    }

    // ---- Vallas, con el clip: despega con un pie, pasa las piernas por delante, se apoya en el canto y cae corriendo.
    // Del clip sale sólo la pose; avanza el jugador. Segundos en que las piernas ya van arriba, la cadera pasa sobre las manos, y sigue corriendo al otro lado.
    const float VaultTucked = .47f, VaultOver = .5f, VaultEnd = 1, VaultReach = 1.9f;
    // De las medidas del clip a las de Maikol, con la suela en el piso.
    const float VaultScale = 1.51f, VaultSole = -.18f;
    Vector3 vaultPlant, vaultCrest, vaultAhead;
    float vaultPhase, vaultIn, vaultOut, vaultTravel, vaultFrom, vaultArc, vaultDepth;
    bool vaultMirrored;

    float VaultTime => vaultPhase < .48f ? Mathf.Lerp(vaultFrom,VaultTucked,vaultPhase/.48f) : vaultPhase < .52f ? Mathf.Lerp(VaultTucked,VaultOver,(vaultPhase-.48f)/.04f) :
        Mathf.Lerp(VaultOver,VaultEnd,(vaultPhase-.52f)/.48f);

    // Metros del centro de algo profundo a donde se apoya: cerca del canto de salida.
    static float VaultSpan(float depth) => Mathf.Max(0,depth*.5f-.3f);

    void BeginVault(Vector3 crest, float depth, Vector3 start, Vector3 ahead, float travel)
    {
        // Sobre algo profundo se sostiene la pose mientras dura; sobre una valla, el cruce es un instante.
        float middle = Mathf.Max(.2f,Vector3.Dot(crest-start,ahead)), span = VaultSpan(depth);
        vaultIn = Mathf.Max(.15f,middle-span);
        vaultOut = Mathf.Min(travel-.1f,Mathf.Max(vaultIn+.01f,middle+span));
        vaultTravel = travel;
        vaultPhase = vaultArc = 0;
        vaultAhead = ahead;
        vaultDepth = depth;
        vaultCrest = start+ahead*Vector3.Dot(crest-start,ahead);
        vaultCrest.y = crest.y;
        vaultPlant = vaultCrest+ahead*span+Vector3.up*.12f;
        if (vaultReel == null) return;
        // De cerca se salta los primeros pasos. Despega con la pierna que le toca.
        vaultFrom = 0;
        while (vaultFrom < .2f && (vaultReel.At(0,VaultTucked).z-vaultReel.At(0,vaultFrom).z)*VaultScale > vaultIn) vaultFrom += .01f;
        vaultMirrored = vaultReel.At(3,vaultFrom).z > vaultReel.At(4,vaultFrom).z != LeftAhead > 0;
    }

    float VaultPhaseAt(float walked) => walked < vaultIn ? .48f*walked/vaultIn : walked < vaultOut ? Mathf.Lerp(.48f,.52f,(walked-vaultIn)/(vaultOut-vaultIn)) :
        Mathf.Lerp(.52f,1,(walked-vaultOut)/Mathf.Max(.01f,vaultTravel-vaultOut));

    void PoseVault()
    {
        if (vaultReel == null) return;
        float s = VaultTime, floor = figure.Root.position.y-vaultArc;
        float Height(float seconds) => floor+vaultReel.At(0,seconds).y*VaultScale+VaultSole;
        figure.Show(vaultReel,s,vaultMirrored,1);
        // La cadera pasa a un palmo del canto, sea alto o bajo; despega y cae como en el clip.
        float over = SmoothStep01(Mathf.InverseLerp(.1f,VaultTucked,s))*(1-SmoothStep01(Mathf.InverseLerp(.68f,.92f,s)));
        var hips = transform.position;
        hips.y = Height(s)+over*(Mathf.Max(vaultPlant.y+.14f,floor+1)-Height(.6f));
        figure.Hips.position = hips;
        float hold = SmoothStep01(Mathf.Min((s-.44f)/.08f,(.78f-s)/.1f));
        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1 : 1;
            // Las palmas quedan clavadas en el canto mientras el cuerpo pasa.
            var (hand,shoulder) = i == 0 ? (figure.LeftHand,figure.LeftShoulder) : (figure.RightHand,figure.RightShoulder);
            var palm = vaultPlant+transform.right*(side*.38f);
            float reach = hold*Mathf.InverseLerp(1.15f,.8f,Vector3.Distance(shoulder.position,palm));
            if (reach <= 0) continue;
            figure.Grab(i,Vector3.Lerp(hand.position,palm,reach),-vaultAhead+transform.right*(side*.5f));
            figure.Hand(i,transform.forward+transform.right*(side*.6f),Vector3.up,-10,reach);
        }
    }

    // Ningún pie atraviesa el obstáculo ni entra al piso. Va después de fundir con la carrera, que si no lo vuelve a meter.
    void ClearVault()
    {
        if (vaultReel == null) return;
        float floor = figure.Root.position.y-vaultArc, clear = vaultCrest.y+.32f, walked = vaultPhase < .48f ? vaultPhase/.48f*vaultIn : vaultTravel;
        for (int i = 0; i < 2; i++)
        {
            var leg = i == 0 ? figure.leftLeg : figure.rightLeg;
            Vector3 foot = leg[2].position, goal = foot;
            float along = Vector3.Dot(foot-vaultCrest,vaultAhead), edge = Mathf.Abs(along)-vaultDepth*.5f;
            // Saltando pegado, el pie sube tan rápido como puede y mientras tanto espera delante de la cara.
            goal.y = Mathf.Max(foot.y,floor+.2f,Mathf.Min(floor+.35f+walked*3,Mathf.Lerp(floor,clear,SmoothStep01(Mathf.InverseLerp(.5f,.2f,edge)))));
            if (along < 0 && goal.y < clear)
                goal -= vaultAhead*Mathf.Max(0,.34f-edge-.6f*Mathf.InverseLerp(clear-.25f,clear,goal.y));
            if (goal == foot) continue;
            var sole = leg[2].rotation;
            ObraActor.Reach(leg,goal,figure.Bend(i,false)+vaultAhead*.05f);
            leg[2].rotation = sole;
        }
    }

    // ---- Subirse a un borde, con el clip: las manos no se mueven del canto, pasa un pie por encima, después el otro, y termina agachado arriba.
    // En el clip: alto y plano del canto, y el segundo en que la cadera llega a lo más alto. Scale lo lleva a las medidas de Maikol y Pace es su velocidad.
    const float ClipLip = 1.77f, ClipWall = .43f, ClipScale = 1.18f, ClipTop = 1, ClipPace = 1.2f;
    Vector3 topLip, topAhead, topTravel;
    // Segundo en que parte el clip, y metros del canto a lo que haya enfrente.
    float overFrom, overRoom;

    float OverTime => Mathf.Lerp(overFrom,ClipTop,bodyFlowTraversal.Progress);
    // Con los pies en el aire se avanza hasta donde va a quedar parado.
    float OverTravel(float seconds) => SmoothStep01(Mathf.InverseLerp(.6f,.97f,seconds));
    Vector3 OnLip(Vector3 clip) => topLip+(Vector3.Cross(Vector3.up,topAhead)*clip.x+Vector3.up*(clip.y-ClipLip)+topAhead*(clip.z-ClipWall))*ClipScale;

    // Dónde queda el cuerpo pegado al muro antes de subir. Deja listo el clip: parte a la altura a la que ya está la cadera.
    Vector3 ApproachLip(Vector3 landing, Vector3 normal, out float duration)
    {
        topAhead = -Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
        float top = landing.y-(transform.position.y-GetControllerBottomY());
        var from = new Vector3(transform.position.x,top-.12f,transform.position.z);
        bool found = Physics.Raycast(from,topAhead,out var face,3,movementCollisionMask | parkourMask,QueryTriggerInteraction.Ignore) && !IsSelf(face.collider);
        var hug = found ? new Vector3(face.point.x,transform.position.y,face.point.z)-topAhead*HangDistance : transform.position;
        topLip = new Vector3(hug.x,top,hug.z)+topAhead*HangDistance;
        duration = 0;
        if (overReel == null) return hug;
        overFrom = .1f;
        while (overFrom < .45f && OnLip(overReel.At(0,overFrom)).y < figure.Hips.position.y) overFrom += .01f;
        duration = (ClipTop-overFrom)/ClipPace;
        overRoom = Physics.Raycast(topLip+Vector3.up*1.1f-topAhead*.3f,topAhead,out face,3,movementCollisionMask | parkourMask,QueryTriggerInteraction.Ignore) && !IsSelf(face.collider) ? face.distance-.3f : 9;
        topTravel = Vector3.ProjectOnPlane(landing-OnLip((overReel.At(3,ClipTop)+overReel.At(4,ClipTop))*.5f),Vector3.up);
        return hug;
    }

    void PoseClimbOver()
    {
        if (overReel == null) return;
        // El clip termina en cuclillas con los pies recién llegando; aquí ya los apoya, para salir de ahí poniéndose de pie.
        float s = OverTime, plant = SmoothStep01(Mathf.InverseLerp(.8f,.98f,s));
        var travel = topTravel*OverTravel(s);
        var hips = OnLip(overReel.At(0,s))+travel+Vector3.up*(.12f*plant);
        hips -= topAhead*Mathf.Max(0,Vector3.Dot(hips-topLip,topAhead)-overRoom+.42f);
        figure.Show(overReel,s,false,1);
        figure.Hips.position = hips;
        // Con una pared enfrente no cabe echado adelante: se endereza desde la cintura lo que haga falta.
        var spine = figure.Neck.position-hips;
        float ahead = Vector3.Dot(spine,topAhead), room = overRoom-.42f-Vector3.Dot(hips-topLip,topAhead);
        if (ahead > room)
        {
            float back = (Mathf.Asin(Mathf.Clamp01(ahead/spine.magnitude))-Mathf.Asin(Mathf.Clamp(room/spine.magnitude,-.3f,1)))*Mathf.Rad2Deg*1.3f;
            figure.Lean(-back,back*.5f);
        }
        // La palma queda plantada en el canto hasta que suelta, aunque el clip la levante o la deslice al empujar.
        Vector3 Palm(int i)
        {
            var palm = OnLip(overReel.At(1+i,Mathf.Min(s,.62f)));
            palm.y = Mathf.Min(palm.y,topLip.y+.09f);
            return palm;
        }
        float Hold(int i) => 1-SmoothStep01(Mathf.InverseLerp(.73f,.88f,s+.04f*i));
        // Las manos mandan mientras sostienen: si los brazos no alcanzan, el cuerpo va hacia ellas.
        for (int i = 0; i < 2; i++)
        {
            var way = Palm(i)-(i == 0 ? figure.LeftShoulder : figure.RightShoulder).position;
            figure.Hips.position += way.normalized*(Mathf.Max(0,way.magnitude-.7f)*.6f*Hold(i));
        }
        for (int i = 0; i < 2; i++)
        {
            // La zapatilla es más grande que la del clip: contra el muro se aparta, y arriba pisa más alto.
            var foot = OnLip(overReel.At(3+i,s));
            float over = SmoothStep01(Mathf.InverseLerp(-.2f,.1f,foot.y-topLip.y));
            // Primero avanza el derecho, que es el que sube antes. Ninguno entra al canto sin haberlo pasado por arriba.
            foot += topTravel*SmoothStep01(i == 0 ? Mathf.InverseLerp(.74f,1,s) : Mathf.InverseLerp(.6f,.92f,s))+Vector3.up*(.09f*over)-topAhead*(.16f*(1-over));
            float inside = SmoothStep01(Mathf.InverseLerp(-.28f,-.08f,Vector3.Dot(foot-topLip,topAhead)));
            foot.y = Mathf.Lerp(Mathf.Max(foot.y,Mathf.Lerp(foot.y,topLip.y+.24f,inside)),topLip.y+.24f,plant);
            var leg = i == 0 ? figure.leftLeg : figure.rightLeg;
            var sole = Quaternion.Slerp(leg[2].rotation,figure.Sole(i),plant);
            ObraActor.Reach(leg,foot,figure.Bend(i,false)+topAhead*.1f);
            float cramped = Mathf.InverseLerp(overRoom-.34f,overRoom-.12f,Vector3.Dot(leg[1].position-topLip,topAhead));
            if (cramped > 0)
            {
                // La rodilla se abre antes de entrar a la pared.
                Quaternion thigh = leg[0].rotation, shin = leg[1].rotation;
                Knee(leg,foot,i == 0 ? -1 : 1,overRoom-Vector3.Dot(transform.position-topLip,topAhead));
                leg[0].rotation = Quaternion.Slerp(thigh,leg[0].rotation,cramped);
                leg[1].rotation = Quaternion.Slerp(shin,leg[1].rotation,cramped);
            }
            leg[2].rotation = sole;
            if (Hold(i) <= 0) continue;
            var arm = i == 0 ? figure.leftArm : figure.rightArm;
            var palm = arm[2].rotation;
            figure.Grab(i,Vector3.Lerp(arm[2].position,Palm(i),Hold(i)),figure.Bend(i,true)-topAhead*.05f);
            arm[2].rotation = palm;
        }
    }

    // ---- Apoyos: cada mano y cada pie se queda donde se agarró hasta que el cuerpo lo deja atrás. Entonces busca el siguiente, de a uno por par.
    struct Grip { public Vector3 from, at; public float t; }

    // Manos 0 y 1, pies 2 y 3.
    readonly Grip[] grips = new Grip[4];
    int gripFrame = -9;
    bool gripFresh;
    Vector3 climbVelocity, climbedFrom;
    float wallDepth;

    // Cuánto va en el aire esa mano o ese pie: 0 apoyado, 1 a medio camino.
    float Lifted(int i) => Mathf.Sin(grips[i].t*Mathf.PI);

    // Al bajar, el cuerpo no se adelanta a los pies: frena mientras el más alto queda cerca de la cadera, y sigue cuando ese pie baja.
    float DescentSpeed(float speed) => Time.frameCount > gripFrame+1 ? speed : Mathf.Min(speed,12*Mathf.Max(0,Mathf.Min(Below(2),Below(3))-.77f));
    float Below(int foot) => transform.position.y-grips[foot].at.y;
    // El que frena al cuerpo tiene que soltarse aunque esté casi en su sitio; si no, los dos se esperan.
    bool Blocks(int foot) => climbInput < 0 && Below(foot) < .89f;

    // Al empezar, todo queda apoyado donde está.
    void RefreshGrips(float dt)
    {
        gripFresh = Time.frameCount > gripFrame+1;
        gripFrame = Time.frameCount;
        var moved = gripFresh ? Vector3.zero : Vector3.ClampMagnitude(Vector3.ProjectOnPlane(transform.position-climbedFrom,transform.forward)/dt,3.5f);
        climbedFrom = transform.position;
        climbVelocity = gripFresh ? Vector3.zero : Vector3.Lerp(climbVelocity,moved,1-Mathf.Exp(-dt/.05f));
    }

    // Con cue, el pie sale junto con su mano en vez de esperar a quedarse atrás.
    Vector3 Take(int i, Vector3 home, float slack, float seconds, float lift, float dt, bool cue = false)
    {
        ref var grip = ref grips[i];
        if (gripFresh || (grip.at-home).sqrMagnitude > 1.2f) grip = new Grip { from = home, at = home, t = 1 };
        if (grip.t < 1)
        {
            grip.t = Mathf.Min(1,grip.t+dt/seconds);
            // Cae adelante de su sitio, para que el cuerpo lo alcance. Apunta mientras va por el aire: si el cuerpo frena a mitad de paso, no pisa de más.
            var goal = home+Vector3.ClampMagnitude(climbVelocity*(seconds*(1-grip.t)),.45f)+Vector3.ClampMagnitude(climbVelocity,1)*slack*.8f;
            grip.at = Vector3.Lerp(grip.from,goal,SmoothStep01(grip.t));
        }
        else if (grips[i^1].t > .72f && (grip.at-home).magnitude > (cue ? slack*.25f : slack))
        {
            grip.from = grip.at;
            grip.t = 0;
        }
        return grip.at+(Vector3.up*.3f-transform.forward)*(lift*Lifted(i));
    }

    // El muro frente a esa parte del cuerpo. Si ahí hay un hueco, el plano del resto.
    Vector3 OnWall(float x, float y, float gap)
    {
        const float behind = .2f;
        var from = figure.Root.TransformPoint(x,y,-behind);
        bool found = Physics.Raycast(from,transform.forward,out var hit,wallDepth+behind+.3f,movementCollisionMask | parkourMask,QueryTriggerInteraction.Ignore) && !IsSelf(hit.collider);
        return from+transform.forward*((found ? hit.distance : wallDepth+behind)-gap);
    }

    // La rodilla va al frente, como sube una persona, y se abre hacia afuera sólo lo que el muro la obliga. wall: metros del cuerpo al muro.
    void Knee(Transform[] leg, Vector3 ankle, float half, float wall)
    {
        const float open = 10, widest = 42, thickness = .1f;
        Vector3 ahead = transform.forward, down = (ankle-leg[0].position).normalized;
        ObraActor.Reach(leg,ankle,ahead);
        var bend = Vector3.ProjectOnPlane(leg[1].position-leg[0].position,down);
        float room = wall-thickness-Vector3.Dot(leg[1].position-bend-transform.position,ahead), needed = Vector3.Dot(bend,ahead);
        float turn = needed > .01f ? Mathf.Clamp(Mathf.Acos(Mathf.Clamp01(room/needed))*Mathf.Rad2Deg,open,widest) : open;
        ObraActor.Reach(leg,ankle,Quaternion.AngleAxis(-half*turn,down)*Vector3.ProjectOnPlane(ahead,down));
    }

    // ---- Trepar: manos y pies quietos en el muro y el cuerpo moviéndose entre ellos.
    void PoseClimb(float dt)
    {
        RefreshGrips(dt);
        wallDepth = GetClimbSurfaceOffset();
        if (Physics.Raycast(transform.position,transform.forward,out var face,1.6f,movementCollisionMask | parkourMask,QueryTriggerInteraction.Ignore) && !IsSelf(face.collider)) wallDepth = face.distance;
        if (!climbAllowSideways && climbReel != null && climbCollider.GetComponentInParent<ClimbableSurface>() is { } ladder) { PoseLadder(ladder,dt); return; }
        float pace = Mathf.Clamp01(climbVelocity.magnitude/1.6f), seconds = Mathf.Lerp(.34f,.21f,pace), side = Vector3.Dot(climbVelocity,transform.right), rise = climbVelocity.y;
        // Quieto descansa sobre una pierna casi estirada, con el otro pie más arriba; en marcha los dos dan el mismo paso.
        float apart = .13f*(1-pace), slack = Mathf.Lerp(.07f,.22f,pace);
        const float gap = .36f;
        float tread = .48f-.09f*Mathf.Clamp01(-rise);
        Vector3 leftHold = OnWall(-.34f,2.43f+apart*.7f,.06f), rightHold = OnWall(.34f,2.43f-apart*.7f,.06f);
        Vector3 left = Take(0,leftHold,slack,seconds,.14f,dt), right = Take(1,rightHold,slack,seconds,.14f,dt);
        Vector3 leftHome = OnWall(-.18f,tread-apart,gap), rightHome = OnWall(.18f,tread+apart,gap);
        // Sale el pie más atrasado: si partiera el que ya está bien puesto, la otra pierna se doblaría esperándolo.
        bool leftFirst = (grips[2].at-leftHome).sqrMagnitude > (grips[3].at-rightHome).sqrMagnitude;
        Vector3 leftFoot = Take(2,leftHome,slack*1.2f,seconds,.1f,dt,Blocks(2) || grips[1].t < .4f && leftFirst), rightFoot = Take(3,rightHome,slack*1.2f,seconds,.1f,dt,Blocks(3) || grips[0].t < .4f && !leftFirst);
        float reach = Lifted(0)-Lifted(1), step = Lifted(2)-Lifted(3);
        // El peso va al pie apoyado: esa cadera baja, la del pie que sube se levanta con él, y el hombro contrario busca arriba.
        var pose = new Pose { hips = new(.05f*step+.03f*Mathf.Clamp(side,-1,1),1.3f+.04f*(Lifted(2)+Lifted(3))+.012f*Mathf.Sin(Time.time*2.1f),wallDepth-.54f),
            turn = new(0,5*step,-7*step-5*Mathf.Clamp(side,-1,1)), bend = 20, twist = 16*reach, nod = -20-10*Mathf.Clamp(rise,-2.4f,1), grip = 0, air = true,
            left = figure.Root.InverseTransformPoint(left), right = figure.Root.InverseTransformPoint(right),
            leftFoot = figure.Root.InverseTransformPoint(leftFoot), rightFoot = figure.Root.InverseTransformPoint(rightFoot) };
        figure.Blend(pose,1);
        figure.Twist(0,18*Mathf.Clamp(side,-1,1)-9*reach,7*step-5*reach);
        for (int i = 0; i < 2; i++)
        {
            float half = i == 0 ? -1 : 1, held = 1-Lifted(i), swing = Lifted(2+i);
            // El torso se movió después de poner las manos: vuelven a su agarre, con los codos colgando.
            figure.Grab(i,i == 0 ? left : right,transform.right*(half*.5f)-Vector3.up-transform.forward*.25f);
            figure.Hand(i,Vector3.up+transform.right*(half*.25f)+transform.forward*.12f,-transform.forward+Vector3.up*.2f,18+14*held,.4f+.6f*held);
            var leg = i == 0 ? figure.leftLeg : figure.rightLeg;
            Knee(leg,i == 0 ? leftFoot : rightFoot,half,wallDepth);
            // En el aire la punta cae; al estirarse la pierna, empuja con ella.
            float stretched = Mathf.InverseLerp(.9f,1.01f,Vector3.Distance(leg[0].position,leg[2].position));
            leg[2].rotation = Quaternion.AngleAxis(half*7,Vector3.up)*Quaternion.AngleAxis(-Mathf.Lerp(14,-18,Mathf.Max(swing,stretched*.7f)),transform.right)*figure.Sole(i);
        }
    }

    // ---- Escala: el cuerpo entero del clip de trepar, y manos y pies en los peldaños. Cada uno sube de a dos y los demás esperan: mano derecha, pie izquierdo,
    // mano izquierda, pie derecho. Todo sale de cuántos peldaños lleva subidos, así que al bajar es la misma película hacia atrás.
    // Medidas en peldaños: cada uno es media vuelta del clip, y la otra media es la misma en espejo.
    const float LadderReach = .385f, LadderRest = .55f, HandOff = .9f, HandOn = 1.54f, FootOff = .55f, FootOn = 1.45f;
    float ladderLag, ladderLagSpeed, ladderStill;

    void PoseLadder(ClimbableSurface ladder, float dt)
    {
        float counted = ladder.Count(figure.Root.position.y+LadderReach);
        // Quieto, se acomoda donde los cuatro apoyos quedan puestos; al seguir, vuelve de a poco.
        bool moving = climbInput != 0;
        float settle = Mathf.Round(counted-LadderRest)+LadderRest-counted;
        if (gripFresh) (ladderLag,ladderLagSpeed,ladderStill) = (settle,0,1);
        ladderLag = Mathf.SmoothDamp(ladderLag,moving ? 0 : settle,ref ladderLagSpeed,moving ? .3f : .13f,9,dt);
        ladderStill = Mathf.MoveTowards(ladderStill,moving ? 0 : 1,dt/.2f);
        float at = counted+ladderLag, half = at-.75f, along = half-Mathf.Floor(half);
        bool mirrored = (Mathf.FloorToInt(half)&1) != 0;
        float breath = ladderStill*Mathf.Sin(Time.time*2.1f);

        // La costura entre una media vuelta y la siguiente se funde.
        float seam = SmoothStep01(Mathf.InverseLerp(.8f,1,along));
        figure.Show(climbReel,LadderClip(along),mirrored,1);
        var hips = climbReel.At(0,LadderClip(along),mirrored);
        if (mirrored) hips.x -= .14f; else hips.x += .14f;
        if (seam > 0)
        {
            figure.Show(climbReel,LadderClip(along-1),!mirrored,seam);
            var next = climbReel.At(0,LadderClip(along-1),!mirrored);
            next.x += mirrored ? .14f : -.14f;
            hips = Vector3.Lerp(hips,next,seam);
        }
        const float scale = ObraActor.PlayerScale;
        figure.Hips.position = figure.Root.position+transform.right*(hips.x*scale*.8f)+transform.forward*(wallDepth-.12f+(hips.z-.16f)*scale)
            +Vector3.up*((.97f+(hips.y-.97f)*.55f)*scale-.13f+ladderLag*ladder.rungGap+.012f*breath);

        for (int i = 0; i < 2; i++)
        {
            float side = i == 0 ? -1 : 1;
            var foot = Rung(ladder,at,1-i,FootOff,FootOn,1,out float step);
            var hand = Rung(ladder,at,i,HandOff,HandOn,4,out float reach);
            var leg = i == 0 ? figure.leftLeg : figure.rightLeg;
            foot += transform.right*(side*.17f)+Vector3.up*.12f-transform.forward*(.2f+.2f*step);
            ObraActor.Reach(leg,foot,figure.Bend(i,false)+transform.forward*.2f);
            leg[2].rotation = Quaternion.AngleAxis(side*7,Vector3.up)*Quaternion.AngleAxis(24*step-6,transform.right)*figure.Sole(i);
            hand += transform.right*(side*.27f)-Vector3.up*.03f-transform.forward*(.05f+.2f*reach);
            figure.Grab(i,hand,figure.Bend(i,true)-Vector3.up*.2f);
            figure.Hand(i,Vector3.up+transform.right*(side*.2f)+transform.forward*.12f,-transform.forward+Vector3.up*.2f,18+14*(1-reach),.4f+.6f*(1-reach));
        }
    }

    // Segundos del clip en cada punto de la media vuelta: suelta la mano, la lleva arriba, se toma y tira.
    static float LadderClip(float along) =>
        along < .15f ? .92f+along*1.53f : along < .45f ? Mathf.Lerp(1.15f,1.42f,(along-.15f)/.3f) : along < .79f ? Mathf.Lerp(1.42f,1.7f,(along-.45f)/.34f) : 1.7f+(along-.79f)*1.05f;

    // Dónde va ese apoyo: quieto en un peldaño, o en el aire hacia el de dos más arriba. air: 0 apoyado, 1 a medio camino.
    Vector3 Rung(ClimbableSurface ladder, float at, int turn, float off, float on, int above, out float air)
    {
        float since = at-turn+1-off;
        int round = Mathf.FloorToInt(since*.5f)*2;
        float way = Mathf.Clamp01((since-round)/(on-off));
        // Si se detiene con uno en el aire, lo apoya en el más cercano.
        way = Mathf.Lerp(way,Mathf.Round(way),SmoothStep01(ladderStill));
        air = Mathf.Sin(way*Mathf.PI);
        int from = round+turn+above-2;
        return new Vector3(transform.position.x,Mathf.Lerp(ladder.Height(from),ladder.Height(from+2),SmoothStep01(way)),transform.position.z)+transform.forward*wallDepth;
    }

    // ---- Colgado: la pose y las ventanas en que las manos sueltan y vuelven a tomar el borde.
    (Pose pose, Vector2 release, Vector2 grab) HangPose()
    {
        if (!ledgeMoving)
        {
            // Respira y va pasando el peso de un brazo al otro.
            var still = Hang.pose;
            float weight = Mathf.Sin(Time.time*.8f)*(1-Mathf.Abs(ledgeLean));
            still.hips += new Vector3(.045f*weight,.014f*Mathf.Sin(Time.time*2.1f)-.02f*weight*weight,0);
            still.turn.z = -3*weight;
            still.twist = 4*weight;
            return (still,default,default);
        }
        float t = ledgeMove.Progress;
        if (!ledgeMove.from) return (Along(FromGround,ledgeMove.length > .2f ? t : 1),default,new(.6f,.92f));
        if (LeapingUp) return (Hang.pose,new(.3f,.4f),new(.47f,.57f));
        if (ledgeMove.up) return (Along(UpHop,t),new(.3f,.52f),new(.74f,.92f));
        return SideHopping(out _) ? (Hang.pose,new(.32f,.42f),new(.68f,.8f)) : (Hang.pose,new(.12f,.4f),new(.55f,.95f));
    }
}
