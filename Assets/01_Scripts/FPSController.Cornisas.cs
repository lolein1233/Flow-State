using UnityEngine;

// Cornisas: colgarse de un borde, deslizarse con las manos, saltar obstáculos y pasar a bordes más altos.
public partial class FPSController
{
    [Header("Cornisas")]
    [SerializeField, Min(.2f)] float ledgeSpeed = 2.1f;
    [Tooltip("Metros máximos de un salto hacia el lado.")]
    [SerializeField, Min(1)] float ledgeHop = 2.9f;
    [Tooltip("Metros máximos hacia un borde de más arriba.")]
    [SerializeField, Min(1)] float ledgeLeap = 2.9f;

    // Medidas del clip colgado con la escala del jugador: altura de las manos y distancia del cuerpo al canto.
    const float HandRise = 1.29f, HangDistance = .66f, HangRadius = .34f, HandStride = .34f;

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
    float ledgeAt, ledgeLean, ledgePreviousVertical, ledgeReleasedAt = -999, ledgeSettledAt, lastLookTime = -999, ledgeViewVelocity;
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
        HangFrom(edge,at,Mathf.Lerp(.26f,.5f,distance/3.4f),.12f);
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
        foreach (var edge in Cornisa.All)
        {
            float rise = edge.Height-hands.y;
            if (rise < -.25f || rise > jump) continue;
            var way = hands-edge.transform.position;
            float outward = Vector3.Dot(way,edge.Outward), along = Vector3.Dot(way,edge.Axis);
            if (outward < .1f || outward > 3 || Mathf.Abs(along) > edge.Half+.6f || Vector3.Dot(heading,-edge.Outward) < .4f) continue;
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
        ledgeLean = 0;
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
        // Un paso hacia afuera, para no caer raspando el muro.
        controller.Move(climbNormal*.18f);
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
        for (int i = 0; i < 2; i++)
        {
            handTime[i] = Mathf.Min(1,handTime[i]+deltaTime/(hurry ? .13f : .18f));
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
            BeginLedgeMove(target,at,target == ledge ? .4f : .52f,.42f,false);
            return;
        }
        if (dropPressed || down)
        {
            if (FindLower(out var lower,out float lowerAt)) BeginLedgeMove(lower,lowerAt,.42f,.12f,false);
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
                ExitClimb(false);
                StartCoroutine(TopOutMove(landing,-normal,surface,normal));
                return;
            }
            if (FindHigher(out var higher,out float higherAt))
            {
                BeginLedgeMove(higher,higherAt,hurry ? .32f : .4f,.1f,true);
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
                ExitClimb(false);
                StartCoroutine(TopOutMove(landing,-normal,surface,normal));
                return;
            }
        }

