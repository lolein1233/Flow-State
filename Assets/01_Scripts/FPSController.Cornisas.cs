using UnityEngine;

// Cornisas: colgarse de un borde, deslizarse con las manos, saltar obstáculos y pasar a bordes más altos.
public partial class FPSController
{
    [Header("Cornisas")]
    [SerializeField, Min(.2f)] float ledgeSpeed = 1.55f;
    [Tooltip("Metros máximos de un salto hacia el lado.")]
    [SerializeField, Min(1)] float ledgeHop = 2.9f;
    [Tooltip("Metros que busca recorrer un salto hacia el lado cuando hay espacio. Sin espacio, cae donde quepa.")]
    [SerializeField, Min(1)] float ledgeStretch = 2.5f;
    [Tooltip("Metros máximos hacia un borde de más arriba.")]
    [SerializeField, Min(1)] float ledgeLeap = 2.9f;

    // Medidas del clip colgado con la escala del jugador: altura de las manos y distancia del cuerpo al canto.
    const float HandRise = 1.29f, HangDistance = .66f, HangRadius = .34f, HandStride = .5f;

    struct LedgeMove
    {
        public Cornisa from, to;
        public float fromAt, toAt, time, length, arc;
        public Vector3 start;
        public Quaternion turn;
        public bool up, stand;
        public float Progress => length > 0 ? Mathf.Clamp01(time/length) : 1;
    }

    Cornisa ledge;
    LedgeMove ledgeMove;
    bool ledgeMoving, ledgeStanding;
    float ledgeAt, ledgeLean, ledgePreviousVertical, ledgeReleasedAt = -999, ledgeSettledAt, lastLookTime = -999, ledgeViewVelocity, ledgePace, handSeconds = .26f;
    readonly float[] handAt = new float[2], handFrom = new float[2], handGoal = new float[2], handTime = { 1, 1 };
    Transform[] ledgeLeftArm => figure.leftArm;
    Transform[] ledgeRightArm => figure.rightArm;
    Transform[] ledgeLeftLeg => figure.leftLeg;
    Transform[] ledgeRightLeg => figure.rightLeg;
    Transform ledgeHips => figure.Hips;

    public bool IsOnLedge => ledge;
    // Colgado frente a un cartel, con la lata en la mano libre.
    public bool PaintingOnLedge => graffitiMode && ledge;
    public bool CanPaintFromLedge => ledge && !ledgeMoving && GraffitiAvailable;
    public bool IsStandingOnLedge => ledge && ledgeStanding;
    // El cartel puede quedar bajo la cornisa de la que cuelga.
    bool BoardBelow => ledge.Board && ledge.Board.bounds.max.y < ledge.Height+.6f;

    // Echado hacia atrás, para ver lo que pinta por encima de las manos. De pie, a la altura de los ojos.
    Vector3 LedgePaintEye => ledgeStanding ? StandPosition(ledge,ledgeAt)+ledge.Outward*1.75f+Vector3.up*1.05f :
        ledge.Edge(ledgeAt)+ledge.Outward*1.95f+Vector3.up*(BoardBelow ? -.7f : .55f);
    float LedgePaintPitch => ledgeStanding ? -12 : BoardBelow ? 14 : ledge.Board ? -34 : -8;

    void AimFromLedge(float yaw, float pitchDelta)
    {
        float wall = Quaternion.LookRotation(-ledge.Outward).eulerAngles.y;
        orbitYaw = wall+Mathf.Clamp(Mathf.DeltaAngle(wall,orbitYaw+yaw),-62,62);
        pitch = Mathf.Clamp(pitch+pitchDelta,-70,55);
    }
    // Con un salto desde aquí se alcanza un borde.
    public bool LedgeInReach => !ledge && stableGrounded && FindFromGround(Vector3.zero,out _,out _);

    // Qué se puede hacer ahora mismo, para el cartel de objetivo.
    public string LedgeHint
    {
        get
        {
            if (!ledge || ledgeMoving) return "";
            if (ledgeStanding) return CanGoUp() ? "[W]   Sube" : "[A] [D]   Deslízate";
            for (int side = -1; side <= 1; side += 2)
                if ((LedgeBlocked(side) || LedgeEnds(side) && !FindCorner(side,out _,out _)) && FindHop(side,out _,out _)) return side > 0 ? "[D] + [ESPACIO]" : "[A] + [ESPACIO]";
            if (CanGoUp()) return "[W]   Sube";
            if (FindStand(out _)) return "[ESPACIO]   Párate";
            return "[A] [D]   Deslízate";
        }
    }

    // Lo mismo, pero hacia un punto de la ruta: la tecla que de verdad acerca.
    public string LedgeHintTo(Vector3 goal)
    {
        if (!ledge || ledgeMoving) return "";
        float rise = goal.y-ledge.Height, side = Mathf.Sign(Vector3.Dot(goal-transform.position,transform.right));
        // A la vuelta de la esquina manda el camino por los bordes, no la línea recta.
        if (!Leads(ledge,goal))
        {
            int right = CornersTo(goal,1), left = CornersTo(goal,-1);
            if (right != left) side = right < left ? 1 : -1;
            else if (Mathf.Abs(Vector3.Dot(goal-ledge.transform.position,ledge.Outward)) > 1.2f)
                side = RightSign(ledge)*((ledge.Edge(ledge.Half)-goal).sqrMagnitude < (ledge.Edge(-ledge.Half)-goal).sqrMagnitude ? 1 : -1);
        }
        // La meta está arriba, o ya detrás de este borde.
        bool over = rise > .7f || rise > -4 && Vector3.Dot(goal-ledge.transform.position,ledge.Outward) < -.9f;
        if (over && CanGoUp(rise > .7f)) return "[W]   Sube";
        if (ledgeStanding)
        {
            float next = ledgeAt+RightSign(ledge)*side*.4f;
            bool tip = Mathf.Abs(next) > ledge.Half-.35f;
            if (tip ? !FindStandCorner(side,out _,out _) : !StandClear(ledge,next)) return "[S]   Cuélgate";
        }
        else if (LedgeBlocked(side) || LedgeEnds(side) && !FindCorner(side,out _,out _))
        {
            if (FindHop(side,out _,out _)) return side > 0 ? "[D] + [ESPACIO]" : "[A] + [ESPACIO]";
            side = -side;
        }
        return side > 0 ? "[D]   Deslízate" : "[A]   Deslízate";
    }

