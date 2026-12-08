using System;
using UnityEngine;

namespace Flowstate.Skating
{
    public enum SkateState { Grounded, Braking, Airborne, Grinding, WallRide }

    public struct SkateCommand
    {
        public float Magnitude;
        public int Heading;
        public Vector2 Axes;
        public bool PropulsionHeld, PropulsionPressed, Brake, JumpPressed, JumpHeld, Deploying, FreeRide;
        public bool SwitchStance, Fakie, BalanceHeld, AlternateBalanceHeld;
        public SkateTrickFamily TrickFamily;
    }

    public sealed class SkateMotor
    {
        internal const float ShopifyStrokeDuration = 0.575f;
        internal const float ShopifyStrokeContact = 0.2833f;
        public const int Frequency = 30;
        public const float MaxSpeed = 4.6296296f;
        public const float NormalTarget = 1.8518518f;
        public const float PropulsionTarget = 2.5f;
        public const float CoastCutoff = 0.1388889f;
        public const float DegreesPerAngleUnit = 360f / 65536f;
        public const int WallEntryAngle = 14563;
        public const int WallContinueAngle = 5461;
        public const int WallOppositeTolerance = 910;

        const float Gain = CoastCutoff / MaxSpeed;
        const float JumpHeight = 17f;
        const int RiseSteps = 18;
        static readonly float Gravity = JumpDecrement(JumpHeight, RiseSteps);

        int brakeRemaining, pulseRemaining, pulseLockout, airAge, wallRemaining;
        int boardJumpBuffer;
        float brakeIncrement, trickDistance, carve, carveRemainder;
        bool rising, normalJump;
        SkateboardTuning board;
        BoardBehaviour behaviour;
        bool switchHeld, pushHeld, pushQueued, chargingJump;
        float strokeAge, strokeGain, strokeLimit, chargeTime;
        float airSpinRate, landingGripTime, shopifySteerHold, lastShopifySteer;
        int airTravelHeading, landingTravelHeading;
        bool launchedOffRail;
        public bool SwitchStance { get; private set; }
        public bool FootBraking { get; private set; }
        internal float PushPhase => behaviour == BoardBehaviour.Shopify && Propelling
            ? Mathf.Clamp01(strokeAge / ShopifyStrokeDuration) : -1f;
        internal float JumpCharge => chargingJump ? chargeTime / 0.5f : 0f;
        float worldSpeedPerStep, boardStep;

        public SkateState State { get; private set; }
        public int Heading { get; private set; }
        public float Speed { get; private set; }
        public float TargetSpeed { get; private set; }
        public float VerticalSpeed { get; private set; }
        public float LandingSpeed { get; private set; }
        public int LandingSequence { get; private set; }
        public int TrickSequence { get; private set; }
        public int Chain { get; private set; }
        public long Ticks { get; private set; }
        public int AirSteps { get; private set; }
        public bool Propelling { get; private set; }
        public bool JumpedThisStep { get; private set; }
        public Vector3 Forward => Quaternion.Euler(0f, Heading * DegreesPerAngleUnit, 0f) * Vector3.forward;
        internal Vector3 AirTravelForward => behaviour == BoardBehaviour.Shopify
            ? Quaternion.Euler(0f, airTravelHeading * DegreesPerAngleUnit, 0f) * Vector3.forward : Forward;
        internal Vector3 GroundTravelForward => landingGripTime > 0f
            ? Quaternion.Euler(0f, landingTravelHeading * DegreesPerAngleUnit, 0f) * Vector3.forward : Forward;

        public void Configure(SkateProfile profile)
        {
            board = profile && profile.useBoardTuning ? profile.boardTuning : null;
            behaviour = profile ? profile.boardBehaviour : BoardBehaviour.Flowstate;
            worldSpeedPerStep = profile ? profile.ToWorldSpeed(1f) : 1f;
            boardStep = 1f / (profile ? profile.TickRate : SkateboardTuning.Frequency);
        }

