using System;
using System.Collections;
using System.Linq;
using System.Reflection;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;
using Object = UnityEngine.Object;

namespace Flowstate.Skating.Tests
{
    public sealed class SkatingLabPlayTests
    {
        const string ScenePath = "Assets/Experiments/AdvancedSkating/SkatingLab.unity";
        Scene lab;
        Component fps, motor, presentation;
        ScriptableObject boardProfile;
        CharacterController capsule;
        bool fpsWasEnabled;

        [UnitySetUp]
        public IEnumerator Setup()
        {
#if UNITY_EDITOR
            var operation = UnityEditor.SceneManagement.EditorSceneManager.LoadSceneAsyncInPlayMode(
                ScenePath, new LoadSceneParameters(LoadSceneMode.Single));
            yield return operation;
            lab = SceneManager.GetSceneByPath(ScenePath);
            Assert.That(lab.isLoaded, Is.True);
            var objects = lab.GetRootGameObjects().SelectMany(x => x.GetComponentsInChildren<Component>(true)).ToArray();
            fps = objects.Single(c => c && c.GetType().Name == "FPSController");
            motor = objects.Single(c => c && c.GetType().Name == "SkateLocomotion");
            presentation = objects.Single(c => c && c.GetType().Name == "SkatePresentation");
            boardProfile = UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                "Assets/Experiments/AdvancedSkating/Board Profile.asset");
            Assert.That(boardProfile, Is.Not.Null);
            var baseline = UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                "Assets/Experiments/AdvancedSkating/Reference Profile.asset");
            motor.GetType().GetMethod("Configure").Invoke(motor, new object[] { baseline });
            SetCarry(false);
            capsule = fps.GetComponent<CharacterController>();
            fpsWasEnabled = ((Behaviour)fps).enabled;
            ((Behaviour)fps).enabled = false;
#else
            Assert.Ignore("The development scene is kept outside Build Settings.");
            yield break;
#endif
        }

        void SetCarry(bool value) =>
            presentation.GetType().GetField("carryAndThrowDeck", BindingFlags.Instance | BindingFlags.NonPublic)
                .SetValue(presentation, value);

        void UseSceneBoardProfile()
        {
            Assert.That(boardProfile.name, Is.EqualTo("Board Profile"));
            motor.GetType().GetMethod("Configure").Invoke(motor, new object[] { boardProfile });
        }

        [UnityTest]
        public IEnumerator F7CyclesAllFourProfilesAndDefersTheChangeUntilDismount()
        {
            UseSceneBoardProfile();
            var router = lab.GetRootGameObjects().SelectMany(root => root.GetComponents<Component>())
                .Single(component => component.GetType().Name == "SkateLabStations");
            var pending = router.GetType().GetProperty("PendingProfile");
            var profile = motor.GetType().GetProperty("Profile");
            var settings = InputSystem.settings;
            var previousBackgroundBehavior = settings.backgroundBehavior;
            var previousEditorBehavior = settings.editorInputBehaviorInPlayMode;
            Keyboard keyboard = null;
            var frameEnd = new WaitForEndOfFrame();
            try
            {
                settings.backgroundBehavior = InputSettings.BackgroundBehavior.IgnoreFocus;
                settings.editorInputBehaviorInPlayMode = InputSettings.EditorInputBehaviorInPlayMode.AllDeviceInputAlwaysGoesToGameView;
                keyboard = InputSystem.AddDevice<Keyboard>();
                foreach (var (name, rate) in new[] { ("Bomb Rush Profile", 60), ("Shopify Profile", 50),
                    ("Reference Profile", 30), ("Board Profile", 60) })
                {
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F7));
                    yield return null;
                    yield return frameEnd;
                    var selected = (ScriptableObject)profile.GetValue(motor);
                    Assert.That(selected.name, Is.EqualTo(name));
                    Assert.That(selected.GetType().GetProperty("TickRate").GetValue(selected), Is.EqualTo(rate));
                    InputSystem.QueueStateEvent(keyboard, new KeyboardState());
                    yield return null;
                }

                Place(-34f, 0.03f, 2f);
                Start(Vector3.zero);
                InputSystem.QueueStateEvent(keyboard, new KeyboardState(Key.F7));
                yield return null;
                yield return frameEnd;
                var requested = (ScriptableObject)pending.GetValue(router);
                Assert.That(requested.name, Is.EqualTo("Bomb Rush Profile"));
                Assert.That(profile.GetValue(motor), Is.SameAs(boardProfile));

                motor.GetType().GetMethod("End").Invoke(motor, null);
                yield return null;
                yield return frameEnd;
                Assert.That(profile.GetValue(motor), Is.SameAs(requested));
                Assert.That(pending.GetValue(router), Is.Null);
            }
            finally
            {
                if (keyboard != null) InputSystem.RemoveDevice(keyboard);
                settings.backgroundBehavior = previousBackgroundBehavior;
                settings.editorInputBehaviorInPlayMode = previousEditorBehavior;
            }
        }

        [UnityTest]
        public IEnumerator EquippedBoardMovesFromTheHandToTheActualCapsuleFoot()
        {
            UseSceneBoardProfile();
            Place(-34f, 0.03f, 2f);
            SetCarry(true);
            ((Behaviour)fps).enabled = true;
            yield return null;
            yield return null;
            yield return null;
            Transform deck = capsule.transform.Find("FlowstateSkateBoard(Clone)");
            Assert.That(deck, Is.Not.Null);
            Transform hand = fps.GetComponentsInChildren<Transform>()
                .First(bone => bone.name.EndsWith(":RightHand", StringComparison.Ordinal));
            Assert.That(Vector3.Distance(deck.position, hand.position), Is.LessThan(0.6f));
            AssertDeckClearsRider(deck);
            var mode = fps.GetType().GetMethod("SetSkating", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(mode.Invoke(fps, new object[] { true }), Is.EqualTo(true));
            var deploying = presentation.GetType().GetProperty("DeployingDeck");
            Assert.That(deploying.GetValue(presentation), Is.EqualTo(true));
            float deadline = Time.realtimeSinceStartup + 3f;
            while ((bool)deploying.GetValue(presentation) && Time.realtimeSinceStartup < deadline)
            {
                if (Vector3.Dot(deck.up, capsule.transform.up) < 0.95f) AssertDeckClearsRider(deck);
                yield return null;
            }
            Assert.That(deploying.GetValue(presentation), Is.EqualTo(false));
            Assert.That(Field<int>("TickRate"), Is.EqualTo(60));
            Assert.That(deck.position.y - Field<Vector3>("FootPosition").y, Is.EqualTo(0.17f).Within(0.035f));
            Assert.That(deck.up.y, Is.GreaterThan(0.9f));

            presentation.GetType().GetMethod("BeginDeckPickup").Invoke(presentation, null);
            Assert.That(mode.Invoke(fps, new object[] { false }), Is.EqualTo(true));
            Assert.That(deck.gameObject.activeSelf, Is.True);
            yield return new WaitForSeconds(0.42f);
            Assert.That(Vector3.Distance(deck.position, hand.position), Is.LessThan(0.6f));
            yield return new WaitForSeconds(0.30f);
            AssertDeckClearsRider(deck);
        }

        void AssertDeckClearsRider(Transform deck)
        {
            var root = capsule.transform;
            var center = root.TransformPoint(capsule.center);
            var scale = root.lossyScale;
            float radius = capsule.radius * Mathf.Max(Mathf.Abs(scale.x), Mathf.Abs(scale.z));
            float nearest = float.PositiveInfinity;
            foreach (var filter in deck.GetComponentsInChildren<MeshFilter>())
            {
                if (!filter.sharedMesh) continue;
                Bounds bounds = filter.sharedMesh.bounds;
                for (int i = 0; i < 8; i++)
                {
                    var corner = new Vector3((i & 1) == 0 ? bounds.min.x : bounds.max.x,
                        (i & 2) == 0 ? bounds.min.y : bounds.max.y, (i & 4) == 0 ? bounds.min.z : bounds.max.z);
                    nearest = Mathf.Min(nearest, Vector3.Dot(filter.transform.TransformPoint(corner) - center, root.right));
                }
            }
            Assert.That(nearest, Is.InRange(radius + 0.015f, radius + 0.6f), "tilted deck clears the rider along the carry side");
        }

        [UnityTest]
        public IEnumerator BoardProfileAcceleratesOnTheSceneFloorAndChainsAnInputOnTheRail()
        {
            UseSceneBoardProfile();
            Place(-34f, 0.025f, 2f);
            Start(Vector3.zero);
            for (int i = 0; i < 15; i++) Step(1f);
            Assert.That(Field<long>("Ticks"), Is.EqualTo(30));
            Assert.That(Field<Vector3>("Velocity").z, Is.EqualTo(5.75f).Within(0.02f));

            Place(3f, 1.1f, 17f);
            Start(Vector3.forward * 6f);
            Step(0f);
            Assert.That(State(), Is.EqualTo("Grinding"));
            var type = motor.GetType();
            var advance = type.GetMethod("AdvanceWithTrick");
            object c = type.GetMethod("CreateCommand").Invoke(null, new object[] { Vector2.up, 0f, false, false, false, false });
            object trick = Enum.Parse(advance.GetParameters()[3].ParameterType, "ThreeSixtyFlip");
            advance.Invoke(motor, new[] { (object)(1f / 60f), c, false, trick });
            Assert.That(Field<object>("BalanceTrick").ToString(), Is.EqualTo("Boardslide"));
            Assert.That(Field<int>("Chain"), Is.EqualTo(1));
            yield return null;
        }

        [UnityTearDown]
        public IEnumerator Cleanup()
        {
            if (fps) ((Behaviour)fps).enabled = fpsWasEnabled;
            if (lab.isLoaded && SceneManager.sceneCount > 1) yield return SceneManager.UnloadSceneAsync(lab);
        }

        [UnityTest]
        public IEnumerator RestingOnTheWiderDeckKeepsBothKneesOutOfADeepSquat()
        {
            UseSceneBoardProfile();
            Place(-34f, 0.03f, 2f);
            ((Behaviour)fps).enabled = true;
            yield return null;
            yield return null;
            var mode = fps.GetType().GetMethod("SetSkating", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(mode.Invoke(fps, new object[] { true }), Is.EqualTo(true));
            yield return new WaitForSeconds(0.28f);
            yield return new WaitForEndOfFrame();
            Transform[] bones = fps.GetComponentInChildren<Animator>().GetComponentsInChildren<Transform>();
            Vector3 Bone(string name) => bones.First(t => t.name.EndsWith(":" + name, StringComparison.Ordinal)).position;
            foreach (string leg in new[] { "Left", "Right" })
            {
                Vector3 knee = Bone(leg + "Leg");
                float flex = Vector3.Angle(knee - Bone(leg + "UpLeg"), Bone(leg + "Foot") - knee);
                Assert.That(flex, Is.InRange(25f, 65f), leg + " knee in the riding pose");
            }
        }


        [UnityTest]
        public IEnumerator ShopifyPushTurnsTheBodyBeforeContactAndKeepsBothSupportsStable()
        {
            var shopify = UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                "Assets/Experiments/AdvancedSkating/Shopify Profile.asset");
            Assert.That(shopify, Is.Not.Null);
            motor.GetType().GetMethod("Configure").Invoke(motor, new object[] { shopify });
            Place(-34f, 0.03f, 2f);
            Start(Vector3.zero);

            var animator = fps.GetComponentInChildren<Animator>();
            presentation.GetType().GetMethod("Configure").Invoke(presentation, new object[] { animator });
            presentation.GetType().GetMethod("SetActive").Invoke(presentation, new object[] { true });
            MethodInfo present = presentation.GetType().GetMethod("Step");
            var telemetry = motor.GetType().GetProperty("Frame");
            var viewOffset = motor.GetType().GetProperty("ViewOffset");
            void Present() => present.Invoke(presentation, new[] { telemetry.GetValue(motor), 1f / 30f,
                viewOffset.GetValue(motor) });
            Transform[] bones = animator.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => bones.First(t => t.name.EndsWith(":" + name, StringComparison.Ordinal));
            Transform hips = Bone("Hips"), frontToe = Bone("LeftToeBase"), pushToe = Bone("RightToeBase");
            Transform thigh = Bone("RightUpLeg"), knee = Bone("RightLeg"), ankle = Bone("RightFoot");
            Transform deck = capsule.transform.Find("FlowstateSkateBoard(Clone)");
            Assert.That(deck, Is.Not.Null);

            Step(0f);
            Present();
            Quaternion ridingHips = hips.rotation;
            Vector3 firstFront = Quaternion.Inverse(deck.rotation) * (frontToe.position - deck.position);
            float maxPreparationTurn = 0f, maxFrontDrift = 0f, maxSlip = 0f, recoveryLift = 0f;
            float minimumFlex = 180f, topSpeed = 0f;
            Vector3? planted = null;
            int contactSamples = 0;
            for (int i = 0; i < 56; i++)
            {
                Step(i < 46 ? 1f : 0f);
                Present();
                float phase = Field<float>("PushPhase");
                topSpeed = Mathf.Max(topSpeed, Field<Vector3>("Velocity").magnitude);
                if (phase >= 0.38f && phase <= 0.54f)
                    minimumFlex = Mathf.Min(minimumFlex, Vector3.Angle(knee.position - thigh.position, ankle.position - knee.position));
                if (phase >= 0.25f && phase < 0.49f)
                    maxPreparationTurn = Mathf.Max(maxPreparationTurn, Quaternion.Angle(ridingHips, hips.rotation));
                Vector3 front = Quaternion.Inverse(deck.rotation) * (frontToe.position - deck.position);
                maxFrontDrift = Mathf.Max(maxFrontDrift, Vector3.Distance(front, firstFront));
                if (i < 18 && phase >= 0.55f && phase <= 0.70f)
                {
                    planted ??= pushToe.position;
                    maxSlip = Mathf.Max(maxSlip, Vector3.Distance(pushToe.position, planted.Value));
                    Assert.That(pushToe.position.y, Is.InRange(-0.015f, 0.065f), "pushing shoe reaches the flat ground");
                    contactSamples++;
                }
                if (phase >= 0.81f && phase <= 0.96f)
                    recoveryLift = Mathf.Max(recoveryLift, pushToe.position.y);
            }

            Assert.That(maxPreparationTurn, Is.GreaterThan(25f), "pelvis turns before the pushing foot contacts");
            Assert.That(contactSamples, Is.GreaterThanOrEqualTo(2));
            Assert.That(topSpeed, Is.GreaterThan(6f), "repeat the movement at rolling speed");
            Assert.That(minimumFlex, Is.InRange(23f, 100f), "pushing knee does not lock while looking for the ground");
            Assert.That(maxFrontDrift, Is.LessThan(0.035f), "front shoe stays on the deck across repeated pushes");
            Assert.That(maxSlip, Is.LessThan(0.025f), "pushing shoe stays at its world contact");
            Assert.That(recoveryLift, Is.GreaterThan(0.30f), "pushing shoe clears the deck on recovery");
            Assert.That(Quaternion.Angle(ridingHips, hips.rotation), Is.LessThan(8f), "pelvis returns to rolling stance");
            yield return null;
        }

        [UnityTest]
        public IEnumerator MountedViewFramesTheLargerDeckAndHidesTheCameraSprayProp()
        {
            Place(-34f, 0.03f, 2f);
            ((Behaviour)fps).enabled = true;
            yield return null;
            yield return null;
            var camera = fps.GetComponentInChildren<Camera>(true);
            var prop = camera.transform.Find("Spray Test update (1)");
            Assert.That(prop, Is.Not.Null);
            bool previouslyVisible = prop.gameObject.activeSelf;
            MethodInfo mode = fps.GetType().GetMethod("SetSkating", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(mode.Invoke(fps, new object[] { true }), Is.EqualTo(true));
            yield return null;
            yield return new WaitForEndOfFrame();
            Transform deck = capsule.transform.Find("FlowstateSkateBoard(Clone)");
            Vector3 viewport = camera.WorldToViewportPoint(deck.position);
            Assert.That(prop.gameObject.activeSelf, Is.False);
            Assert.That(viewport.z, Is.GreaterThan(1.5f));
            Assert.That(viewport.x, Is.InRange(0.1f, 0.9f));
            Assert.That(viewport.y, Is.InRange(0.08f, 0.85f));
            var clarity = capsule.transform.Find("Nitidez de patinaje").GetComponents<Behaviour>()
                .Single(component => component.GetType().Name == "Volume");
            Assert.That(clarity.isActiveAndEnabled, Is.True);
            var boards = deck.GetComponentsInChildren<MeshRenderer>();
            Bounds deckBounds = boards[0].bounds;
            foreach (MeshRenderer renderer in boards) deckBounds.Encapsulate(renderer.bounds);
            Assert.That(deckBounds.size.z, Is.GreaterThan(1.75f));
            Assert.That(mode.Invoke(fps, new object[] { false }), Is.EqualTo(true));
            Assert.That(prop.gameObject.activeSelf, Is.EqualTo(previouslyVisible));
            Assert.That(clarity.isActiveAndEnabled, Is.False);
        }

        [UnityTest]
        public IEnumerator SecondJumpPressCyclesFourTricksAndNeverQueuesAnotherOllie()
        {
            UseSceneBoardProfile();
            Place(-34f, 0.03f, 2f);
            Start(Vector3.zero);
            string[] expected = { "Kickflip", "Heelflip", "ThreeSixtyFlip", "ThreeSixtyShoveIt", "Kickflip" };
            for (int count = 0; count < expected.Length; count++)
            {
                Step(0f, jump: true, held: true);
                Assert.That(Field<object>("AirTrick").ToString(), Is.EqualTo("None"));
                for (int i = 0; i < 5; i++) Step(0f, held: i < 2);
                Step(0f, jump: true, held: true);
                Assert.That(Field<object>("AirTrick").ToString(), Is.EqualTo(expected[count]));
                Assert.That(Field<float>("AirTrickDuration"), Is.InRange(0.29f, 0.68f));
                for (int i = 0; i < 40; i++)
                    Step(0f, jump: i == 1 || i == 18, held: false);
                Assert.That(State(), Is.EqualTo("Grounded"));
                Assert.That(Field<int>("JumpSequence"), Is.EqualTo(count + 1));
                Assert.That(Field<int>("TrickSequence"), Is.EqualTo(count + 1));
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator RollingOffAnUphillLipCarriesVerticalSpeedWithoutAnOllie()
        {
            UseSceneBoardProfile();
            var ramp = GameObject.CreatePrimitive(PrimitiveType.Cube);
            try
            {
                Vector3 start = new Vector3(110f, 4f, 0f);
                Vector3 run = new Vector3(0f, 1.6f, 6f);
                Quaternion rise = Quaternion.LookRotation(run);
                ramp.transform.SetPositionAndRotation(start + run * 0.5f - rise * Vector3.up * 0.12f, rise);
                ramp.transform.localScale = new Vector3(4f, 0.24f, run.magnitude);
                Place(110f, 4.55f, 2f);
                Start(Vector3.forward * 8f);
                Assert.That(State(), Is.EqualTo("Grounded"));

                for (int i = 0; i < 35 && State() != "Airborne"; i++) Step(1f);
                Assert.That(State(), Is.EqualTo("Airborne"));
                Assert.That(Field<float>("VerticalSpeed"), Is.GreaterThan(0.5f));
                Assert.That(Field<int>("JumpSequence"), Is.Zero);
            }
            finally { Object.Destroy(ramp); }
            yield return null;
        }

        [UnityTest]
        public IEnumerator DirectionSelectsTwoDistinctTricksWithOneOlliePerFlight()
        {
            UseSceneBoardProfile();
            Place(-34f, 0.03f, 2f);
            Start(Vector3.forward * 3f);
            Step(0f, jump: true, held: true, steer: -1f);
            for (int i = 0; i < 5; i++) Step(0f, held: true);
            Assert.That(Field<object>("AirTrick").ToString(), Is.EqualTo("VarialKickflip"));

            Step(0f, jump: true, steer: 1f);
            Assert.That(Field<object>("AirTrick").ToString(), Is.EqualTo("VarialKickflip"));
            for (int i = 0; i < 40; i++) Step(0f);
            Assert.That(State(), Is.EqualTo("Grounded"));
            Assert.That(Field<int>("JumpSequence"), Is.EqualTo(1));

            Step(0f, jump: true, held: true);
            for (int i = 0; i < 5; i++) Step(0f, held: true);
            Step(0f, jump: true, held: true, steer: 1f);
            Assert.That(Field<object>("AirTrick").ToString(), Is.EqualTo("Impossible"));
            Assert.That(Field<int>("JumpSequence"), Is.EqualTo(2));
            Assert.That(Field<int>("TrickSequence"), Is.EqualTo(2));
            yield return null;
        }

        [UnityTest]
        public IEnumerator AirTricksRotateTheDeckOnDistinctAxesAndCatchItBeforeTheLanding()
        {
            Component presentation = capsule.GetComponents<Component>().Single(c => c.GetType().Name == "SkatePresentation");
            presentation.GetType().GetMethod("SetActive").Invoke(presentation, new object[] { true });
            Transform deck = capsule.transform.Find("FlowstateSkateBoard(Clone)");
            Assert.That(deck, Is.Not.Null);
            foreach (string name in new[] { "Kickflip", "ThreeSixtyFlip" })
            {
                Place(-34f, 0.03f, 2f);
                Start(Vector3.zero);
                SampleAirTrick(presentation, deck, name, charge: false);
                yield return null;
            }
            var shopify = UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                "Assets/Experiments/AdvancedSkating/Shopify Profile.asset");
            motor.GetType().GetMethod("Configure").Invoke(motor, new object[] { shopify });
            foreach (string name in new[] { "Kickflip", "ThreeSixtyFlip" })
            {
                Place(-34f, 0.03f, 2f);
                Start(Vector3.zero);
                for (int tick = 0; tick < 17; tick++) Step(0f, jump: tick == 0, held: true);
                SampleAirTrick(presentation, deck, name, charge: true);
                yield return null;
            }
        }

        void SampleAirTrick(Component presentation, Transform deck, string name, bool charge)
        {
            Type type = motor.GetType();
            MethodInfo advance = type.GetMethod("AdvanceWithTrick");
            MethodInfo makeCommand = type.GetMethod("CreateCommand");
            MethodInfo draw = presentation.GetType().GetMethod("Step");
            var trickType = advance.GetParameters()[3].ParameterType;
            object none = Enum.Parse(trickType, "None");
            object frame = null;
            float minUp = 1f, minForward = 1f;
            bool caughtInAir = false;
            for (int i = 0; i < 42; i++)
            {
                object command = makeCommand.Invoke(null, new object[] { Vector2.zero, 0f, !charge && i == 0, !charge, false, false });
                advance.Invoke(motor, new[] { (object)(1f / 30f), command, false,
                    i == 0 ? Enum.Parse(trickType, name) : none });
                frame = type.GetProperty("Frame").GetValue(motor);
                draw.Invoke(presentation, new[] { frame, (object)(1f / 30f), Vector3.zero });
                minUp = Mathf.Min(minUp, Vector3.Dot(deck.up, Vector3.up));
                minForward = Mathf.Min(minForward, Vector3.Dot(deck.forward, capsule.transform.forward));
                float duration = Field<float>("AirTrickDuration");
                if (State() == "Airborne" && duration > 0f &&
                    Field<float>("AirTrickTime") >= 0.90f * duration && Vector3.Dot(deck.up, Vector3.up) > 0.88f)
                    caughtInAir = true;
            }
            Assert.That(caughtInAir, Is.True, "the deck must level out while MAIKOL is still airborne");
            Assert.That(Field<int>("TrickSequence"), Is.EqualTo(1), name);
            Assert.That(Field<int>("LandingSequence"), Is.EqualTo(1), name);
            Assert.That(minUp, Is.LessThan(-0.55f), name);
            if (name == "Kickflip") Assert.That(minForward, Is.GreaterThan(0.75f), name);
            else Assert.That(minForward, Is.LessThan(-0.55f), name);
            Assert.That(Vector3.Dot(deck.up, Vector3.up), Is.GreaterThan(0.95f), name);
        }


        [UnityTest]
        public IEnumerator CompletedHalfTurnsPersistWhenThePresentationMissesTheAirborneFrames()
        {
            UseSceneBoardProfile();
            Place(-34f, 0.03f, 2f);
            Start(Vector3.zero);
            presentation.GetType().GetMethod("SetActive").Invoke(presentation, new object[] { true });
            var deck = capsule.transform.Find("FlowstateSkateBoard(Clone)");
            Assert.That(deck, Is.Not.Null);
            Type type = motor.GetType();
            MethodInfo advance = type.GetMethod("AdvanceWithTrick");
            MethodInfo makeCommand = type.GetMethod("CreateCommand");
            MethodInfo draw = presentation.GetType().GetMethod("Step");
            var frame = type.GetProperty("Frame");
            var trickType = advance.GetParameters()[3].ParameterType;
            object none = Enum.Parse(trickType, "None");
            object halfTurn = Enum.Parse(trickType, "Frontside180");

            for (int cycle = 0; cycle < 2; cycle++)
            {
                for (int tick = 0; tick < 42; tick++)
                {
                    object command = makeCommand.Invoke(null, new object[] { Vector2.zero, 0f, tick == 0, true, false, false });
                    advance.Invoke(motor, new[] { (object)(1f / 30f), command, false, tick == 0 ? halfTurn : none });
                }

                Assert.That(Field<int>("LandingSequence"), Is.EqualTo(cycle + 1));
                Assert.That(Field<bool>("BoardReversed"), Is.EqualTo(cycle == 0));
                Assert.That(Field<bool>("BodyReversed"), Is.EqualTo(cycle == 0));
                draw.Invoke(presentation, new[] { frame.GetValue(motor), (object)(1f / 30f), Vector3.zero });
                float alignment = Vector3.Dot(deck.forward, capsule.transform.forward);
                Assert.That(cycle == 0 ? -alignment : alignment, Is.GreaterThan(0.95f));
            }
            yield return null;
        }


        [UnityTest]
        public IEnumerator ShopifyBacksideLandingGraduallySpotsTravelWithoutTurningTheBoardBack()
        {
            var shopify = UnityEditor.AssetDatabase.LoadAssetAtPath<ScriptableObject>(
                "Assets/Experiments/AdvancedSkating/Shopify Profile.asset");
            Assert.That(shopify, Is.Not.Null);
            motor.GetType().GetMethod("Configure").Invoke(motor, new object[] { shopify });
            Place(-34f, 0.03f, 2f);
            Start(Vector3.forward * 4f);

            var animator = fps.GetComponentInChildren<Animator>();
            animator.Play("Base Layer.SkateRide", 0, 0f);
            animator.Update(0f);
            presentation.GetType().GetMethod("Configure").Invoke(presentation, new object[] { animator });
            presentation.GetType().GetMethod("SetActive").Invoke(presentation, new object[] { true });
            Transform deck = capsule.transform.Find("FlowstateSkateBoard(Clone)");
            Assert.That(deck, Is.Not.Null);
            Transform[] bones = animator.GetComponentsInChildren<Transform>();
            Transform Bone(string name) => bones.First(t => t.name.EndsWith(":" + name, StringComparison.Ordinal));
            Transform head = Bone("Head"), frontToe = Bone("LeftToeBase"), rearToe = Bone("RightToeBase");
            Type type = motor.GetType();
            MethodInfo advance = type.GetMethod("AdvanceWithTrick"), make = type.GetMethod("CreateCommand");
            MethodInfo draw = presentation.GetType().GetMethod("Step");
            var frame = type.GetProperty("Frame");
            var offset = type.GetProperty("ViewOffset");
            Type trickType = advance.GetParameters()[3].ParameterType;
            object none = Enum.Parse(trickType, "None"), backside = Enum.Parse(trickType, "Backside180");
            const float dt = 0.02f;
            void Simulate(bool pressed, bool held, object trick)
            {
                object command = make.Invoke(null, new object[] { Vector2.zero, 0f, pressed, held, false, false });
                advance.Invoke(motor, new[] { (object)dt, command, false, trick });
                draw.Invoke(presentation, new[] { frame.GetValue(motor), (object)dt, offset.GetValue(motor) });
            }
            Vector3 Facing() => Vector3.ProjectOnPlane(head.forward, Vector3.up).normalized;

            for (int tick = 0; tick < 25; tick++) Simulate(tick == 0, true, none);
            bool visibleTurn = false;
            for (int tick = 0; tick < 60 && Field<int>("LandingSequence") == 0; tick++)
            {
                Simulate(false, false, tick == 0 ? backside : none);
                if (State() == "Airborne" && Vector3.Dot(Facing(), Vector3.forward) < -0.4f) visibleTurn = true;
            }

            Assert.That(visibleTurn, Is.True, "the rider completes the backside pose in the air");
            Assert.That(Field<bool>("BodyReversed"), Is.True);
            Assert.That(Vector3.Dot(Facing(), Vector3.forward), Is.LessThan(0f), "no instant head snap at touchdown");
            Vector3 frontSupport = deck.InverseTransformPoint(frontToe.position);
            Vector3 rearSupport = deck.InverseTransformPoint(rearToe.position);
            Vector3 previous = Facing();
            for (int tick = 0; tick < 15; tick++)
            {
                Simulate(false, false, none);
                Vector3 forward = Facing();
                Assert.That(Vector3.Angle(previous, forward), Is.LessThan(15f), "smooth recovery between samples");
                previous = forward;
                Assert.That(Vector3.Distance(deck.InverseTransformPoint(frontToe.position), frontSupport), Is.LessThan(0.06f));
                Assert.That(Vector3.Distance(deck.InverseTransformPoint(rearToe.position), rearSupport), Is.LessThan(0.06f));
            }

            Vector3 travel = Vector3.ProjectOnPlane(Field<Vector3>("Velocity"), Vector3.up);
            Assert.That(travel.z, Is.GreaterThan(2f));
            Assert.That(Vector3.Dot(deck.forward, travel.normalized), Is.LessThan(-0.95f), "keep the finished board turn");
            Assert.That(Vector3.Dot(Facing(), travel.normalized), Is.GreaterThan(0.70f), "look into the direction of travel");
            yield return null;
        }

        [UnityTest]
        public IEnumerator RailContactEmitsStretchedParticlesWithTheProjectShader()
        {
            Place(3f, 1.1f, 17f);
            Start(Vector3.forward * 6f);
            Step(0f);
            Assert.That(State(), Is.EqualTo("Grinding"));
            Component presentation = capsule.GetComponents<Component>().Single(c => c.GetType().Name == "SkatePresentation");
            presentation.GetType().GetMethod("SetActive").Invoke(presentation, new object[] { true });
            object frame = motor.GetType().GetProperty("Frame").GetValue(motor);
            presentation.GetType().GetMethod("Step").Invoke(presentation, new[] { frame, (object)(1f / 30f), Vector3.zero });
            var particles = capsule.GetComponentInChildren<ParticleSystem>();
            Assert.That(particles, Is.Not.Null);
            Assert.That(particles.particleCount, Is.GreaterThan(10));
            var renderer = particles.GetComponent<ParticleSystemRenderer>();
            Assert.That(renderer.renderMode, Is.EqualTo(ParticleSystemRenderMode.Stretch));
            Assert.That(renderer.sharedMaterial.shader.name, Is.EqualTo("FLOWSTATE/Graffiti/Cartoon Aerosol Particle"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator MountedCapsuleAcceleratesJumpsAndReturnsToGround()
        {
            Place(-34f, 0.025f, 0f);
            Start(Vector3.zero);
            for (int i = 0; i < 60; i++) Step(1f);
            Assert.That(Field<float>("SourceSpeed"), Is.EqualTo(1.5540617f).Within(0.0001f));
            Assert.That(capsule.transform.position.z, Is.GreaterThan(4f));
            float ground = capsule.transform.position.y, apex = ground;
            for (int i = 0; i < 45; i++)
            {
                Step(0f, i == 0, true);
                apex = Mathf.Max(apex, capsule.transform.position.y);
            }
            Assert.That(apex - ground, Is.EqualTo(1.7f).Within(0.07f));
            Assert.That(Field<int>("LandingSequence"), Is.EqualTo(1));
            Assert.That(State(), Is.EqualTo("Grounded"));
            yield return null;
        }

        [UnityTest]
        public IEnumerator RailAcquiresTheCapsuleAndKeepsChainAcrossAnAuthoredJoin()
        {
            Place(3f, 1.1f, 19.5f);
            Start(Vector3.forward * 6f);
            bool caught = false;
            for (int i = 0; i < 42; i++)
            {
                Step(0f);
                caught |= State() == "Grinding";
            }
            Assert.That(caught, Is.True);
            Assert.That(capsule.transform.position.z, Is.GreaterThan(23f));
            Assert.That(Field<int>("TrickSequence"), Is.GreaterThan(0));
            Assert.That(Field<int>("Chain"), Is.GreaterThan(0));
            Step(0f, jump: true, held: true);
            Assert.That(State(), Is.EqualTo("Airborne"));
            Assert.That(Field<float>("SourceSpeed"), Is.GreaterThan(0.5f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator RailEntryPreservesBackwardTravel()
        {
            Place(3f, 1.1f, 17f);
            Start(Vector3.back * 6f);
            float approachZ = capsule.transform.position.z;
            Step(0f);
            Assert.That(State(), Is.EqualTo("Grinding"));
            Assert.That(capsule.transform.position.z, Is.LessThan(approachZ));
            Assert.That(Field<Vector3>("Velocity").z, Is.LessThan(0f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator VoluntaryRailExitCannotRecaptureTheSameContactImmediately()
        {
            Place(3f, 1.1f, 17f);
            Start(Vector3.forward * 6f);
            Step(0f);
            Assert.That(State(), Is.EqualTo("Grinding"));
            Step(0f, exitSurface: true);
            Assert.That(State(), Is.EqualTo("Airborne"));
            for (int i = 0; i < 4; i++)
            {
                Step(0f);
                Assert.That(State(), Is.EqualTo("Airborne"), "drop from the same rail");
            }
            yield return null;
        }

        [UnityTest]
        public IEnumerator EligibleWallAcquiresAscendingPlayerAndCanBeExitedByJump()
        {
            Place(17.94f, 0.025f, 9f);
            Start(Vector3.forward * 5f);
            Step(0f, true, true);
            for (int i = 0; i < 7 && State() != "WallRide"; i++) Step(0f, false, true);
            Assert.That(State(), Is.EqualTo("WallRide"));
            float entry = Field<float>("SourceSpeed");
            Vector3 before = capsule.transform.position;
            Step(0f, true, true);
            Assert.That(State(), Is.EqualTo("Airborne"));
            Assert.That(Field<float>("SourceSpeed"), Is.EqualTo(entry).Within(0.001f));
            Assert.That(capsule.transform.position.x, Is.LessThan(before.x - 0.1f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator RampReducesTheTargetAndWallConstrainsTheCapsule()
        {
            Place(-10f, 0.29f, 10f);
            Start(Vector3.forward * 4f);
            for (int i = 0; i < 5; i++) Step(1f);
            Assert.That(Field<Vector3>("GroundNormal").z, Is.LessThan(-0.1f));
            Assert.That(Field<float>("TargetSourceSpeed"), Is.LessThan(1.75f));

            Place(-34f, 0.025f, 60f);
            Start(Vector3.forward * 7.5f);
            for (int i = 0; i < 24; i++) Step(1f);
            Assert.That(capsule.transform.position.z, Is.LessThan(63.4f));
            Assert.That(Field<float>("SourceSpeed"), Is.LessThan(1.5f));
            yield return null;
        }

        [UnityTest]
        public IEnumerator DismountLetsTheExistingControllerVaultTheLabObstacle()
        {
            // Use the 1.07 m obstacle. The first is within the authored step-up range.
            Place(31f, 0.03f, 12.25f);
            ((Behaviour)fps).enabled = true;
            yield return null;
            yield return null;
            MethodInfo mode = fps.GetType().GetMethod("SetSkating", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(mode.Invoke(fps, new object[] { true }), Is.EqualTo(true), "mount on flat ground");
            Assert.That(mode.Invoke(fps, new object[] { false }), Is.EqualTo(true), "dismount on flat ground");
            MethodInfo vault = fps.GetType().GetMethod("TryStartParkour", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(vault.Invoke(fps, new object[] { Vector3.forward }), Is.EqualTo(true), "start the existing vault");
            MethodInfo isParkouring = fps.GetType().GetMethod("IsParkouring");
            Assert.That(isParkouring.Invoke(fps, null), Is.EqualTo(true));
            Assert.That(motor.GetType().GetProperty("IsActive").GetValue(motor), Is.EqualTo(false));
            float stop = Time.realtimeSinceStartup + 3f;
            while ((bool)isParkouring.Invoke(fps, null) && Time.realtimeSinceStartup < stop)
                yield return null;
            Assert.That(isParkouring.Invoke(fps, null), Is.EqualTo(false), "complete the existing vault");
            Assert.That(capsule.transform.position.z, Is.GreaterThan(14.675f));
        }

        [UnityTest]
        public IEnumerator MountedParkourTransferRequiresAValidObstacleAndHandsOverTheCapsule()
        {
            UseSceneBoardProfile();
            Place(-34f, 0.03f, 2f);
            ((Behaviour)fps).enabled = true;
            yield return null;
            yield return null;
            const BindingFlags flags = BindingFlags.Instance | BindingFlags.NonPublic;
            var mode = fps.GetType().GetMethod("SetSkating", flags);
            var transfer = fps.GetType().GetMethod("TryTransferSkateToParkour", flags);
            var active = motor.GetType().GetProperty("IsActive");
            Assert.That(mode.Invoke(fps, new object[] { true }), Is.EqualTo(true));
            Assert.That(transfer.Invoke(fps, null), Is.EqualTo(false));
            Assert.That(active.GetValue(motor), Is.EqualTo(true));

            Place(31f, 0.03f, 12.25f);
            yield return null;
            Assert.That(transfer.Invoke(fps, null), Is.EqualTo(true));
            Assert.That(fps.GetType().GetMethod("IsParkouring").Invoke(fps, null), Is.EqualTo(true));
            Assert.That(active.GetValue(motor), Is.EqualTo(false));
        }

        [UnityTest]
        public IEnumerator OptInMovementHandsBackToFpsWhenGraffitiOrTeleportInterrupts()
        {
            Place(-34f, 0.03f, 2f);
            ((Behaviour)fps).enabled = true;
            // Let the authored controller acquire floor contact and finish its initial setup.
            yield return null;
            yield return null;
            MethodInfo mode = fps.GetType().GetMethod("SetSkating", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(mode.Invoke(fps, new object[] { true }), Is.EqualTo(true));
            Assert.That(motor.GetType().GetProperty("IsActive").GetValue(motor), Is.EqualTo(true));
            fps.GetType().GetMethod("SetGraffitiMode").Invoke(fps, new object[] { true });
            Assert.That(motor.GetType().GetProperty("IsActive").GetValue(motor), Is.EqualTo(false));
            fps.GetType().GetMethod("SetGraffitiMode").Invoke(fps, new object[] { false });
            yield return null;
            Assert.That(mode.Invoke(fps, new object[] { true }), Is.EqualTo(true));
            fps.GetType().GetMethod("SetTeleportTransition").Invoke(fps, new object[] { true });
            Assert.That(motor.GetType().GetProperty("IsActive").GetValue(motor), Is.EqualTo(false));
        }

        void Place(float x, float bottom, float z)
        {
            capsule.enabled = false;
            var t = capsule.transform;
            t.rotation = Quaternion.identity;
            float centerToBottom = capsule.height * 0.5f * t.lossyScale.y - t.TransformVector(capsule.center).y;
            t.position = new Vector3(x, bottom + centerToBottom, z);
            capsule.enabled = true;
            Physics.SyncTransforms();
        }

        void Start(Vector3 velocity) =>
            Assert.That(motor.GetType().GetMethod("Begin").Invoke(motor, new object[] { velocity }), Is.EqualTo(true));

        void Step(float magnitude, bool jump = false, bool held = false, bool exitSurface = false, float steer = 0f)
        {
            Type type = motor.GetType();
            object command = type.GetMethod("CreateCommand").Invoke(null,
                new object[] { new Vector2(steer, magnitude), 0f, jump, held, false, false });
            type.GetMethod("Advance").Invoke(motor, new[] { (object)(1f / 30f), command, exitSurface, false });
        }

        T Field<T>(string name)
        {
            object frame = motor.GetType().GetProperty("Frame").GetValue(motor);
            return (T)frame.GetType().GetField(name).GetValue(frame);
        }

        string State() => Field<object>("State").ToString();
    }
}
