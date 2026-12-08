using System;
using UnityEngine;
using UnityEngine.InputSystem;

namespace Flowstate.Skating
{
    public enum SkateAirTrick
    {
        None, Kickflip, ThreeSixtyFlip, Heelflip, ThreeSixtyShoveIt, VarialKickflip, Impossible, Nollie,
        BunnyHop, PopShuvIt, FrontsideShuvIt, VarialHeelflip, Hardflip, InwardHeelflip, Frontside180,
        Backside180, Frontside360, Backside360, Bigflip, Indy, Melon, Nosegrab, Tailgrab
    }
    public enum SkateBalanceTrick
    {
        None, TailManual, NoseManual, Crooked, Boardslide, FiftyFifty, FiveO, Nosegrind,
        Smith, Feeble, Lipslide, Noseslide, Tailslide, Bluntslide
    }

    public struct SkateTelemetryFrame
    {
        public SkateState State;
        public long Ticks;
        public int JumpSequence, LandingSequence, TrickSequence, Chain, TickRate;
        public SkateAirTrick AirTrick;
        public SkateBalanceTrick BalanceTrick;
        public float AirTrickTime, AirTrickDuration, Steering;
        public float BalanceError, PushPhase, JumpCharge;
        public bool HasTimedPush;
        public bool SwitchStance, Fakie, FootBraking;
        public bool BoardReversed, BodyReversed;
        public int ComboPoints, ComboMultiplier, TotalScore;
        public Vector3 Velocity, GroundNormal, FootPosition, SurfaceNormal, SurfacePoint, Forward;
        public float SourceSpeed, TargetSourceSpeed, Acceleration, YawRate, VerticalSpeed;
        public float LandingImpactSpeed, AirTime, Distance, UnityUnitsPerSourceUnit;
        public float WheelAudioLevel;
        public bool Propelling, HasSurfaceContact, Supported;
    }

    [DisallowMultipleComponent]
    [RequireComponent(typeof(CharacterController))]
    public sealed class SkateLocomotion : MonoBehaviour
    {
        [SerializeField] SkateProfile profile;
        readonly SkateMotor motor = new SkateMotor();
        readonly SkateStepClock clock = new SkateStepClock();
        readonly RaycastHit[] query = new RaycastHit[16];
        CharacterController capsule;
        SkateRail rail, lastReleasedRail;
        float railDistance, airborneStartY, totalDistance, bankExitSpeed;
        int railDirection, wallSide;
        Collider wall;
        Vector3 wallPoint, wallNormal, lastWallExitPoint, lastWallExitNormal;
        bool jumpEdge, propulsionEdge, explicitExit, previousPropulsion, sideHit, wallExitGuard, mountJump;
        SkateAirTrick bufferedTrick, airTrick, directionalOllie;
        SkateBalanceTrick balanceTrick;
        int jumpSequence, nextOllieTrick, bankSampleAge;
        float airTrickDuration, balanceError, balanceDistance;
        Vector2 jumpAxes, mountJumpAxes;
        SkateTrickFamily jumpFamily, mountJumpFamily;
        readonly SkateCombo combo = new SkateCombo();
        bool trickCaught, balanceLocked, boardReversed, bodyReversed;
        bool ollieInFlight;
        long trickRequestTick, trickStartTick, balanceStartTick;
        bool contactDuringMove;
        Vector3 sideNormal;
        Vector3 previousTickPosition, currentTickPosition;

        public bool IsActive { get; private set; }
        public bool Ready => profile && isActiveAndEnabled;
        public SkateTelemetryFrame Frame { get; private set; }
        public CollisionFlags MoveFlags { get; private set; }
        public SkateProfile Profile => profile;
        public Vector3 ViewOffset => IsActive
            ? Vector3.Lerp(previousTickPosition, currentTickPosition, clock.Fraction) - currentTickPosition
            : Vector3.zero;
        internal float RenderStepFraction => clock.Fraction;
        public event Action<SkateTelemetryFrame> StepCompleted;
        public void Configure(SkateProfile configuration) => profile = configuration;