    // Alguna forma de seguir hacia arriba desde aquí, parándose primero si hace falta.
    bool CanGoUp(bool higher = true)
    {
        if (ledgeStanding) return higher && FindHigher(out _,out _);
        return FindTopOut(out _,out _) || higher && FindHigher(out _,out _) || !ledge.Standable && FindNarrowTop(out _,out _) ||
            higher && FindStand(out float at) && FindVertical(at,.7f,StandReach,2.2f,out _,out _);
    }

    // El punto está en este borde o justo encima.
    static bool Leads(Cornisa edge, Vector3 goal)
    {
        var way = goal-edge.transform.position;
        return Mathf.Abs(Vector3.Dot(way,edge.Outward)) < .8f && Mathf.Abs(Vector3.Dot(way,edge.Axis)) < edge.Half+.4f && way.y > -1 && way.y < 5;
    }

    // Cuántas esquinas hay que doblar hacia ese lado para llegar.
    int CornersTo(Vector3 goal, float side)
    {
        var edge = ledge;
        float end = RightSign(edge)*side*edge.Half;
        for (int steps = 1; steps < 7; steps++)
        {
            var tip = edge.Edge(end);
            Cornisa next = null;
            foreach (var other in Cornisa.All)
            {
                if (other == edge || Mathf.Abs(other.Height-edge.Height) > .35f) continue;
                bool starts = (other.Edge(-other.Half)-tip).sqrMagnitude < .25f;
                if (!starts && (other.Edge(other.Half)-tip).sqrMagnitude > .25f) continue;
                next = other;
                end = starts ? other.Half : -other.Half;
                break;
            }
            if (!next) break;
            if (Leads(next,goal)) return steps;
            edge = next;
        }
        return int.MaxValue;
    }

    // +1 si avanzar a la derecha del jugador es avanzar por el eje de la cornisa.
    static float RightSign(Cornisa edge) => Vector3.Dot(Vector3.Cross(Vector3.up,-edge.Outward),edge.Axis) > 0 ? 1 : -1;

    static Vector3 HangPosition(Cornisa edge, float at) => edge.Edge(at)+edge.Outward*HangDistance-Vector3.up*HandRise;

    bool HangClear(Cornisa edge, float at)
    {
        var body = HangPosition(edge,at);
        int count = Physics.OverlapCapsuleNonAlloc(body+Vector3.up*1.05f,body-Vector3.up*.75f,HangRadius,physicsOverlapBuffer,
            movementCollisionMask,QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) if (!IsSelf(physicsOverlapBuffer[i])) return false;
        // Y que nada tape el canto donde van las manos.
        count = Physics.OverlapBoxNonAlloc(edge.Edge(at)+Vector3.up*.14f+edge.Outward*.02f,new Vector3(edge.Hands+.02f,.07f,.07f),physicsOverlapBuffer,
            edge.transform.rotation,movementCollisionMask,QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) if (!IsSelf(physicsOverlapBuffer[i])) return false;
        return true;
    }

    // En el aire y yendo hacia el muro: las manos agarran el borde que pasa frente a ellas.
    bool TryGrabLedge(Vector3 heading)
    {
        if (graffitiMode || skating || !canMove || hasCombatLockPoint || verticalVelocity > 6.5f || Time.time-ledgeReleasedAt < .4f) return false;
        Cornisa best = null;
        float bestAt = 0, bestCost = float.MaxValue;
        var hands = transform.position+Vector3.up*HandRise;
        foreach (var edge in Cornisa.All)
        {
            float rise = hands.y-edge.Height;
            if (rise < -.4f || rise > .4f) continue;
            var way = hands-edge.transform.position;
            float outward = Vector3.Dot(way,edge.Outward), along = Vector3.Dot(way,edge.Axis);
            if (outward < .1f || outward > 1.35f || Mathf.Abs(along) > edge.Half+.25f) continue;
            bool towards = heading.sqrMagnitude > .01f ? Vector3.Dot(heading,-edge.Outward) > .3f :
                Vector3.Dot(transform.forward,-edge.Outward) > .6f && Input.GetKey(jumpKey);
            float at = edge.Along(hands), cost = Mathf.Abs(rise)+outward;
            if (!towards || cost >= bestCost || !HangClear(edge,at)) continue;
            best = edge; bestAt = at; bestCost = cost;
        }
        if (!best) return false;
        HangFrom(best,bestAt);
        return true;
    }

    // De pie y mirando al muro, un salto lleva las manos al borde: no hay que acertar el momento.
    bool TryLeapToLedge(Vector3 heading)
    {
        if (graffitiMode || skating || !canMove || hasCombatLockPoint || !FindFromGround(heading,out var edge,out float at)) return false;
        float distance = (HangPosition(edge,at)-transform.position).magnitude;
        HangFrom(edge,at,Mathf.Clamp(.42f+.0765f*distance,.42f,.84f),.12f);
        return true;
    }

    bool FindFromGround(Vector3 heading, out Cornisa target, out float at)
    {
        target = null;
        at = 0;
        float best = float.MaxValue;
        if (heading.sqrMagnitude < .01f) heading = transform.forward;
        var hands = transform.position+Vector3.up*HandRise;
        float jump = jumpHeight+.35f;
        // Con carrera se alcanza desde más lejos: lo que se recorre mientras se sube.
        float reach = 3+.2f*currentPlanarSpeed;
        foreach (var edge in Cornisa.All)
        {
            float rise = edge.Height-hands.y;
            if (rise < -.25f || rise > jump) continue;
            var way = hands-edge.transform.position;
            float outward = Vector3.Dot(way,edge.Outward), along = Vector3.Dot(way,edge.Axis);
            if (outward < .1f || outward > reach || Mathf.Abs(along) > edge.Half+.6f || Vector3.Dot(heading,-edge.Outward) < .4f) continue;
            float spot = edge.Along(hands), cost = outward+Mathf.Abs(rise)*.5f;
            if (cost >= best || !HangClear(edge,spot)) continue;
            // Nada en medio entre el cuerpo y el sitio donde queda colgado.
            var from = transform.position+Vector3.up*.6f;
            var path = HangPosition(edge,spot)+Vector3.up*.6f-from;
            if (Physics.SphereCast(from,HangRadius*.8f,path.normalized,out var hit,path.magnitude,movementCollisionMask,QueryTriggerInteraction.Ignore) && !IsSelf(hit.collider)) continue;
            best = cost;
            target = edge;
            at = spot;
        }
        return target;
    }

