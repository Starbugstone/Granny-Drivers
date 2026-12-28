using GrannyRacer.Input;
using GrannyRacer.Walker;
using UnityEngine;

namespace GrannyRacer.Racing
{
    public enum AiDrivingState { Waiting, Racing, Overtaking, Cooling, Avoiding, Reversing, Recovering, Finished }

    [DefaultExecutionOrder(-1100)]
    public sealed class AiRacerInput : MonoBehaviour, IRacerInputSource
    {
        [SerializeField] private RaceController race;
        [SerializeField] private int racerIndex;
        [SerializeField, Min(.5f)] private float stuckReverseAfter = 2f;
        [SerializeField, Min(2f)] private float stuckResetAfter = 5f;
        [SerializeField] private bool drawDebug;
        private ArcadeWalkerController walker;
        private RaceItemSystem items;
        private RacerInputState sample;
        private AiPersonality personality;
        private readonly RaycastHit[] sensorHits = new RaycastHit[16];
        private readonly float[] laneClearance = new float[3];
        private float decisionTimer;
        private float laneHold;
        private float laneOffset;
        private float desiredLane;
        private float stuckTime;
        private float lostTime;
        private float mistakeRemaining;
        private bool cooling;
        private uint randomState;
        public AiDrivingState DrivingState { get; private set; }
        public Vector3 Target { get; private set; }
        public float TargetSpeed { get; private set; }
        public float RoadDistance { get; private set; }
        public float StuckSeconds => stuckTime;
        public int Recoveries { get; private set; }
        public string RecoveryReason { get; private set; }
        public int ItemTarget { get; private set; } = -1;
        public float LaneOffset => laneOffset;

        public void Configure(RaceController controller, int index) { race = controller; racerIndex = index; }
        public RacerInputState Sample() => sample;
        private void Awake() => walker = GetComponent<ArcadeWalkerController>();
        private void Start()
        {
            items = race.GetComponent<RaceItemSystem>();
            walker.SetInputSource(this);
            race.RaceReset += ResetBrain;
            ResetBrain();
        }
        private void OnDestroy() { if (race != null) race.RaceReset -= ResetBrain; }
        private void ResetBrain()
        {
            personality = walker.Profile == null ? new AiPersonality() : walker.Profile.Personality;
            sample = default; stuckTime = lostTime = decisionTimer = laneHold = mistakeRemaining = 0;
            laneOffset = desiredLane = 0f; cooling = false; Recoveries = 0; RecoveryReason = "None";
            randomState = (uint)(12345 + racerIndex * 7919);
        }