        public bool Begin(Vector3 velocity)
        {
            capsule = GetComponent<CharacterController>();
            if (!Ready || !capsule.enabled) return false;
            IsActive = true;
            rail = null;
            lastReleasedRail = null;
            wall = null;
            wallExitGuard = false;
            clock.SetFrequency(profile.TickRate);
            FlushInput();
            totalDistance = 0f;
            bankExitSpeed = 0f;
            bankSampleAge = 0;
            combo.Drop();
            balanceError = balanceDistance = 0f;
            balanceLocked = trickCaught = boardReversed = bodyReversed = false;
            jumpSequence = 0;
            nextOllieTrick = 0;
            ollieInFlight = false;
            airTrick = SkateAirTrick.None;
            balanceTrick = SkateBalanceTrick.None;
            previousTickPosition = currentTickPosition = transform.position;
            Vector3 foot = GetFootPosition();
            bool grounded = ProbeGround(foot, out RaycastHit hit);
            airborneStartY = foot.y;
            float speed = Vector3.Dot(velocity, transform.forward) / profile.ToWorldSpeed(1f);
            motor.Configure(profile);
            motor.Reset(SkateMotor.ToHeading(transform.forward), speed, grounded || capsule.isGrounded);
            Frame = new SkateTelemetryFrame
            {
                Forward = transform.forward, GroundNormal = grounded ? hit.normal : Vector3.up,
                FootPosition = foot, State = motor.State, Supported = grounded || capsule.isGrounded,
                SourceSpeed = motor.Speed, Velocity = velocity, UnityUnitsPerSourceUnit = profile.Scale,
                TickRate = profile.TickRate,
                HasTimedPush = profile.useBoardTuning && profile.boardBehaviour == BoardBehaviour.Shopify,
                PushPhase = -1f
            };
            return true;
        }

        public void End()
        {
            if (IsActive && Frame.Supported) combo.Bank();
            else combo.Drop();
            IsActive = false;
            rail = null;
            lastReleasedRail = null;
            wall = null;
            clock.Reset();
            FlushInput();
        }

        public void FlushInput()
        {
            motor.CancelBufferedJump();
            jumpEdge = propulsionEdge = explicitExit = previousPropulsion = mountJump = false;
            bufferedTrick = directionalOllie = SkateAirTrick.None;
            jumpAxes = mountJumpAxes = Vector2.zero;
            jumpFamily = mountJumpFamily = SkateTrickFamily.Standard;
        }

        void OnDisable() => End();

        public void Drive(float seconds, Vector2 axes, float cameraYaw, bool jumpPressed, bool jumpHeld, bool brake,
            bool deploying = false, bool canBufferDeckJump = false)
        {
            if (!IsActive) return;
            bool propulsion = Input.GetKey(profile.propulsionKey);
            bool balanceInput = motor.State == SkateState.Grounded || motor.State == SkateState.Grinding;
            bool firstBalance = balanceInput && Input.GetKeyDown(profile.trickKey);
            bool secondBalance = balanceInput && Input.GetKeyDown(profile.threeSixtyFlipKey);
            bool firstHeld = Input.GetKey(profile.trickKey);
            bool secondHeld = Input.GetKey(profile.threeSixtyFlipKey);
            Gamepad pad = Gamepad.current;
            if (pad != null)
            {
                Vector2 padAxes = pad.leftStick.ReadValue();
                if (!profile.useBoardTuning)
                {
                    // The legacy reference uses a per-axis dead zone on raw values.
                    Vector2 stick = pad.leftStick.ReadUnprocessedValue();
                    padAxes = Vector2.ClampMagnitude(new Vector2(RawAxis(stick.x), RawAxis(stick.y)) / 127f, 1f);
                }
                if (padAxes.sqrMagnitude > axes.sqrMagnitude) axes = padAxes;
                firstHeld |= pad.buttonWest.isPressed;
                secondHeld |= pad.buttonNorth.isPressed;
                propulsion |= pad.rightTrigger.ReadValue() > 30f / 255f;
                jumpPressed |= pad.buttonSouth.wasPressedThisFrame;
                jumpHeld |= pad.buttonSouth.isPressed;
                firstBalance |= balanceInput && pad.buttonWest.wasPressedThisFrame;
                secondBalance |= balanceInput && pad.buttonNorth.wasPressedThisFrame;
            }
            SkateTrickFamily family = firstHeld ? (secondHeld ? SkateTrickFamily.Grab : SkateTrickFamily.Flip) :
                secondHeld ? SkateTrickFamily.Spin : SkateTrickFamily.Standard;
            if (deploying)
            {
                if (canBufferDeckJump && jumpPressed)
                {
                    mountJump = true;
                    mountJumpAxes = axes;
                    mountJumpFamily = family;
                }
                jumpPressed = false;
            }
            else if (mountJump)
            {
                jumpPressed = true;
                mountJump = false;
                axes = mountJumpAxes;
                family = mountJumpFamily;
            }
            var command = CreateCommand(axes, cameraYaw, jumpPressed, jumpHeld, propulsion, brake);
            if (profile.useBoardTuning && profile.boardBehaviour == BoardBehaviour.Shopify)
                command.Axes = new Vector2(Mathf.Clamp(axes.x, -1f, 1f), Mathf.Clamp(axes.y, -1f, 1f));
            command.Deploying = deploying;
            command.FreeRide = profile.UsesRelativeSteering;
            command.BalanceHeld = !deploying && firstHeld;
            command.AlternateBalanceHeld = !deploying && secondHeld;
            command.TrickFamily = family;
            command.SwitchStance = Input.GetKey(KeyCode.X) || (pad != null && pad.leftStickButton.isPressed);
            command.Fakie = axes.y < -0.1f && (Input.GetKey(KeyCode.LeftAlt) || (pad != null && pad.leftTrigger.isPressed));
            AdvanceWithTrick(seconds, command, Input.GetKeyDown(profile.exitSurfaceKey), deploying || jumpPressed ? SkateAirTrick.None :
                secondBalance ? SkateAirTrick.ThreeSixtyFlip : firstBalance ? SkateAirTrick.Kickflip : SkateAirTrick.None);
        }