    void HangFrom(Cornisa edge, float at, float length = .14f, float arc = 0)
    {
        isClimbing = true;
        isParkouring = false;
        isAirRolling = false;
        landingAnimationQueued = false;
        verticalVelocity = 0;
        currentPlanarSpeed = 0;
        currentPlanarVelocity = Vector3.zero;
        climbInput = climbAnimationInput = 0;
        climbNormal = edge.Outward;
        climbCollider = null;
        jumpPressedTime = -999f;
        stableGrounded = false;
        TrySetCrouched(false);
        ResetAnimatorTrigger(JumpHash);
        ResetAnimatorTrigger(RollHash);
        ResetAnimatorTrigger(LandHash);
        SetAnimatorBool(FallingHash,false);
        SetAnimatorBool(ParkourHash,false);
        SetAnimatorBool(ClimbingHash,true);
        SetAnimatorFloat(ClimbInputHash,0);
        TriggerAnimator(HangHash);
        ledge = edge;
        ledgeStanding = false;
        ledgeLean = ledgePace = 0;
        ledgePreviousVertical = 1;
        PlaceHands(edge,at);
        BeginLedgeMove(edge,at,length,arc,false);
        ledgeMove.from = null;
    }

    void PlaceHands(Cornisa edge, float at)
    {
        float right = RightSign(edge);
        for (int i = 0; i < 2; i++)
        {
            handAt[i] = handFrom[i] = handGoal[i] = at+(i == 0 ? -right : right)*edge.Hands;
            handTime[i] = 1;
        }
    }

    static Vector3 LedgeSpot(Cornisa edge, float at, bool stand, FPSController who) => stand ? who.StandPosition(edge,at) : HangPosition(edge,at);

    void BeginLedgeMove(Cornisa to, float at, float length, float arc, bool up, bool stand = false)
    {
        ledgeMove = new LedgeMove { from = ledge, fromAt = ledgeAt, to = to, toAt = at, start = transform.position, turn = transform.rotation,
            length = length, arc = arc, up = up, stand = stand };
        ledgeMoving = true;
    }

    // Suelta el borde sin tocar el resto del estado: lo llama ExitClimb.
    void LeaveLedge()
    {
        if (!ledge) return;
        ledge = null;
        ledgeMoving = ledgeStanding = false;
        ledgeReleasedAt = Time.time;
        // Un paso hacia afuera, para no caer raspando el muro. Al subirse no: el cuerpo se iría hacia atrás de golpe.
        if (!isParkouring) controller.Move(climbNormal*.18f);
    }

    void StepLedge(Vector2 input, bool jumpPressed, bool dropPressed, bool hurry, float deltaTime)
    {
        if (PaintingOnLedge)
        {
            // Una mano pinta y la otra sostiene: se avanza despacio y sólo entre trazos.
            hurry = jumpPressed = dropPressed = false;
            input = canMove ? new Vector2(input.x*.5f,0) : Vector2.zero;
        }
        else if (!ledge || !ledge.isActiveAndEnabled || graffitiMode || !canMove)
        {
            ExitClimb(false);
            return;
        }
        handSeconds = hurry ? .16f : .21f;
        for (int i = 0; i < 2; i++)
        {
            handTime[i] = Mathf.Min(1,handTime[i]+deltaTime/handSeconds);
            handAt[i] = Mathf.Lerp(handFrom[i],handGoal[i],SmoothStep01(handTime[i]));
        }
        if (ledgeMoving)
        {
            AdvanceLedgeMove(deltaTime);
            if (ledge) FollowLedgeView(deltaTime);
            return;
        }
        if (ledgeStanding)
        {
            StepStanding(input,jumpPressed,dropPressed,hurry,deltaTime);
            return;
        }

        float side = Mathf.Abs(input.x) > .25f ? Mathf.Sign(input.x) : 0, pace = PaintingOnLedge ? .5f : 1;
        // Mantener W encadena bordes: basta un respiro entre uno y otro.
        bool up = input.y > .6f && (ledgePreviousVertical <= .6f || Time.time-ledgeSettledAt > .12f), down = input.y < -.6f && ledgePreviousVertical >= -.6f;
        ledgePreviousVertical = input.y;
        climbAnimationInput = 0;

        if (jumpPressed && side != 0 && FindHop(side,out var target,out float at))
        {
            HopTo(target,at);
            return;
        }
        if (dropPressed || down)
        {
            if (FindLower(out var lower,out float lowerAt)) BeginLedgeMove(lower,lowerAt,.58f,.12f,false);
            else
            {
                ExitClimb(false);
                TriggerAnimator(JumpHash);
            }
            return;
        }
        // ESPACIO se para en la cornisa. W sigue subiendo, y si no alcanza otro borde, también se para.
        if (jumpPressed && side == 0 && FindStand(out float stand))
        {
            StartCoroutine(StandUp(ledge,stand,false));
            return;
        }
        if (up || jumpPressed && side == 0)
        {
            if (FindTopOut(out var landing,out var surface))
            {
                var normal = ledge.Outward;
                isParkouring = true;
                ExitClimb(false);
                StartCoroutine(TopOutMove(landing,-normal,surface,normal));
                return;
            }
            if (FindHigher(out var higher,out float higherAt))
            {
                BeginLedgeMove(higher,higherAt,hurry ? .66f : .8f,.1f,true);
                return;
            }
            if (FindStand(out stand))
            {
                StartCoroutine(StandUp(ledge,stand,false));
                return;
            }
            if (FindNarrowTop(out landing,out surface))
            {
                var normal = ledge.Outward;
                isParkouring = true;
                ExitClimb(false);
                StartCoroutine(TopOutMove(landing,-normal,surface,normal));
                return;
            }
        }

        float travel = 0;
        if (side != 0)
        {
            float right = RightSign(ledge), step = right*Pace(side,pace*ledgeSpeed*(hurry ? 1.45f : 1)*Pull(side),deltaTime)*deltaTime;
            float next = ledge.Along(ledge.Edge(ledgeAt+step));
            if (HangClear(ledge,next+right*side*.12f)) { travel = next-ledgeAt; ledgeAt = next; }
            // En la punta, si otro borde empieza ahí mismo, se da la vuelta sin soltarse.
            if (Mathf.Abs(travel) < Mathf.Abs(step)*.1f && !PaintingOnLedge && FindCorner(side,out var around,out float aroundAt))
            {
                BeginLedgeMove(around,aroundAt,hurry ? .45f : .55f,.16f,false);
                return;
            }
        }
        else ledgePace = 0;
        ReachAlong(travel,travel/deltaTime);
        ledgeLean = Mathf.Lerp(ledgeLean,travel != 0 ? -side : 0,1-Mathf.Exp(-5*deltaTime));
        SettleOnLedge();
        FollowLedgeView(deltaTime);
    }

