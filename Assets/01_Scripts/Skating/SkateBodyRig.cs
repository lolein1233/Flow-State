using System;
using FlowState.BodyFlow;
using UnityEngine;

namespace Flowstate.Skating
{
    sealed class SkateBodyRig
    {
        public struct PushPose
        {
            public Vector3 foot;
            public float weight, counterSwing, plantedWeight, heelLift;
            public bool timed;
            public float phase, load, drive, footForward;
        }

        // Original additive poses sampled on the same normalized clock as the pushing shoe.
        // The shoulders anticipate, the hips transfer over the front truck, then the arms follow the strike.
        static readonly AnimationCurve PushPelvisYaw = PushTrack(
            new Keyframe(0.13f, -9f), new Keyframe(0.33f, -36f), new Keyframe(0.49f, -42f),
            new Keyframe(0.61f, -37f), new Keyframe(0.78f, -21f), new Keyframe(0.94f, -3f));
        static readonly AnimationCurve PushPelvisAdvance = PushTrack(
            new Keyframe(0.15f, 0.055f), new Keyframe(0.34f, 0.17f), new Keyframe(0.50f, 0.18f),
            new Keyframe(0.67f, 0.11f), new Keyframe(0.84f, 0.045f));
        static readonly AnimationCurve PushSpinePitch = PushTrack(
            new Keyframe(0.20f, 3f), new Keyframe(0.40f, 10f), new Keyframe(0.53f, 13f),
            new Keyframe(0.66f, 8f), new Keyframe(0.84f, -2f));
        static readonly AnimationCurve PushChestYaw = PushTrack(
            new Keyframe(0.13f, -6f), new Keyframe(0.30f, -13f), new Keyframe(0.49f, -8f),
            new Keyframe(0.69f, 10f), new Keyframe(0.84f, 4f));
        static readonly AnimationCurve PushLeadingArm = PushTrack(
            new Keyframe(0.14f, -7f), new Keyframe(0.38f, -23f), new Keyframe(0.52f, -9f),
            new Keyframe(0.72f, 25f), new Keyframe(0.88f, 12f));
        static readonly AnimationCurve PushTrailingArm = PushTrack(
            new Keyframe(0.20f, 7f), new Keyframe(0.43f, 18f), new Keyframe(0.56f, 6f),
            new Keyframe(0.76f, -32f), new Keyframe(0.90f, -13f));
        static readonly AnimationCurve PushLeadingElbow = PushTrack(
            new Keyframe(0.19f, -7f), new Keyframe(0.44f, -16f), new Keyframe(0.58f, -4f),
            new Keyframe(0.74f, 6f), new Keyframe(0.88f, -4f));
        static readonly AnimationCurve PushTrailingElbow = PushTrack(
            new Keyframe(0.32f, 5f), new Keyframe(0.58f, -4f), new Keyframe(0.80f, -19f),
            new Keyframe(0.92f, -8f));

        static AnimationCurve PushTrack(params Keyframe[] poses)
        {
            var keys = new Keyframe[poses.Length + 2];
            keys[0] = new Keyframe(0f, 0f);
            poses.CopyTo(keys, 1);
            keys[keys.Length - 1] = new Keyframe(1f, 0f);
            var track = new AnimationCurve(keys);
            for (int i = 1; i < keys.Length - 1; i++) track.SmoothTangents(i, 0f);
            return track;
        }

        struct JointPose
        {
            public Transform bone;
            Vector3 position;
            Quaternion rotation;

            public void Capture()
            {
                if (!bone) return;
                position = bone.localPosition;
                rotation = bone.localRotation;
            }

            public void Restore()
            {
                if (!bone) return;
                bone.SetLocalPositionAndRotation(position, rotation);
            }

            public void BlendToCurrent(float weight)
            {
                if (!bone) return;
                bone.SetLocalPositionAndRotation(Vector3.Lerp(position, bone.localPosition, weight),
                    Quaternion.Slerp(rotation, bone.localRotation, weight));
            }
        }

