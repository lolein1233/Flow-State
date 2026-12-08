using System;
using System.Reflection;
using Flowstate.Skating;
using NUnit.Framework;
using UnityEngine;

public sealed class SkateMotorTests
{
    [TestCase(-1f)]
    [TestCase(1f)]
    public void ShopifyAirSpinUsesTheReferenceRateAndContinuesAfterReleasingTheKey(float steering)
    {
        var profile = ScriptableObject.CreateInstance<SkateProfile>();
        try
        {
            profile.useBoardTuning = true;
            profile.boardBehaviour = BoardBehaviour.Shopify;
            var motor = new SkateMotor();
            motor.Configure(profile);
            motor.Reset(0, 5f / profile.ToWorldSpeed(1f), true);
            motor.Step(new SkateCommand { JumpPressed = true }, true, 0);
            Assert.That(motor.State, Is.EqualTo(SkateState.Airborne));
            var turn = new SkateCommand { Axes = new Vector2(steering, 0f), FreeRide = true };
            for (int i = 0; i < 10; i++) motor.Step(turn, false, 0);
            Assert.That(Vector3.SignedAngle(Vector3.forward, motor.Forward, Vector3.up),
                Is.EqualTo(51.1947f * steering).Within(0.02f));
            for (int i = 0; i < 5; i++) motor.Step(default, false, 0);
            Assert.That(Vector3.SignedAngle(Vector3.forward, motor.Forward, Vector3.up),
                Is.EqualTo(71.9316f * steering).Within(0.02f));
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(5f).Within(0.001f));

            for (int i = 0; i < 10; i++) motor.Step(turn, false, 0);
            motor.ResolveContact(true, false, 1f);
            Assert.That(motor.State, Is.EqualTo(SkateState.Grounded));
            Assert.That(motor.Speed, Is.LessThan(0f), "The board landed with its nose opposite to travel.");
            var travel = typeof(SkateMotor).GetProperty("GroundTravelForward", BindingFlags.Instance | BindingFlags.NonPublic);
            Assert.That(Vector3.Angle(Vector3.forward, -(Vector3)travel.GetValue(motor)), Is.LessThan(0.01f));
            motor.Step(default, true, 0);
            Assert.That(Vector3.Angle(Vector3.forward, -(Vector3)travel.GetValue(motor)), Is.InRange(1f, 25f));
        }
        finally { UnityEngine.Object.DestroyImmediate(profile); }
    }

    [TestCase(1f, 8f)]
    [TestCase(-1f, 8f)]
    [TestCase(1f, -8f)]
    public void ShopifyGroundSteeringBuildsAProgressiveCarveAndLetsTheBoardCoast(float direction, float speed)
    {
        var profile = ScriptableObject.CreateInstance<SkateProfile>();
        try
        {
            profile.useBoardTuning = true;
            profile.boardBehaviour = BoardBehaviour.Shopify;
            var motor = new SkateMotor();
            motor.Configure(profile);
            motor.Reset(0, speed / profile.ToWorldSpeed(1f), true);
            var turn = new SkateCommand { Axes = Vector2.right * direction, FreeRide = true };

            motor.Step(turn, true, 0, rollingResistance: 0f);
            float first = SkateMotor.SignedAngle(0, motor.Heading) * SkateMotor.DegreesPerAngleUnit;
            Assert.That(first * direction, Is.InRange(0.32f, 0.36f));
            for (int i = 1; i < 50; i++) motor.Step(turn, true, 0, rollingResistance: 0f);
            int heading = motor.Heading;
            motor.Step(turn, true, 0, rollingResistance: 0f);
            float sustained = SkateMotor.SignedAngle(heading, motor.Heading) * SkateMotor.DegreesPerAngleUnit;
            Assert.That(sustained * direction, Is.InRange(2.76f, 2.82f));
            heading = motor.Heading;
            motor.Step(new SkateCommand { FreeRide = true }, true, 0, rollingResistance: 0f);
            Assert.That(motor.Heading, Is.EqualTo(heading));
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(speed).Within(0.001f));
        }
        finally { UnityEngine.Object.DestroyImmediate(profile); }
    }

    [Test]
    public void ShopifyLosesExcessSpeedOverSeveralSteps()
    {
        var profile = ScriptableObject.CreateInstance<SkateProfile>();
        try
        {
            profile.useBoardTuning = true;
            profile.boardBehaviour = BoardBehaviour.Shopify;
            var motor = new SkateMotor();
            motor.Configure(profile);
            motor.Reset(0, 25f / profile.ToWorldSpeed(1f), true);

            motor.Step(default, true, 0);
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(24.4616f).Within(0.001f));
            for (int i = 0; i < 5; i++) motor.Step(default, true, 0);
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.InRange(21.8f, 22.1f));
        }
        finally { UnityEngine.Object.DestroyImmediate(profile); }
    }

    [Test]
    public void ShopifyQueuesASecondTapDuringTheFirstPushAndMatchesTheFlatSpeedTrace()
    {
        var profile = ScriptableObject.CreateInstance<SkateProfile>();
        try
        {
            profile.useBoardTuning = true;
            profile.boardBehaviour = BoardBehaviour.Shopify;
            Assert.That(profile.TickRate, Is.EqualTo(50));
            var motor = new SkateMotor();
            motor.Configure(profile);
            motor.Reset(0, 0f, true);
            var push = new SkateCommand { Axes = Vector2.up, FreeRide = true, Magnitude = 1f };
            for (int tick = 1; tick <= 58; tick++)
            {
                motor.Step(tick == 1 || tick == 8 ? push : default, true, 0);
                if (tick == 15) Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(0.185005f).Within(0.001f));
                if (tick == 29) Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(3.029900f).Within(0.001f));
                if (tick == 50) Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(4.875880f).Within(0.001f));
            }
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(7.216574f).Within(0.001f));
        }
        finally { UnityEngine.Object.DestroyImmediate(profile); }
    }

    [Test]
    public void ShopifyPushAppliesSpeedAfterTheFootContactAndChargeLaunchesOnRelease()
    {
        var profile = ScriptableObject.CreateInstance<SkateProfile>();
        try
        {
            profile.useBoardTuning = true;
            profile.boardBehaviour = BoardBehaviour.Shopify;
            profile.boardTuning.gravity = 21.582f;
            var motor = new SkateMotor();
            motor.Configure(profile);
            motor.Reset(0, 0f, true);
            var push = new SkateCommand { Axes = Vector2.up, FreeRide = true, Magnitude = 1f };
            for (int i = 0; i < 14; i++) motor.Step(push, true, 0);
            Assert.That(motor.Speed, Is.Zero);
            for (int i = 14; i < 29; i++) motor.Step(push, true, 0);
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.InRange(2.75f, 3.23f));

            var jump = new SkateCommand { JumpPressed = true, JumpHeld = true };
            motor.Step(jump, true, 0);
            jump.JumpPressed = false;
            for (int i = 1; i < 25; i++) motor.Step(jump, true, 0);
            Assert.That(motor.State, Is.EqualTo(SkateState.Grounded));
            motor.Step(default, true, 0);
            Assert.That(motor.JumpedThisStep, Is.True);
            Assert.That(profile.ToWorldSpeed(motor.VerticalSpeed),
                Is.EqualTo(Mathf.Sqrt(2f * 21.582f * 0.8f) * 1.26f).Within(0.001f));
        }
        finally { UnityEngine.Object.DestroyImmediate(profile); }
    }

    [Test]
    public void BombRushProfileAimsRelativeToTheCameraAndUsesItsPassiveDeceleration()
    {
        var profile = ScriptableObject.CreateInstance<SkateProfile>();
        try
        {
            profile.useBoardTuning = true;
            profile.boardBehaviour = BoardBehaviour.BombRush;
            var motor = new SkateMotor();
            motor.Configure(profile);
            motor.Reset(0, 0f, true);
            var command = SkateLocomotion.CreateCommand(Vector2.up, 90f, false, false, false, false);
            for (int i = 0; i < 30; i++) motor.Step(command, true, 0);
            Assert.That(motor.Forward.x, Is.GreaterThan(0.99f));
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(5.75f).Within(0.001f));
            for (int i = 0; i < 30; i++) motor.Step(default, true, 0);
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(0.25f).Within(0.001f));
        }
        finally { UnityEngine.Object.DestroyImmediate(profile); }
    }

    [Test]
    public void BoardProfileUsesItsTimeBaseAndMeasuredRideCurve()
    {
        var profile = ScriptableObject.CreateInstance<Flowstate.Skating.SkateProfile>();
        try
        {
            profile.useBoardTuning = true;
            var motor = new Flowstate.Skating.SkateMotor();
            motor.Configure(profile);
            motor.Reset(0, 0f, true);
            var clock = new Flowstate.Skating.SkateStepClock();
            clock.SetFrequency(profile.TickRate);
            var command = new Flowstate.Skating.SkateCommand { Magnitude = 1 };
            for (int frame = 0; frame < 60; frame++)
                for (int step = clock.Add(1d / 120d); step > 0; step--)
                    motor.Step(command, true, 0);
            Assert.That(motor.Ticks, Is.EqualTo(30));
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(5.75f).Within(0.0001f));
            for (int step = 0; step < 45; step++) motor.Step(command, true, 0);
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(9f).Within(0.0001f));
            for (int step = 0; step < 30; step++) motor.Step(default, true, 0);
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(3.5f).Within(0.0001f));

            command.JumpPressed = command.JumpHeld = true;
            motor.Step(command, true, 0);
            Assert.That(profile.ToWorldSpeed(motor.VerticalSpeed), Is.EqualTo(8f).Within(0.0001f));
            command.JumpPressed = false;
            motor.Step(command, false, 0);
            Assert.That(profile.ToWorldSpeed(motor.VerticalSpeed), Is.EqualTo(8f - 14.5f / 60f).Within(0.0001f));

            motor.Reset(0, 0f, true);
            command.Brake = true;
            for (int step = 0; step < 60; step++) motor.Step(command, true, 0);
            Assert.That(motor.Speed, Is.Zero, "Holding slide and forward at rest must not restart acceleration.");
        }
        finally { UnityEngine.Object.DestroyImmediate(profile); }
    }

    static Type Motor => Type.GetType("Flowstate.Skating.SkateMotor, Assembly-CSharp");

    [Test]
    public void HeldSteeringContinuesThroughTheArcWhileTheBoardCoasts()
    {
        var profile = ScriptableObject.CreateInstance<SkateProfile>();
        try
        {
            profile.useBoardTuning = true;
            var motor = new SkateMotor();
            motor.Configure(profile);
            motor.Reset(0, 9f / profile.ToWorldSpeed(1f), true);
            var command = new SkateCommand { Axes = Vector2.right, FreeRide = true, Magnitude = 1f };
            for (int i = 0; i < 90; i++) motor.Step(command, true, 0);

            Assert.That(motor.Forward.z, Is.LessThan(-0.88f));
            Assert.That(profile.ToWorldSpeed(motor.Speed), Is.EqualTo(4.8f).Within(0.001f));
        }
        finally { UnityEngine.Object.DestroyImmediate(profile); }
    }

    [Test]
    public void FlatResponseUsesProportionalAcceleration()
    {
        float speed = 0f;
        for (int i = 0; i < 30; i++)
            speed = Call<float>("ApproachSpeed", speed, 1.8518518f, 1f, 1f);

        Assert.That(speed, Is.EqualTo(1.109246f).Within(0.00001f));
        Assert.That(Call<float>("ApproachSpeed", 0f, 2.5f, 3f, 1f), Is.EqualTo(0.225f).Within(0.00001f));
        Assert.That(Call<float>("ApproachSpeed", 4.5f, 10f, 3f, 1f), Is.EqualTo(4.6296296f).Within(0.00001f));
    }

    [Test]
    public void CoastStopsAfterTheObservedThreshold()
    {
        float speed = 2.5f;
        float distance = 0f;
        for (int i = 0; i < 94; i++)
        {
            speed = Call<float>("ApproachSpeed", speed, 0f, 1f, 1f);
            distance += speed;
        }

        Assert.That(speed, Is.GreaterThan(0.1388889f));
        Assert.That(distance, Is.EqualTo(76.21874f).Within(0.001f));
        Assert.That(Call<float>("ApproachSpeed", speed, 0f, 1f, 1f), Is.Zero);
    }

    [TestCase(-1f, 6)]
    [TestCase(0.5f, 15)]
    [TestCase(0.9259259f, 18)]
    [TestCase(1.8518518f, 21)]
    [TestCase(2.7777777f, 30)]
    public void BrakingDurationIsSelectedAtEntry(float initialSpeed, int ticks)
    {
        Assert.That(Call<int>("BrakingSteps", initialSpeed), Is.EqualTo(ticks));
    }

    [Test]
    public void SteeringWrapsAndDependsOnSpeedAndPropulsion()
    {
        Assert.That(Call<int>("SignedAngle", 65500, 80), Is.EqualTo(116));
        Assert.That(Call<int>("SteeringLimit", 1.8518518f, false, false), Is.EqualTo(1237));
        Assert.That(Call<int>("SteeringLimit", 2.5f, true, false), Is.EqualTo(480));
        Assert.That(Call<int>("TurnTowards", 65500, 80, 50), Is.EqualTo(14));
    }

    [Test]
    public void DiscreteJumpSumsToSeventeenSourceUnits()
    {
        float gravity = Call<float>("JumpDecrement", 17f, 18);
        float speed = 18f * gravity;
        float height = 0f;
        for (int i = 0; i < 18; i++)
        {
            height += speed;
            speed -= gravity;
        }

        Assert.That(height, Is.EqualTo(17f).Within(0.00002f));
        Assert.That(speed, Is.EqualTo(0f).Within(0.000002f));
    }

    [Test]
    public void BrakeFromSustainedSpeedUsesTwentyOneStepsAndTwentyFiveUnits()
    {
        var motor = new SkateMotor();
        motor.Reset(0, 2.5f, true);
        float distance = 0f;
        for (int i = 0; i < 21; i++)
        {
            motor.Step(new SkateCommand { Magnitude = 1f, Heading = 32768 }, true, 0);
            distance += motor.Speed;
        }
        Assert.That(motor.State, Is.EqualTo(SkateState.Grounded));
        Assert.That(motor.Speed, Is.Zero);
        Assert.That(distance, Is.EqualTo(25f).Within(0.00002f));
        Assert.That(motor.Heading, Is.Zero);
    }

    [TestCase(30)]
    [TestCase(60)]
    [TestCase(120)]
    public void RenderCadenceDoesNotChangeTheTwoSecondCurve(int renderRate)
    {
        var clock = new SkateStepClock();
        var motor = new SkateMotor();
        motor.Reset(0, 0f, true);
        for (int frame = 0; frame < 2 * renderRate; frame++)
        {
            int steps = clock.Add(1d / renderRate);
            for (int i = 0; i < steps; i++)
                motor.Step(new SkateCommand { Magnitude = 1f }, true, 0);
        }
        Assert.That(motor.Ticks, Is.EqualTo(60));
        Assert.That(motor.Speed, Is.EqualTo(1.5540617f).Within(0.00001f));
    }

    [Test]
    public void JumpRetainsLongitudinalMomentumAndReleaseShortensArc()
    {
        float apex(bool held)
        {
            var motor = new SkateMotor();
            motor.Reset(0, 1.75f, true);
            motor.Step(new SkateCommand { JumpHeld = true, JumpPressed = true }, true, 0);
            float height = motor.VerticalSpeed;
            while (motor.VerticalSpeed > 0.0001f)
            {
                motor.Step(new SkateCommand { JumpHeld = held }, false, 0);
                height += Mathf.Max(0f, motor.VerticalSpeed);
            }
            Assert.That(motor.Speed, Is.EqualTo(1.75f));
            return height;
        }
        Assert.That(apex(true), Is.EqualTo(17f).Within(0.00002f));
        Assert.That(apex(false), Is.LessThan(10f));
    }

    [Test]
    public void GrindCountsStrictDistanceAndSlopeAddsMomentum()
    {
        var motor = new SkateMotor();
        motor.Reset(0, 2f, true);
        motor.BeginSurface(SkateState.Grinding, 0, 2f);
        motor.RegisterDistance(35f);
        Assert.That(motor.Chain, Is.Zero);
        motor.RegisterDistance(1f);
        Assert.That(motor.Chain, Is.EqualTo(1));
        motor.Step(default, false, -6371);
        Assert.That(motor.Speed, Is.EqualTo(2.0462963f).Within(0.00001f));
        motor.Step(new SkateCommand { JumpPressed = true, JumpHeld = true }, false, 0);
        Assert.That(motor.State, Is.EqualTo(SkateState.Airborne));
        Assert.That(motor.Speed, Is.EqualTo(2.0462963f).Within(0.00001f));
    }

    [Test]
    public void WallRideKeepsMomentumUntilItsCounterExpires()
    {
        var motor = new SkateMotor();
        motor.BeginSurface(SkateState.WallRide, 0, 2f);
        for (int i = 0; i < 15; i++) motor.Step(default, false, 0);
        Assert.That(motor.State, Is.EqualTo(SkateState.WallRide));
        Assert.That(motor.Speed, Is.EqualTo(2f));
        motor.Step(default, false, 0);
        Assert.That(motor.State, Is.EqualTo(SkateState.Airborne));
    }

    static T Call<T>(string name, params object[] args)
    {
        Assert.That(Motor, Is.Not.Null, "SkateMotor must provide the tested reference equations.");
        MethodInfo method = Motor.GetMethod(name, BindingFlags.Public | BindingFlags.Static);
        Assert.That(method, Is.Not.Null, name);
        return (T)method.Invoke(null, args);
    }
}