    // Parte de a poco: el peso no arranca de golpe.
    float Pace(float side, float speed, float deltaTime) => ledgePace = Mathf.MoveTowards(ledgePace*side > 0 ? ledgePace : 0,side*speed,5*deltaTime);

    // El cuerpo espera mientras la mano de adelante busca, y se va con ella cuando la de atrás se junta.
    float Pull(float side)
    {
        int lead = side > 0 ? 1 : 0;
        return 1-.4f*Mathf.Sin(handTime[lead]*Mathf.PI)+.35f*Mathf.Sin(handTime[1-lead]*Mathf.PI);
    }

    // La cámara se acomoda detrás cuando el jugador no está mirando a otra parte.
    void FollowLedgeView(float deltaTime)
    {
        if (graffitiMode || Time.time-lastLookTime < .7f) { ledgeViewVelocity = 0; return; }
        float wall = Quaternion.LookRotation(-(ledgeMoving ? ledgeMove.to : ledge).Outward).eulerAngles.y;
        orbitYaw = Mathf.SmoothDampAngle(orbitYaw,wall,ref ledgeViewVelocity,.28f,Mathf.Infinity,deltaTime);
    }

    // ---- De pie sobre la cornisa: de cara al muro, con las manos apoyadas y pasos cortos de lado.
    const float StandReach = 4.5f;

    Vector3 StandPosition(Cornisa edge, float at) => BuildGroundedRootPosition(edge.Edge(at))-edge.Outward*edge.Inset;

    bool StandClear(Cornisa edge, float at)
    {
        if (!edge.Standable) return false;
        var feet = edge.Edge(at)-edge.Outward*edge.Inset;
        int count = Physics.OverlapCapsuleNonAlloc(feet+Vector3.up*.55f,feet+Vector3.up*2.65f,.25f,physicsOverlapBuffer,movementCollisionMask,QueryTriggerInteraction.Ignore);
        for (int i = 0; i < count; i++) if (!IsSelf(physicsOverlapBuffer[i])) return false;
        return true;
    }

    // Dónde caben los pies, aquí mismo o a un paso.
    bool FindStand(out float at)
    {
        at = ledgeAt;
        if (!ledge || !ledge.Standable) return false;
        for (int i = 0; i < 11; i++)
        {
            at = ledgeAt+(i%2 == 0 ? -1 : 1)*((i+1)/2)*.25f;
            if (Mathf.Abs(at) <= Mathf.Max(0,ledge.Half-.35f)+.1f && StandClear(ledge,at)) return true;
        }
        return false;
    }

    System.Collections.IEnumerator StandUp(Cornisa edge, float at, bool paint)
    {
        var normal = edge.Outward;
        Physics.Raycast(edge.Edge(at)-normal*.12f+Vector3.up*.4f,Vector3.down,out var floor,.9f,movementCollisionMask,QueryTriggerInteraction.Ignore);
        isParkouring = true;
        ExitClimb(false);
        yield return TopOutMove(StandPosition(edge,at),-normal,floor.collider,normal);
        StandOn(edge,at);
        if (paint) EnterGraffitiMode();
    }

    void StandOn(Cornisa edge, float at)
    {
        ledge = edge;
        ledgeAt = at;
        ledgeMoving = false;
        ledgeStanding = isClimbing = true;
        isParkouring = isAirRolling = landingAnimationQueued = false;
        climbNormal = edge.Outward;
        climbCollider = null;
        climbInput = climbAnimationInput = verticalVelocity = currentPlanarSpeed = 0;
        currentPlanarVelocity = Vector3.zero;
        ledgeLean = ledgePace = 0;
        ledgePreviousVertical = 1;
        ledgeSettledAt = Time.time;
        SetAnimatorBool(ClimbingHash,false);
        SetAnimatorBool(FallingHash,false);
        PlaceHands(edge,at);
        SettleOnLedge();
    }

    void StepStanding(Vector2 input, bool jumpPressed, bool dropPressed, bool hurry, float deltaTime)
    {
        float side = Mathf.Abs(input.x) > .25f ? Mathf.Sign(input.x) : 0;
        bool up = input.y > .6f && (ledgePreviousVertical <= .6f || Time.time-ledgeSettledAt > .2f), down = input.y < -.6f && ledgePreviousVertical >= -.6f;
        ledgePreviousVertical = input.y;
        if (dropPressed || down)
        {
            // De vuelta a colgarse, aquí o en el hueco más cercano. Nunca al vacío.
            for (int i = 0; i < 13; i++)
            {
                float spot = ledgeAt+(i%2 == 0 ? -1 : 1)*((i+1)/2)*.25f;
                if (Mathf.Abs(spot) > Mathf.Max(0,ledge.Half-.45f)+.1f || !HangClear(ledge,spot)) continue;
                ledgeStanding = false;
                BeginLedgeMove(ledge,spot,.62f,.3f,false);
                TriggerAnimator(HangHash);
                return;
            }
            return;
        }
        if (jumpPressed && side != 0 && FindHop(side,out var target,out float at) || (up || jumpPressed) && FindHigher(out target,out at))
        {
            ledgeStanding = false;
            BeginLedgeMove(target,at,.72f,.14f,true);
            TriggerAnimator(HangHash);
            return;
        }
        float travel = 0;
        if (side != 0)
        {
            float right = RightSign(ledge), pace = Pace(side,ledgeSpeed*.65f*(PaintingOnLedge ? .6f : hurry ? 1.45f : 1),deltaTime);
            float step = right*pace*deltaTime, next = Mathf.Clamp(ledgeAt+step,-Mathf.Max(0,ledge.Half-.35f),Mathf.Max(0,ledge.Half-.35f));
            if (StandClear(ledge,next+right*side*.1f)) { travel = next-ledgeAt; ledgeAt = next; }
            if (Mathf.Abs(travel) < Mathf.Abs(step)*.1f && !PaintingOnLedge && FindStandCorner(side,out var around,out float aroundAt))
            {
                BeginLedgeMove(around,aroundAt,.66f,.02f,false,true);
                return;
            }
        }
        else ledgePace = 0;
        ledgeLean = Mathf.Lerp(ledgeLean,travel != 0 ? -side : 0,1-Mathf.Exp(-5*deltaTime));
        SettleOnLedge();
        FollowLedgeView(deltaTime);
    }

    bool FindStandCorner(float side, out Cornisa target, out float at) => FindTip(side,true,out target,out at);