        readonly Transform hips, spine, chest, neck, head, leftArm, rightArm, leftElbow, rightElbow;
        readonly Transform leftHand, leftMiddle, rightHand, rightMiddle;
        readonly Transform rightIndex, rightPinky;
        readonly Transform[] gripJoints;
        readonly Leg front, rear;
        readonly JointPose[] pose, equipmentPose;
        JointPose[] dismountPose;
        bool captured;
        float recoveryTurnSide;

        readonly struct Leg
        {
            public readonly Transform thigh, knee, foot, toe;
            public Leg(Transform thigh, Transform knee, Transform foot, Transform toe) =>
                (this.thigh, this.knee, this.foot, this.toe) = (thigh, knee, foot, toe);
        }

        readonly struct ShoePose
        {
            public readonly Quaternion rotation;
            public readonly Vector3 soleOffset, heading;

            public ShoePose(Quaternion rotation, Vector3 soleOffset, Vector3 heading) =>
                (this.rotation, this.soleOffset, this.heading) = (rotation, soleOffset, heading);
        }

        public bool IsMapped => hips && chest && front.foot && rear.foot;

        public SkateBodyRig(Animator animator)
        {
            var bones = animator.GetComponentsInChildren<Transform>(true);
            hips = Find(bones, "Hips");
            spine = Find(bones, "Spine");
            chest = Find(bones, "Spine2");
            neck = Find(bones, "Neck");
            head = Find(bones, "Head");
            leftArm = Find(bones, "LeftArm");
            rightArm = Find(bones, "RightArm");
            leftElbow = Find(bones, "LeftForeArm");
            rightElbow = Find(bones, "RightForeArm");
            rightHand = Find(bones, "RightHand");
            leftHand = Find(bones, "LeftHand");
            leftMiddle = Find(bones, "LeftHandMiddle1");
            rightMiddle = Find(bones, "RightHandMiddle1");
            rightIndex = Find(bones, "RightHandIndex1");
            rightPinky = Find(bones, "RightHandPinky1");
            gripJoints = new[] { rightIndex, rightMiddle, Find(bones, "RightHandRing1"), rightPinky,
                Find(bones, "RightHandIndex2"), Find(bones, "RightHandMiddle2"),
                Find(bones, "RightHandRing2"), Find(bones, "RightHandPinky2") };
            front = new Leg(Find(bones, "LeftUpLeg"), Find(bones, "LeftLeg"),
                Find(bones, "LeftFoot"), Find(bones, "LeftToeBase"));
            rear = new Leg(Find(bones, "RightUpLeg"), Find(bones, "RightLeg"),
                Find(bones, "RightFoot"), Find(bones, "RightToeBase"));
            Transform[] driven = { hips, spine, chest, neck, head, leftArm, rightArm, leftElbow, rightElbow, leftHand, rightHand,
                front.thigh, front.knee, front.foot, rear.thigh, rear.knee, rear.foot };
            pose = new JointPose[driven.Length + gripJoints.Length];
            for (int i = 0; i < driven.Length; i++) pose[i].bone = driven[i];
            for (int i = 0; i < gripJoints.Length; i++) pose[driven.Length + i].bone = gripJoints[i];
            equipmentPose = (JointPose[])pose.Clone();
        }

        static Transform Find(Transform[] bones, string name)
        {
            foreach (Transform bone in bones)
                if (bone.name == name || bone.name.EndsWith(":" + name, StringComparison.Ordinal)) return bone;
            return null;
        }

        public void Restore()
        {
            if (!captured) return;
            foreach (JointPose joint in pose) joint.Restore();
            captured = false;
        }

        public Transform DeckHand => rightHand;
        public Vector3 DeckPalm => rightMiddle ? Vector3.Lerp(rightHand.position, rightMiddle.position, 0.7f) : rightHand.position;

