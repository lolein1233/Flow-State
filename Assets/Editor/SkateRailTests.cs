#if UNITY_INCLUDE_TESTS
using System.Collections.Generic;
using NUnit.Framework;
using UnityEngine;

namespace Flowstate.Skating.Tests
{
    public sealed class SkateRailTests
    {
        private readonly List<GameObject> created = new List<GameObject>();

        [TearDown]
        public void TearDown()
        {
            foreach (GameObject item in created) Object.DestroyImmediate(item);
            created.Clear();
        }

        [Test]
        public void ProjectMeasuresNearestPositionAndDistanceInWorldUnderNonuniformScale()
        {
            var rail = Make("Scaled corner", new Vector3(10f, 1f, -4f),
                Vector3.zero, Vector3.right * 2f, new Vector3(2f, 0f, 3f));
            rail.transform.localScale = new Vector3(2f, 1f, 3f);

            Assert.That(Length(rail), Is.EqualTo(13f).Within(.0001f));
            Assert.That(Project(rail, new Vector3(15f, 2f, 2f), out var sample), Is.True);
            AssertVector(sample.Position, new Vector3(14f, 1f, 2f));
            AssertVector(sample.Tangent, Vector3.forward);
            Assert.That(sample.Distance, Is.EqualTo(10f).Within(.0001f));

            rail.transform.position += Vector3.right * 2f;
            Assert.That(Project(rail, new Vector3(15f, 2f, 2f), out sample), Is.True);
            AssertVector(sample.Position, new Vector3(16f, 1f, 2f));
        }

        [Test]
        public void SamplesCornerAtItsDistanceWithTangentForDirectionOfTravel()
        {
            var rail = Make("Corner", Vector3.zero,
                Vector3.zero, Vector3.right * 2f, new Vector3(2f, 0f, 2f));

            Assert.That(SampleAt(rail, 2f, 1, out var forward), Is.True);
            AssertVector(forward.Position, Vector3.right * 2f);
            AssertVector(forward.Tangent, Vector3.forward);
            Assert.That(SampleAt(rail, 2f, -1, out var reverse), Is.True);
            AssertVector(reverse.Position, forward.Position);
            AssertVector(reverse.Tangent, Vector3.left);
        }

        [Test]
        public void IgnoresRepeatedPointsAndRejectsCollapsedPath()
        {
            var rail = Make("Repeats", Vector3.zero,
                Vector3.zero, Vector3.zero, Vector3.up * 2f, Vector3.up * 2f);

            Assert.That(Project(rail, Vector3.right + Vector3.up, out var sample), Is.True);
            AssertVector(sample.Position, Vector3.up);
            AssertVector(sample.Tangent, Vector3.up);
            Assert.That(sample.Distance, Is.EqualTo(1f).Within(.0001f));
            Assert.That(SampleAt(rail, 8f, 1, out sample), Is.True);
            AssertVector(sample.Position, Vector3.up * 2f);
            Assert.That(sample.Distance, Is.EqualTo(2f).Within(.0001f));

            SetPath(rail, Vector3.zero, Vector3.zero);
            Assert.That(Length(rail), Is.Zero);
            Assert.That(Project(rail, Vector3.up, out _), Is.False);
            Assert.That(SampleAt(rail, 0f, 1, out _), Is.False);
        }

