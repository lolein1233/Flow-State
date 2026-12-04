using System.Collections.Generic;
using UnityEngine;

namespace Flowstate.Skating
{
    [DisallowMultipleComponent]
    public sealed class SkateRail : MonoBehaviour
    {
        [SerializeField] Vector3[] points = { Vector3.zero, Vector3.forward * 4f };
        [SerializeField, Min(0f)] float contactOffset = 0.05f;
        [SerializeField, Min(0f)] float connectionGap = 0.03f;
        [SerializeField] SkateRail startConnection, endConnection;
        [SerializeField] bool startConnectsToStart, endConnectsToStart = true;

        static readonly List<SkateRail> Rails = new List<SkateRail>();
        const float Degenerate = 0.0001f;
        public static IReadOnlyList<SkateRail> ActiveRails => Rails;
        public float ContactOffset => contactOffset;
        public float Length
        {
            get
            {
                float total = 0f;
                for (int i = 1; i < points.Length; i++)
                {
                    float distance = Vector3.Distance(WorldPoint(i - 1), WorldPoint(i));
                    if (distance > Degenerate) total += distance;
                }
                return total;
            }
        }

        public struct Sample
        {
            public Vector3 Position { get; set; }
            public Vector3 Tangent { get; set; }
            public float Distance { get; set; }
        }

        void OnEnable() { if (!Rails.Contains(this)) Rails.Add(this); }
        void OnDisable() => Rails.Remove(this);
        Vector3 WorldPoint(int i) => transform.TransformPoint(points[i]);

        public void SetPath(params Vector3[] localPoints)
        {
            points = localPoints == null ? System.Array.Empty<Vector3>() : (Vector3[])localPoints.Clone();
        }

        public void Connect(bool atStart, SkateRail other, bool otherAtStart)
        {
            Disconnect(atStart);
            if (!other || (other == this && atStart == otherAtStart)) return;
            other.Disconnect(otherAtStart);
            SetLink(atStart, other, otherAtStart);
            other.SetLink(otherAtStart, this, atStart);
        }

        void Disconnect(bool atStart)
        {
            SkateRail other = atStart ? startConnection : endConnection;
            bool theirStart = atStart ? startConnectsToStart : endConnectsToStart;
            SetLink(atStart, null, true);
            if (other && (theirStart ? other.startConnection : other.endConnection) == this)
                other.SetLink(theirStart, null, true);
        }

        void SetLink(bool atStart, SkateRail rail, bool nextStart)
        {
            if (atStart) { startConnection = rail; startConnectsToStart = nextStart; }
            else { endConnection = rail; endConnectsToStart = nextStart; }
        }

        public bool TryProject(Vector3 worldPosition, out Sample sample)
        {
            sample = default;
            float best = float.PositiveInfinity;
            float distance = 0f;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = WorldPoint(i - 1), delta = WorldPoint(i) - a;
                float length = delta.magnitude;
                if (length <= Degenerate) continue;
                Vector3 tangent = delta / length;
                float t = Mathf.Clamp(Vector3.Dot(worldPosition - a, tangent), 0f, length);
                Vector3 projected = a + tangent * t;
                float sq = (worldPosition - projected).sqrMagnitude;
                if (sq < best)
                {
                    best = sq;
                    sample = new Sample { Position = projected, Tangent = tangent, Distance = distance + t };
                }
                distance += length;
            }
            return !float.IsPositiveInfinity(best);
        }

        public bool TrySample(float distance, int direction, out Sample sample)
        {
            sample = default;
            float total = Length;
            if (total <= Degenerate) return false;
            float along = Mathf.Clamp(distance, 0f, total);
            float cursor = 0f;
            bool sampled = false;
            for (int i = 1; i < points.Length; i++)
            {
                Vector3 a = WorldPoint(i - 1), delta = WorldPoint(i) - a;
                float length = delta.magnitude;
                if (length <= Degenerate) continue;
                float end = cursor + length;
                Vector3 tangent = delta / length;
                sample = new Sample
                {
                    Position = a + tangent * Mathf.Clamp(along - cursor, 0f, length),
                    Tangent = direction < 0 ? -tangent : tangent,
                    Distance = along
                };
                sampled = true;
                if (along < end || (direction < 0 && along <= end)) break;
                cursor = end;
            }
            return sampled;
        }