        public void CaptureEquipmentPose()
        {
            for (int i = 0; i < equipmentPose.Length; i++) equipmentPose[i].Capture();
            Restore();
        }

        public void CaptureDismountPose()
        {
            dismountPose ??= (JointPose[])pose.Clone();
            for (int i = 0; i < dismountPose.Length; i++) dismountPose[i].Capture();
        }

        public void BlendFromDismount(float equipmentWeight)
        {
            if (dismountPose == null) return;
            foreach (JointPose joint in dismountPose) joint.BlendToCurrent(equipmentWeight);
        }

        public void BlendFromEquipment(float rideWeight, float frontFootWeight = -1f, float rearFootWeight = -1f)
        {
            foreach (JointPose joint in equipmentPose)
            {
                float weight = rideWeight;
                if (frontFootWeight >= 0f &&
                    (joint.bone == front.thigh || joint.bone == front.knee || joint.bone == front.foot))
                    weight = frontFootWeight;
                if (rearFootWeight >= 0f &&
                    (joint.bone == rear.thigh || joint.bone == rear.knee || joint.bone == rear.foot))
                    weight = rearFootWeight;
                joint.BlendToCurrent(weight);
            }
        }

        public void ApplyEquipment(Transform player, float reach, float transfer, float pickupBend = 0f)
        {
            if (!IsMapped || !rightArm || !rightElbow || !rightHand) return;
            for (int i = 0; i < pose.Length; i++) pose[i].Capture();
            captured = true;
            Vector3 up = player.up, forward = player.forward, right = player.right;
            float carry = (1f - reach) * (1f - transfer);
            float breath = Mathf.Sin(Time.time * 2.2f);
            Vector3 hipOffset = -up * (0.045f * reach + 0.075f * transfer) + forward * (0.035f * reach) +
                right * (0.028f * carry) + pickupBend * (0.08f * right - 0.30f * up - 0.025f * forward);
            hips.position += hipOffset;
            Rotate(spine, right, 7f * reach + 9f * transfer + 14f * pickupBend);
            Rotate(spine, forward, -12f * pickupBend);
            Rotate(spine, forward, (2f + 0.8f * breath) * carry);
            Rotate(chest, up, 8f * reach - 6f * transfer);
            Rotate(leftArm, forward, -9f * reach - 24f * transfer + breath * carry - 15f * pickupBend);
            if (pickupBend > 0f)
            {
                float support = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(pickupBend / 0.27f));
                KeepEquipmentSupport(front, hipOffset * support, forward);
                KeepEquipmentSupport(rear, hipOffset * support, forward);
            }
            Vector3 shoulder = rightArm.position;
            Vector3 target = shoulder + right * Mathf.Lerp(0.16f, 0.36f, reach) +
                forward * Mathf.Lerp(0.11f, 0.56f, reach) - up * Mathf.Lerp(0.53f, 0.36f, reach);
            AimEquipmentArm(target, right * 0.40f - forward);
        }

        static void KeepEquipmentSupport(Leg leg, Vector3 shift, Vector3 forward)
        {
            Vector3 soleOffset = SoleOffset(leg);
            Plant(leg, leg.foot.position + soleOffset - shift, new ShoePose(leg.foot.rotation, soleOffset, forward));
        }

