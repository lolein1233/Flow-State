using FlowState.BodyFlow;
using UnityEngine;
using Pose = ObraActor.Pose;

// El cuerpo de Maikol después del Animator: se inclina al correr, frena, y dibuja sus poses de salto, valla y cornisa.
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
    // Vallas: a la mitad, la cadera pasa justo sobre el obstáculo.
    static readonly Key[] SpeedVault = {
        K(0,   0,1.22f,0,      0,0,0,      16,0,-10,  -.34f,1.45f,-.25f,.32f,1.6f,.42f,  -.15f,.42f,-.5f, .15f,.28f,.4f),
        K(.25f,.03f,1.05f,.05f,14,0,10,    32,-10,-32,-.42f,1.1f,.5f,   .45f,1.5f,-.15f, -.12f,.3f,-.7f,  .25f,.85f,.42f),
        K(.42f,.12f,.8f,-.12f, 32,0,34,    34,0,-50,  -.42f,.44f,.24f,  .45f,1.25f,-.15f,.35f,.74f,-.85f, .7f,.75f,.3f),
        K(.5f, .14f,.76f,-.1f, 30,0,40,    36,0,-52,  -.42f,.42f,-.05f, .45f,1.15f,-.05f,.7f,.8f,-.6f,    .85f,.78f,.35f),
        K(.6f, .1f,.88f,.02f,  16,0,28,    30,0,-34,  -.58f,.75f,-.2f,  .5f,1.35f,.35f,  .55f,.76f,.12f,  .5f,.74f,.6f),
        K(.8f, .02f,1.1f,.02f, 4,0,6,      22,8,-20,  -.5f,1.25f,-.2f,  .42f,1.5f,.4f,   -.05f,.62f,.05f, .16f,.32f,.6f),
        K(1,   0,1.14f,.03f,   0,0,0,      18,0,-12,  -.34f,1.5f,.4f,   .34f,1.42f,-.25f,-.15f,.45f,-.5f, .15f,.24f,.25f) };
    static readonly Key[] Kong = {
        SpeedVault[0],
        K(.25f,0,1.02f,.05f,   30,0,0,     34,0,-50,  -.32f,1.2f,.85f,  .32f,1.2f,.85f,  -.17f,.5f,-.75f, .17f,.42f,-.65f),
        K(.38f,0,.8f,-.32f,    50,0,0,     38,0,-72,  -.3f,.45f,.22f,   .3f,.45f,.22f,   -.2f,.85f,-1.1f, .2f,.8f,-1),
        K(.5f, 0,.96f,-.3f,     16,0,0,     80,0,-76,  -.34f,.44f,.05f,  .34f,.44f,.05f,  -.13f,.6f,-.36f, .13f,.62f,-.28f),
        K(.6f, 0,.94f,-.08f,   0,0,0,      52,0,-46,  -.45f,.75f,-.1f,  .45f,.75f,-.1f,  -.13f,.74f,.42f, .13f,.7f,.5f),
        K(.8f, 0,1.06f,0,      0,0,0,      26,0,-22,  -.5f,1.25f,-.1f,  .5f,1.25f,-.1f,  -.16f,.42f,.35f, .16f,.3f,.6f),
        SpeedVault[6] };
    // Cornisa: canto a 2,80 m de los pies y muro a 66 cm.
    static readonly Key Hang = K(0, 0,1.55f,.3f, 0,0,0, 10,0,-16, -.42f,2.85f,.61f, .42f,2.85f,.61f, -.18f,.5f,.44f, .24f,.72f,.44f);
    static readonly Key[] SideHop = { Hang,
        K(.16f,-.12f,1.52f,.3f,0,0,-5,     12,0,-14,  -.42f,2.85f,.61f, .42f,2.85f,.61f, -.36f,.76f,.44f, .12f,.95f,.44f),
        K(.38f,.08f,1.55f,.2f, 0,14,-18,   8,12,-10,  -.5f,2.62f,.55f,  .7f,2.6f,.42f,   -.5f,.7f,.44f,   .34f,1,.4f),
        K(.6f, 0,1.52f,.18f,   0,8,-8,     6,0,-14,   -.22f,2.66f,.45f, .5f,2.72f,.5f,   -.42f,.66f,.16f, -.04f,.8f,.06f),
        K(.8f, .08f,1.51f,.32f,0,0,7,      8,0,-14,   -.42f,2.85f,.61f, .42f,2.85f,.61f, .1f,.54f,.4f,    .46f,.7f,.4f),
        Last(Hang) };
    static readonly Key[] UpHop = { Hang,
        K(.18f,0,1.36f,.24f,   0,0,0,      16,0,-30,  -.42f,2.85f,.61f, .42f,2.85f,.61f, -.24f,.72f,.44f, .28f,.92f,.44f),
        K(.4f, 0,1.42f,.28f,   0,0,0,      8,0,-34,   -.42f,2.85f,.61f, .42f,2.85f,.61f, -.18f,.44f,.44f, .28f,.95f,.44f),
        K(.62f,0,1.44f,.26f,   0,0,0,      0,8,-26,   -.34f,2.5f,.5f,   .3f,2.72f,.52f,  -.16f,.45f,.22f, .2f,.64f,.32f),
        K(.82f,0,1.64f,.3f,    0,0,0,      4,0,-20,   -.42f,2.93f,.6f,  .42f,2.93f,.6f,  -.17f,.64f,.34f, .22f,.84f,.38f),
        Last(Hang) };
    static readonly Key[] FromGround = {
        K(0,   0,1.02f,-.1f,   0,0,0,      38,0,-30,  -.42f,1.2f,-.52f, .43f,1.16f,-.52f,-.17f,.2f,.02f,  .17f,.2f,-.02f),
        K(.24f,0,1.2f,0,       0,0,0,      20,0,-26,  -.4f,1.7f,.62f,   .4f,1.66f,.6f,   -.16f,.08f,-.02f,.17f,.06f,-.06f), UpHop[3], UpHop[4], Last(Hang) };
    // Subirse a una cornisa angosta: tira, empuja, pisa y se endereza de cara al muro.
    static readonly Key[] Mount = { Hang,
        K(.2f, 0,1.4f,.26f,    0,0,0,      14,0,-30,  -.42f,2.8f,.6f,   .42f,2.8f,.6f,   -.2f,.6f,.44f,   .27f,.9f,.44f),
        K(.45f,0,1.3f,.04f,    4,0,0,      16,0,-20,  -.36f,1.5f,.5f,   .36f,1.5f,.5f,   -.18f,.4f,.3f,   .24f,.95f,.36f),
        K(.7f, 0,.95f,-.16f,   0,0,0,      12,0,-14,  -.36f,.6f,.36f,   .36f,.6f,.36f,   -.2f,.3f,-.05f,  .22f,.3f,.3f),
        K(.86f,0,1.02f,-.1f,   0,0,0,      5,0,-6,  -.46f,1.5f,.42f,  .46f,1.5f,.42f,  -.2f,.17f,-.02f, .2f,.17f,.1f),
        K(1,   0,1.28f,-.02f,  0,0,0,      2,0,0,     -.5f,1.85f,.36f,  .5f,1.85f,.36f,  -.2f,.16f,0,     .2f,.16f,0) };
    // Subirse del todo: tira con los brazos, pasa el pecho, empuja hasta estirarlos, sube un pie al canto y se levanta sobre él.
    static readonly Key[] Mantle = { Hang,
        K(.17f,0,1.42f,.22f,   0,0,0,      16,0,-30,  -.4f,2.8f,.6f,    .4f,2.8f,.6f,    -.22f,.66f,.44f, .26f,.96f,.44f),
        K(.34f,0,1.42f,.28f,   0,0,0,      8,6,-24,   -.38f,2.2f,.6f,   .38f,2.2f,.6f,   -.2f,.4f,.42f,   .28f,1.02f,.44f),
        K(.46f,.03f,1.28f,.14f,12,4,0,     28,4,-30,  -.38f,1.45f,.56f, .38f,1.45f,.56f, -.18f,.32f,.2f,  .3f,.92f,.42f),
        K(.58f,.06f,1.04f,.06f,18,0,-4,    40,0,-40,  -.38f,.6f,.45f,   .38f,.6f,.45f,   -.16f,.12f,-.3f, .28f,.76f,.36f),
        K(.7f, .06f,1,.06f,    12,0,-3,    38,6,-34,  -.42f,.5f,.4f,    .46f,.85f,.3f,   -.16f,.34f,-.5f, .22f,.26f,.18f),
        K(.86f,.02f,1.16f,.02f,4,0,0,      20,8,-14,  -.5f,1.2f,.28f,   .5f,1.15f,-.2f,  -.17f,.42f,.24f, .18f,.24f,-.24f),
        K(1,   0,1.27f,0,      0,0,0,      8,0,-4,    -.42f,1.3f,.06f,  .42f,1.28f,.12f, -.17f,.16f,.16f, .17f,.16f,-.12f) };
    // De un muro a otro: se encoge, empuja con las piernas, se abre al girar y llega con las manos por delante.
    static readonly Key[] WallLeap = {
        K(0,   0,1.1f,.2f,     0,0,0,      20,0,-10,  -.4f,2.1f,.5f,    .4f,2.05f,.5f,   -.24f,.74f,.42f, .26f,.9f,.42f),
        K(.16f,0,1.3f,.02f,    -8,0,0,     4,20,-10,  -.7f,2,.1f,       .74f,1.9f,.05f,  -.2f,.5f,.42f,   .22f,.62f,.42f),
        K(.44f,0,1.36f,0,      4,0,8,      18,10,-6,  -.84f,2,.02f,     .8f,2.15f,.1f,   -.2f,.8f,.02f,   .22f,.62f,-.2f),
        K(.74f,0,1.36f,-.04f,  -4,0,0,     6,0,-14,   -.44f,2.4f,.5f,   .44f,2.35f,.5f,  -.22f,.66f,.4f,  .24f,.5f,.34f),
        K(1,   0,1.24f,.2f,    0,0,0,      18,0,-22,  -.36f,2.34f,.58f, .36f,2.2f,.58f,  -.27f,.52f,.44f, .27f,.8f,.44f) };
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
    }

    void PoseBody(float dt)
    {
        if (figure == null || !animator) return;
        if (!animator.isActiveAndEnabled || skating) { figure.Forget(); return; }
        // En pausa el Animator puede no reescribir los huesos: se repite la misma pose, sin acumular.
        if (dt <= 0) { figure.Hold(); return; }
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
        else if (isParkouring && bodyFlowTraversal.Action == BodyFlowAction.TopOut) { act = Act.TopOut; figure.Blend(Along(mounting ? Mount : Mantle,bodyFlowTraversal.Progress),1); HoldLip(); }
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
        // El salto entra casi de golpe: si se funde despacio, la carga de las piernas no se alcanza a ver.
        figure.Settle((int)act,act == Act.Leap ? .05f : act == Act.Vault ? .1f : .15f,dt);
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

    // ---- Vallas
    Vector3 vaultPlant;
    float vaultPhase, vaultIn, vaultOut, vaultTravel;
    bool vaultKong;

    void BeginVault(Vector3 crest, float depth, bool kong, Vector3 start, Vector3 ahead, float travel)
    {
        // Sobre algo profundo se sostiene la pose mientras dura; sobre una valla, el cruce es un instante.
        float middle = Mathf.Max(.2f,Vector3.Dot(crest-start,ahead)), span = Mathf.Max(0,depth*.5f-.3f);
        vaultIn = Mathf.Max(.15f,middle-span);
        vaultOut = Mathf.Min(travel-.1f,Mathf.Max(vaultIn+.01f,middle+span));
        vaultTravel = travel;
        vaultKong = kong;
        vaultPhase = 0;
        vaultPlant = start+ahead*Vector3.Dot(crest-start,ahead)-ahead*span;
        vaultPlant.y = crest.y+.12f;
    }

    float VaultPhaseAt(float walked) => walked < vaultIn ? .48f*walked/vaultIn : walked < vaultOut ? Mathf.Lerp(.48f,.52f,(walked-vaultIn)/(vaultOut-vaultIn)) :
        Mathf.Lerp(.52f,1,(walked-vaultOut)/Mathf.Max(.01f,vaultTravel-vaultOut));

    void PoseVault()
    {
        figure.Blend(Along(vaultKong ? Kong : SpeedVault,vaultPhase),1);
        // Las palmas quedan clavadas en el canto mientras el cuerpo pasa.
        float hold = SmoothStep01(Mathf.Min((vaultPhase-.34f)/.08f,(.62f-vaultPhase)/.08f));
        if (hold <= 0) return;
        void Plant(bool left, float side)
        {
            var palm = vaultPlant+transform.right*side;
            var (hand,shoulder) = left ? (figure.LeftHand,figure.LeftShoulder) : (figure.RightHand,figure.RightShoulder);
            float reach = hold*Mathf.InverseLerp(1.15f,.8f,Vector3.Distance(shoulder.position,palm));
            var point = Vector3.Lerp(hand.position,palm,reach);
            if (left) figure.GrabLeft(point); else figure.GrabRight(point);
            figure.Hand(left ? 0 : 1,transform.forward+transform.right*(side*.6f),Vector3.up,-10,reach);
        }
        Plant(true,vaultKong ? -.32f : -.42f);
        if (vaultKong) Plant(false,.32f);
    }

    // ---- Subir un muro con las manos en el canto
    Vector3 topLip, topSide;
    bool hasLip, mounting;

    // Dónde queda el cuerpo pegado al muro antes de subir.
    Vector3 ApproachLip(Vector3 landing, Vector3 normal)
    {
        normal = Vector3.ProjectOnPlane(normal,Vector3.up).normalized;
        float top = landing.y-(transform.position.y-GetControllerBottomY());
        var from = new Vector3(transform.position.x,top-.12f,transform.position.z);
        hasLip = Physics.Raycast(from,-normal,out var face,3,movementCollisionMask | parkourMask,QueryTriggerInteraction.Ignore) && !IsSelf(face.collider);
        if (!hasLip) return transform.position;
        topLip = new Vector3(face.point.x,top+.05f,face.point.z);
        topSide = Vector3.Cross(Vector3.up,-normal);
        return new Vector3(face.point.x,transform.position.y,face.point.z)+normal*HangDistance;
    }

    void HoldLip()
    {
        if (!hasLip) return;
        float t = bodyFlowTraversal.Progress;
        // El pie que sube pisa el canto y no se mueve de ahí mientras el cuerpo le pasa por encima.
        float step = mounting ? 0 : SmoothStep01(Mathf.Min((t-.5f)/.1f,(.86f-t)/.1f));
        if (step > 0)
        {
            var leg = figure.rightLeg;
            var foot = topLip+transform.forward*.2f+topSide*.24f+Vector3.up*.17f;
            ObraActor.Reach(leg,Vector3.Lerp(leg[2].position,foot,step),transform.forward+Vector3.up*.6f+topSide*.35f);
            leg[2].rotation = Quaternion.Slerp(leg[2].rotation,figure.Sole(1),step);
        }
        for (int i = 0; i < 2; i++)
        {
            // Suelta primero la mano del lado del pie que subió.
            float hold = SmoothStep01(Mathf.Min((t-.04f)/.14f,((i == 1 && !mounting ? .66f : .76f)-t)/.12f));
            if (hold <= 0) continue;
            var lip = topLip+topSide*(i == 0 ? -.36f : .36f);
            if (i == 0) figure.GrabLeft(Vector3.Lerp(figure.LeftHand.position,lip,hold)); else figure.GrabRight(Vector3.Lerp(figure.RightHand.position,lip,hold));
            // Colgando engancha los dedos; ya arriba, apoya la palma entera.
            float press = SmoothStep01((t-.34f)/.14f);
            figure.Hand(i,transform.forward+Vector3.up*Mathf.Lerp(.9f,-.05f,press),Vector3.up-transform.forward*Mathf.Lerp(.8f,0,press),Mathf.Lerp(34,-8,press),hold);
        }
    }

    // ---- Apoyos: cada mano y cada pie se queda donde se agarró hasta que el cuerpo lo deja atrás. Entonces busca el siguiente, de a uno por par.
    struct Grip { public Vector3 from, at, goal; public float t; }

    // Manos 0 y 1, pies 2 y 3.
    readonly Grip[] grips = new Grip[4];
    int gripFrame = -9;
    bool gripFresh;
    Vector3 climbVelocity, climbedFrom;
    float wallDepth;

    // Cuánto va en el aire esa mano o ese pie: 0 apoyado, 1 a medio camino.
    float Lifted(int i) => Mathf.Sin(grips[i].t*Mathf.PI);

    // Al empezar, todo queda apoyado donde está.
    void RefreshGrips(float dt)
    {
        gripFresh = Time.frameCount > gripFrame+1;
        gripFrame = Time.frameCount;
        var moved = gripFresh ? Vector3.zero : Vector3.ClampMagnitude(Vector3.ProjectOnPlane(transform.position-climbedFrom,transform.forward)/dt,3.5f);
        climbedFrom = transform.position;
        climbVelocity = gripFresh ? Vector3.zero : Vector3.Lerp(climbVelocity,moved,1-Mathf.Exp(-dt/.05f));
    }

    Vector3 Take(int i, Vector3 home, float slack, float seconds, float lift, float dt)
    {
        ref var grip = ref grips[i];
        if (gripFresh || (grip.at-home).sqrMagnitude > 1.2f) grip = new Grip { from = home, at = home, goal = home, t = 1 };
        if (grip.t < 1)
        {
            grip.t = Mathf.Min(1,grip.t+dt/seconds);
            grip.at = Vector3.Lerp(grip.from,grip.goal,SmoothStep01(grip.t));
        }
        else if (grips[i^1].t > .72f && (grip.at-home).magnitude > slack)
        {
            // Cae adelante de su sitio, para que el cuerpo lo alcance.
            grip.from = grip.at;
            grip.goal = home+Vector3.ClampMagnitude(climbVelocity*seconds,.45f)+Vector3.ClampMagnitude(climbVelocity,1)*slack*.8f;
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

    // ---- Trepar: manos y pies quietos en el muro y el cuerpo moviéndose entre ellos.
    void PoseClimb(float dt)
    {
        RefreshGrips(dt);
        wallDepth = GetClimbSurfaceOffset();
        if (Physics.Raycast(transform.position,transform.forward,out var face,1.6f,movementCollisionMask | parkourMask,QueryTriggerInteraction.Ignore) && !IsSelf(face.collider)) wallDepth = face.distance;
        float seconds = Mathf.Lerp(.34f,.24f,climbVelocity.magnitude/1.6f), side = Vector3.Dot(climbVelocity,transform.right), rise = climbVelocity.y;
        Vector3 left = Take(0,OnWall(-.34f,2.36f,.06f),.24f,seconds,.14f,dt), right = Take(1,OnWall(.34f,2.2f,.06f),.24f,seconds,.14f,dt);
        Vector3 leftFoot = Take(2,OnWall(-.27f,.5f,.2f),.26f,seconds,.12f,dt), rightFoot = Take(3,OnWall(.27f,.76f,.2f),.26f,seconds,.12f,dt);
        float reach = Lifted(0)-Lifted(1), step = Lifted(2)-Lifted(3);
        // El peso va al pie apoyado, y el hombro de la mano que busca sube y se adelanta.
        var pose = new Pose { hips = new(.07f*step+.03f*Mathf.Clamp(side,-1,1),1.3f+.05f*(Lifted(0)+Lifted(1))+.012f*Mathf.Sin(Time.time*2.1f),wallDepth-.43f),
            turn = new(0,5*reach,-5*reach-5*Mathf.Clamp(side,-1,1)), bend = 12, twist = 14*reach, nod = -14-10*Mathf.Clamp(rise,-2.4f,1), grip = 0, air = true,
            left = figure.Root.InverseTransformPoint(left), right = figure.Root.InverseTransformPoint(right),
            leftFoot = figure.Root.InverseTransformPoint(leftFoot), rightFoot = figure.Root.InverseTransformPoint(rightFoot) };
        figure.Blend(pose,1);
        figure.Twist(0,18*Mathf.Clamp(side,-1,1)-9*reach);
        for (int i = 0; i < 2; i++)
        {
            float half = i == 0 ? -1 : 1, held = 1-Lifted(i);
            figure.Hand(i,Vector3.up+transform.right*(half*.25f)+transform.forward*.12f,-transform.forward+Vector3.up*.2f,18+14*held,.4f+.6f*held);
            // Rodillas hacia afuera y punta del pie contra el muro.
            var leg = i == 0 ? figure.leftLeg : figure.rightLeg;
            ObraActor.Reach(leg,i == 0 ? leftFoot : rightFoot,transform.right*(half*.8f)+Vector3.up*.35f+transform.forward*.3f);
            leg[2].rotation = Quaternion.AngleAxis(half*16,Vector3.up)*Quaternion.AngleAxis(-38,transform.right)*figure.Sole(i);
        }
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
        if (ledgeMove.up) return (Along(UpHop,t),new(.3f,.52f),new(.74f,.92f));
        float across = Vector3.Dot(HangPosition(ledgeMove.to,ledgeMove.toAt)-ledgeMove.start,transform.right);
        if (Mathf.Abs(across) < 1.1f) return (Hang.pose,new(.12f,.4f),new(.55f,.95f));
        // Mientras más lejos, más se abre el cuerpo.
        var pose = Pose.Mix(Hang.pose,Along(SideHop,t),1+.25f*Mathf.InverseLerp(1.5f,3.4f,Mathf.Abs(across)));
        return (across > 0 ? pose : pose.Mirrored(),new(.12f,.24f),new(.78f,.92f));
    }
}