        public void Advance(float seconds, SkateCommand command, bool exitSurface = false, bool trick = false) =>
            AdvanceWithTrick(seconds, command, exitSurface, trick ? SkateAirTrick.Kickflip : SkateAirTrick.None);

        public void AdvanceWithTrick(float seconds, SkateCommand command, bool exitSurface, SkateAirTrick trick)
        {
            if (!IsActive || !capsule || !capsule.enabled) return;
            if (command.JumpPressed)
            {
                jumpEdge = true;
                jumpAxes = command.Axes;
                jumpFamily = command.TrickFamily;
            }
            propulsionEdge |= command.PropulsionPressed || (command.PropulsionHeld && !previousPropulsion);
            explicitExit |= exitSurface;
            if (trick != SkateAirTrick.None)
            {
                bufferedTrick = trick;
                trickRequestTick = motor.Ticks;
            }
            previousPropulsion = command.PropulsionHeld;
            int steps = clock.Add(seconds);
            for (int i = 0; i < steps; i++)
            {
                command.JumpPressed = jumpEdge;
                command.PropulsionPressed = propulsionEdge;
                Tick(command, explicitExit);
                jumpEdge = propulsionEdge = explicitExit = false;
            }
        }

        static int RawAxis(float value)
        {
            int raw = Mathf.Clamp(Mathf.RoundToInt(value * (value < 0f ? 32768f : 32767f)), -32768, 32767);
            if (Mathf.Abs(raw) <= 7849) return 0;
            return raw / 256;
        }

        public static SkateCommand CreateCommand(Vector2 axes, float cameraYaw, bool jump, bool held, bool propulsion, bool brake)
        {
            axes = Vector2.ClampMagnitude(axes, 1f);
            int direction = SkateMotor.ToAngleUnit(Mathf.Atan2(axes.x, axes.y) * Mathf.Rad2Deg);
            return new SkateCommand
            {
                Magnitude = Mathf.Floor(axes.magnitude * 255f) / 255f,
                Heading = (SkateMotor.ToAngleUnit(cameraYaw) + ((direction >> 8) << 8)) & 65535,
                Axes = axes,
                JumpPressed = jump, JumpHeld = held, PropulsionHeld = propulsion, Brake = brake
            };
        }