        public void ConstrainEquipmentHand(Transform player, Vector3 grip, Quaternion orientation, float weight)
        {
            if (!captured || !rightArm || !rightElbow || !rightHand || weight <= 0f) return;
            Vector3 target = Vector3.Lerp(DeckPalm, grip, weight);
            Quaternion correction = Quaternion.identity;
            Vector3 curlAxis = Vector3.zero;
            if (rightMiddle && rightIndex && rightPinky)
            {
                Vector3 along = rightMiddle.position - rightHand.position;
                Vector3 dorsal = Vector3.Cross(rightIndex.position - rightPinky.position, along);
                if (along.sqrMagnitude > 0.0001f && dorsal.sqrMagnitude > 0.0000001f)
                {
                    Quaternion handBasis = Quaternion.LookRotation(along, dorsal);
                    Quaternion gripBasis = Quaternion.LookRotation(orientation * Vector3.left, orientation * Vector3.down);
                    correction = Quaternion.RotateTowards(Quaternion.identity,
                        gripBasis * Quaternion.Inverse(handBasis), 105f * weight);
                    curlAxis = Vector3.Cross(correction * dorsal, correction * along).normalized;
                }
            }

            Quaternion wrist = correction * rightHand.rotation;
            rightHand.rotation = wrist;
            if (curlAxis.sqrMagnitude > 0f)
                for (int i = 0; i < gripJoints.Length; i++)
                    Rotate(gripJoints[i], curlAxis, (i < 4 ? 25f : 32f) * weight);
            Vector3 palmOffset = DeckPalm - rightHand.position;
            AimEquipmentArm(target - palmOffset, player.right * 0.40f - player.forward);
            rightHand.rotation = wrist;
        }

        void AimEquipmentArm(Vector3 target, Vector3 pole)
        {
            Vector3 shoulder = rightArm.position, elbow = rightElbow.position, hand = rightHand.position;
            if ((elbow - shoulder).sqrMagnitude < 0.0001f || (hand - elbow).sqrMagnitude < 0.0001f) return;
            BodyFlowKinematics.SolveTwoBone(shoulder, target, pole,
                Vector3.Distance(shoulder, elbow), Vector3.Distance(elbow, hand), 12f, 135f,
                out Vector3 solvedElbow, out Vector3 solvedHand);
            rightArm.rotation = Quaternion.FromToRotation(elbow - shoulder, solvedElbow - shoulder) * rightArm.rotation;
            rightElbow.rotation = Quaternion.FromToRotation(rightHand.position - rightElbow.position,
                solvedHand - solvedElbow) * rightElbow.rotation;
        }