        private void FixedUpdate()
        {
            if (race == null || !race.IsInitialized || race.Route == null || personality == null) return;
            if (race.State != RaceState.Racing || race.HasFinished(racerIndex))
            {
                sample = default;
                DrivingState = race.HasFinished(racerIndex) ? AiDrivingState.Finished : AiDrivingState.Waiting;
                return;
            }
            var route = race.Route;
            var position = transform.position;
            var along = route.Project(position, out var roadDistance);
            RoadDistance = roadDistance;
            var centre = route.Sample(along, out var direction, out var width);
            var dt = Time.fixedDeltaTime;
            var speed = walker.Speed;
            var expected = race.GetExpectedCheckpoint(racerIndex);
            var last = race.GetLastCheckpoint(racerIndex);
            var sectorLength = Mathf.Repeat(route.Distances[route.CheckpointPoints[expected]]
                - route.Distances[route.CheckpointPoints[last]], route.Length);
            var sectorTravel = Mathf.Repeat(along - route.Distances[route.CheckpointPoints[last]], route.Length);
            var missedGate = sectorTravel > sectorLength + 5f && sectorTravel < route.Length - 12f;
            var lost = roadDistance > width * .5f + 3f || missedGate
                || (speed > 2f && Vector3.Dot(transform.forward, direction) < -.5f);
            lostTime = lost ? lostTime + dt : 0f;
            stuckTime = speed < 1.2f || stuckTime > stuckReverseAfter ? stuckTime + dt : 0f;
            if (lostTime > 2.5f || stuckTime > stuckResetAfter)
            {
                RecoveryReason = missedGate ? "Missed required gate" : lostTime > 2.5f ? "Off route or wrong way" : "Blocked after reverse";
                walker.ResetToSpawn(); Recoveries++;
                stuckTime = lostTime = 0f; laneOffset = desiredLane = 0f;
                sample = default; DrivingState = AiDrivingState.Recovering;
                return;
            }
            if (stuckTime > stuckReverseAfter && stuckTime < stuckReverseAfter + 1.2f)
            {
                DrivingState = AiDrivingState.Reversing;
                sample = new RacerInputState(0, 1, racerIndex % 2 == 0 ? -.6f : .6f, false, false, false, false, false, false, false, false);
                return;
            }
            if (stuckTime >= stuckReverseAfter + 1.2f && speed > 3f) stuckTime = 0f;

            decisionTimer -= dt; laneHold -= dt;
            if (decisionTimer <= 0f)
            {
                decisionTimer = personality.decisionInterval;
                EvaluateLanes(centre, direction, width, speed);
                if (NextRandom() < personality.errorRate * personality.decisionInterval * .2f)
                    mistakeRemaining = .6f; // A small hesitation; never an intentional crash.
            }
            laneOffset = Mathf.MoveTowards(laneOffset, desiredLane, dt * 1.8f);
            mistakeRemaining = Mathf.Max(0f, mistakeRemaining - dt);
            var lookAhead = 6f + speed * .32f;
            Target = route.Sample(along + lookAhead, out var targetForward, out var targetWidth)
                + Vector3.Cross(Vector3.up, targetForward) * Mathf.Clamp(laneOffset, -targetWidth * .25f, targetWidth * .25f);
            var toTarget = Target - position; toTarget.y = 0;
            var angle = Vector3.SignedAngle(transform.forward, toTarget, Vector3.up);
            var velocity = walker.Velocity; velocity.y = 0;
            var slip = speed > 2f ? Vector3.SignedAngle(transform.forward, velocity, Vector3.up) : 0f;
            var availableYaw = walker.Handling.steeringDegreesPerSecond * WalkerHandlingMath.SteeringScale(speed,
                walker.Handling.steeringFalloffSpeed, walker.Handling.topSpeedSteeringScale);
            var steering = AiDecisionMath.Steering(angle, slip, speed, toTarget.magnitude, availableYaw);
            TargetSpeed = route.CornerSpeed(along, walker.Stats.BoostMaximumSpeed,
                Mathf.Lerp(17f, 22f, personality.riskTolerance) * (walker.Profile == null ? 1f : walker.Profile.Adherence), 23f) * personality.pace;
            var lane = desiredLane < -.5f ? 0 : desiredLane > .5f ? 2 : 1;
            var clearance = laneClearance[lane];
            var avoiding = clearance < Mathf.Max(5f, speed * .7f);
            if (avoiding) TargetSpeed = Mathf.Min(TargetSpeed, Mathf.Max(3f, (clearance - 2f) * 1.5f));
            cooling = AiDecisionMath.Cooling(cooling, walker.Heat, personality.heatCeiling,
                walker.HeatStage == SlipperHeatStage.BurnedOut);
            var boost = !cooling && !avoiding && mistakeRemaining <= 0f && TargetSpeed > walker.Stats.MaximumSpeed + 3f
                && Mathf.Abs(angle) < 17f && roadDistance < width * .3f;
            var desiredSpeed = boost || walker.IsTrackBoostActive ? TargetSpeed : Mathf.Min(TargetSpeed, walker.Stats.MaximumSpeed);
            if (mistakeRemaining > 0f) desiredSpeed *= .85f;
            var throttle = speed < desiredSpeed + .3f ? 1f : 0f;
            var brake = Mathf.Clamp01((speed - desiredSpeed - 1f) / 5f);
            DrivingState = avoiding ? AiDrivingState.Avoiding : cooling ? AiDrivingState.Cooling
                : Mathf.Abs(desiredLane) > .5f ? AiDrivingState.Overtaking : AiDrivingState.Racing;
            var useItem = DecideItem(direction);
            sample = new RacerInputState(throttle, brake, steering, boost, boost && !sample.Boost,
                false, false, false, false, false, false, useItem);
        }