        void Tick(SkateCommand command, bool exitSurface)
        {
            Vector3 foot = GetFootPosition();
            Vector3 previousPosition = transform.position;
            SkateState prior = motor.State;
            bool ollieTap = command.JumpPressed && prior == SkateState.Airborne && ollieInFlight;
            if (ollieTap) command.JumpPressed = false;
            bool supported = ProbeGround(foot, out RaycastHit groundHit);
            Vector3 normal = supported ? groundHit.normal : Vector3.up;
            SkateSurface groundSurface = supported ? groundHit.collider.GetComponentInParent<SkateSurface>() : null;
            bool detach = false;
            if (exitSurface && (rail || wall))
            {
                ReleaseSurface(foot);
                detach = true;
            }
            if (wall && !command.JumpPressed && !RefreshWall(foot))
            {
                ReleaseSurface(foot);
                detach = true;
            }
            if (!detach && !command.JumpPressed && motor.State == SkateState.Airborne &&
                (motor.AirSteps > 1 || !supported))
            {
                if (!TryCatchRail(foot) && foot.y > airborneStartY && !supported)
                    TryCatchWall(foot);
            }
            else if (wall && !command.JumpPressed && motor.AirSteps > 1 &&
                TryCatchRail(foot))
                wall = null;

            Vector3 slopeDirection = rail && rail.TrySample(railDistance, railDirection, out SkateRail.Sample localSample)
                ? localSample.Tangent
                : Vector3.ProjectOnPlane(motor.Forward, normal).normalized;
            int slope = Mathf.RoundToInt(Mathf.Asin(Mathf.Clamp(slopeDirection.y, -1f, 1f)) *
                Mathf.Rad2Deg / SkateMotor.DegreesPerAngleUnit);
            float previousSpeed = motor.Speed;
            int previousHeading = motor.Heading;
            motor.Step(command, supported && !detach, slope, groundSurface && groundSurface.alternateResponse,
                groundSurface ? groundSurface.rollingResistance : 1f);
            if (profile.IsFlowstateBoard && !detach && !motor.JumpedThisStep && bankSampleAge <= 7 && bankExitSpeed > 0.7f &&
                (prior == SkateState.Grounded || prior == SkateState.Braking) && motor.State == SkateState.Airborne)
                motor.CarryBankExit(bankExitSpeed);
            if (motor.JumpedThisStep)
            {
                jumpSequence++;
                ollieInFlight = true;
                airborneStartY = foot.y;
                directionalOllie = SelectedAirTrick();
            }
            if (ollieTap) TryOllieTrick(foot);
            if (directionalOllie != SkateAirTrick.None && motor.State == SkateState.Airborne && motor.AirSteps >= 3)
            {
                StartAirTrick(directionalOllie, foot);
                directionalOllie = SkateAirTrick.None;
            }
            UpdateTrick(foot, command);

            Vector3 request;
            Vector3 contactPoint = foot, surfaceNormal = normal;
            bool hasSurface = supported && motor.State != SkateState.Airborne;
            float railTravel = 0f;
            float advance = profile.ToWorldDistance(motor.Speed);
            bool reachedRailEnd = false;
            if (motor.State == SkateState.Grinding && rail)
            {
                reachedRailEnd = !SkateRail.TryAdvance(ref rail, ref railDistance, ref railDirection,
                    Mathf.Abs(advance), out SkateRail.Sample sample, out railTravel);
                contactPoint = sample.Position;
                surfaceNormal = Vector3.ProjectOnPlane(Vector3.up, sample.Tangent).normalized;
                request = contactPoint + Vector3.up * rail.ContactOffset - foot;
                motor.AlignToSurface(SkateMotor.ToHeading(sample.Tangent));
                hasSurface = true;
            }
            else if (motor.State == SkateState.WallRide && wall)
            {
                contactPoint = wallPoint;
                surfaceNormal = wallNormal;
                request = Vector3.ProjectOnPlane(motor.Forward, wallNormal).normalized * advance;
                request -= wallNormal * Mathf.Min(0.035f, profile.Scale);
                hasSurface = true;
            }
            else
            {
                if (wall)
                {
                    Vector3 push = motor.JumpedThisStep ? wallNormal * profile.ToWorldDistance(3f) : Vector3.zero;
                    RememberWallExit(foot);
                    request = AirRequest(advance) + push;
                }
                else if (motor.State == SkateState.Airborne)
                    request = AirRequest(advance);
                else
                    request = Vector3.ProjectOnPlane(motor.GroundTravelForward, normal).normalized * advance -
                        Vector3.up * Mathf.Min(profile.groundProbe, 0.12f);
                rail = null;
                if (prior != SkateState.Airborne && motor.State == SkateState.Airborne)
                    airborneStartY = foot.y;
            }

            sideHit = false;
            contactDuringMove = true;
            // No other controller drives the capsule while this adapter is mounted.
            transform.rotation = Quaternion.Euler(0f, motor.Heading * SkateMotor.DegreesPerAngleUnit, 0f);
            MoveFlags = capsule.Move(request);
            contactDuringMove = false;

            Vector3 actual = transform.position - previousPosition;
            previousTickPosition = previousPosition;
            currentTickPosition = transform.position;
            Vector3 after = GetFootPosition();
            bool onGround = (MoveFlags & CollisionFlags.Below) != 0;
            bool sampledGround = ProbeGround(after, out RaycastHit afterHit);
            bool ceiling = (MoveFlags & CollisionFlags.Above) != 0;
            if (sampledGround) normal = afterHit.normal;
            else if (!onGround) normal = Vector3.up;

            float retention = ObstructionRetention(request, actual);
            if (motor.State == SkateState.Grinding && rail)
            {
                if (retention < 1f && rail.TryProject(after, out SkateRail.Sample actualRail))
                {
                    railTravel = Mathf.Min(railTravel, actual.magnitude);
                    railDistance = actualRail.Distance;
                    reachedRailEnd = true;
                }
                if (!profile.useBoardTuning) motor.RegisterDistance(railTravel / profile.Scale);
                if (reachedRailEnd) ReleaseSurface(after);
            }
            else if (motor.State == SkateState.WallRide)
            {
                motor.RegisterDistance(Mathf.Abs(Vector3.Dot(actual, motor.Forward)) / profile.Scale);
                if (retention < 1f) ReleaseSurface(after);
            }
            motor.ResolveContact(onGround, ceiling, retention);
            if (retention < 1f && motor.State == SkateState.Grounded)
            {
                Vector3 tangent = Vector3.ProjectOnPlane(actual, Vector3.up);
                if (tangent.sqrMagnitude > 0.0001f)
                {
                    int slide = SkateMotor.ToHeading(tangent * (motor.Speed < 0f ? -1f : 1f));
                    motor.AlignToSurface(SkateMotor.TurnTowards(motor.Heading, slide, 1820));
                }
            }
            bool finalSupported = motor.State == SkateState.Grounded || motor.State == SkateState.Braking;
            if (!finalSupported || !profile.IsFlowstateBoard) bankExitSpeed = 0f;
            else
            {
                float uphill = sampledGround
                    ? Vector3.ProjectOnPlane(motor.Forward, normal).normalized.y * profile.ToWorldSpeed(motor.Speed)
                    : 0f;
                // The sweep normal rolls over a convex lip before support is lost.
                if (uphill > 0.7f)
                {
                    bankExitSpeed = uphill;
                    bankSampleAge = 0;
                }
                else bankSampleAge++;
            }
            if (airTrick != SkateAirTrick.None)
            {
                var pose = SkateTricks.Get(airTrick);
                float progress = (motor.Ticks - trickStartTick) / (profile.TickRate * airTrickDuration);
                if (!trickCaught && progress >= SkateTricks.AirCatchPhase)
                {
                    trickCaught = true;
                    if (profile.IsFlowstateBoard)
                        combo.Add(100 + Mathf.RoundToInt(Mathf.Abs(pose.Spin) / 12f), (int)airTrick);
                }
                if (motor.State != SkateState.Airborne)
                {
                    if (trickCaught)
                    {
                        boardReversed ^= Mathf.Abs(Mathf.DeltaAngle(0f, pose.Spin)) > 90f;
                        bodyReversed ^= Mathf.Abs(Mathf.DeltaAngle(0f, pose.BodyYaw)) > 90f;
                    }
                    else if (profile.IsFlowstateBoard) combo.Drop();
                }
            }
            if (motor.State != SkateState.Airborne)
            {
                airTrick = SkateAirTrick.None;
                directionalOllie = SkateAirTrick.None;
                ollieInFlight = false;
            }
            ClearUnsupportedBalance();
            if (!finalSupported && !rail && !wall) hasSurface = false;
            if (finalSupported && sampledGround) { contactPoint = afterHit.point; surfaceNormal = normal; hasSurface = true; }

            if (profile.IsFlowstateBoard)
            {
                combo.Tick(finalSupported && balanceTrick == SkateBalanceTrick.None, profile.TickRate);
                if (motor.State == SkateState.Grinding || SkateTricks.IsManual(balanceTrick))
                {
                    balanceDistance += actual.magnitude;
                    if (balanceDistance >= 3f)
                    {
                        combo.Add(15, 100 + (int)balanceTrick);
                        balanceDistance %= 3f;
                    }
                }
                else balanceDistance = 0f;
            }
            totalDistance += actual.magnitude;
            int tickRate = profile.TickRate;
            Frame = new SkateTelemetryFrame
            {
                State = motor.State, Ticks = motor.Ticks, TickRate = tickRate, Velocity = actual * tickRate,
                GroundNormal = normal, Forward = motor.Forward, SourceSpeed = motor.Speed,
                TargetSourceSpeed = motor.TargetSpeed, UnityUnitsPerSourceUnit = profile.Scale,
                Acceleration = profile.ToWorldSpeed(motor.Speed - previousSpeed) * tickRate,
                YawRate = SkateMotor.SignedAngle(previousHeading, motor.Heading) * SkateMotor.DegreesPerAngleUnit * tickRate,
                JumpSequence = jumpSequence, LandingSequence = motor.LandingSequence,
                TrickSequence = motor.TrickSequence, Chain = motor.Chain, AirTrick = airTrick, BalanceTrick = balanceTrick,
                AirTrickTime = airTrick == SkateAirTrick.None ? 0f : (float)(motor.Ticks - trickStartTick) / tickRate,
                AirTrickDuration = airTrick == SkateAirTrick.None ? 0f : airTrickDuration,
                Steering = command.Axes.x, BalanceError = balanceError,
                TotalScore = combo.Total, ComboPoints = combo.Points, ComboMultiplier = combo.Multiplier,
                SwitchStance = motor.SwitchStance, Fakie = motor.Speed < 0f, FootBraking = motor.FootBraking,
                BoardReversed = boardReversed, BodyReversed = bodyReversed,
                LandingImpactSpeed = profile.ToWorldSpeed(motor.LandingSpeed), Distance = totalDistance,
                VerticalSpeed = profile.ToWorldSpeed(motor.VerticalSpeed), AirTime = (float)motor.AirSteps / tickRate,
                Supported = finalSupported || motor.State == SkateState.Grinding,
                FootPosition = after, SurfaceNormal = surfaceNormal, SurfacePoint = contactPoint,
                HasSurfaceContact = hasSurface, Propelling = motor.Propelling,
                HasTimedPush = profile.useBoardTuning && profile.boardBehaviour == BoardBehaviour.Shopify,
                PushPhase = motor.PushPhase, JumpCharge = motor.JumpCharge,
                WheelAudioLevel = groundSurface ? groundSurface.wheelAudioLevel : 1f
            };
            StepCompleted?.Invoke(Frame);
        }