        [Test]
        public void TransfersRemainingDistanceAcrossEndToEndLinkInBothDirections()
        {
            var first = Make("First", Vector3.zero, Vector3.zero, Vector3.right * 2f);
            var second = Make("Second", Vector3.zero, new Vector3(2f, 0f, 3f), Vector3.right * 2f);
            Connect(first, false, second, false);
            var current = first;
            var distance = 1.5f;
            var direction = 1;

            Assert.That(Advance(ref current, ref distance, ref direction, 1.25f,
                out var sample, out var travelled), Is.True);
            Assert.That(current, Is.SameAs(second));
            Assert.That(distance, Is.EqualTo(2.25f).Within(.0001f));
            Assert.That(direction, Is.EqualTo(-1));
            AssertVector(sample.Position, new Vector3(2f, 0f, .75f));
            AssertVector(sample.Tangent, Vector3.forward);
            Assert.That(travelled, Is.EqualTo(1.25f).Within(.0001f));

            direction = 1;
            Assert.That(Advance(ref current, ref distance, ref direction, 1.25f,
                out sample, out _), Is.True);
            Assert.That(current, Is.SameAs(first));
            Assert.That(distance, Is.EqualTo(1.5f).Within(.0001f));
            Assert.That(direction, Is.EqualTo(-1));
            AssertVector(sample.Tangent, Vector3.left);
        }

        [Test]
        public void DeliversEndpointAfterOverrunAndCountsOnlyTravelOnRail()
        {
            var current = Make("Open end", Vector3.zero, Vector3.zero, Vector3.forward * 5f);
            var distance = 4.5f;
            var direction = 1;

            Assert.That(Advance(ref current, ref distance, ref direction, .5f,
                out var sample, out var travelled), Is.True);
            Assert.That(distance, Is.EqualTo(5f).Within(.0001f));
            Assert.That(travelled, Is.EqualTo(.5f).Within(.0001f));
            Assert.That(Advance(ref current, ref distance, ref direction, .5f,
                out sample, out travelled), Is.False);
            Assert.That(distance, Is.EqualTo(5f).Within(.0001f));
            Assert.That(travelled, Is.Zero);
            AssertVector(sample.Position, Vector3.forward * 5f);
            AssertVector(sample.Tangent, Vector3.forward);

            distance = 4.5f;
            Assert.That(Advance(ref current, ref distance, ref direction, 3f,
                out sample, out travelled), Is.False);
            Assert.That(travelled, Is.EqualTo(.5f).Within(.0001f));
        }

        [Test]
        public void FailsAtDisconnectedGeometryAndDisabledOrDegenerateTarget()
        {
            var first = Make("Approach", Vector3.zero, Vector3.zero, Vector3.right * 2f);
            var second = Make("Remote", Vector3.right * 3f, Vector3.zero, Vector3.right);
            Connect(first, false, second, true);
            AssertStopsAtEnd(first);

            second.transform.position = Vector3.right * 2f;
            second.enabled = false;
            AssertStopsAtEnd(first);

            second.enabled = true;
            SetPath(second, Vector3.zero, Vector3.zero);
            AssertStopsAtEnd(first);
        }

        [Test]
        public void CarriesDistanceThroughMultipleRailsBeforeReportingOpenEnd()
        {
            var first = Make("First", Vector3.zero, Vector3.zero, Vector3.right);
            var middle = Make("Middle", Vector3.right, Vector3.zero, Vector3.right * 2f);
            var last = Make("Last", Vector3.right * 3f, Vector3.zero, Vector3.right * 3f);
            Connect(first, false, middle, true);
            Connect(middle, false, last, true);
            var current = first;
            var distance = .5f;
            var direction = 1;

            Assert.That(Advance(ref current, ref distance, ref direction, 10f,
                out var sample, out var travelled), Is.False);
            Assert.That(current, Is.SameAs(last));
            Assert.That(distance, Is.EqualTo(3f).Within(.0001f));
            Assert.That(travelled, Is.EqualTo(5.5f).Within(.0001f));
            AssertVector(sample.Position, Vector3.right * 6f);
        }