        public void Reset(int heading, float speed, bool supported)
        {
            State = supported ? SkateState.Grounded : SkateState.Airborne;
            Heading = heading & 65535;
            airTravelHeading = Heading;
            airSpinRate = 0f;
            landingGripTime = 0f;
            launchedOffRail = false;
            Speed = board == null ? Mathf.Clamp(speed, -MaxSpeed, MaxSpeed) : speed;
            TargetSpeed = VerticalSpeed = LandingSpeed = 0f;
            brakeRemaining = pulseRemaining = pulseLockout = airAge = wallRemaining = 0;
            CancelBufferedJump();
            switchHeld = pushHeld = pushQueued = SwitchStance = FootBraking = false;
            strokeAge = 10f;
            strokeGain = 0f;
            carve = carveRemainder = shopifySteerHold = lastShopifySteer = 0f;
            LandingSequence = TrickSequence = Chain = AirSteps = 0;
            Ticks = 0;
            trickDistance = 0f;
            rising = normalJump = Propelling = JumpedThisStep = false;
        }

        internal void CancelBufferedJump()
        {
            boardJumpBuffer = 0;
            chargingJump = false;
            chargeTime = 0f;
        }

        public void Step(SkateCommand input, bool supported, int slope, bool alternateSurface = false, float rollingResistance = 1f)
        {
            if (board != null)
            {
                StepBoard(input, supported, slope, rollingResistance);
                return;
            }
            Ticks++;
            Propelling = JumpedThisStep = false;
            TargetSpeed = 0f;
            if (pulseLockout > 0) pulseLockout--;
            float magnitude = Mathf.Clamp01(input.Magnitude);
            if (magnitude < 0.05f) magnitude = 0f;
            if (magnitude > 0.9f) magnitude = 1f;
            int headingError = SignedAngle(Heading, input.Heading);

            if (State == SkateState.Grinding || State == SkateState.WallRide)
            {
                if (input.JumpPressed)
                {
                    Launch();
                    return;
                }

                if (State == SkateState.Grinding)
                {
                    float previous = Speed;
                    Speed = AdvanceGrind(Speed, slope);
                    if (Speed == 0f && previous != 0f) EndChain();
                }
                else if (--wallRemaining < 0)
                {
                    LeaveSurface();
                    AdvanceAir(input, magnitude, headingError);
                }

                return;
            }

            if (State == SkateState.Airborne)
            {
                AdvanceAir(input, magnitude, headingError);
                return;
            }

            if (input.JumpPressed)
            {
                Launch();
                return;
            }

            if (!supported)
            {
                LeaveSurface();
                AdvanceAir(input, magnitude, headingError);
                return;
            }

            if (State != SkateState.Braking && Mathf.Abs(Speed) > CoastCutoff &&
                (input.Brake || (magnitude > 0.1f && Mathf.Abs(headingError) > 25486)))
            {
                brakeRemaining = BrakingSteps(Speed);
                brakeIncrement = -Speed / brakeRemaining;
                pulseRemaining = 0;
                State = SkateState.Braking;
            }

            if (State == SkateState.Braking)
            {
                Speed += brakeIncrement;
                if (--brakeRemaining == 0)
                {
                    Speed = 0f;
                    State = SkateState.Grounded;
                }
                return;
            }

            if (input.PropulsionPressed && magnitude == 1f && pulseLockout == 0 && !alternateSurface)
                pulseRemaining = pulseLockout = 60;
            if (magnitude != 1f || alternateSurface) pulseRemaining = 0;

            if (magnitude != 0f)
                Heading = TurnTowards(Heading, input.Heading, SteeringLimit(Speed, input.PropulsionHeld, alternateSurface));

            float goal = input.PropulsionHeld ? PropulsionTarget : NormalTarget;
            float incline = Mathf.Clamp01((Mathf.Abs(slope) - 546f) / (6371f - 546f));
            float slopeOffset = slope > 0 ? -1.3888888f * incline : 5.5555553f * incline;
            if (alternateSurface)
                slopeOffset = slope > 0 ? -0.46296296f * incline : 3.7037036f * incline;
            TargetSpeed = goal * magnitude + slopeOffset;
            Propelling = magnitude != 0f && TargetSpeed > Speed;
            Speed = ApproachSpeed(Speed, TargetSpeed, pulseRemaining > 0 ? 3f : 1f,
                magnitude == 0f && input.PropulsionHeld ? 0.1f : 1f);
            if (pulseRemaining > 0) pulseRemaining--;
        }