    // De cara al muro: abre un pie, le pasa el peso, junta el otro, y las palmas van tanteando la pared una por una.
    void PoseStanding(float dt)
    {
        RefreshGrips(dt);
        Vector3 outward = ledge.Outward, right = transform.right;
        float side = -ledgeLean, step = Lifted(2)-Lifted(3), reach = Lifted(0)-Lifted(1), breath = Mathf.Sin(Time.time*2.1f);
        // Los pies de la animación, llevados al piso de la cornisa. Vale aunque el modelo venga corrido de otra superficie.
        float sole = Mathf.Min(ledgeLeftLeg[2].position.y,ledgeRightLeg[2].position.y);
        if (!ledgeMoving) ledgeHips.position += Vector3.up*Mathf.Clamp(ledge.Height+.16f-sole,-.5f,.5f);
        // El peso va al pie apoyado y las rodillas ceden al abrir el paso.
        ledgeHips.position += Vector3.down*(.055f+.04f*Mathf.Abs(step)-.008f*breath)+right*(.06f*step+.03f*side+.02f*Mathf.Sin(Time.time*.7f)*(1-Mathf.Abs(side)));
        ledgeHips.rotation = Quaternion.AngleAxis(-4*side-3*step,transform.forward)*ledgeHips.rotation;
        figure.Twist(6*reach,34*side-5*reach);
        float room = Physics.Raycast(new Vector3(transform.position.x,ledge.Height+.75f,transform.position.z),-outward,out var front,1.6f,movementCollisionMask,QueryTriggerInteraction.Ignore) && !IsSelf(front.collider) ? front.distance : 1.6f;
        for (int i = 0; i < 2; i++)
        {
            float half = i == 0 ? -1 : 1;
            var from = transform.position+Vector3.up*(.4f+.07f*half)+right*(half*.46f);
            var palm = Physics.Raycast(from+outward*.3f,-outward,out var wall,1.6f,movementCollisionMask,QueryTriggerInteraction.Ignore) && !IsSelf(wall.collider) ?
                wall.point+outward*.07f : from-outward*.35f;
            figure.Grab(i,Take(i,palm,.26f,.34f,.08f,dt),right*(half*.6f)-Vector3.up*.9f+outward*.25f);
            // La palma, plana contra el muro.
            figure.Hand(i,Vector3.up+right*(half*.45f)-outward*.05f,outward,-6+20*Lifted(i),.85f);
            var leg = i == 0 ? ledgeLeftLeg : ledgeRightLeg;
            var home = new Vector3(transform.position.x,ledge.Height+.16f,transform.position.z)+right*(half*.2f);
            Knee(leg,Take(2+i,home,.15f,.27f,0,dt)+Vector3.up*(.09f*Lifted(2+i)),half,room);
            leg[2].rotation = Quaternion.AngleAxis(half*12,Vector3.up)*Quaternion.AngleAxis(14*Lifted(2+i),right)*figure.Sole(i);
        }
    }

    void SettleOnLedge()
    {
        transform.SetPositionAndRotation(LedgeSpot(ledge,ledgeAt,ledgeStanding,this),Quaternion.LookRotation(-ledge.Outward));
        climbNormal = ledge.Outward;
        Physics.SyncTransforms();
    }

    // Una mano a la vez: primero la de adelante, después la que quedó atrás.
    void ReachAlong(float travel, float pace)
    {
        if (travel == 0 || handTime[0] < 1 || handTime[1] < 1) return;
        float right = RightSign(ledge), ahead = Mathf.Sign(travel);
        int hand = -1;
        float worst = HandStride*.5f;
        for (int i = 0; i < 2; i++)
        {
            float home = ledgeAt+(i == 0 ? -right : right)*ledge.Hands, behind = (home-handAt[i])*ahead;
            if (behind <= worst) continue;
            worst = behind;
            hand = i;
        }
        if (hand < 0) return;
        handFrom[hand] = handAt[hand];
        handGoal[hand] = Mathf.Clamp(ledgeAt+(hand == 0 ? -right : right)*ledge.Hands+ahead*HandStride*.5f+pace*handSeconds,-ledge.Half,ledge.Half);
        handTime[hand] = 0;
    }

    void AdvanceLedgeMove(float deltaTime)
    {
        ledgeMove.time += deltaTime;
        // Los saltos largos primero se cargan: el cuerpo se queda, junta fuerza y recién entonces sale.
        float t = ledgeMove.Progress, eased = SmoothStep01(ledgeMove.from && !ledgeMove.stand && ledgeMove.length > .65f ? Mathf.InverseLerp(.2f,.9f,t) : t);
        if (LeapingUp) eased = Risen(UpTime);
        var end = LedgeSpot(ledgeMove.to,ledgeMove.toAt,ledgeMove.stand,this);
        var away = ledgeMove.from ? (ledgeMove.from.Outward+ledgeMove.to.Outward).normalized : ledgeMove.to.Outward;
        var arc = Mathf.Sin(eased*Mathf.PI)*ledgeMove.arc*(away+Vector3.up*.35f);
        transform.SetPositionAndRotation(Vector3.Lerp(ledgeMove.start,end,eased)+arc,
            Quaternion.Slerp(ledgeMove.turn,Quaternion.LookRotation(-ledgeMove.to.Outward),SmoothStep01(Mathf.InverseLerp(.1f,.8f,t))));
        climbAnimationInput = ledgeMove.up && t < .75f ? 1 : 0;
        Physics.SyncTransforms();
        if (t < 1) return;
        ledge = ledgeMove.to;
        ledgeAt = ledgeMove.toAt;
        PlaceHands(ledge,ledgeAt);
        ledgeMoving = false;
        // El cuerpo llega con lo que traía: los brazos lo frenan y queda meciéndose.
        var brought = (end-ledgeMove.start)/Mathf.Max(.15f,ledgeMove.length);
        hangDropSpeed = -Mathf.Clamp(Mathf.Abs(brought.y)*.12f+brought.magnitude*.12f,.3f,1.5f);
        hangSwaySpeed = Mathf.Clamp(Vector3.Dot(brought,transform.right)*.35f,-2,2);
        ledgeSettledAt = Time.time;
        SettleOnLedge();
    }

    // Vuelve directo al borde: caer no cuesta la subida entera.
    public void HangOn(Cornisa edge, float at)
    {
        TeleportTo(HangPosition(edge,at),Quaternion.LookRotation(-edge.Outward));
        // No hay suelo con que alinear los pies: buscarlo hundía el modelo un poco más cada vez.
        groundAlignmentFramesRemaining = 0;
        HangFrom(edge,at,.01f);
        orbitYaw = cameraYaw = transform.eulerAngles.y;
    }

    public Cornisa Ledge => ledgeMoving ? null : ledge;
    public float LedgeAt => ledgeAt;