        void UpdateTrick(Vector3 foot, SkateCommand command)
        {
            ClearUnsupportedBalance();
            float balanceTime = (float)(motor.Ticks - balanceStartTick) / profile.TickRate;
            bool manual = SkateTricks.IsManual(balanceTrick);
            bool anyHeld = command.BalanceHeld || command.AlternateBalanceHeld;
            if (!anyHeld) balanceLocked = false;
            if (profile.IsFlowstateBoard && manual)
            {
                float bias = balanceTrick == SkateBalanceTrick.TailManual ? 1f : -1f;
                balanceError += (bias * (0.27f + 0.20f * Mathf.Min(balanceTime, 3f)) +
                    command.Axes.y * 1.3f) / profile.TickRate;
                if (Mathf.Abs(balanceError) >= 1f || profile.ToWorldSpeed(Mathf.Abs(motor.Speed)) < 0.65f)
                {
                    balanceLocked = true;
                    balanceTrick = SkateBalanceTrick.None;
                    combo.Drop();
                }
            }
            if (profile.IsFlowstateBoard && balanceTrick == SkateBalanceTrick.None && motor.State == SkateState.Grinding)
                balanceTrick = SkateBalanceTrick.FiftyFifty;
            if (profile.IsFlowstateBoard && !balanceLocked && anyHeld && !command.JumpPressed &&
                motor.State == SkateState.Grounded && balanceTrick == SkateBalanceTrick.None &&
                profile.ToWorldSpeed(Mathf.Abs(motor.Speed)) >= 2f && bufferedTrick == SkateAirTrick.None)
                StartBalance(command.AlternateBalanceHeld ? SkateBalanceTrick.NoseManual : SkateBalanceTrick.TailManual);
            if (balanceTrick != SkateBalanceTrick.None && balanceTime >= 0.666f &&
                (!profile.IsFlowstateBoard || (manual && !anyHeld))) balanceTrick = SkateBalanceTrick.None;
            if (!SkateTricks.IsManual(balanceTrick)) balanceError = 0f;
            if (bufferedTrick == SkateAirTrick.None) return;
            if (motor.Ticks - trickRequestTick > 5 * profile.TickRate / SkateMotor.Frequency)
            {
                bufferedTrick = SkateAirTrick.None;
                return;
            }
            if (profile.useBoardTuning && (motor.State == SkateState.Grinding ||
                (motor.State == SkateState.Grounded && profile.ToWorldSpeed(Mathf.Abs(motor.Speed)) >= 2f)))
            {
                if (!balanceLocked && (balanceTrick == SkateBalanceTrick.None || balanceTrick == SkateBalanceTrick.FiftyFifty || balanceTime >= 0.461f))
                {
                    bool alternate = bufferedTrick == SkateAirTrick.ThreeSixtyFlip;
                    var next = motor.State == SkateState.Grinding
                        ? SkateTricks.SelectRail(alternate, command.Axes)
                        : alternate ? SkateBalanceTrick.NoseManual : SkateBalanceTrick.TailManual;
                    StartBalance(next);
                }
                bufferedTrick = SkateAirTrick.None;
                return;
            }
            if (motor.State != SkateState.Airborne || motor.AirSteps < 2) return;
            StartAirTrick(bufferedTrick, foot);
            bufferedTrick = SkateAirTrick.None;
        }