        void StepBoard(SkateCommand input, bool supported, int slope, float rollingResistance)
        {
            Ticks++;
            Propelling = JumpedThisStep = false;
            TargetSpeed = 0f;
            float step = boardStep;
            bool shopify = behaviour == BoardBehaviour.Shopify;
            if (behaviour == BoardBehaviour.BombRush) input.FreeRide = false;
            if (input.FreeRide && supported && State == SkateState.Grounded && input.SwitchStance && !switchHeld)
                SwitchStance = !SwitchStance;
            switchHeld = input.SwitchStance;
            FootBraking = false;
            int error = SignedAngle(Heading, input.Heading);
            bool inAir = State == SkateState.Airborne;
            bool canJump = !inAir || (!normalJump && AirSteps <= (shopify ? 6 : 7));
            if (shopify)
            {
                if (input.JumpPressed) chargingJump = true;
                if (chargingJump && input.JumpHeld && canJump && (supported || !inAir))
                    chargeTime = Mathf.Min(0.5f, chargeTime + step);
                if (chargingJump && !input.JumpHeld)
                {
                    chargingJump = false;
                    boardJumpBuffer = 5;
                }
            }
            else if (input.JumpPressed) boardJumpBuffer = 6;
            if (boardJumpBuffer > 0 && canJump)
            {
                float bonus = State == SkateState.Grinding ? board.grindJumpBonus :
                    State == SkateState.WallRide ? board.wallJumpBonus : 0f;
                float jumpSpeed = shopify ? Mathf.Sqrt(2f * board.gravity * 0.8f) *
                    Mathf.Lerp(1f, State == SkateState.Grinding ? 1.35f : 1.26f, chargeTime / 0.5f) : board.jumpSpeed + bonus;
                if (!inAir)
                {
                    launchedOffRail = State == SkateState.Grinding;
                    airTravelHeading = landingGripTime > 0f ? landingTravelHeading : Heading;
                    landingGripTime = 0f;
                    airSpinRate = 0f;
                }
                Launch();
                VerticalSpeed = jumpSpeed / worldSpeedPerStep;
                CancelBufferedJump();
                strokeGain = 0f;
                pushQueued = false;
                return;
            }
            if (boardJumpBuffer > 0 && --boardJumpBuffer == 0) chargeTime = 0f;

            float speed = Speed * worldSpeedPerStep;
            if (State == SkateState.Grinding)
            {
                float goal = input.PropulsionHeld ? board.boostSpeed : board.grindSpeed;
                if (input.Brake) goal = board.grindSpeed * 0.35f;
                float rate = speed < goal ? board.grindAcceleration :
                    speed < board.grindSpeed ? board.grindSlowDeceleration : board.grindFastDeceleration;
                TargetSpeed = goal / worldSpeedPerStep;
                Speed = Mathf.MoveTowards(speed, goal, rate * step) / worldSpeedPerStep;
                return;
            }

            if (State == SkateState.WallRide)
            {
                if (--wallRemaining >= 0) return;
                LeaveSurface();
            }
            else if (!supported)
                LeaveSurface();

            if (State == SkateState.Airborne)
            {
                if (shopify) pushQueued = false;
                AirSteps++;
                float vertical = VerticalSpeed * worldSpeedPerStep;
                float elapsedSinceLaunch = (AirSteps - 1) * step;
                if (!shopify && normalJump && !input.JumpHeld && elapsedSinceLaunch > 0.06f && elapsedSinceLaunch < 0.08f &&
                    vertical > board.jumpSpeed * 0.76f)
                    vertical *= 0.76f;
                vertical -= board.gravity * step;
                VerticalSpeed = (shopify ? vertical : Mathf.Max(-board.terminalSpeed, vertical)) / worldSpeedPerStep;
                bool braking = input.FreeRide ? input.Axes.y < -0.28f :
                    input.Magnitude > 0.5f && Mathf.Cos(error * DegreesPerAngleUnit * Mathf.Deg2Rad) < -0.8f;
                if (shopify)
                {
                    float axis = Mathf.Clamp(input.Axes.x, -1f, 1f);
                    float targetSpinRate = Mathf.Sign(axis) * Mathf.Pow(Mathf.Abs(axis), 1.5f) * 420f;
                    float response = launchedOffRail ? 30f : 10f;
                    airSpinRate = Mathf.Lerp(airSpinRate, targetSpinRate, 1f - Mathf.Exp(-response * step));
                    RotateHeading(airSpinRate * step);
                }
                else if (input.FreeRide) ApplyCarve(input.Axes.x, 62f, step);
                if (!shopify && braking)
                    speed = Mathf.MoveTowards(speed, 0f, board.airDeceleration * 3f * step);
                else if (!shopify && (input.FreeRide ? input.Axes.y > 0.05f : input.Magnitude > 0.02f))
                {
                    if (!input.FreeRide) TurnBoard(error, board.turnInAir * step);
                    float throttle = input.FreeRide ? input.Axes.y : input.Magnitude;
                    float wanted = throttle > 0.52f ? board.rideSpeed : board.slowSpeed;
                    if (speed < wanted) speed = Mathf.MoveTowards(speed, wanted, board.airAcceleration * step);
                }
                Speed = speed / worldSpeedPerStep;
                return;
            }

            State = input.Brake && Mathf.Abs(speed) > 0.05f ? SkateState.Braking : SkateState.Grounded;
            if (input.Deploying)
            {
                State = SkateState.Grounded;
                TargetSpeed = Speed;
                if (input.FreeRide && shopify) SteerShopify(input.Axes.x, speed, step, 0.75f);
                else if (input.FreeRide) ApplyCarve(input.Axes.x, 90f, step);
                else if (input.Magnitude > 0.02f) TurnBoard(error, 3f * step);
                return;
            }
            if (input.FreeRide && shopify)
                SteerShopify(input.Axes.x, speed, step, Mathf.Lerp(1f, 1.25f, JumpCharge));
            else if (input.FreeRide)
            {
                float pace = Mathf.Abs(speed) / Mathf.Max(0.01f, board.rideSpeed);
                ApplyCarve(input.Axes.x * (speed < -0.05f ? -1f : 1f), Mathf.Lerp(172f, 116f, pace), step);
            }
            else if (input.Magnitude > 0.02f)
            {
                float turn = Mathf.Lerp(board.turnAtRest, board.turnAtSpeed,
                    Mathf.Abs(speed) / Mathf.Max(0.01f, board.rideSpeed));
                TurnBoard(error, turn * step);
            }
            if (landingGripTime > 0f)
            {
                int gripTurn = Mathf.RoundToInt(SignedAngle(landingTravelHeading, Heading) * (1f - Mathf.Exp(-14f * step)));
                landingTravelHeading = (landingTravelHeading + gripTurn) & 65535;
                landingGripTime = Mathf.Max(0f, landingGripTime - step);
            }
            if (input.Brake)
            {
                if (shopify)
                {
                    pushQueued = false;
                    strokeGain = 0f;
                }
                float slideLoss = Mathf.Abs(speed) > board.rideSpeed ? board.slideFastDeceleration : board.slideSlowDeceleration;
                Speed = Mathf.MoveTowards(speed, 0f, slideLoss * step) / worldSpeedPerStep;
                return;
            }
            float sine = Mathf.Sin(slope * DegreesPerAngleUnit * Mathf.Deg2Rad);
            if (shopify)
            {
                StepPushStroke(input, speed, sine, rollingResistance);
                return;
            }
            float drive = input.FreeRide ? input.Axes.y : input.Magnitude;
            float target = drive < 0.02f && !(input.FreeRide && input.PropulsionHeld && speed > 0.1f) ? 0f :
                input.PropulsionHeld ? board.boostSpeed : drive > 0.52f ? board.rideSpeed : board.slowSpeed;
            if (input.FreeRide && input.Fakie && drive < -0.1f) target = -board.slowSpeed;
            FootBraking = input.FreeRide && drive < -0.1f && !input.Fakie && Mathf.Abs(speed) > 0.15f;
            TargetSpeed = target / worldSpeedPerStep;
            Propelling = Mathf.Abs(target) > Mathf.Abs(speed) + 0.15f;
            float changeRate = target > speed ? board.groundAcceleration :
                input.FreeRide && Mathf.Abs(drive) <= 0.02f && target == 0f ? board.coastDeceleration : board.groundDeceleration;
            if (input.FreeRide && Mathf.Abs(drive) <= 0.02f && target == 0f)
                changeRate = board.coastDeceleration * rollingResistance;
            speed = Mathf.MoveTowards(speed, target, changeRate * step);
            if (input.FreeRide) speed -= board.gravity * sine * step;
            Speed = Mathf.Clamp(speed, -board.boostSpeed, board.boostSpeed) / worldSpeedPerStep;
        }