        private void EvaluateLanes(Vector3 centre, Vector3 direction, float width, float speed)
        {
            var right = Vector3.Cross(Vector3.up, direction);
            var spacing = Mathf.Min(2f, width * .24f);
            var bestCost = float.PositiveInfinity; var bestLane = 0f;
            for (var lane = 0; lane < 3; lane++)
            {
                var offset = (lane - 1) * spacing;
                var target = centre + direction * Mathf.Max(8f, speed * .8f) + right * offset;
                var delta = target - transform.position; delta.y = 0;
                var clear = 30f;
                var hits = Physics.SphereCastNonAlloc(transform.position + Vector3.up * .05f,
                    .55f, delta.normalized, sensorHits, Mathf.Min(30f, delta.magnitude),
                    Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore);
                for (var h = 0; h < hits; h++)
                {
                    var hit = sensorHits[h];
                    if (hit.collider.transform.IsChildOf(transform) || hit.normal.y > .65f) continue;
                    clear = Mathf.Min(clear, hit.distance);
                }
                var cost = Mathf.Abs(offset) * (1f - personality.overtakeBias) + Mathf.Abs(offset - desiredLane) * .3f;
                if (clear < 20f) cost += (20f - clear) * (1f + personality.obstacleCaution);
                for (var r = 0; r < race.Racers.Length; r++)
                {
                    if (r == racerIndex) continue;
                    var rival = race.Racers[r];
                    var gap = rival.transform.position - transform.position;
                    var ahead = Vector3.Dot(gap, direction);
                    var side = Vector3.Dot(rival.transform.position - centre + rival.Velocity * .25f, right);
                    if (ahead > -3f && ahead < 22f && Mathf.Abs(side - offset) < 1.5f)
                    {
                        cost += (22f - Mathf.Max(0f, ahead)) * 2f;
                        if (ahead > 0f) clear = Mathf.Min(clear, ahead);
                    }
                }
                if (items != null && items.HasTrapNear(target, 4f)) cost += 18f;
                laneClearance[lane] = clear;
                // Stable tie-break prevents symmetric opponents choosing precisely the same line.
                cost += lane == racerIndex % 3 ? 0f : .15f;
                if (cost < bestCost) { bestCost = cost; bestLane = offset; }
            }
            var current = desiredLane < -.5f ? 0 : desiredLane > .5f ? 2 : 1;
            if (laneHold <= 0f || laneClearance[current] < 4f)
            {
                if (Mathf.Abs(bestLane - desiredLane) > .1f) laneHold = 1.1f;
                desiredLane = bestLane;
            }
        }

        private bool DecideItem(Vector3 forward)
        {
            if (items == null) return false;
            var inventory = items.Inventory(racerIndex);
            ItemTarget = -1;
            for (var i = 0; i < race.Racers.Length; i++)
            {
                if (i == racerIndex || race.HasFinished(i)) continue;
                var gap = race.Racers[i].transform.position - transform.position;
                var behind = -Vector3.Dot(gap, forward);
                var side = Mathf.Abs(Vector3.Dot(gap, Vector3.Cross(Vector3.up, forward)));
                if (behind > 2f && behind < 16f && side < 2.5f) { ItemTarget = i; break; }
            }
            return AiDecisionMath.ShouldUseItem(inventory.Held,
                items.HasTrapNear(transform.position + forward * Mathf.Max(3f, walker.Speed * .5f), 5f),
                ItemTarget >= 0, TargetSpeed, walker.Stats.MaximumSpeed, walker.Heat,
                walker.IsGrounded, DrivingState == AiDrivingState.Reversing, inventory.HeldSeconds, personality,
                items.HasPickupAhead(transform.position, forward, 42f));
        }

        private float NextRandom()
        {
            randomState ^= randomState << 13; randomState ^= randomState >> 17; randomState ^= randomState << 5;
            return (randomState & 0x00ffffff) / 16777216f;
        }

        private void OnDrawGizmosSelected()
        {
            if (!drawDebug || !Application.isPlaying || race == null || race.Route == null) return;
            Gizmos.color = Color.cyan;
            var points = race.Route.Points;
            for (var i = 0; i < points.Length; i++) Gizmos.DrawLine(points[i].position + Vector3.up,
                points[(i + 1) % points.Length].position + Vector3.up);
            Gizmos.color = Color.yellow; Gizmos.DrawLine(transform.position, Target + Vector3.up);
            Gizmos.DrawWireSphere(Target + Vector3.up, .5f);
        }
    }
}