        [Test]
        public void ClosedRouteConsumesMultipleLapsAndContinuesInCorrectDirection()
        {
            var first = Make("Cycle side", Vector3.zero, Vector3.zero, Vector3.right * 2f);
            var second = Make("Cycle return", Vector3.zero,
                Vector3.right * 2f, new Vector3(2f, 0f, 1f), Vector3.forward, Vector3.zero);
            Connect(first, false, second, true);
            Connect(second, false, first, true);
            var current = first;
            var distance = 1f;
            var direction = 1;
            const float travel = 6f * 1048576f + 3f;

            Assert.That(Advance(ref current, ref distance, ref direction, travel,
                out var sample, out var travelled), Is.True);
            Assert.That(current, Is.SameAs(second));
            Assert.That(distance, Is.EqualTo(2f).Within(.0001f));
            Assert.That(direction, Is.EqualTo(1));
            Assert.That(travelled, Is.EqualTo(travel));
            AssertVector(sample.Position, new Vector3(1f, 0f, 1f));
            AssertVector(sample.Tangent, Vector3.left);
        }

        private static void AssertStopsAtEnd(Behaviour rail)
        {
            var current = rail;
            var distance = 1f;
            var direction = 1;
            Assert.That(Advance(ref current, ref distance, ref direction, 2f,
                out var sample, out var travelled), Is.False);
            Assert.That(current, Is.SameAs(rail));
            Assert.That(travelled, Is.EqualTo(1f).Within(.0001f));
            AssertVector(sample.Position, Vector3.right * 2f);
        }

        private static void AssertVector(Vector3 actual, Vector3 expected)
        {
            Assert.That(Vector3.Distance(actual, expected), Is.LessThan(.0001f));
        }

        private Behaviour Make(string name, Vector3 position, params Vector3[] points)
        {
            var type = typeof(FPSController).Assembly.GetType("Flowstate.Skating.SkateRail");
            Assert.That(type, Is.Not.Null, "The rail traversal component must be available at runtime.");
            var item = new GameObject(name);
            created.Add(item);
            item.transform.position = position;
            var rail = (Behaviour)item.AddComponent(type);
            SetPath(rail, points);
            return rail;
        }

        private static void SetPath(Behaviour rail, params Vector3[] points)
        {
            rail.GetType().GetMethod("SetPath").Invoke(rail, new object[] { points });
        }

        private static float Length(Behaviour rail)
        {
            return (float)rail.GetType().GetProperty("Length").GetValue(rail);
        }

        private static void Connect(Behaviour rail, bool atStart, Behaviour other, bool otherAtStart)
        {
            rail.GetType().GetMethod("Connect").Invoke(rail, new object[] { atStart, other, otherAtStart });
        }

        private static bool Project(Behaviour rail, Vector3 position, out TestSample sample)
        {
            object[] args = { position, null };
            var success = (bool)rail.GetType().GetMethod("TryProject").Invoke(rail, args);
            sample = new TestSample(args[1]);
            return success;
        }

        private static bool SampleAt(Behaviour rail, float distance, int direction, out TestSample sample)
        {
            object[] args = { distance, direction, null };
            var success = (bool)rail.GetType().GetMethod("TrySample").Invoke(rail, args);
            sample = new TestSample(args[2]);
            return success;
        }

        private static bool Advance(ref Behaviour rail, ref float distance, ref int direction,
            float travel, out TestSample sample, out float travelled)
        {
            var type = rail.GetType();
            var method = type.GetMethod("TryAdvance", new[] { type.MakeByRefType(), typeof(float).MakeByRefType(),
                typeof(int).MakeByRefType(), typeof(float), type.GetNestedType("Sample").MakeByRefType(), typeof(float).MakeByRefType() });
            object[] args = { rail, distance, direction, travel, null, 0f };
            var success = (bool)method.Invoke(null, args);
            rail = (Behaviour)args[0];
            distance = (float)args[1];
            direction = (int)args[2];
            sample = new TestSample(args[4]);
            travelled = (float)args[5];
            return success;
        }

        private readonly struct TestSample
        {
            private readonly object value;

            public TestSample(object value)
            {
                this.value = value;
            }

            public Vector3 Position => (Vector3)value.GetType().GetProperty("Position").GetValue(value);
            public Vector3 Tangent => (Vector3)value.GetType().GetProperty("Tangent").GetValue(value);
            public float Distance => (float)value.GetType().GetProperty("Distance").GetValue(value);
        }
    }
}
#endif