        public void Apply(Vector3 deckPoint, Quaternion deckStance, Vector3 interpolation, float lean, float pace,
            PushPose push, float brake, float grind, float wall, float compression, float tuck, float flipRelease,
            float scoop, float halfStance, float ridingCrouch, Vector3 pivot, Quaternion bodyTurn, float contact,
            SkateGrab grab, float reach, Vector3 grip, float idleWeight = 0f, float idleTime = 0f,
            float flickDirection = 1f, Vector3 recoveryLook = default, float recoveryWeight = 0f)
        {
            if (!IsMapped) return;
            for (int i = 0; i < pose.Length; i++) pose[i].Capture();
            captured = true;

            Vector3 up = deckStance * Vector3.up;
            Vector3 forward = deckStance * Vector3.forward;
            Vector3 right = deckStance * Vector3.right;
            float balance = Mathf.Clamp(lean + 0.65f * wall, -1f, 1f);
            hips.position = pivot + bodyTurn * (hips.position - pivot);
            hips.rotation = bodyTurn * hips.rotation;
            float load = push.timed ? push.load : push.weight;
            float drive = push.drive;
            float openStance = Mathf.Max(push.load, 0.82f * drive);
            float idleSway = Mathf.Sin(1.4f * idleTime) * idleWeight;
            float breath = Mathf.Sin(2f * idleTime + 0.45f) * idleWeight;
            float pushCrouch = push.timed ? 0.11f * load - 0.036f * drive : 0.055f * load;
            float crouch = ridingCrouch + 0.025f * pace + 0.065f * brake + 0.025f * grind +
                0.12f * compression + 0.09f * tuck - 0.065f * flipRelease + pushCrouch + 0.24f * reach;
            float swing = push.counterSwing;
            float pushAdvance = push.timed ? PushPelvisAdvance.Evaluate(push.phase) : 0.105f * load;
            float pushTurn = push.timed ? PushPelvisYaw.Evaluate(push.phase) : -38f * openStance;
            hips.position += interpolation - up * crouch +
                right * (0.10f * balance - 0.105f * load + 0.022f * idleSway) +
                forward * (0.045f * pace - 0.09f * brake + 0.055f * compression + pushAdvance +
                    0.15f * contact + 0.05f * idleWeight + 0.012f * idleSway);
            Rotate(hips, up, -4f * balance + 9f * scoop + pushTurn - 3f * idleWeight);
            Rotate(hips, forward, -5f * balance - 6f * push.load - 2.5f * idleWeight - 1.2f * idleSway);
            AlignTorso(forward, right, up, balance, pace, load, compression, tuck, scoop, openStance);
            float pushPitch = push.timed ? PushSpinePitch.Evaluate(push.phase) : 12f * push.load - 5f * drive;
            float chestTurn = push.timed ? PushChestYaw.Evaluate(push.phase) : -7f * openStance + 10f * drive;
            Rotate(spine, right, pushPitch - 3f * idleWeight + 1.2f * breath);
            Rotate(spine, forward, 2f * idleWeight + 1.4f * idleSway);
            Rotate(chest, up, chestTurn + 3f * idleSway);
            Rotate(neck, up, -0.21f * (pushTurn + chestTurn) + 4f * idleWeight - 2f * idleSway);
            Rotate(neck, right, -0.24f * pushPitch - 1.2f * breath);
            SpotTravelDirection(recoveryLook, up, recoveryWeight);
            if (push.timed || idleWeight > 0f)
                RelaxRideArms(up, push.timed ? 1f : idleWeight, idleWeight);
            Rotate(spine, right, 27f * reach);
            Rotate(chest, up, (grab == SkateGrab.Melon || grab == SkateGrab.Nose ? -14f : 14f) * reach);
            float leadingArmSwing = push.timed ? PushLeadingArm.Evaluate(push.phase) : 31f * swing;
            float trailingArmSwing = push.timed ? PushTrailingArm.Evaluate(push.phase) : -38f * swing;
            float leadingElbowSwing = push.timed ? PushLeadingElbow.Evaluate(push.phase) : -17f * swing;
            float trailingElbowSwing = push.timed ? PushTrailingElbow.Evaluate(push.phase) : 21f * swing;
            float flick = flipRelease * flickDirection;
            float flickCounter = 0.5f * (flick - flipRelease);
            bool leadingGrab = grab == SkateGrab.Melon || grab == SkateGrab.Nose;
            Rotate(leftArm, forward, -9f - 12f * balance - 18f * grind - 17f * flipRelease - 9f * scoop +
                4f * idleWeight + 1.4f * breath - (leadingGrab ? 0f : 15f * reach));
            Rotate(rightArm, forward, 9f - 12f * balance + 18f * grind + 17f * flipRelease - 9f * scoop -
                4f * idleWeight - breath + (leadingGrab ? 15f * reach : 0f));
            Rotate(leftArm, right, leadingArmSwing + 18f * tuck + 10f * brake + 13f * scoop + 5f * flickCounter);
            Rotate(rightArm, right, trailingArmSwing + 13f * tuck - 8f * brake - 14f * scoop - 5f * flickCounter);
            Rotate(leftElbow, right, leadingElbowSwing - 16f * tuck);
            Rotate(rightElbow, right, trailingElbowSwing + 18f * tuck);

            Vector3 frontFoot = deckPoint + forward * (halfStance + 0.20f * flipRelease + 0.10f * scoop) +
                right * (0.015f + 0.22f * flick + 0.08f * scoop) +
                up * (0.055f + 0.34f * flipRelease + 0.09f * scoop);
            Vector3 rearFoot = deckPoint - forward * (halfStance + 0.06f * flipRelease + 0.12f * scoop) +
                right * (0.01f - 0.22f * flick - 0.12f * scoop) +
                up * (0.055f + 0.40f * flipRelease - 0.12f * scoop);
            float kneeFlexion = 42f + 90f * ridingCrouch + 5f * pace + 17f * load +
                15f * brake + 12f * grind + 22f * compression + 26f * tuck + 24f * flipRelease + 38f * reach -
                5f * idleWeight - 1.2f * breath;
            ShoePose frontShoe = OrientShoe(front, right, forward, up, 0f, 0f);
            ShoePose rearShoe = OrientShoe(rear, right, -forward, up, push.heelLift, push.footForward);
            Vector3 frontOffset = push.timed ? frontShoe.soleOffset : SoleOffset(front);
            Vector3 rearOffset = push.timed ? rearShoe.soleOffset : SoleOffset(rear);
            float frontLift = PelvisLift(front, frontFoot, frontOffset, up, kneeFlexion);
            float rearLift = PelvisLift(rear, rearFoot, rearOffset, up, kneeFlexion);
            rearFoot = Vector3.Lerp(rearFoot, push.foot, push.weight);
            float frontSupportWeight = Mathf.Max(Mathf.Max(push.weight, push.load), 0.12f * idleWeight);
            float lift = Mathf.Lerp((frontLift + rearLift) * 0.5f, frontLift, frontSupportWeight);
            float reachWeight = push.timed ? Mathf.Max(push.plantedWeight, push.weight) : push.plantedWeight;
            if (reachWeight > 0f)
            {
                float rearReach = PelvisLift(rear, rearFoot, rearOffset, up, 30f);
                lift = Mathf.Lerp(lift, Mathf.Min(lift, rearReach), reachWeight);
            }
            float minLift = Mathf.Lerp(-0.06f, -0.29f, reachWeight);
            float maxLift = Mathf.Lerp(0.34f, 0.18f, tuck);
            // The front leg keeps the deck contact when the other leg trails behind.
            if (push.timed)
                minLift = Mathf.Min(maxLift, Mathf.Max(minLift, PelvisLift(front, frontFoot, frontOffset, up, 120f)));
            hips.position += up * Mathf.Clamp(lift, minLift, maxLift);
            Plant(front, frontFoot, frontShoe);
            Plant(rear, rearFoot, rearShoe);
            if (grab != SkateGrab.None && reach > 0f)
                ReachForDeck(grab, grip, reach, forward, up);
        }