    bool LedgeBlocked(float side)
    {
        float right = RightSign(ledge), next = ledgeAt+right*side*.35f;
        return Mathf.Abs(next) < ledge.Half-.45f && !HangClear(ledge,next);
    }

    bool LedgeEnds(float side) => RightSign(ledge)*side*ledgeAt > ledge.Half-.75f;

    // Otro borde que empieza donde termina éste: esquinas del edificio, hacia afuera o hacia adentro.
    bool FindCorner(float side, out Cornisa target, out float at) => FindTip(side,false,out target,out at);

    bool FindTip(float side, bool standing, out Cornisa target, out float at)
    {
        target = null;
        at = 0;
        float end = RightSign(ledge)*side*ledge.Half;
        if (Mathf.Abs(ledgeAt-end) > .75f) return false;
        var tip = ledge.Edge(end);
        foreach (var edge in Cornisa.All)
        {
            if (edge == ledge || Mathf.Abs(edge.Height-ledge.Height) > .35f) continue;
            float near = (edge.Edge(-edge.Half)-tip).sqrMagnitude < (edge.Edge(edge.Half)-tip).sqrMagnitude ? -edge.Half : edge.Half;
            if ((edge.Edge(near)-tip).sqrMagnitude > .5f*.5f) continue;
            float spot = edge.Along(edge.Edge(near));
            if (!(standing ? StandClear(edge,spot) : HangClear(edge,spot))) continue;
            target = edge;
            at = spot;
            return true;
        }
        return false;
    }

    // Por encima de lo que estorba, en el mismo borde o en otro que quede hacia ese lado.
    bool FindHop(float side, out Cornisa target, out float at)
    {
        if (!FindNearHop(side,out target,out at)) return false;
        // Ya se sabe a qué borde va: el salto se estira hacia ese lado mientras siga habiendo dónde colgarse.
        var from = HangPosition(ledge,ledgeAt);
        var aside = ledge.Axis*(RightSign(ledge)*side);
        float along = Mathf.Sign(Vector3.Dot(target.Axis,aside));
        if (Mathf.Abs(Vector3.Dot(target.Axis,aside)) < .7f) return true;
        while (Vector3.Dot(HangPosition(target,at)-from,aside) < ledgeStretch-.1f)
        {
            float next = at+along*.2f;
            if (Mathf.Abs(next) > target.Half-.45f || !HangClear(target,next)) break;
            at = next;
        }
        return true;
    }

    // Lo que dura y lo que se despega del muro crecen con lo que se salta.
    void HopTo(Cornisa target, float at)
    {
        float far = Mathf.InverseLerp(1.5f,3.8f,(HangPosition(target,at)-transform.position).magnitude);
        BeginLedgeMove(target,at,Mathf.Lerp(.66f,.86f,far),Mathf.Lerp(.42f,.62f,far),false);
    }

    bool FindNearHop(float side, out Cornisa target, out float at)
    {
        target = ledge;
        float right = RightSign(ledge);
        for (float reach = 1.5f; reach <= ledgeHop; reach += .2f)
        {
            at = ledgeAt+right*side*reach;
            if (Mathf.Abs(at) <= ledge.Half-.45f && HangClear(ledge,at)) return true;
        }
        var from = HangPosition(ledge,ledgeAt);
        var aside = ledge.Axis*(right*side);
        float best = float.MaxValue;
        at = 0;
        foreach (var edge in Cornisa.All)
        {
            if (edge == ledge || Vector3.Dot(edge.Outward,ledge.Outward) < -.2f) continue;
            float spot = edge.Along(from+aside*1.7f);
            var way = HangPosition(edge,spot)-from;
            float across = Vector3.Dot(way,aside);
            if (across < .7f || across > ledgeHop+.4f || way.y < -2.4f || way.y > 2.4f || way.magnitude > ledgeHop+1.2f || way.sqrMagnitude >= best || !HangClear(edge,spot)) continue;
            best = way.sqrMagnitude;
            target = edge;
            at = spot;
        }
        return best < float.MaxValue;
    }

    bool FindHigher(out Cornisa target, out float at) => FindVertical(ledgeAt,.7f,ledgeStanding ? StandReach : ledgeLeap,ledgeStanding ? 2.2f : 1.9f,out target,out at);
    bool FindLower(out Cornisa target, out float at) => FindVertical(ledgeAt,-3.1f,-.7f,.9f,out target,out at);

    bool FindVertical(float here, float lowest, float highest, float aside, out Cornisa target, out float at)
    {
        target = null;
        at = 0;
        float best = float.MaxValue;
        var from = HangPosition(ledge,here);
        foreach (var edge in Cornisa.All)
        {
            float rise = edge.Height-ledge.Height;
            if (edge == ledge || rise < lowest || rise > highest || Vector3.Dot(edge.Outward,ledge.Outward) < -.2f) continue;
            float middle = edge.Along(from);
            // Si justo ahí hay algo, el hueco libre más cercano hacia cualquiera de los lados.
            for (int i = 0; i < 13; i++)
            {
                float spot = middle+(i%2 == 0 ? -1 : 1)*((i+1)/2)*.3f;
                if (Mathf.Abs(spot) > Mathf.Max(0,edge.Half-.45f)+.01f) continue;
                var way = Vector3.ProjectOnPlane(HangPosition(edge,spot)-from,Vector3.up);
                float cost = way.magnitude+Mathf.Abs(rise)*.3f;
                if (way.magnitude > aside || cost >= best || !HangClear(edge,spot)) continue;
                best = cost;
                target = edge;
                at = spot;
                break;
            }
        }
        return target;
    }

    // Arriba tiene que caber de pie.
    bool FindTopOut(out Vector3 landing, out Collider surface)
    {
        var edge = ledge.Edge(ledgeAt);
        surface = null;
        if (ledge.NoTop) { landing = default; return false; }
        if (!TryFindGround(edge-ledge.Outward*(GetControllerWorldRadius()+.35f),out landing) || Mathf.Abs(landing.y-BuildGroundedRootPosition(edge).y) > .4f) return false;
        if (Physics.Raycast(edge-ledge.Outward*.2f+Vector3.up*.5f,Vector3.down,out var floor,1.2f,movementCollisionMask,QueryTriggerInteraction.Ignore)) surface = floor.collider;
        return surface;
    }