        void ClearUnsupportedBalance()
        {
            if (balanceTrick == SkateBalanceTrick.None) return;
            bool supported = SkateTricks.IsManual(balanceTrick)
                ? motor.State == SkateState.Grounded : motor.State == SkateState.Grinding;
            if (!supported) { balanceTrick = SkateBalanceTrick.None; balanceError = 0f; }
        }

        void StartBalance(SkateBalanceTrick next)
        {
            balanceTrick = next;
            balanceError = 0f;
            balanceStartTick = motor.Ticks;
            motor.RegisterTrick();
        }

        SkateAirTrick SelectedAirTrick()
        {
            if (!profile.useBoardTuning || (profile.boardBehaviour == BoardBehaviour.Shopify &&
                jumpFamily == SkateTrickFamily.Standard)) return SkateAirTrick.None;
            return SkateTricks.SelectAir(jumpFamily, jumpAxes);
        }

        void TryOllieTrick(Vector3 foot)
        {
            if (motor.State != SkateState.Airborne) return;
            SkateAirTrick directional = SelectedAirTrick();
            if (directional != SkateAirTrick.None)
            {
                StartAirTrick(directional, foot);
                return;
            }
            SkateAirTrick choice = nextOllieTrick switch
            {
                0 => SkateAirTrick.Kickflip,
                1 => SkateAirTrick.Heelflip,
                2 => SkateAirTrick.ThreeSixtyFlip,
                _ => SkateAirTrick.ThreeSixtyShoveIt
            };
            if (StartAirTrick(choice, foot))
                nextOllieTrick = (nextOllieTrick + 1) % 4;
        }