        void SpotTravelDirection(Vector3 travel, Vector3 up, float weight)
        {
            if (weight <= 0f || !head || !neck)
            {
                recoveryTurnSide = 0f;
                return;
            }

            Vector3 facing = Vector3.ProjectOnPlane(head.forward, up).normalized;
            Vector3 target = Vector3.ProjectOnPlane(travel, up).normalized;
            if (facing.sqrMagnitude < 0.5f || target.sqrMagnitude < 0.5f) return;
            float yaw = Vector3.SignedAngle(facing, target, up);
            // Keep the same shoulder when the target is almost directly behind the head.
            if (recoveryTurnSide == 0f || Mathf.Abs(yaw) < 155f) recoveryTurnSide = Mathf.Sign(yaw);
            else yaw = Mathf.Abs(yaw) * recoveryTurnSide;
            float correction = Mathf.Clamp(yaw, -125f, 125f) * weight;
            float torso = Mathf.Clamp(correction * 0.38f, -48f, 48f);
            Rotate(spine, up, torso * 0.40f);
            Rotate(chest, up, torso * 0.60f);
            Rotate(neck, up, (correction - torso) * 0.72f);
            Rotate(head, up, (correction - torso) * 0.28f);
        }

        void ReachForDeck(SkateGrab grab, Vector3 grip, float weight, Vector3 forward, Vector3 up)
        {
            bool leadingArm = grab == SkateGrab.Melon || grab == SkateGrab.Nose;
            Transform arm = leadingArm ? leftArm : rightArm;
            Transform elbow = leadingArm ? leftElbow : rightElbow;
            Transform wrist = leadingArm ? leftHand : rightHand;
            Transform fingers = leadingArm ? leftMiddle : rightMiddle;
            if (!arm || !elbow || !wrist) return;
            Vector3 palmOffset = fingers ? 0.7f * (fingers.position - wrist.position) : Vector3.zero;
            Vector3 start = arm.position;
            Vector3 upper = elbow.position - start, lower = wrist.position - elbow.position;
            Vector3 target = Vector3.Lerp(wrist.position, grip - palmOffset, weight);
            Vector3 pole = (leadingArm ? forward : -forward) + 0.35f * up;
            BodyFlowKinematics.SolveTwoBone(start, target, pole, upper.magnitude, lower.magnitude,
                5f, 145f, out Vector3 joint, out Vector3 end);
            Quaternion orientation = wrist.rotation;
            arm.rotation = Quaternion.FromToRotation(upper, joint - start) * arm.rotation;
            elbow.rotation = Quaternion.FromToRotation(wrist.position - elbow.position, end - joint) * elbow.rotation;
            wrist.rotation = orientation;
        }