        void StepPushStroke(SkateCommand input, float speed, float slopeSine, float resistance)
        {
            float step = boardStep;
            const float stroke = ShopifyStrokeDuration, contact = ShopifyStrokeContact;
            bool push = input.Axes.y > 0.1f;
            FootBraking = input.Axes.y < -0.1f;
            float magnitude = Mathf.Abs(speed);
            float excessDrag = 0.5f * Mathf.Max(0f, magnitude - 12f) * Mathf.Lerp(1f, 0.65f, JumpCharge);
            float loss = (0.42f + 0.3f * Mathf.Clamp01(4f - magnitude) + excessDrag) * resistance;
            if (FootBraking) loss += 12f;
            speed = Mathf.MoveTowards(speed, 0f, loss * step);
            speed -= 13.734f * slopeSine * step;
            magnitude = Mathf.Abs(speed);
            float interval = Mathf.Lerp(0.6f, 4f, Mathf.InverseLerp(8.4f, 12f, magnitude));
            if (FootBraking || input.JumpHeld)
            {
                pushQueued = false;
                strokeGain = 0f;
            }
            else
            {
                pushQueued |= push && !pushHeld;
                pushHeld = push;
                if (magnitude > 15f) pushQueued = false;
                bool start = magnitude <= 15f && (pushQueued ? strokeAge >= stroke : push && strokeAge >= interval);
                if (start)
                {
                    strokeAge = 0f;
                    strokeGain = (magnitude < 0.5f ? 2.3f : 3.3f) * (pushQueued ? 1.3f : 1f) + 0.42f * stroke;
                    strokeLimit = pushQueued ? 15f : 12f;
                    pushQueued = false;
                }
            }
            float before = Mathf.InverseLerp(contact, stroke, strokeAge);
            strokeAge += step;
            float after = Mathf.InverseLerp(contact, stroke, strokeAge);
            float impulse = Mathf.Min(strokeGain * (after - before), Mathf.Max(0f, strokeLimit - magnitude));
            speed += impulse * (speed < -0.05f ? -1f : 1f);
            Propelling = strokeGain > 0f && strokeAge < stroke;
            TargetSpeed = (Propelling ? strokeLimit : 0f) / worldSpeedPerStep;
            if (Mathf.Abs(speed) > 22f) speed = Mathf.MoveTowards(speed, Mathf.Sign(speed) * 22f, 20f * step);
            Speed = speed / worldSpeedPerStep;
        }