    // Un antepecho: no hay piso detrás al mismo nivel, pero se puede quedar parado encima.
    bool FindNarrowTop(out Vector3 landing, out Collider surface)
    {
        landing = default;
        surface = null;
        if (ledge.NoTop) return false;
        float radius = GetControllerWorldRadius();
        // Lo más adentro que quepa: un balcón angosto deja más piso que el puro canto.
        for (float inside = .84f; inside > 0; inside -= .24f)
        {
            var top = ledge.Edge(ledgeAt)-ledge.Outward*inside;
            if (!Physics.Raycast(top+Vector3.up*.4f,Vector3.down,out var floor,.7f,movementCollisionMask,QueryTriggerInteraction.Ignore)) continue;
            var foot = floor.point+Vector3.up*(radius+.12f);
            int count = Physics.OverlapCapsuleNonAlloc(foot,foot+Vector3.up*(controller.height*transform.lossyScale.y-2*radius),radius,
                physicsOverlapBuffer,movementCollisionMask,QueryTriggerInteraction.Ignore);
            bool free = true;
            for (int i = 0; i < count; i++) free &= IsSelf(physicsOverlapBuffer[i]);
            if (!free) continue;
            landing = BuildGroundedRootPosition(floor.point);
            surface = floor.collider;
            return true;
        }
        return false;
    }

    // Después del Animator: manos sobre el canto, pies contra el muro y el cuerpo acompañando el avance.
    void PoseOnLedge(float dt)
    {
        if (ledgeStanding || ledgeMoving && ledgeMove.stand)
        {
            PoseStanding(dt);
            return;
        }
        var outward = ledge.Outward;
        var (pose,release,grab) = HangPose();
        if (ledgeMoving) hangDrop = hangDropSpeed = hangSway = hangSwaySpeed = 0;
        else
        {
            RefreshGrips(dt);
            Spring(ref hangDrop,ref hangDropSpeed,0,1.7f,.38f,dt);
            Spring(ref hangSway,ref hangSwaySpeed,-.045f*Vector3.Dot(climbVelocity,transform.right),1.3f,.4f,dt);
        }
        float drop = Mathf.Clamp(hangDrop,-.2f,.08f), sway = Mathf.Clamp(hangSway,-.25f,.25f);
        // La mano que busca: su hombro sube, el torso gira hacia ella y el cuerpo cuelga de la otra.
        float seek = Mathf.Sin(handTime[0]*Mathf.PI)-Mathf.Sin(handTime[1]*Mathf.PI);
        pose.hips += new Vector3(sway+.04f*seek,drop,-.5f*drop);
        pose.turn += new Vector3(40*drop,4*seek,sway*70-4*seek);
        pose.twist += 11*seek;
        figure.Blend(pose,1);
        // De la cintura para arriba, los clips. Las piernas no: con las medidas de Maikol quedan en cuclillas contra el muro.
        ShowLedgeClips(dt);
        figure.Twist(0,-ledgeLean*32-7*seek);
        // Inclinación hacia donde avanza y un leve bajón entre mano y mano.
        float bob = 1-Mathf.Abs(handTime[0] < 1 ? handTime[0]*2-1 : handTime[1] < 1 ? handTime[1]*2-1 : 1);
        ledgeHips.rotation = Quaternion.AngleAxis(ledgeLean*7,transform.forward)*ledgeHips.rotation;
        ledgeHips.position += Vector3.down*(.05f*bob)+transform.right*(-ledgeLean*.05f);

        PoseLedgeLegs(sway,dt);
        int hop = ShowHop();
        if (LeapingUp) ShowHopUp();
        var grip = ledge;
        bool arriving = false;
        if (ledgeMoving)
        {
            arriving = ledgeMove.Progress > grab.x-.06f || !ledgeMove.from;
            grip = arriving ? ledgeMove.to : ledgeMove.from;
        }
        for (int i = 0; i < 2; i++)
        {
            var arm = i == 0 ? ledgeLeftArm : ledgeRightArm;
            float at = !arriving ? handAt[i] :
                ledgeMove.toAt+(i == 0 ? -1 : 1)*RightSign(grip)*grip.Hands;
            if (i == 1 && PaintingOnLedge)
            {
                var out1 = Quaternion.Euler(pitch,orbitYaw,0)*Vector3.forward;
                figure.Grab(i,arm[0].position+out1*.75f+outward*.2f,transform.right*.6f-Vector3.up*.6f);
                continue;
            }
            float hold = 1;
            if (ledgeMoving)
            {
                // Una mano se adelanta a la otra al soltar y al agarrar.
                float t = ledgeMove.Progress+(hop == 0 ? i == 1 ? .06f : -.04f : (hop > 0) == (i == 1) ? .1f : -.08f);
                hold = arriving ? SmoothStep01(Mathf.InverseLerp(grab.x,Mathf.Min(.95f,grab.y),t)) : 1-SmoothStep01(Mathf.InverseLerp(release.x,release.y,t));
            }
            if (hold <= 0) continue;
            float lift = !ledgeMoving && handTime[i] < 1 ? .1f*Mathf.Sin(handTime[i]*Mathf.PI) : 0;
            // La muñeca queda bajo el canto y los dedos se enganchan por encima.
            var palm = grip.Edge(at)+outward*(.08f+lift*.7f)+Vector3.up*(lift-.02f);
            figure.Grab(i,Vector3.Lerp(arm[2].position,palm,hold),transform.right*(i == 0 ? -.7f : .7f)-Vector3.up*.7f+outward*.35f);
            figure.Hand(i,Vector3.up*.9f-outward*(.55f-lift*3),outward*.8f+Vector3.up*.55f,34-lift*240,hold);
        }
    }

    void PoseLedgeLegs(float sway, float dt)
    {
        for (int i = 0; i < 2; i++)
        {
            var leg = i == 0 ? ledgeLeftLeg : ledgeRightLeg;
            var foot = leg[2].position;
            var from = transform.position+transform.right*Vector3.Dot(foot-transform.position,transform.right)+Vector3.up*(foot.y-transform.position.y);
            // Los pies buscan el muro donde esté; si queda lejos, las piernas cuelgan. Entre una cosa y otra no hay salto.
            float gap = Physics.Raycast(from,transform.forward,out var hit,1.5f,movementCollisionMask,QueryTriggerInteraction.Ignore) && !IsSelf(hit.collider) ? hit.distance : 1.5f;
            float near = SmoothStep01(Mathf.InverseLerp(1.5f,.95f,gap));
            foot += transform.forward*(Mathf.Clamp(gap-HangDistance,-.4f,.45f)*near)+transform.right*((ledgeLean*.16f+sway*1.6f)*(1-near));
            // Sin muro donde apoyarse, cuelgan casi estiradas.
            foot -= (Vector3.up*(i == 0 ? .1f : .22f)+transform.forward*.14f)*(1-near);
            float half = i == 0 ? -1 : 1, going = Mathf.Clamp01(Mathf.Abs(ledgeLean)*1.4f);
            // Contra el muro el pie pisa y se queda. Avanzando, sale con la mano de su lado y las piernas se abren.
            foot += transform.right*(half*.12f*going*near);
            if (!ledgeMoving)
            {
                var step = Take(2+i,foot,Mathf.Lerp(.12f,.2f,going),Mathf.Lerp(.27f,.2f,going),.11f,dt,handTime[i] is > .15f and < 1);
                // El de atrás se junta con el otro, pero no lo toca ni lo pasa.
                var aside = transform.right*(half*Mathf.Max(0,.28f-half*Vector3.Dot(grips[2+i].at-grips[3-i].at,transform.right)));
                grips[2+i].at += aside;
                foot = Vector3.Lerp(foot,step+aside,near);
            }
            Knee(leg,foot,half,gap);
            leg[2].rotation = Quaternion.AngleAxis(half*7*near,Vector3.up)*Quaternion.AngleAxis(Mathf.Lerp(28,-14+30*(ledgeMoving ? 0 : Lifted(2+i)),near),transform.right)*figure.Sole(i);
        }
    }

