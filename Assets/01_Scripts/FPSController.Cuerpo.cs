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
            leftFoot = new(a,b,c), rightFoot = new(d,e,f), air = true } };

    //  t    cadera           giro        flex tor cab   mano izquierda   mano derecha     pie izquierdo    pie derecho
    static readonly Key[] Stride = {
        K(0,   0,1.34f,.05f,   6,0,0,      12,12,-14, -.28f,1.8f,.5f,   .42f,1.5f,-.36f, -.14f,.36f,-.5f, .16f,.8f,.42f),
        K(.22f,0,1.36f,0,      8,0,0,      12,16,-14, -.4f,1.95f,.52f,  .58f,1.65f,-.4f, -.15f,.72f,-.8f, .16f,.66f,.74f),
        K(.5f, 0,1.3f,0,       4,0,0,      18,8,-14,  -.5f,1.75f,.42f,  .6f,1.7f,-.25f,  -.15f,.8f,-.62f, .16f,.56f,.76f),
        K(.8f, 0,1.28f,0,      0,0,0,      16,-6,0,   -.58f,1.55f,.1f,  .52f,1.6f,.3f,   -.15f,.55f,-.3f, .16f,.34f,.52f),
        K(1,   0,1.08f,-.02f,  0,0,0,      26,-10,-14,-.45f,1.35f,-.3f, .35f,1.5f,.42f,  -.15f,.5f,-.45f, .16f,.24f,.34f) };
    static readonly Key[] Hop = {
        K(0,   0,1.16f,-.04f,  0,0,0,      26,0,-20,  -.42f,1.25f,-.32f,.42f,1.25f,-.32f,-.17f,.24f,.04f, .17f,.24f,-.04f),
        K(.18f,0,1.36f,.02f,   -3,0,0,     -4,0,-10,  -.36f,2.45f,.4f,  .36f,2.4f,.42f,  -.14f,.36f,-.1f, .15f,.32f,-.14f),
        K(.45f,0,1.3f,0,       0,0,0,      18,6,-6,   -.55f,1.95f,.38f, .6f,1.8f,.28f,   -.17f,.72f,.14f, .17f,.52f,-.18f),
        K(.8f, 0,1.32f,0,      0,0,0,      8,0,10,    -.66f,1.7f,.12f,  .66f,1.65f,.12f, -.18f,.36f,.14f, .18f,.32f,.02f) };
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
    static readonly Key[] FromGround = { Hop[0], new Key { at = .24f, pose = Hop[1].pose }, UpHop[3], UpHop[4], Last(Hang) };
    // Subirse a una cornisa angosta: tira, empuja, pisa y se endereza de cara al muro.
    static readonly Key[] Mount = { Hang,
        K(.2f, 0,1.4f,.26f,    0,0,0,      14,0,-30,  -.42f,2.8f,.6f,   .42f,2.8f,.6f,   -.2f,.6f,.44f,   .27f,.9f,.44f),
        K(.45f,0,1.3f,.04f,    4,0,0,      16,0,-20,  -.36f,1.5f,.5f,   .36f,1.5f,.5f,   -.18f,.4f,.3f,   .24f,.95f,.36f),
        K(.7f, 0,.95f,-.16f,   0,0,0,      12,0,-14,  -.36f,.6f,.36f,   .36f,.6f,.36f,   -.2f,.3f,-.05f,  .22f,.3f,.3f),
        K(.86f,0,1.08f,-.1f,   0,0,0,      5,0,-6,  -.46f,1.5f,.42f,  .46f,1.5f,.42f,  -.2f,.24f,-.02f, .2f,.24f,.1f),
        K(1,   0,1.28f,-.02f,  0,0,0,      2,0,0,     -.5f,1.85f,.36f,  .5f,1.85f,.36f,  -.2f,.24f,0,     .2f,.24f,0) };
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
        MeasureRun(dt);
        if (stableGrounded) leaping = false;

        Act act = Act.Ground;
        if (ledge)
        {
            act = PaintingOnLedge ? Act.Paint : ledgeStanding || ledgeMoving && ledgeMove.stand ? Act.Stand : Act.Hang;
            PoseOnLedge();
        }
        else if (isParkouring && bodyFlowTraversal.Action == BodyFlowAction.Vault) { act = Act.Vault; PoseVault(); }
        else if (isParkouring && bodyFlowTraversal.Action == BodyFlowAction.TopOut) { act = Act.TopOut; if (mounting) figure.Blend(Along(Mount,bodyFlowTraversal.Progress),1); HoldLip(); }
        else if (isParkouring) act = Act.Other;
        // El clip de trepar deja las manos en el aire: el cuerpo se arrima al muro desde los pies.
        else if (isClimbing) { act = Act.Climb; figure.Tilt(7,0); }
        else if (isAirRolling) act = Act.Roll;
        else if (leaping) { act = Act.Leap; PoseLeap(); }
        else if (!stableGrounded && airborneAnimationTime > minimumFallingAirTime) act = Act.Fall;
        else if (IsCrouched)
        {
            // La espalda menos doblada y la vista al frente.
            act = Act.Crouch;
            figure.Lean(-12,-30);
        }
        else PoseRun(dt);
        figure.Settle((int)act,act == Act.Vault ? .1f : .15f,dt);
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
        // Si la caída sigue de largo, manda el clip de caída.
        figure.Blend(leapMirrored ? pose.Mirrored() : pose,1-Mathf.InverseLerp(1.05f,1.35f,t));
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
        float t = bodyFlowTraversal.Progress, hold = SmoothStep01(Mathf.Min((t-.04f)/.14f,(.72f-t)/.14f));
        if (hold <= 0) return;
        figure.GrabLeft(Vector3.Lerp(figure.LeftHand.position,topLip-topSide*.36f,hold));
        figure.GrabRight(Vector3.Lerp(figure.RightHand.position,topLip+topSide*.36f,hold));
    }

    // ---- Colgado: la pose y las ventanas en que las manos sueltan y vuelven a tomar el borde.
    (Pose pose, Vector2 release, Vector2 grab) HangPose()
    {
        if (!ledgeMoving)
        {
            var still = Hang.pose;
            still.hips.y += .014f*Mathf.Sin(Time.time*2.1f);
            return (still,default,default);
        }
        float t = ledgeMove.Progress;
        if (!ledgeMove.from) return (Along(FromGround,ledgeMove.length > .2f ? t : 1),default,new(.6f,.92f));
        if (ledgeMove.up) return (Along(UpHop,t),new(.3f,.52f),new(.74f,.92f));
        float across = Vector3.Dot(HangPosition(ledgeMove.to,ledgeMove.toAt)-ledgeMove.start,transform.right);
        if (Mathf.Abs(across) < 1.1f) return (Hang.pose,new(.12f,.4f),new(.55f,.95f));
        var pose = Along(SideHop,t);
        return (across > 0 ? pose : pose.Mirrored(),new(.12f,.24f),new(.78f,.92f));
    }
}