        bool StartAirTrick(SkateAirTrick trick, Vector3 foot)
        {
            if (airTrick != SkateAirTrick.None || motor.AirSteps < 2) return false;
            bool board = profile.useBoardTuning;
            float elapsed = (float)motor.AirSteps / profile.TickRate;
            if (elapsed > (board ? 0.46f : 0.35f) || motor.VerticalSpeed <= 0f) return false;
            float duration = board ? SkateTricks.Get(trick).Duration :
                (trick == SkateAirTrick.ThreeSixtyFlip ? 0.46f : 0.37f);
            if (board)
            {
                if (profile.boardBehaviour == BoardBehaviour.Shopify)
                    duration = SkateTricks.ShopifyDuration(trick, duration);
                float vertical = profile.ToWorldSpeed(motor.VerticalSpeed);
                float gravity = Mathf.Max(0.01f, profile.boardTuning.gravity);
                float height = Mathf.Max(0f, foot.y - airborneStartY);
                float catchTime = (vertical + Mathf.Sqrt(vertical * vertical + 2f * gravity * height)) / gravity - 0.09f;
                if (catchTime < 0.29f) return false;
                duration = Mathf.Min(duration, catchTime);
            }
            airTrick = trick;
            trickCaught = false;
            airTrickDuration = duration;
            trickStartTick = motor.Ticks;
            motor.RegisterTrick();
            return true;
        }

        Vector3 AirRequest(float forward) => motor.AirTravelForward * forward + Vector3.up * profile.ToWorldDistance(motor.VerticalSpeed);

        bool TryCatchRail(Vector3 foot)
        {
            if (Mathf.Abs(motor.Speed) < profile.minimumGrindSpeed || motor.VerticalSpeed > 0f) return false;
            float best = profile.railCatchRadius * profile.railCatchRadius;
            if (lastReleasedRail && (!lastReleasedRail.TryProject(foot, out SkateRail.Sample released) ||
                (released.Position + Vector3.up * lastReleasedRail.ContactOffset - foot).sqrMagnitude >= best))
                lastReleasedRail = null;
            Vector3 travelHeading = motor.Speed < 0f ? -motor.Forward : motor.Forward;
            SkateRail candidate = null;
            SkateRail.Sample bestSample = default;
            int bestDirection = 1;
            foreach (SkateRail nearby in SkateRail.ActiveRails)
            {
                if (!nearby || nearby == lastReleasedRail || nearby.gameObject.scene != gameObject.scene ||
                    !nearby.TryProject(foot, out var sample)) continue;
                float sq = (sample.Position + Vector3.up * nearby.ContactOffset - foot).sqrMagnitude;
                if (sq >= best) continue;
                int direction = Vector3.Dot(travelHeading, sample.Tangent) >= 0f ? 1 : -1;
                if (!nearby.TrySample(sample.Distance, direction, out sample) ||
                    Vector3.Angle(travelHeading, Vector3.ProjectOnPlane(sample.Tangent, Vector3.up)) > profile.railEntryAngle)
                    continue;
                candidate = nearby;
                best = sq;
                bestSample = sample;
                bestDirection = direction;
            }
            if (!candidate) return false;
            rail = candidate;
            railDirection = bestDirection;
            railDistance = bestSample.Distance;
            motor.BeginSurface(SkateState.Grinding, SkateMotor.ToHeading(bestSample.Tangent), Mathf.Abs(motor.Speed));
            return true;
        }