        public static bool TryAdvance(ref SkateRail rail, ref float distance, ref int direction,
            float travel, out Sample sample) => TryAdvance(ref rail, ref distance, ref direction, travel, out sample, out _);

        public static bool TryAdvance(ref SkateRail rail, ref float distance, ref int direction,
            float travel, out Sample sample, out float distanceTravelled)
        {
            sample = default;
            distanceTravelled = 0f;
            if (!rail || travel < 0f || float.IsNaN(travel) || float.IsInfinity(travel)) return false;
            direction = direction < 0 ? -1 : 1;
            SkateRail cycleStart = rail;
            int cycleDirection = direction;
            float cyclePosition = Mathf.Clamp(distance, 0f, rail.Length);
            float remaining = travel;
            bool crossed = false;
            for (int hop = 0; hop < 2048; hop++)
            {
                float length = rail.Length;
                distance = Mathf.Clamp(distance, 0f, length);
                if (length <= Degenerate) return false;
                float available = direction > 0 ? length - distance : distance;
                if (remaining <= available)
                {
                    distance += direction * remaining;
                    distanceTravelled = travel;
                    return rail.TrySample(distance, direction, out sample);
                }

                if (crossed && rail == cycleStart && direction == cycleDirection &&
                    (direction > 0 ? distance <= cyclePosition : distance >= cyclePosition))
                {
                    float toOrigin = Mathf.Abs(distance - cyclePosition);
                    float loopLength = travel - remaining + toOrigin;
                    if (remaining >= toOrigin && loopLength > Degenerate)
                    {
                        remaining = (remaining - toOrigin) % loopLength;
                        distance = cyclePosition;
                        crossed = false;
                        cycleStart = null;
                        continue;
                    }
                }

                remaining -= available;
                distanceTravelled = travel - remaining;
                distance = direction > 0 ? length : 0f;
                rail.TrySample(distance, direction, out sample);
                if (!rail.TryGetLink(direction < 0, out SkateRail next, out bool nextStart)) return false;
                rail = next;
                direction = nextStart ? 1 : -1;
                distance = nextStart ? 0f : rail.Length;
                crossed = true;
            }
            return false;
        }

        bool TryGetLink(bool start, out SkateRail other, out bool destinationStart)
        {
            other = start ? startConnection : endConnection;
            destinationStart = start ? startConnectsToStart : endConnectsToStart;
            if (!other || !other.isActiveAndEnabled || points.Length < 2 || other.points.Length < 2 ||
                other.Length <= Degenerate) return false;
            SkateRail back = destinationStart ? other.startConnection : other.endConnection;
            bool backStart = destinationStart ? other.startConnectsToStart : other.endConnectsToStart;
            float gap = Mathf.Min(connectionGap, other.connectionGap);
            return back == this && backStart == start &&
                (WorldPoint(start ? 0 : points.Length - 1) -
                 other.WorldPoint(destinationStart ? 0 : other.points.Length - 1)).sqrMagnitude <= gap * gap;
        }

        void OnDrawGizmos()
        {
            if (points == null || points.Length == 0) return;
            Gizmos.color = Color.yellow;
            for (int i = 1; i < points.Length; i++)
                Gizmos.DrawLine(WorldPoint(i - 1), WorldPoint(i));
            Gizmos.color = startConnection && !TryGetLink(true, out _, out _) ? Color.red : Color.green;
            Gizmos.DrawSphere(WorldPoint(0), 0.06f);
            Gizmos.color = endConnection && !TryGetLink(false, out _, out _) ? Color.red : Color.cyan;
            Gizmos.DrawSphere(WorldPoint(points.Length - 1), 0.06f);
        }
    }
}
