using System;
using UnityEngine;

namespace GrannyRacer.Racing
{
    /// <summary>The actual baked road polyline, with arc distances and curvature cached once.</summary>
    public sealed class RaceRoute
    {
        public readonly TrackWaypoint[] Points;
        public readonly float[] Distances;
        public readonly float[] Curvature;
        public readonly int[] CheckpointPoints;
        public float Length { get; }

        public RaceRoute(TrackWaypoint[] points)
        {
            if (points == null || points.Length < 3) throw new ArgumentException("AI route requires a closed road with at least three points.");
            Points = points;
            Distances = new float[points.Length + 1];
            Curvature = new float[points.Length];
            var count = 0;
            for (var i = 0; i < points.Length; i++)
            {
                if (i == 0 || points[i].checkpoint) count++;
                var a = points[i].position - points[(i - 1 + points.Length) % points.Length].position;
                var b = points[(i + 1) % points.Length].position - points[i].position;
                Distances[i + 1] = Distances[i] + b.magnitude;
                Curvature[i] = 2f * Vector3.Cross(a, b).magnitude
                    / Mathf.Max(.001f, a.magnitude * b.magnitude * (a + b).magnitude);
            }
            Length = Distances[points.Length];
            if (Length < 1f || count < 2) throw new ArgumentException("AI route needs nonzero length and at least two checkpoint gates.");
            CheckpointPoints = new int[count];
            count = 0;
            for (var i = 0; i < points.Length; i++)
                if (i == 0 || points[i].checkpoint) CheckpointPoints[count++] = i;
        }

        public float Wrap(float distance) => Mathf.Repeat(distance, Length);

        public Vector3 Sample(float distance, out Vector3 forward, out float width)
        {
            distance = Wrap(distance);
            var index = SegmentAt(distance);
            var next = (index + 1) % Points.Length;
            var span = Mathf.Max(.001f, Distances[index + 1] - Distances[index]);
            var t = (distance - Distances[index]) / span;
            forward = (Points[next].position - Points[index].position).normalized;
            width = Mathf.Lerp(Points[index].width, Points[next].width, t);
            return Vector3.Lerp(Points[index].position, Points[next].position, t);
        }

        public int SegmentAt(float distance)
        {
            distance = Wrap(distance);
            var low = 0; var high = Points.Length - 1;
            while (low < high)
            {
                var middle = (low + high + 1) / 2;
                if (Distances[middle] <= distance) low = middle; else high = middle - 1;
            }
            return low;
        }

        public float Project(Vector3 position, out float roadDistance)
        {
            return ProjectSegments(position, 0, Points.Length, out roadDistance);
        }

        // Restrict progress to the last validated sector. A nearby parallel road cannot grant a lap.
        public float SectorFraction(Vector3 position, int lastCheckpoint)
        {
            var start = CheckpointPoints[lastCheckpoint];
            var end = CheckpointPoints[(lastCheckpoint + 1) % CheckpointPoints.Length];
            var count = (end - start + Points.Length) % Points.Length;
            var projected = ProjectSegments(position, start, count, out _);
            var length = Mathf.Repeat(Distances[end] - Distances[start], Length);
            var along = Mathf.Repeat(projected - Distances[start], Length);
            // Rounding at the shared endpoint must never jump a whole circuit.
            if (along > length + .1f) along = 0f;
            return Mathf.Clamp(along / Mathf.Max(.01f, length), 0f, .999f);
        }

        private float ProjectSegments(Vector3 position, int start, int count, out float roadDistance)
        {
            position.y = 0;
            var best = float.PositiveInfinity; var result = Distances[start];
            for (var step = 0; step < count; step++)
            {
                var i = (start + step) % Points.Length;
                var a = Points[i].position; a.y = 0;
                var b = Points[(i + 1) % Points.Length].position; b.y = 0;
                var delta = b - a;
                var t = Mathf.Clamp01(Vector3.Dot(position - a, delta) / Mathf.Max(.001f, delta.sqrMagnitude));
                var square = (position - a - delta * t).sqrMagnitude;
                if (square >= best) continue;
                best = square;
                result = Distances[i] + (Distances[i + 1] - Distances[i]) * t;
            }
            roadDistance = Mathf.Sqrt(best);
            return Wrap(result);
        }

        public float CornerSpeed(float distance, float maxSpeed, float lateralAcceleration, float braking)
        {
            var nearest = SegmentAt(distance);
            var target = maxSpeed;
            var preview = Mathf.Max(35f, maxSpeed * maxSpeed / (2f * braking) + 12f);
            for (var step = 0; step < Points.Length; step++)
            {
                var i = (nearest + step) % Points.Length;
                var along = step == 0 ? 0f : Mathf.Repeat(Distances[i] - distance, Length);
                if (along > preview) break;
                var cornerSquared = lateralAcceleration / Mathf.Max(.001f, Curvature[i]);
                target = Mathf.Min(target, Mathf.Sqrt(cornerSquared + 2f * braking * Mathf.Max(0f, along - 6f)));
            }
            return target;
        }
    }
}