        void SteerShopify(float input, float speed, float step, float weight)
        {
            float axis = Mathf.Clamp(input, -1f, 1f);
            float request = Mathf.Sign(axis) * Mathf.Pow(Mathf.Abs(axis), 1.5f);
            carve = Mathf.Lerp(carve, request, 1f - Mathf.Exp(-10f * step));
            shopifySteerHold = Mathf.Abs(request) > 0.2f && request * lastShopifySteer > 0f
                ? Mathf.Min(1f, shopifySteerHold + step) : 0f;
            lastShopifySteer = Mathf.Abs(request) > 0.2f ? request : 0f;
            float rollingSpeed = Mathf.Max(Mathf.Abs(speed), 3f);
            float rate = rollingSpeed * Mathf.Min(1f / 1.4f, 13f / (rollingSpeed * rollingSpeed));
            float tightening = Mathf.SmoothStep(1f, 1.5f, shopifySteerHold);
            RotateHeading(carve * Mathf.Abs(request) * rate * tightening * weight * Mathf.Rad2Deg * step);
        }

        void ApplyCarve(float axis, float degreesPerSecond, float step)
        {
            float request = Mathf.Abs(axis) < 0.08f ? 0f : axis;
            carve = Mathf.MoveTowards(carve, request, 7.5f * step);
            RotateHeading(carve * degreesPerSecond * step);
        }