        bool TryCatchWall(Vector3 foot)
        {
            if (Mathf.Abs(motor.Speed) < profile.minimumWallSpeed) return false;
            if (wallExitGuard && Vector3.Dot(foot - lastWallExitPoint, lastWallExitNormal) <= 0.02f) return false;
            Vector3 right = Vector3.Cross(Vector3.up, motor.Forward);
            if (!FindWall(foot, right, out RaycastHit hit) && !FindWall(foot, -right, out hit) &&
                !FindWall(foot, motor.Forward, out hit)) return false;
            Vector3 tangent = Vector3.ProjectOnPlane(motor.Forward, hit.normal);
            tangent.y = 0f;
            if (tangent.sqrMagnitude < 0.01f) return false;
            int heading = SkateMotor.ToHeading(tangent);
            int delta = SkateMotor.SignedAngle(motor.Heading, heading);
            if (Mathf.Abs(delta) >= SkateMotor.WallEntryAngle) return false;
            wallSide = Vector3.Dot(right, hit.normal) < 0f ? 1 : -1;
            SetWall(hit);
            wallExitGuard = false;
            motor.BeginSurface(SkateState.WallRide, heading, motor.Speed);
            return true;
        }

        bool RefreshWall(Vector3 foot)
        {
            if (!FindWall(foot, -wallNormal, out RaycastHit hit)) return false;
            Vector3 tangent = Vector3.ProjectOnPlane(motor.Forward, hit.normal);
            tangent.y = 0f;
            if (tangent.sqrMagnitude < 0.01f) return false;
            int heading = SkateMotor.ToHeading(tangent);
            int delta = SkateMotor.SignedAngle(motor.Heading, heading) * wallSide;
            if (delta < -SkateMotor.WallOppositeTolerance || delta >= SkateMotor.WallContinueAngle) return false;
            SetWall(hit);
            motor.AlignToSurface(heading);
            return true;
        }

        void SetWall(RaycastHit hit)
        {
            wall = hit.collider;
            wallNormal = hit.normal;
            wallPoint = hit.point;
        }

        void ReleaseSurface(Vector3 foot)
        {
            if (rail) lastReleasedRail = rail;
            rail = null;
            if (wall) RememberWallExit(foot);
            airborneStartY = foot.y;
            motor.LeaveSurface();
        }

        void RememberWallExit(Vector3 foot)
        {
            lastWallExitPoint = foot;
            lastWallExitNormal = wallNormal;
            wallExitGuard = true;
            wall = null;
        }

        bool FindWall(Vector3 foot, Vector3 direction, out RaycastHit best)
        {
            Vector3 origin = foot + Vector3.up * CapsuleHeight() * 0.52f;
            int count = Physics.RaycastNonAlloc(origin, direction, query, CapsuleRadius() + profile.wallReach,
                profile.solidLayers, QueryTriggerInteraction.Ignore);
            best = default;
            float nearest = float.PositiveInfinity;
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = query[i];
                if (hit.distance >= nearest || Mathf.Abs(hit.normal.y) > 0.25f || IsSelf(hit.collider)) continue;
                if (!hit.collider.GetComponentInParent<SkateWallSurface>()) continue;
                nearest = hit.distance;
                best = hit;
            }
            return best.collider;
        }

        bool ProbeGround(Vector3 foot, out RaycastHit best)
        {
            float radius = CapsuleRadius() * 0.8f;
            const float lift = 0.035f;
            int count = Physics.SphereCastNonAlloc(foot + Vector3.up * (radius + lift), radius, Vector3.down,
                query, profile.groundProbe + lift, profile.solidLayers, QueryTriggerInteraction.Ignore);
            best = default;
            float nearest = float.PositiveInfinity;
            float minimumNormal = Mathf.Cos(capsule.slopeLimit * Mathf.Deg2Rad);
            for (int i = 0; i < count; i++)
            {
                RaycastHit hit = query[i];
                if (hit.distance >= nearest || hit.normal.y < minimumNormal || IsSelf(hit.collider)) continue;
                nearest = hit.distance;
                best = hit;
            }
            return best.collider;
        }

        Vector3 GetFootPosition() => transform.TransformPoint(capsule.center) - Vector3.up * (CapsuleHeight() * 0.5f);
        float CapsuleHeight() => capsule.height * Mathf.Abs(transform.lossyScale.y);
        float CapsuleRadius() => capsule.radius * Mathf.Max(Mathf.Abs(transform.lossyScale.x), Mathf.Abs(transform.lossyScale.z));
        bool IsSelf(Collider other) => !other || other.transform.IsChildOf(transform);

        void OnControllerColliderHit(ControllerColliderHit hit)
        {
            if (!contactDuringMove || Mathf.Abs(hit.normal.y) > 0.55f || hit.collider == wall) return;
            sideHit = true;
            sideNormal = hit.normal;
        }

        float ObstructionRetention(Vector3 requested, Vector3 actual)
        {
            if (!sideHit || Vector3.Dot(requested, sideNormal) >= -0.0001f) return 1f;
            requested.y = actual.y = 0f;
            float intended = requested.magnitude;
            if (intended < 0.001f) return 1f;
            return Mathf.Clamp01(actual.magnitude / intended) * profile.sideCollisionRetention;
        }
    }
}