    float hangDrop, hangDropSpeed, hangSway, hangSwaySpeed, clipHold, shimmyAt;

    // Quieto cuelga con el clip de colgarse. Al deslizarse, el otro clip avanza con las manos: cada tramo dura lo que dura el agarre.
    void ShowLedgeClips(float dt)
    {
        clipHold = Mathf.MoveTowards(clipHold,ledgeMoving || PaintingOnLedge ? 0 : 1,dt/.18f);
        if (clipHold <= 0 || hangReel == null || shimmyReel == null) return;
        figure.Show(hangReel,Mathf.Repeat(Time.time,hangReel.length),false,SmoothStep01(clipHold),false);
        bool right = ledgeLean < 0;
        int first = right ? 1 : 0;
        float goal = handTime[first] < 1 ? Mathf.Lerp(.03f,.3f,handTime[first]) : handTime[1-first] < 1 ? Mathf.Lerp(.39f,.69f,handTime[1-first]) : shimmyAt, gap = Mathf.Repeat(goal-shimmyAt,1);
        if (gap < .6f) shimmyAt = Mathf.Repeat(shimmyAt+Mathf.Min(gap,6*dt),1);
        figure.Show(shimmyReel,shimmyAt*shimmyReel.length,!right,SmoothStep01(clipHold)*Mathf.Clamp01(Mathf.Abs(ledgeLean)*1.4f),false);
    }

    // El salto hacia el lado: el cuerpo entero del clip, sobre el recorrido del salto. Devuelve hacia dónde va, o cero.
    int ShowHop()
    {
        if (hopReel == null || !ledgeMoving || !SideHopping(out float across)) return 0;
        float t = ledgeMove.Progress, s = .05f+t, weight = SmoothStep01(Mathf.Min(t/.16f,(1-t)/.22f));
        var rise = (hopReel.At(0,s)-hopReel.At(0,0))*ClipScale;
        var hips = figure.Hips.position+transform.up*(rise.y*.75f)+transform.forward*rise.z;
        figure.Show(hopReel,s,across > 0,weight);
        figure.Hips.position = Vector3.Lerp(figure.Hips.position,hips,weight);
        return across > 0 ? 1 : -1;
    }

    // El salto hacia arriba, con su clip: junta fuerza, se estira, suelta arriba y frena con los brazos. Parado en la cornisa parte de otra pose.
    const float UpFrom = .12f, UpPeak = .8f, UpTo = 1.2f;
    bool LeapingUp => hopUpReel != null && ledgeMoving && ledgeMove.up && ledgeMove.from && ledgeMove.start.y < ledgeMove.from.Height;
    float UpTime => Mathf.Lerp(UpFrom,UpTo,ledgeMove.Progress);

    // Cuánto del salto lleva subido la cadera del clip.
    float Risen(float s) => Mathf.InverseLerp(hopUpReel.At(0,UpFrom).y,hopUpReel.At(0,UpPeak).y,hopUpReel.At(0,Mathf.Min(s,UpPeak)).y);

    void ShowHopUp()
    {
        float t = ledgeMove.Progress, s = UpTime, weight = SmoothStep01(Mathf.Min(t/.12f,(1-t)/.2f));
        // Pasa un poco de largo y vuelve a colgarse. Antes de salir, el peso baja.
        float past = s < UpPeak ? Risen(s)*(hopUpReel.At(0,UpPeak).y-hopUpReel.At(0,UpTo).y) : hopUpReel.At(0,s).y-hopUpReel.At(0,UpTo).y;
        float load = .14f*Mathf.Sin(Mathf.InverseLerp(UpFrom,.34f,s)*Mathf.PI), back = hopUpReel.At(0,s).z-hopUpReel.At(0,0).z;
        var hips = figure.Hips.position+Vector3.up*(past*ClipScale-load)+transform.forward*(back*ClipScale*.8f);
        Vector3 leftFoot = ledgeLeftLeg[2].position, rightFoot = ledgeRightLeg[2].position;
        Quaternion leftSole = ledgeLeftLeg[2].rotation, rightSole = ledgeRightLeg[2].rotation;
        figure.Show(hopUpReel,s,false,weight);
        figure.Hips.position = Vector3.Lerp(figure.Hips.position,hips,weight);
        // Los pies empujan desde donde estaban y, arriba, vuelven al muro.
        float push = 1-SmoothStep01(Mathf.InverseLerp(.3f,.44f,s)), land = SmoothStep01(Mathf.InverseLerp(.84f,1.04f,s));
        for (int i = 0; i < 2; i++)
        {
            var leg = i == 0 ? ledgeLeftLeg : ledgeRightLeg;
            // En el clip las puntas miran hacia adentro.
            var sole = Quaternion.Slerp(leg[2].rotation,i == 0 ? leftSole : rightSole,Mathf.Max(.6f,land));
            ObraActor.Reach(leg,Vector3.Lerp(Vector3.Lerp(leg[2].position,grips[2+i].at,push),i == 0 ? leftFoot : rightFoot,land),figure.Bend(i,false)+transform.forward*.1f);
            leg[2].rotation = sole;
        }
    }

    bool SideHopping(out float across)
    {
        across = 0;
        if (!ledgeMove.from || ledgeMove.up) return false;
        across = Vector3.Dot(HangPosition(ledgeMove.to,ledgeMove.toAt)-ledgeMove.start,transform.right);
        return Mathf.Abs(across) >= 1.1f;
    }
}