        void RotateHeading(float degrees)
        {
            float turn = degrees / DegreesPerAngleUnit + carveRemainder;
            int whole = Mathf.RoundToInt(turn);
            carveRemainder = turn - whole;
            Heading = (Heading + whole) & 65535;
        }

        void TurnBoard(int angleError, float response)
        {
            Heading = (Heading + Mathf.RoundToInt(angleError * Mathf.Clamp01(response))) & 65535;
        }

        public void BeginSurface(SkateState surface, int heading, float speed)
        {
            State = surface;
            Heading = heading & 65535;
            Speed = surface == SkateState.Grinding && board == null ? Mathf.Clamp(speed, -3.3333333f, 3.3333333f) : speed;
            VerticalSpeed = 0f;
            rising = normalJump = false;
            if (surface == SkateState.WallRide) wallRemaining = board == null ? 15 : Mathf.RoundToInt(0.5f / boardStep);
        }

        public void AlignToSurface(int heading) => Heading = heading & 65535;

        public void LeaveSurface()
        {
            if (State != SkateState.Airborne)
            {
                launchedOffRail = State == SkateState.Grinding;
                airTravelHeading = landingGripTime > 0f ? landingTravelHeading : Heading;
                landingGripTime = 0f;
                airSpinRate = 0f;
                if (behaviour == BoardBehaviour.Shopify) carve = shopifySteerHold = lastShopifySteer = 0f;
                State = SkateState.Airborne;
                airAge = AirSteps = 0;
                rising = normalJump = false;
            }
        }

        internal void CarryBankExit(float upwardSpeed)
        {
            VerticalSpeed = Mathf.Max(VerticalSpeed,
                Mathf.Min(upwardSpeed, board.jumpSpeed * 0.70f) / worldSpeedPerStep);
        }

        public void ResolveContact(bool landed, bool ceiling, float forwardRetention)
        {
            if (ceiling && VerticalSpeed > 0f)
            {
                VerticalSpeed = 0f;
                rising = false;
            }

            if (landed && State == SkateState.Airborne && VerticalSpeed <= 0f && !JumpedThisStep)
            {
                if (behaviour == BoardBehaviour.Shopify)
                {
                    bool backwards = Mathf.Abs(SignedAngle(airTravelHeading, Heading)) > 16384;
                    if (backwards) Speed = -Speed;
                    landingTravelHeading = backwards ? (airTravelHeading + 32768) & 65535 : airTravelHeading;
                    landingGripTime = 0.30f;
                }
                LandingSpeed = -VerticalSpeed;
                LandingSequence++;
                State = SkateState.Grounded;
                VerticalSpeed = 0f;
                AirSteps = 0;
                EndChain();
            }

            Speed *= Mathf.Clamp01(forwardRetention);
        }

        public void RegisterDistance(float sourceDistance)
        {
            float threshold;
            switch (State)
            {
                case SkateState.Grinding: threshold = 35f; break;
                case SkateState.WallRide: threshold = 10f; break;
                default: return;
            }
            trickDistance += Mathf.Abs(sourceDistance);
            if (trickDistance <= threshold) return;
            trickDistance = 0f;
            RegisterTrick();
        }

        public void RegisterTrick()
        {
            TrickSequence++;
            Chain++;
        }

        public void EndChain()
        {
            Chain = 0;
            trickDistance = 0f;
        }

        void Launch()
        {
            LeaveSurface();
            VerticalSpeed = RiseSteps * Gravity;
            rising = normalJump = JumpedThisStep = true;
            airAge = 0;
            AirSteps = 1;
        }