        void RelaxRideArms(Vector3 up, float weight, float idleWeight)
        {
            if (!leftArm || !rightArm) return;
            Vector3 across = Vector3.ProjectOnPlane(rightArm.position - leftArm.position, up).normalized;
            Vector3 forward = Vector3.Cross(across, up);
            AimArmSegment(leftArm, leftElbow, -up - 0.16f * across + 0.10f * forward, 38f * weight);
            AimArmSegment(rightArm, rightElbow, -up + 0.20f * across + 0.07f * forward, 38f * weight);
            AimArmSegment(leftElbow, leftHand, -up - 0.08f * across + (0.36f + 0.10f * idleWeight) * forward, 42f * weight);
            AimArmSegment(rightElbow, rightHand, -up + 0.12f * across + (0.28f - 0.13f * idleWeight) * forward, 42f * weight);
        }

        static void AimArmSegment(Transform joint, Transform end, Vector3 toward, float maxDegrees)
        {
            if (!joint || !end) return;
            Vector3 current = end.position - joint.position;
            if (current.sqrMagnitude < 0.0001f) return;
            Vector3 aimed = Vector3.RotateTowards(current.normalized, toward.normalized, maxDegrees * Mathf.Deg2Rad, 0f);
            joint.rotation = Quaternion.FromToRotation(current, aimed) * joint.rotation;
        }

        void AlignTorso(Vector3 forward, Vector3 right, Vector3 up, float carve, float pace, float push,
            float compression, float tuck, float scoop, float openStance)
        {
            if (spine)
            {
                Vector3 axis = (chest.position - spine.position).normalized;
                if (axis.sqrMagnitude > 0.5f)
                {
                    Vector3 upright = (up + forward * (0.09f + 0.10f * pace + 0.21f * push +
                        0.14f * compression + 0.12f * tuck) - right * (0.10f * carve)).normalized;
                    spine.rotation = Quaternion.FromToRotation(axis,
                        Vector3.RotateTowards(axis, upright, 22f * Mathf.Deg2Rad, 0f)) * spine.rotation;
                }
            }
            if (!leftArm || !rightArm) return;
            Vector3 shoulders = Vector3.ProjectOnPlane(rightArm.position - leftArm.position, up);
            if (shoulders.sqrMagnitude < 0.01f) return;
            Vector3 shoulderLine = Quaternion.AngleAxis(-38f * openStance, up) * forward;
            Vector3 aligned = Vector3.Dot(shoulders, shoulderLine) < 0f ? -shoulderLine : shoulderLine;
            float turn = Mathf.Clamp(Vector3.SignedAngle(shoulders, aligned, up) * 0.55f, -15f, 15f);
            Rotate(chest, up, turn + 5f * carve - 14f * scoop);
        }