        float travel = 0;
        if (side != 0)
        {
            float right = RightSign(ledge), step = right*side*pace*ledgeSpeed*(hurry ? 1.45f : 1)*deltaTime;
            float next = ledge.Along(ledge.Edge(ledgeAt+step));
            if (HangClear(ledge,next+right*side*.12f)) { travel = next-ledgeAt; ledgeAt = next; }
            // En la punta, si otro borde empieza ahí mismo, se da la vuelta sin soltarse.
            if (Mathf.Abs(travel) < .0001f && !PaintingOnLedge && FindCorner(side,out var around,out float aroundAt))
            {
                BeginLedgeMove(around,aroundAt,hurry ? .24f : .32f,.16f,false);
                return;
            }
        }
        ReachAlong(travel);
        ledgeLean = Mathf.Lerp(ledgeLean,travel != 0 ? -side : 0,1-Mathf.Exp(-8*deltaTime));
        SettleOnLedge();
        FollowLedgeView(deltaTime);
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
    float standStride;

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
        ExitClimb(false);
        isParkouring = mounting = true;
        yield return TopOutMove(StandPosition(edge,at),-normal,floor.collider,normal);
        mounting = false;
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
        ledgeLean = 0;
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
                BeginLedgeMove(ledge,spot,.42f,.3f,false);
                TriggerAnimator(HangHash);
                return;
            }
            return;
        }
        if (jumpPressed && side != 0 && FindHop(side,out var target,out float at) || (up || jumpPressed) && FindHigher(out target,out at))
        {
            ledgeStanding = false;
            BeginLedgeMove(target,at,.46f,.14f,true);
            TriggerAnimator(HangHash);
            return;
        }
        float travel = 0;
        if (side != 0)
        {
            float right = RightSign(ledge), pace = ledgeSpeed*.62f*(PaintingOnLedge ? .6f : hurry ? 1.45f : 1);
            float next = Mathf.Clamp(ledgeAt+right*side*pace*deltaTime,-Mathf.Max(0,ledge.Half-.35f),Mathf.Max(0,ledge.Half-.35f));
            if (StandClear(ledge,next+right*side*.1f)) { travel = next-ledgeAt; ledgeAt = next; }
            if (Mathf.Abs(travel) < .0001f && !PaintingOnLedge && FindStandCorner(side,out var around,out float aroundAt))
            {
                BeginLedgeMove(around,aroundAt,.42f,.02f,false,true);
                return;
            }
        }
        standStride += Mathf.Abs(travel)*2.6f;
        ledgeLean = Mathf.Lerp(ledgeLean,travel != 0 ? -side : 0,1-Mathf.Exp(-8*deltaTime));
        SettleOnLedge();
        FollowLedgeView(deltaTime);
    }

    bool FindStandCorner(float side, out Cornisa target, out float at) => FindTip(side,true,out target,out at);

    // Manos en el muro y pies que se juntan y se abren al avanzar.
    void PoseStanding()
    {
        var outward = ledge.Outward;
        var right = transform.right;
        float beat = Mathf.Abs(ledgeLean) > .05f ? Mathf.Sin(standStride*Mathf.PI) : 0;
        // Los pies de la animación, llevados al piso de la cornisa. Vale aunque el modelo venga corrido de otra superficie.
        float sole = Mathf.Min(ledgeLeftLeg[2].position.y,ledgeRightLeg[2].position.y);
        if (!ledgeMoving) ledgeHips.position += Vector3.up*Mathf.Clamp(ledge.Height+.13f-sole,-.5f,.5f);
        ledgeHips.position += Vector3.down*(.03f+.03f*Mathf.Abs(beat));
        for (int i = 0; i < 2; i++)
        {
            float half = i == 0 ? -1 : 1;
            var arm = i == 0 ? ledgeLeftArm : ledgeRightArm;
            var from = transform.position+Vector3.up*(.34f+.05f*half)+right*(half*(.5f+.16f*beat*half));
            var palm = Physics.Raycast(from+outward*.3f,-outward,out var wall,1.6f,movementCollisionMask,QueryTriggerInteraction.Ignore) && !IsSelf(wall.collider) ?
                wall.point+outward*.07f : from-outward*.35f;
            ObraActor.Reach(arm,palm,right*(half*.5f)-Vector3.up*.9f+outward*.25f);
            var leg = i == 0 ? ledgeLeftLeg : ledgeRightLeg;
            float lift = Mathf.Max(0,beat*half)*.09f;
            var foot = new Vector3(transform.position.x,ledge.Height+.13f+lift,transform.position.z)+right*(half*(.2f+.1f*beat*half));
            ObraActor.Reach(leg,foot,right*(half*.35f)+outward*.1f-outward*.6f);
        }
    }

    void SettleOnLedge()
    {
        transform.SetPositionAndRotation(LedgeSpot(ledge,ledgeAt,ledgeStanding,this),Quaternion.LookRotation(-ledge.Outward));
        climbNormal = ledge.Outward;
        Physics.SyncTransforms();
    }

    // Una mano a la vez: primero la de adelante, después la que quedó atrás.
    void ReachAlong(float travel)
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
        handGoal[hand] = Mathf.Clamp(ledgeAt+(hand == 0 ? -right : right)*ledge.Hands+ahead*HandStride,-ledge.Half,ledge.Half);
        handTime[hand] = 0;
    }

    void AdvanceLedgeMove(float deltaTime)
    {
        ledgeMove.time += deltaTime;
        float t = ledgeMove.Progress, eased = SmoothStep01(t);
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
    void PoseOnLedge()
    {
        if (ledgeStanding || ledgeMoving && ledgeMove.stand)
        {
            PoseStanding();
            return;
        }
        var outward = ledge.Outward;
        var (pose,release,grab) = HangPose();
        figure.Blend(pose,1);
        // Inclinación hacia donde avanza y un leve bajón entre mano y mano.
        float bob = 1-Mathf.Abs(handTime[0] < 1 ? handTime[0]*2-1 : handTime[1] < 1 ? handTime[1]*2-1 : 1);
        ledgeHips.rotation = Quaternion.AngleAxis(ledgeLean*7,transform.forward)*ledgeHips.rotation;
        ledgeHips.position += Vector3.down*(.05f*bob)+transform.right*(-ledgeLean*.05f);

        var grip = ledge;
        float hold = 1;
        bool arriving = false;
        if (ledgeMoving)
        {
            float t = ledgeMove.Progress;
            arriving = t > grab.x || !ledgeMove.from;
            grip = arriving ? ledgeMove.to : ledgeMove.from;
            hold = arriving ? SmoothStep01(Mathf.InverseLerp(grab.x,grab.y,t)) : 1-SmoothStep01(Mathf.InverseLerp(release.x,release.y,t));
        }
        for (int i = 0; i < 2; i++)
        {
            var arm = i == 0 ? ledgeLeftArm : ledgeRightArm;
            float at = !arriving ? handAt[i] :
                ledgeMove.toAt+(i == 0 ? -1 : 1)*RightSign(grip)*grip.Hands;
            if (i == 1 && PaintingOnLedge)
            {
                var out1 = Quaternion.Euler(pitch,orbitYaw,0)*Vector3.forward;
                ObraActor.Reach(arm,arm[0].position+out1*.75f+outward*.2f,transform.right*.6f-Vector3.up*.6f);
                continue;
            }
            if (hold <= 0) continue;
            float lift = !ledgeMoving && handTime[i] < 1 ? .1f*Mathf.Sin(handTime[i]*Mathf.PI) : 0;
            var palm = grip.Edge(at)+outward*(.05f+lift*.6f)+Vector3.up*(.05f+lift);
            ObraActor.Reach(arm,Vector3.Lerp(arm[2].position,palm,hold),transform.right*(i == 0 ? -.7f : .7f)-Vector3.up*.7f+outward*.35f);
        }
        for (int i = 0; i < 2; i++)
        {
            var leg = i == 0 ? ledgeLeftLeg : ledgeRightLeg;
            var foot = leg[2].position;
            // Un paso por cada mano que avanza.
            float swing = handTime[1-i] < 1 ? Mathf.Sin(handTime[1-i]*Mathf.PI) : 0;
            var from = transform.position+transform.right*Vector3.Dot(foot-transform.position,transform.right)+Vector3.up*(foot.y-transform.position.y);
            // Los pies buscan el muro donde esté; si queda lejos, las piernas cuelgan. Entre una cosa y otra no hay salto.
            float gap = Physics.Raycast(from,transform.forward,out var hit,1.5f,movementCollisionMask,QueryTriggerInteraction.Ignore) && !IsSelf(hit.collider) ? hit.distance : 1.5f;
            float near = SmoothStep01(Mathf.InverseLerp(1.5f,.95f,gap));
            foot += transform.forward*(Mathf.Clamp(gap-HangDistance,-.4f,.45f)*near-.12f*swing)+Vector3.up*(.06f*swing)+transform.right*(ledgeLean*.16f*(1-near));
            float half = i == 0 ? -1 : 1;
            ObraActor.Reach(leg,foot,transform.right*(half*.65f)+Vector3.up*.1f+transform.forward*.35f);
            leg[2].rotation = Quaternion.AngleAxis(Mathf.Lerp(25,-50,near),transform.right)*figure.Sole(i);
        }
    }
}