        void AdvanceAir(SkateCommand input, float magnitude, int headingError)
        {
            airAge++;
            AirSteps++;
            if (rising)
            {
                VerticalSpeed = !input.JumpHeld && airAge >= 6 ? 0f : VerticalSpeed - Gravity;
                rising = VerticalSpeed > 0f;
            }
            else
            {
                float fall = normalJump && input.JumpHeld ? Gravity : 2f * Gravity;
                VerticalSpeed = Mathf.Max(-5.5555553f, VerticalSpeed - fall);
            }

            if (magnitude <= 0.5f) return;
            if (Mathf.Abs(headingError) < 27306)
            {
                if (Speed < 0.46296296f)
                    Speed = Mathf.Min(0.46296296f, Speed + 0.46296296f);
                if (Mathf.Abs(headingError) > 1820)
                    Heading = TurnTowards(Heading, input.Heading, 182);
            }
            else
            {
                Speed = Mathf.Max(0f, Speed - 0.0617284f);
            }
        }

        public static float ApproachSpeed(float speed, float target, float positiveGain, float lossGain)
        {
            float change = Gain * (target - speed);
            float next = Mathf.Clamp(speed + change * (change >= 0f ? positiveGain : lossGain), -MaxSpeed, MaxSpeed);
            return target == 0f && Mathf.Abs(next) < CoastCutoff ? 0f : next;
        }

        public static int BrakingSteps(float speed) => speed <= 0f ? 6 : speed < 0.9259259f ? 15 :
            speed < NormalTarget ? 18 : speed < 2.7777777f ? 21 : 30;

        public static int SteeringLimit(float speed, bool propulsion, bool alternateSurface)
        {
            float response = 1f - Mathf.Clamp01(Mathf.Abs(speed) / MaxSpeed);
            float limit = alternateSurface ? 0.1f + (propulsion ? 0.2f : 0.4f) * response :
                propulsion ? 0.08f + 0.4f * response : 0.2f + 0.8f * response;
            return (int)(1820f * limit);
        }

        public static int SignedAngle(int from, int to) => ((to - from + 32768) & 65535) - 32768;
        public static int TurnTowards(int from, int to, int limit) => (from + Mathf.Clamp(SignedAngle(from, to), -limit, limit)) & 65535;
        public static int ToAngleUnit(float degrees) => Mathf.RoundToInt(degrees / DegreesPerAngleUnit) & 65535;
        public static int ToHeading(Vector3 direction) => ToAngleUnit(Mathf.Atan2(direction.x, direction.z) * Mathf.Rad2Deg);
        public static float JumpDecrement(float height, int steps) => height / (steps * (steps + 1) * 0.5f);

        public static float AdvanceGrind(float speed, int slope)
        {
            float blend = Mathf.Clamp01((Mathf.Abs(slope) - 546f) / (6371f - 546f));
            const float baseLoss = 0.00648148f, extraLoss = 0.01851852f;
            float increment = slope < -546 ? 0.04629629f * blend :
                slope > 546 ? -(baseLoss + extraLoss * (speed < 0.5555556f ? 1f : blend)) :
                speed == 0f ? 0f : -Mathf.Sign(speed) * (Mathf.Abs(speed) < 0.5555556f ? extraLoss : baseLoss);
            float next = Mathf.Clamp(speed + increment, -3.3333333f, 3.3333333f);
            return (speed > 0f && next < 0f) || (speed < 0f && next > 0f) ? 0f : next;
        }
    }

    public sealed class SkateStepClock
    {
        double period = 1.0 / SkateMotor.Frequency;
        double remainder;
        public float Fraction => (float)Math.Min(1d, remainder / period);

        public int Add(double seconds)
        {
            if (seconds <= 0d || double.IsNaN(seconds) || double.IsInfinity(seconds)) return 0;
            remainder += seconds;
            int steps = (int)Math.Min(12d, Math.Floor((remainder + 1e-9) / period));
            remainder = Math.Max(0d, remainder - steps * period);
            return steps;
        }

        public void Reset() => remainder = 0d;
        public void SetFrequency(int frequency)
        {
            period = 1d / frequency;
            Reset();
        }
    }
}
