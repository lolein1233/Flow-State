using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace Flowstate.Skating
{
    [DefaultExecutionOrder(-80)]
    public sealed class SkatePresentation : MonoBehaviour
    {
        [SerializeField] bool useFirstPerson;
        [SerializeField] bool bodyFeedback = true, cameraFeedback = true, contactParticles = true, wheelAudio = true;
        [SerializeField] KeyCode viewKey = KeyCode.V;
        [SerializeField] Vector3 deckScale = new Vector3(1.51f, 1.08f, 1.46f);
        [SerializeField, Range(0f, 0.18f)] float ridingCrouch = 0.035f;
        [SerializeField] Color deckTint = new Color(0.30f, 0.84f, 0.94f);
        [SerializeField] bool carryAndThrowDeck;
        [SerializeField] GameObject mountedHiddenProp;
        [SerializeField] Shader grindShader;
        [SerializeField, Range(0f, 6f)] float maxCameraRoll = 2.2f;
        [SerializeField, Range(0f, 4f)] float maxCameraPitch = 1.15f;
        [SerializeField, Range(0f, 12f)] float maxFovOffset = 3f;
        [SerializeField, Range(0f, 0.12f)] float landingCompression = 0.045f;
        [SerializeField, Min(1f)] float cameraResponse = 12f;
        [SerializeField] GameObject deckPrefab;
        [SerializeField] Material contactParticleMaterial;
        [SerializeField, Range(0f, 0.2f)] float wheelVolume = 0.045f;

        SkateBodyRig rig;
        SkateLocomotion locomotion;
        CharacterController rider;
        Renderer[] bodyRenderers;
        bool[] bodyWasHidden;
        bool firstPerson, bodyHidden, propWasActive;
        Transform deck;
        ParticleSystem sparks;
        AudioSource wheel;
        AudioClip wheelClip;
        Material generatedContactMaterial;
        Volume mountedVolume;
        VolumeProfile mountedProfile;
        MotionBlur mountedMotionBlur;
        float phase, pushDuration, pushRelease, bodyLean, brakePose, grindPose, wallPose, landing, airLift, chargePose, grindEmission;
        float idleWeight, idleTime, recoveryLookWeight;
        Vector3 recoveryLook;
        Vector3 plantedPushFoot, previousPushStrike, pushRecoveryStart, pushRecoveryTangent;
        bool pushCycle, pushFootPlanted, pushRecovering;
        float balancePitch, balanceYaw, balanceRoll, balanceContact, switchYaw, footBrake;
        int jumpSequence, landingSequence;
        bool grinding, jumpPose;
        const float DeckReleaseTime = 0.23f;
        const float DeckContactTime = 0.53f;
        const float DeckSettleTime = 0.69f;
        const float DeckPickupTime = 0.66f;
        const float DeckCatch = 0.61f;
        const float SideClearance = 0.028f;
        float deployTime;
        float pickupTime;
        bool releasedDeck, pickingUp, pickupInHand, pickupFromSide, placeFromFloor;
        Pose releasePose, pickupPose;
        Bounds deckBounds;
        Vector3 carryGrip;

        public bool IsActive { get; private set; }
        public bool UseFirstPerson => IsActive ? firstPerson : useFirstPerson;
        public float HeightOffset { get; private set; }
        public float PitchOffset { get; private set; }
        public float Roll { get; private set; }
        public float FovOffset { get; private set; }
        public bool HasMappedBody => rig?.IsMapped == true;
        public bool DeployingDeck => IsActive && carryAndThrowDeck && deployTime < DeckContactTime;
        public bool CanBufferDeckJump => deployTime >= DeckReleaseTime;
        public float DeckDeploymentProgress => carryAndThrowDeck ? Mathf.Clamp01(deployTime / DeckContactTime) : 1f;

        public void Configure(Animator animator)
        {
            rig?.Restore();
            HideBody(false);
            rig = animator ? new SkateBodyRig(animator) : null;
            locomotion = GetComponent<SkateLocomotion>();
            rider = GetComponent<CharacterController>();
            bodyRenderers = animator ? animator.GetComponentsInChildren<Renderer>(true) : null;
            bodyWasHidden = bodyRenderers != null ? new bool[bodyRenderers.Length] : null;
            if (IsActive) HideBody(firstPerson);
        }

        void HideBody(bool hide)
        {
            if (bodyHidden == hide || bodyRenderers == null) return;
            for (int i = 0; i < bodyRenderers.Length; i++)
            {
                Renderer renderer = bodyRenderers[i];
                if (!renderer) continue;
                if (hide) bodyWasHidden[i] = renderer.forceRenderingOff;
                renderer.forceRenderingOff = hide || bodyWasHidden[i];
            }
            bodyHidden = hide;
        }

        public void SetActive(bool active)
        {
            if (active == IsActive) return;
            IsActive = active;
            if (active)
            {
                bool resumePlacement = pickingUp && deck && deck.gameObject.activeSelf;
                firstPerson = useFirstPerson;
                if (rig == null) Configure(GetComponentInChildren<Animator>(true));
                HideBody(firstPerson);
                if (mountedHiddenProp)
                {
                    propWasActive = mountedHiddenProp.activeSelf;
                    mountedHiddenProp.SetActive(false);
                }
                if (Application.isPlaying) EnableMotionClarity();
                EnsureDeck();
                if (deck) deck.gameObject.SetActive(true);
                phase = bodyLean = landing = airLift = chargePose = grindEmission = idleWeight = idleTime = 0f;
                recoveryLookWeight = 0f;
                recoveryLook = default;
                brakePose = grindPose = wallPose = 0f;
                balancePitch = balanceYaw = balanceRoll = balanceContact = footBrake = switchYaw = 0f;
                jumpSequence = landingSequence = 0;
                grinding = jumpPose = false;
                deployTime = 0f;
                releasedDeck = pickingUp = pushCycle = pushFootPlanted = pushRecovering = false;
                placeFromFloor = false;
                if (resumePlacement)
                {
                    var pose = new Pose(deck.position, deck.rotation);
                    releasePose = ToRiderSpace(pose);
                    placeFromFloor = SideOffset(pose) > 0.002f;
                    releasedDeck = true;
                    deployTime = DeckReleaseTime;
                }
                return;
            }
            rig?.Restore();
            HideBody(false);
            if (mountedHiddenProp) mountedHiddenProp.SetActive(propWasActive);
            if (mountedVolume) mountedVolume.enabled = false;
            if (deck) deck.gameObject.SetActive(pickingUp);
            if (wheel) wheel.Stop();
            if (sparks) sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            HeightOffset = PitchOffset = Roll = FovOffset = 0f;
        }

        void EnsureDeck()
        {
            if (deck) return;
            GameObject prefab = deckPrefab ? deckPrefab : Resources.Load<GameObject>("FlowstateSkateBoard");
            if (!prefab) return;
            deck = Instantiate(prefab, transform).transform;
            Vector3 scale = transform.lossyScale;
            deck.localScale = new Vector3(deckScale.x / scale.x, deckScale.y / scale.y, deckScale.z / scale.z);
            if (carryAndThrowDeck) MeasureDeck();
            TintDeck();
        }

        public void PresentCarriedDeck(bool visible, Animator animator)
        {
            if (!carryAndThrowDeck || IsActive) return;
            rig?.Restore();
            if (!visible)
            {
                CancelDeckPickup();
                return;
            }
            if (rig == null) Configure(animator);
            if (rig?.DeckHand == null) return;
            EnsureDeck();
            if (!deck) return;
            Pose pose;
            float gripWeight = 1f;
            if (!pickingUp)
            {
                if (bodyFeedback) rig.ApplyEquipment(transform, 0f, 0f);
                pose = GetCarriedPose(0f);
            }
            else
            {
                pickupTime += Time.deltaTime;
                float progress = Mathf.Clamp01(pickupTime / (pickupInHand ? 0.24f : DeckPickupTime));
                if (pickupInHand)
                {
                    if (bodyFeedback) rig.ApplyEquipment(transform, 1f - Ease(0f, 1f, progress), 0f);
                    if (bodyFeedback) rig.BlendFromDismount(Ease(0f, 0.65f, progress));
                    pose = KeepBesideRider(BlendPoses(FromRiderSpace(pickupPose), GetCarriedPose(0f), Ease(0f, 1f, progress)));
                }
                else
                {
                    float lift = Ease(DeckCatch, 1f, progress);
                    float bend = Ease(0.10f, 0.49f, progress) * (1f - lift);
                    float reach = 0.36f * Ease(0.29f, DeckCatch, progress) * (1f - lift);
                    if (bodyFeedback)
                    {
                        rig.ApplyEquipment(transform, reach, 0f, bend);
                        rig.BlendFromDismount(Ease(0.018f, 0.30f, progress));
                    }
                    Pose from = FromRiderSpace(pickupPose);
                    Pose catchPose = GetCatchPose();
                    if (progress >= DeckCatch)
                        pose = KeepBesideRider(BlendPoses(catchPose, GetCarriedPose(0f), lift));
                    else if (pickupFromSide)
                        pose = KeepBesideRider(BlendPoses(from, catchPose, Ease(0f, DeckCatch, progress)));
                    else
                        pose = TransferDeck(catchPose, from, FootPoint, transform.up, 1f - Ease(0.07f, DeckCatch, progress));
                    gripWeight = Ease(0.48f, DeckCatch, progress);
                }
                pickingUp = progress < 1f;
            }
            if (bodyFeedback)
            {
                rig.ConstrainEquipmentHand(transform, GripPoint(pose), pose.rotation, gripWeight);
                if (gripWeight > 0.75f)
                {
                    pose.position += (rig.DeckPalm - GripPoint(pose)) * Ease(0.75f, 1f, gripWeight);
                    pose = KeepAboveGround(KeepBesideRider(pose), FootPoint, transform.up);
                }
            }
            deck.SetPositionAndRotation(pose.position, pose.rotation);
            deck.gameObject.SetActive(true);
        }

        public void BeginDeckPickup()
        {
            if (!IsActive || !carryAndThrowDeck || !deck || !deck.gameObject.activeSelf) return;
            var pose = new Pose(deck.position, deck.rotation);
            pickupPose = ToRiderSpace(pose);
            pickupInHand = !releasedDeck && deployTime < DeckReleaseTime;
            pickupFromSide = DeployingDeck && SideOffset(pose) <= 0.002f;
            pickupTime = 0f;
            pickingUp = true;
        }

        internal void CancelDeckPickup()
        {
            pickingUp = false;
            if (!IsActive && deck) deck.gameObject.SetActive(false);
        }

        Pose GetCarriedPose(float reach)
        {
            Quaternion orientation = CarryRotation(reach);
            Vector3 palm = rig?.DeckHand ? rig.DeckPalm : FootPoint + transform.up + transform.right * 0.5f;
            Pose pose = KeepBesideRider(new Pose(palm - orientation * carryGrip, orientation));
            return KeepAboveGround(pose, FootPoint, transform.up);
        }

        Quaternion CarryRotation(float reach)
        {
            Vector3 nose = -transform.up + transform.forward * Mathf.Lerp(-0.47f, 0.69f, reach);
            // The wheels face outward. The rail next to the rider is held from the face of the deck.
            return Quaternion.LookRotation(nose, -transform.right);
        }

        Pose GetCatchPose()
        {
            Vector3 beside = FootPoint + transform.up * 0.98f + transform.right * 0.55f - transform.forward * 0.12f;
            Quaternion orientation = Quaternion.LookRotation(-transform.up - 1.28f * transform.forward, -transform.right);
            Pose pose = KeepBesideRider(new Pose(beside, orientation));
            return KeepAboveGround(pose, FootPoint, transform.up);
        }

        float DeployDeck(Vector3 deckPoint, Quaternion stance, Vector3 foot, Vector3 up, float deltaTime, bool airborne)
        {
            deployTime = airborne ? DeckSettleTime : Mathf.Min(DeckSettleTime, deployTime + deltaTime);
            float reach = Ease(0f, DeckReleaseTime, deployTime);
            float flight = Mathf.InverseLerp(DeckReleaseTime, DeckContactTime, deployTime);
            float settle = Ease(0.36f, DeckSettleTime, deployTime);
            if (bodyFeedback && settle < 1f)
            {
                if (!releasedDeck) rig?.ApplyEquipment(transform, reach, 0f);
                else rig?.ApplyEquipment(transform, reach * (1f - flight), flight * (1f - settle), 0.22f * flight * (1f - settle));
            }
            if (!deck) return settle;
            if (!releasedDeck)
            {
                Pose carried = GetCarriedPose(reach);
                releasePose = ToRiderSpace(carried);
                if (deployTime >= DeckReleaseTime) releasedDeck = true;
                if (bodyFeedback) rig?.ConstrainEquipmentHand(transform, GripPoint(carried), carried.rotation,
                    1f - Ease(0f, 0.15f, flight));
            }
            Pose from = FromRiderSpace(releasePose);
            Pose floor = new Pose(deckPoint, stance);
            Pose pose = placeFromFloor ? BlendPoses(from, floor, Ease(0f, 1f, flight)) : TransferDeck(from, floor, foot, up, flight);
            deck.SetPositionAndRotation(pose.position, pose.rotation);
            return settle;
        }

        Pose TransferDeck(Pose held, Pose floor, Vector3 foot, Vector3 up, float time)
        {
            if (time <= 0f) return held;
            if (time >= 1f) return floor;

            // Lower and turn the board outside the rider's silhouette. Once flat, the board can roll under the feet.
            const float flatAt = 0.59f;
            Pose flatBeside = KeepBesideRider(floor);
            if (time >= flatAt) return BlendPoses(flatBeside, floor, Ease(flatAt, 1f, time));
            float lower = Ease(0f, flatAt, time);
            Vector3 nose = Vector3.Slerp(held.rotation * Vector3.forward, floor.rotation * Vector3.forward, lower);
            Vector3 face = Vector3.Slerp(held.rotation * Vector3.up, floor.rotation * Vector3.up, lower);
            Quaternion orientation = Vector3.Cross(nose, face).sqrMagnitude > 0.001f
                ? Quaternion.LookRotation(nose, face) : Quaternion.Slerp(held.rotation, floor.rotation, lower);
            Pose pose = new Pose(Vector3.Lerp(held.position, flatBeside.position, lower), orientation);
            return KeepAboveGround(KeepBesideRider(pose), foot, up);
        }

        Vector3 FootPoint => rider ? transform.TransformPoint(rider.center - Vector3.up * (0.5f * rider.height)) :
            transform.position - transform.up;

        Vector3 GripPoint(Pose pose) => pose.position + pose.rotation * carryGrip;

        Pose ToRiderSpace(Pose pose)
        {
            Quaternion inverse = Quaternion.Inverse(transform.rotation);
            return new Pose(inverse * (pose.position - transform.position), inverse * pose.rotation);
        }

        Pose FromRiderSpace(Pose pose) => new Pose(transform.position + transform.rotation * pose.position,
            transform.rotation * pose.rotation);

        static float Ease(float start, float end, float time) => Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, time));

        static Pose BlendPoses(Pose start, Pose end, float weight) => new Pose(Vector3.Lerp(start.position, end.position, weight),
            Quaternion.Slerp(start.rotation, end.rotation, weight));

        Pose KeepBesideRider(Pose pose)
        {
            pose.position += transform.right * Mathf.Max(0f, SideOffset(pose));
            return pose;
        }

        float SideOffset(Pose pose)
        {
            Vector3 center = rider ? transform.TransformPoint(rider.center) : transform.position;
            Vector3 scale = transform.lossyScale;
            float radius = rider ? rider.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z)) : 0.36f;
            return radius + SideClearance - Vector3.Dot(pose.position - center, transform.right) -
                DeckMinimum(pose.rotation, transform.right);
        }

        Pose KeepAboveGround(Pose pose, Vector3 foot, Vector3 up)
        {
            float clearance = Vector3.Dot(pose.position - foot, up) + DeckMinimum(pose.rotation, up);
            pose.position += up * Mathf.Max(0f, -clearance);
            return pose;
        }

        float DeckMinimum(Quaternion rotation, Vector3 normal)
        {
            Vector3 axis = Quaternion.Inverse(rotation) * normal;
            Vector3 extents = deckBounds.extents;
            return Vector3.Dot(axis, deckBounds.center) -
                (Mathf.Abs(axis.x) * extents.x + Mathf.Abs(axis.y) * extents.y + Mathf.Abs(axis.z) * extents.z);
        }

        void MeasureDeck()
        {
            bool found = false;
            foreach (MeshFilter filter in deck.GetComponentsInChildren<MeshFilter>(true))
            {
                if (!filter.sharedMesh) continue;
                Matrix4x4 toDeck = deck.worldToLocalMatrix * filter.transform.localToWorldMatrix;
                Bounds mesh = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    Vector3 corner = new Vector3((i & 1) == 0 ? mesh.min.x : mesh.max.x,
                        (i & 2) == 0 ? mesh.min.y : mesh.max.y, (i & 4) == 0 ? mesh.min.z : mesh.max.z);
                    Vector3 point = Vector3.Scale(toDeck.MultiplyPoint3x4(corner), deckScale);
                    if (found) deckBounds.Encapsulate(point);
                    else deckBounds = new Bounds(point, Vector3.zero);
                    found = true;
                }
            }
            if (!found) deckBounds = new Bounds(new Vector3(0f, -0.05f, 0f), new Vector3(0.43f, 0.24f, 1.57f));
            carryGrip = new Vector3(deckBounds.max.x - 0.015f, 0.017f, Mathf.Lerp(deckBounds.min.z, deckBounds.max.z, 0.32f));
        }

        void TintDeck()
        {
            MeshRenderer board = null;
            float largest = 0f;
            foreach (MeshRenderer renderer in deck.GetComponentsInChildren<MeshRenderer>())
            {
                float size = renderer.bounds.size.sqrMagnitude;
                if (size <= largest) continue;
                largest = size;
                board = renderer;
            }
            if (!board || !board.sharedMaterial || !board.sharedMaterial.HasProperty("_BaseColor")) return;
            var properties = new MaterialPropertyBlock();
            board.GetPropertyBlock(properties);
            properties.SetColor("_BaseColor", deckTint);
            board.SetPropertyBlock(properties);
        }

        void Update()
        {
            rig?.Restore();
            if (!IsActive || !Input.GetKeyDown(viewKey)) return;
            firstPerson = !firstPerson;
            HideBody(firstPerson);
        }
        void OnDisable()
        {
            SetActive(false);
            rig?.Restore();
            CancelDeckPickup();
        }
        void OnDestroy()
        {
            if (wheelClip) Destroy(wheelClip);
            if (generatedContactMaterial) Destroy(generatedContactMaterial);
            if (mountedMotionBlur) Destroy(mountedMotionBlur);
            if (mountedProfile) Destroy(mountedProfile);
        }

        void EnableMotionClarity()
        {
            if (!mountedVolume)
            {
                var root = new GameObject("Nitidez de patinaje");
                root.transform.SetParent(transform, false);
                mountedVolume = root.AddComponent<Volume>();
                mountedVolume.isGlobal = true;
                mountedVolume.priority = 100f;
                mountedProfile = ScriptableObject.CreateInstance<VolumeProfile>();
                mountedMotionBlur = mountedProfile.Add<MotionBlur>();
                mountedMotionBlur.intensity.Override(0f);
                mountedVolume.sharedProfile = mountedProfile;
            }
            mountedVolume.enabled = true;
        }

        public void SetPaused(bool paused)
        {
            if (paused && wheel) wheel.Stop();
            if (paused && sparks) sparks.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        public void Step(SkateTelemetryFrame frame, float deltaTime, Vector3 interpolation = default)
        {
            if (!IsActive || deltaTime <= 0f) return;
            rig?.Restore();
            float blend = 1f - Mathf.Exp(-cameraResponse * deltaTime);
            bool airborne = frame.State == SkateState.Airborne;
            bool newLanding = frame.LandingSequence != landingSequence;
            if (frame.JumpSequence != jumpSequence) jumpPose = true;
            if (!airborne) jumpPose = false;
            jumpSequence = frame.JumpSequence;
            landingSequence = frame.LandingSequence;
            landing = newLanding ? Mathf.Clamp01(frame.LandingImpactSpeed / 6f) :
                Mathf.MoveTowards(landing, 0f, deltaTime * 3.3f);
            float speed = Mathf.Abs(frame.SourceSpeed);
            bool boardTiming = frame.HasTimedPush || frame.TickRate == SkateboardTuning.Frequency;
            float pace = Mathf.Clamp01(boardTiming ?
                speed * frame.UnityUnitsPerSourceUnit * frame.TickRate / 9f : speed / SkateMotor.PropulsionTarget);
            float yawLean = Mathf.Clamp(frame.YawRate / 165f, -1f, 1f);
            float weightShift = Mathf.Clamp(yawLean * 0.60f + frame.Steering * 0.40f, -1f, 1f);
            bodyLean = Mathf.Lerp(bodyLean, weightShift * (0.20f + 0.80f * pace), blend);
            airLift = Mathf.Lerp(airLift, airborne ? Mathf.Clamp(frame.VerticalSpeed / 5f, -1f, 1f) : 0f, blend);
            brakePose = Mathf.Lerp(brakePose, frame.State == SkateState.Braking ? 1f : 0f, blend);
            grindPose = Mathf.Lerp(grindPose, frame.State == SkateState.Grinding ? 1f : 0f, blend);
            bool onWall = frame.State == SkateState.WallRide;
            wallPose = Mathf.Lerp(wallPose, onWall ?
                Mathf.Sign(Vector3.Dot(-frame.SurfaceNormal, transform.right)) : 0f, blend);
            AdvancePush(frame, pace, deltaTime);
            chargePose = Mathf.Lerp(chargePose, frame.JumpCharge, blend);
            float idleTarget = frame.HasTimedPush && frame.State == SkateState.Grounded && frame.Supported &&
                !frame.Propelling && !DeployingDeck && frame.BalanceTrick == SkateBalanceTrick.None
                ? (1f - Mathf.InverseLerp(0.12f, 1.7f, speed * frame.UnityUnitsPerSourceUnit * frame.TickRate)) *
                    (1f - Mathf.Abs(frame.Steering)) * (1f - frame.JumpCharge) : 0f;
            idleWeight = Mathf.Lerp(idleWeight, idleTarget, 1f - Mathf.Exp(-8f * deltaTime));
            idleTime += deltaTime;

            float tuck = airborne ? Mathf.SmoothStep(0.12f, 1f, Mathf.InverseLerp(0.035f, 0.20f, frame.AirTime)) *
                (1f - 0.90f * Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(-0.8f, -5.2f, frame.VerticalSpeed))) : 0f;
            var trick = SkateTricks.Get(frame.AirTrick);
            SkateAirMotion motion = default;
            if (airborne && frame.AirTrick != SkateAirTrick.None)
            {
                float fraction = locomotion && locomotion.IsActive ? locomotion.RenderStepFraction : 1f;
                float sampleTime = Mathf.Max(0f, frame.AirTrickTime - (1f - fraction) / Mathf.Max(1, frame.TickRate));
                float duration = frame.AirTrickDuration > 0f ? frame.AirTrickDuration : 0.55f;
                motion = SkateTricks.SampleAir(frame.AirTrick, trick, Mathf.Clamp01(sampleTime / duration));
            }
            tuck += motion.Tuck;
            float separation = motion.Separation, reach = motion.Reach;

            Vector3 up = frame.Supported && frame.GroundNormal.sqrMagnitude > 0.5f ? frame.GroundNormal : Vector3.up;
            if (onWall) up = Vector3.Slerp(Vector3.up, frame.SurfaceNormal, 0.47f * Mathf.Abs(wallPose));
            Vector3 heading = frame.Forward.sqrMagnitude > 0.5f ? frame.Forward : transform.forward;
            Vector3 forward = Vector3.ProjectOnPlane(heading, up).normalized;
            if (forward.sqrMagnitude < 0.5f) forward = transform.forward;
            Quaternion travel = Quaternion.LookRotation(forward, up);
            float pop = jumpPose ? -22f * (1f - Mathf.SmoothStep(0f, 1f, frame.AirTime / 0.23f)) : 0f;
            float landingPitch = airborne ? 8f * Mathf.InverseLerp(-2f, -6f, frame.VerticalSpeed) : 0f;
            var balance = SkateTricks.Get(frame.BalanceTrick);
            balancePitch = Mathf.Lerp(balancePitch, balance.Pitch, blend);
            balanceYaw = Mathf.LerpAngle(balanceYaw, balance.Yaw, blend);
            balanceRoll = Mathf.Lerp(balanceRoll, balance.Roll + 8f * frame.BalanceError, blend);
            balanceContact = Mathf.Lerp(balanceContact, balance.Contact, blend);
            footBrake = Mathf.Lerp(footBrake, frame.FootBraking && frame.Supported ? 1f : 0f, blend);
            switchYaw = Mathf.MoveTowards(switchYaw, frame.SwitchStance ? 180f : 0f, 580f * deltaTime);
            float bodyYaw = motion.BodyYaw + switchYaw + (frame.BodyReversed ? 180f : 0f);
            UpdateRecoveryLook(frame, up, forward, bodyYaw, deltaTime);
            Quaternion stance = travel * Quaternion.Euler(0f, balanceYaw - 21f * brakePose, 0f) *
                Quaternion.Euler(pop + motion.Nose + landingPitch + balancePitch, 0f, -8f * bodyLean + balanceRoll);
            float deckHeight = carryAndThrowDeck && deck ? Mathf.Max(0.17f, -deckBounds.min.y) : 0.17f;
            Vector3 deckPoint = frame.FootPosition + interpolation +
                up * (deckHeight - 0.04f * tuck - 0.12f * separation + 0.37f * reach) +
                (forward * 0.16f + travel * Vector3.right * (0.10f * motion.FlickDirection)) * separation;
            Vector3 truck = Vector3.forward * (balanceContact * deckScale.z * 0.36f);
            if (frame.State == SkateState.Grinding && frame.HasSurfaceContact)
                deckPoint = frame.SurfacePoint + interpolation + up * (0.11f * deckScale.y) - stance * truck;
            else deckPoint += travel * truck - stance * truck;
            Vector3 turnPivot = deckPoint + up * 0.65f;
            Quaternion boardRotation = stance * Quaternion.AngleAxis(motion.Spin + (frame.BoardReversed ? 180f : 0f), Vector3.up) *
                Quaternion.AngleAxis(motion.Pitch, Vector3.right) * Quaternion.AngleAxis(motion.Flip, Vector3.forward);
            float rideWeight = 1f;
            if (carryAndThrowDeck && deployTime < DeckSettleTime)
                rideWeight = DeployDeck(deckPoint, stance, frame.FootPosition + interpolation, up, deltaTime, airborne);
            else if (deck)
                deck.SetPositionAndRotation(deckPoint, boardRotation);

            if (bodyFeedback && rideWeight > 0f)
            {
                if (rideWeight < 1f) rig?.CaptureEquipmentPose();
                float halfStance = 0.37f * deckScale.z / 1.17f;
                Quaternion bodyStance = stance * Quaternion.Euler(0f, bodyYaw, 0f);
                Quaternion torsoTurn = Quaternion.AngleAxis(bodyYaw + balanceYaw, up);
                SkateBodyRig.PushPose push = SamplePush(frame, deckPoint, bodyStance, halfStance);
                if (footBrake > 0.02f)
                {
                    if (push.timed) push = default;
                    push.foot = deckPoint + bodyStance * new Vector3(0.36f, -0.14f, -halfStance);
                    push.weight = footBrake;
                }
                Vector3 grip = deckPoint + boardRotation * GrabAnchor(trick.Grab);
                rig?.Apply(deckPoint, bodyStance, interpolation, bodyLean, pace, push, brakePose, grindPose, wallPose,
                    landing, tuck + 0.34f * chargePose, separation, motion.Scoop, halfStance,
                    ridingCrouch + 0.075f * chargePose, turnPivot, torsoTurn,
                    balanceContact, trick.Grab, reach, grip, idleWeight * (1f - footBrake), idleTime, motion.FlickDirection,
                    recoveryLook, recoveryLookWeight);
                if (rideWeight < 1f)
                    rig?.BlendFromEquipment(rideWeight, Ease(0.36f, 0.51f, deployTime), Ease(0.40f, 0.56f, deployTime));
            }

            if (bodyFeedback && carryAndThrowDeck) rig?.CaptureDismountPose();

            float slope = frame.Supported ? -Vector3.Dot(up, heading) : 0f;
            HeightOffset = Mathf.Lerp(HeightOffset, cameraFeedback ? -landingCompression * landing : 0f, blend);
            PitchOffset = Mathf.Lerp(PitchOffset, cameraFeedback ? maxCameraPitch *
                Mathf.Clamp(-frame.Acceleration / 18f + slope * 0.45f + landing * 0.6f - airLift * 0.25f, -1f, 1f) : 0f, blend);
            Roll = Mathf.Lerp(Roll, cameraFeedback ? maxCameraRoll * Mathf.Clamp(-bodyLean + wallPose * 0.6f, -1f, 1f) : 0f, blend);
            FovOffset = Mathf.Lerp(FovOffset, cameraFeedback ? pace * maxFovOffset : 0f, blend);
            UpdateContactFeedback(frame, pace, newLanding, deltaTime);
        }

        void UpdateRecoveryLook(SkateTelemetryFrame frame, Vector3 up, Vector3 forward, float bodyYaw, float deltaTime)
        {
            bool rolling = frame.Supported && (frame.State == SkateState.Grounded || frame.State == SkateState.Braking);
            float targetWeight = 0f;
            if (rolling && !DeployingDeck)
            {
                Vector3 planarVelocity = Vector3.ProjectOnPlane(frame.Velocity, up);
                recoveryLook = planarVelocity.sqrMagnitude > 0.09f ? planarVelocity.normalized :
                    frame.Fakie ? -forward : forward;
                Vector3 stanceForward = Quaternion.AngleAxis(bodyYaw, up) * forward;
                targetWeight = Mathf.InverseLerp(-0.15f, -0.85f, Vector3.Dot(stanceForward, recoveryLook));
            }
            float rate = targetWeight > recoveryLookWeight ? 4f : 8f;
            recoveryLookWeight = Mathf.MoveTowards(recoveryLookWeight, targetWeight, rate * deltaTime);
        }

        Vector3 GrabAnchor(SkateGrab grab)
        {
            float rail = 0.145f * deckScale.x;
            float end = 0.55f * deckScale.z;
            return grab switch
            {
                SkateGrab.Indy => new Vector3(rail, 0.01f, -0.05f),
                SkateGrab.Melon => new Vector3(-rail, 0.01f, 0.05f),
                SkateGrab.Nose => new Vector3(0f, 0.065f, end),
                SkateGrab.Tail => new Vector3(0f, 0.065f, -end),
                _ => Vector3.zero
            };
        }

        void AdvancePush(SkateTelemetryFrame frame, float pace, float deltaTime)
        {
            if (frame.State != SkateState.Grounded || !frame.Supported || DeployingDeck ||
                frame.BalanceTrick != SkateBalanceTrick.None)
            {
                pushCycle = pushFootPlanted = pushRecovering = false;
                return;
            }
            if (frame.HasTimedPush)
            {
                if (!frame.Propelling || !pushCycle || frame.PushPhase < phase)
                {
                    pushFootPlanted = pushRecovering = false;
                    previousPushStrike = default;
                    pushRelease = 0.74f;
                }
                pushCycle = frame.Propelling;
                // Sample the push on the same interpolated step as the displayed deck.
                float fraction = locomotion && locomotion.IsActive ? locomotion.RenderStepFraction : 1f;
                float phasePerStep = 1f / (Mathf.Max(1, frame.TickRate) * SkateMotor.ShopifyStrokeDuration);
                phase = Mathf.Clamp01(frame.PushPhase - (1f - fraction) * phasePerStep);
                return;
            }
            if (pushCycle && (phase += deltaTime / pushDuration) < 1f) return;
            pushCycle = frame.Propelling;
            pushFootPlanted = false;
            phase = 0f;
            pushDuration = Mathf.Lerp(0.61f, 0.52f, pace);
            float speed = Vector3.ProjectOnPlane(frame.Velocity, Vector3.up).magnitude;
            pushRelease = 0.45f + Mathf.Clamp(0.88f / Mathf.Max(0.01f, speed * pushDuration), 0.13f, 0.27f);
        }

        SkateBodyRig.PushPose SamplePush(SkateTelemetryFrame frame, Vector3 deckPoint, Quaternion travel, float halfStance)
        {
            if (frame.HasTimedPush && frame.State == SkateState.Grounded && frame.Supported &&
                frame.BalanceTrick == SkateBalanceTrick.None)
                return SampleTimedPush(frame, deckPoint, travel, halfStance);
            if (!pushCycle) return default;
            Vector3 forward = travel * Vector3.forward;
            Vector3 right = travel * Vector3.right;
            Vector3 up = travel * Vector3.up;
            Vector3 rear = deckPoint - forward * halfStance + right * 0.01f + up * 0.055f;
            Vector3 strike = deckPoint + right * 0.32f + forward * 0.10f;
            Vector3 floor = frame.HasSurfaceContact ? frame.SurfacePoint : frame.FootPosition;
            strike += up * (Vector3.Dot(floor - strike, up) + 0.018f);
            Vector3 target;
            const float contact = 0.45f;
            float plantedWeight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(contact - 0.18f, contact + 0.015f, phase));
            float heelLift = 0f;
            if (phase < contact)
            {
                float step = Mathf.InverseLerp(0f, contact, phase);
                target = Vector3.Lerp(rear, strike, Mathf.SmoothStep(0f, 1f, step)) +
                    up * (0.15f * Mathf.Sin(step * Mathf.PI));
            }
            else
            {
                if (!pushFootPlanted)
                {
                    plantedPushFoot = strike;
                    pushFootPlanted = true;
                }
                // Release before the rolling body pulls the planted foot beyond reach.
                if (Vector3.Dot(plantedPushFoot - deckPoint, forward) < -0.46f)
                    pushRelease = Mathf.Min(pushRelease, phase);
                float recover = Mathf.InverseLerp(pushRelease, 1f, phase);
                plantedWeight *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(recover * 2f));
                heelLift = 16f * Mathf.Sin(Mathf.PI * Mathf.InverseLerp(contact, 1f, phase));
                target = Vector3.Lerp(plantedPushFoot, rear, Mathf.SmoothStep(0f, 1f, recover)) +
                    up * (0.17f * Mathf.Sin(recover * Mathf.PI));
            }
            float weight = Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0f, 0.19f, phase)) *
                (1f - Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(0.82f, 1f, phase)));
            return new SkateBodyRig.PushPose { foot = target, weight = weight, plantedWeight = plantedWeight,
                heelLift = heelLift, counterSwing = Mathf.Sin(phase * Mathf.PI * 2f) * weight };
        }

        SkateBodyRig.PushPose SampleTimedPush(SkateTelemetryFrame frame, Vector3 deckPoint, Quaternion travel, float halfStance)
        {
            var pose = new SkateBodyRig.PushPose { timed = true, phase = pushCycle ? phase : 0f };
            if (!pushCycle) return pose;

            const float contact = SkateMotor.ShopifyStrokeContact / SkateMotor.ShopifyStrokeDuration;
            Vector3 forward = travel * Vector3.forward;
            Vector3 normal = frame.GroundNormal.sqrMagnitude > 0.5f ? frame.GroundNormal.normalized : travel * Vector3.up;
            Vector3 rearLocal = new Vector3(0.01f, 0.055f, -halfStance);
            Vector3 rear = deckPoint + travel * rearLocal;
            Vector3 strike = deckPoint + travel * new Vector3(0.34f, 0f, 0.17f);
            Vector3 floor = frame.HasSurfaceContact ? frame.SurfacePoint : frame.FootPosition;
            strike += normal * (Vector3.Dot(floor - strike, normal) + 0.023f);

            float recover = 0f;
            if (phase < contact)
            {
                previousPushStrike = strike;
                float approach = PushEase(0.08f, contact, phase);
                float arc = PushEase(0.08f, 0.25f, phase) * (1f - PushEase(0.28f, contact, phase));
                pose.foot = Vector3.Lerp(rear, strike, approach) + normal * (0.12f * arc);
                pose.heelLift = 18f * PushEase(0.07f, 0.17f, phase) * (1f - PushEase(0.19f, 0.32f, phase));
            }
            else
            {
                if (!pushFootPlanted)
                {
                    // Reconstruct the strike between rendered samples if the contact marker fell between two frames.
                    float afterContact = (phase - contact) * SkateMotor.ShopifyStrokeDuration;
                    Vector3 rewind = Vector3.ProjectOnPlane(frame.Velocity, normal) * afterContact;
                    plantedPushFoot = previousPushStrike != default
                        ? Vector3.MoveTowards(strike, previousPushStrike, rewind.magnitude) : strike - rewind;
                    pushFootPlanted = true;
                }

                if (!pushRecovering && (phase >= pushRelease || Vector3.Dot(plantedPushFoot - deckPoint, forward) < -0.32f))
                {
                    pushRecovering = true;
                    pushRelease = phase;
                    Quaternion toBoard = Quaternion.Inverse(travel);
                    pushRecoveryStart = toBoard * (plantedPushFoot - deckPoint);
                    float remainingTime = (1f - pushRelease) * SkateMotor.ShopifyStrokeDuration;
                    pushRecoveryTangent = Vector3.ClampMagnitude(
                        toBoard * (-Vector3.ProjectOnPlane(frame.Velocity, normal) * remainingTime), 0.42f);
                }

                pose.foot = plantedPushFoot;
                if (pushRecovering)
                {
                    recover = Mathf.InverseLerp(pushRelease, 1f, phase);
                    float remaining = 1f - recover;
                    Vector3 local = Vector3.Lerp(pushRecoveryStart, rearLocal, Mathf.SmoothStep(0f, 1f, recover)) +
                        pushRecoveryTangent * (recover * remaining * remaining);
                    float arc = PushEase(0f, 0.38f, recover) * (1f - PushEase(0.45f, 1f, recover));
                    float followThrough = Mathf.InverseLerp(-0.45f, 0.17f, pushRecoveryStart.z);
                    local.z -= 0.12f * arc * followThrough;
                    pose.foot = deckPoint + travel * local + normal * (0.23f * arc);
                }
                pose.heelLift = 28f * PushEase(contact, 0.69f, phase) * (1f - PushEase(0.08f, 0.93f, recover));
            }

            pose.weight = PushEase(0.07f, 0.28f, phase) * (1f - PushEase(0.86f, 1f, phase));
            pose.plantedWeight = PushEase(contact - 0.12f, contact, phase) * (1f - PushEase(0f, 0.50f, recover));
            pose.load = PushEase(0f, 0.32f, phase) * (1f - PushEase(0.58f, 0.94f, phase));
            pose.drive = PushEase(contact, 0.69f, phase) * (1f - PushEase(0.73f, 1f, phase));
            pose.footForward = PushEase(0.22f, contact, phase) * (1f - PushEase(0.20f, 0.92f, recover));
            pose.counterSwing = 0.42f * PushEase(0.05f, 0.31f, phase) * (1f - PushEase(0.32f, 0.61f, phase)) -
                0.85f * PushEase(0.38f, 0.74f, phase) * (1f - PushEase(0.78f, 1f, phase));
            return pose;
        }

        static float PushEase(float start, float end, float phase) =>
            Mathf.SmoothStep(0f, 1f, Mathf.InverseLerp(start, end, phase));

        void UpdateContactFeedback(SkateTelemetryFrame frame, float pace, bool newLanding, float deltaTime)
        {
            bool riding = frame.Supported || frame.State == SkateState.WallRide;
            if (Application.isPlaying && wheelAudio && riding && pace > 0.06f)
            {
                EnsureWheel();
                if (!wheel.isPlaying) wheel.Play();
                wheel.pitch = 0.65f + 0.7f * pace;
                wheel.volume = wheelVolume * pace * frame.WheelAudioLevel * (frame.State == SkateState.Grinding ? 1.35f : 1f);
            }
            else if (wheel) wheel.Stop();

            bool railContact = frame.HasSurfaceContact && frame.State == SkateState.Grinding;
            bool grindEntry = railContact && !grinding;
            grinding = railContact;
            if (!railContact) grindEmission = 0f;
            if (!Application.isPlaying || !contactParticles || !frame.HasSurfaceContact) return;
            int count = newLanding ? 5 : 0;
            if (railContact)
            {
                grindEmission += (20f + 45f * pace) * deltaTime;
                int sustained = Mathf.Min(8, Mathf.FloorToInt(grindEmission));
                grindEmission -= sustained;
                count += sustained + (grindEntry ? 14 : 0);
            }
            if (count == 0) return;
            EnsureParticles();
            if (!sparks.isPlaying) sparks.Play();
            Vector3 right = Vector3.Cross(Vector3.up, frame.Forward);
            Vector3 travel = frame.Velocity.sqrMagnitude > 0.01f ? frame.Velocity.normalized : frame.Forward;
            var emit = new ParticleSystem.EmitParams();
            for (int i = 0; i < count; i++)
            {
                emit.position = frame.SurfacePoint + Vector3.up * 0.045f + right * Random.Range(-0.085f, 0.085f);
                emit.velocity = -travel * Random.Range(0.8f, 1.6f + 3.2f * pace) +
                    Vector3.up * Random.Range(0.35f, 1.9f) + right * Random.Range(-1.7f, 1.7f);
                emit.startSize = railContact ? Random.Range(0.06f, i < 3 && grindEntry ? 0.17f : 0.115f) :
                    Random.Range(0.045f, 0.095f);
                sparks.Emit(emit, 1);
            }
        }

        void EnsureWheel()
        {
            if (wheel) return;
            const int rate = 16000;
            var samples = new float[rate];
            var random = new System.Random(3187);
            float filtered = 0f;
            for (int i = 0; i < rate; i++)
            {
                filtered = Mathf.Lerp(filtered, (float)random.NextDouble() * 2f - 1f, 0.24f);
                samples[i] = filtered * 0.17f * Mathf.Sin(Mathf.PI * i / rate);
            }
            wheelClip = AudioClip.Create("FLOWSTATE ruedas", rate, 1, rate, false);
            wheelClip.SetData(samples, 0);
            wheel = gameObject.AddComponent<AudioSource>();
            wheel.clip = wheelClip;
            wheel.loop = true;
            wheel.playOnAwake = false;
            wheel.spatialBlend = 0.3f;
        }

        void EnsureParticles()
        {
            if (sparks) return;
            var root = new GameObject("Contacto de patinaje");
            root.transform.SetParent(transform, false);
            sparks = root.AddComponent<ParticleSystem>();
            var main = sparks.main;
            main.playOnAwake = false;
            main.loop = false;
            main.simulationSpace = ParticleSystemSimulationSpace.World;
            main.startSize = new ParticleSystem.MinMaxCurve(0.025f, 0.06f);
            main.startLifetime = new ParticleSystem.MinMaxCurve(0.16f, 0.27f);
            main.startColor = new ParticleSystem.MinMaxGradient(new Color(1f, 0.55f, 0.14f), new Color(1f, 0.86f, 0.45f));
            main.gravityModifier = 0.55f;
            main.maxParticles = 60;
            var emission = sparks.emission;
            emission.enabled = false;
            if (!contactParticleMaterial)
            {
                Shader shader = grindShader ? grindShader : Shader.Find("FLOWSTATE/Graffiti/Cartoon Aerosol Particle");
                if (shader)
                {
                    generatedContactMaterial = new Material(shader);
                    generatedContactMaterial.SetFloat("_Style", 2f);
                    generatedContactMaterial.SetFloat("_InkWidthPx", 0.75f);
                    generatedContactMaterial.SetFloat("_Softness", 0.02f);
                    generatedContactMaterial.SetFloat("_Registration", 0.02f);
                }
            }
            var renderer = root.GetComponent<ParticleSystemRenderer>();
            renderer.renderMode = ParticleSystemRenderMode.Stretch;
            renderer.lengthScale = 1.7f;
            renderer.velocityScale = 0.16f;
            if (contactParticleMaterial) renderer.sharedMaterial = contactParticleMaterial;
            else if (generatedContactMaterial) renderer.sharedMaterial = generatedContactMaterial;
        }
    }
}