        static Vector3 SoleOffset(Leg leg) =>
            leg.foot && leg.toe ? leg.toe.position - leg.foot.position : Vector3.zero;

        static float PelvisLift(Leg leg, Vector3 soleTarget, Vector3 soleOffset, Vector3 up, float flex)
        {
            if (!leg.thigh || !leg.knee || !leg.foot) return 0f;
            Vector3 ankle = leg.foot.position;
            Vector3 wanted = soleTarget - soleOffset - leg.thigh.position;
            float upper = Vector3.Distance(leg.thigh.position, leg.knee.position);
            float lower = Vector3.Distance(leg.knee.position, ankle);
            float reachSquared = upper * upper + lower * lower + 2f * upper * lower * Mathf.Cos(flex * Mathf.Deg2Rad);
            float verticalReach = Mathf.Sqrt(Mathf.Max(0f, reachSquared - Vector3.ProjectOnPlane(wanted, up).sqrMagnitude));
            return verticalReach + Vector3.Dot(wanted, up);
        }

        static void Rotate(Transform bone, Vector3 axis, float degrees)
        {
            if (bone) bone.rotation = Quaternion.AngleAxis(degrees, axis) * bone.rotation;
        }

        static ShoePose OrientShoe(Leg leg, Vector3 across, Vector3 forward, Vector3 normal,
            float heelLift, float footForward)
        {
            if (!leg.foot) return default;
            Quaternion footRotation = leg.foot.rotation;
            Vector3 soleOffset = SoleOffset(leg);
            Vector3 toe = Vector3.ProjectOnPlane(soleOffset, normal);
            Vector3 shoeHeading = (across + 0.38f * forward).normalized;
            if (footForward > 0f) shoeHeading = Vector3.Slerp(shoeHeading, -forward, footForward);
            if (toe.sqrMagnitude > 0.001f)
            {
                float limit = Mathf.Lerp(32f, 95f, footForward);
                float turn = Mathf.Clamp(Vector3.SignedAngle(toe, shoeHeading, normal), -limit, limit);
                Quaternion correction = Quaternion.AngleAxis(turn, normal);
                footRotation = correction * footRotation;
                soleOffset = correction * soleOffset;
            }
            if (heelLift > 0f)
            {
                Quaternion roll = Quaternion.AngleAxis(heelLift, Vector3.Cross(normal, shoeHeading));
                footRotation = roll * footRotation;
                soleOffset = roll * soleOffset;
            }
            return new ShoePose(footRotation, soleOffset, shoeHeading);
        }

        static void Plant(Leg leg, Vector3 soleTarget, ShoePose shoe)
        {
            if (!leg.thigh || !leg.knee || !leg.foot) return;
            Vector3 root = leg.thigh.position, knee = leg.knee.position, ankle = leg.foot.position;
            Vector3 upper = knee - root, lower = ankle - knee;
            if (upper.sqrMagnitude < 0.0001f || lower.sqrMagnitude < 0.0001f) return;
            Vector3 authoredPole = Vector3.ProjectOnPlane(upper, ankle - root);
            Vector3 pole = authoredPole.normalized + 0.45f * shoe.heading;
            // Use clamped output even if the pose asks for a target just outside leg reach.
            BodyFlowKinematics.SolveTwoBone(root, soleTarget - shoe.soleOffset, pole, upper.magnitude, lower.magnitude,
                15f, 137f, out Vector3 solvedKnee, out Vector3 solvedAnkle);
            leg.thigh.rotation = Quaternion.FromToRotation(upper, solvedKnee - root) * leg.thigh.rotation;
            leg.knee.rotation = Quaternion.FromToRotation(leg.foot.position - leg.knee.position,
                solvedAnkle - solvedKnee) * leg.knee.rotation;
            leg.foot.rotation = shoe.rotation;
        }
    }
}
