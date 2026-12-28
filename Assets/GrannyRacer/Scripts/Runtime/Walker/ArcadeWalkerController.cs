using GrannyRacer.Input;
using GrannyRacer.Racing;
using UnityEngine;

namespace GrannyRacer.Walker
{
    [RequireComponent(typeof(Rigidbody), typeof(PlayerRacerInput))]
    [DefaultExecutionOrder(-1000)]
    public sealed class ArcadeWalkerController : MonoBehaviour
    {
        [SerializeField] private WalkerHandlingSettings handling;
        [SerializeField] private SlipperHeatSettings heatSettings;
        [SerializeField] private Transform visualRoot;
        [SerializeField] private GrannyRacerProfile profile;

        private Rigidbody body;
        private IRacerInputSource inputSource;
        private RacerInputState input;
        private Quaternion spawnRotation;
        private Vector3 spawnPosition;
        private Quaternion visualBaseRotation;
        private bool grounded;
        private bool canDrive = true;
        private float jumpRequestRemaining;
        private float jumpPresentationRemaining;
        private float wobbleRemaining;
        private readonly SlipperHeatModel heat = new SlipperHeatModel();
        private readonly DriftModel drift = new DriftModel();
        private GrannyRacerStats stats;
        private float raceStartBoostRemaining;
        private float raceStartSkidRemaining;
        private float raceStartSkidElapsed;
        private float pendingRaceStartImpulse;
        private WalkerHandlingSettings originalHandling;
        private float overturnedSeconds;
        private float trackBoostRemaining;
        private float pendingTrackBoost;
        [SerializeField] private LayerMask offRoadLayers;
        [SerializeField, Range(.1f, 1)] private float offRoadSpeedScale = .55f;
        public bool IsOffRoad { get; private set; }
        public void ConfigureOffRoad(LayerMask layers) => offRoadLayers = layers;

        public float Speed => body == null ? 0f : body.linearVelocity.magnitude;
        public Vector3 Velocity => body == null ? Vector3.zero : body.linearVelocity;
        public bool CanDrive => canDrive;
        public Transform VisualRoot => visualRoot;
        public IRacerInputSource InputSource => inputSource;
        private float itemSlowRemaining;
        private float itemProtectionRemaining;
        private float pendingItemSlow;
        public float ItemSlowRemaining => itemSlowRemaining;
        public float ItemProtectionRemaining => itemProtectionRemaining;

        public void SetInputSource(IRacerInputSource source) => inputSource = source;

        public bool TryApplyItemSlow(float seconds)
        {
            if (!canDrive || itemProtectionRemaining > 0f || seconds <= 0f) return false;
            itemSlowRemaining = Mathf.Min(seconds, 2f);
            itemProtectionRemaining = itemSlowRemaining + 1.5f;
            pendingItemSlow = .62f;
            wobbleRemaining = handling == null ? 0f : handling.wobbleDuration;
            return true;
        }
        public bool IsGrounded => grounded;
        public bool IsJumping => !grounded || jumpPresentationRemaining > 0f;
        public bool IsSkidding { get; private set; }
        public float VerticalSpeed => body == null ? 0f : Vector3.Dot(body.linearVelocity, transform.up);
        public WalkerHandlingSettings Handling => handling;
        public GrannyRacerProfile Profile => profile;
        public GrannyRacerStats Stats => stats;
        public float Heat => heat.Heat;
        public float ReplacementRemaining => heat.ReplacementRemaining;
        public bool IsBoosting { get; private set; }
        public bool BoostPressedThisFrame { get; private set; }
        public float SteeringInput { get; private set; }
        public SlipperHeatStage HeatStage => heatSettings == null
            ? SlipperHeatStage.Safe
            : heat.GetStage(heatSettings.warningThreshold, heatSettings.criticalThreshold);

        public bool IsDrifting => drift.IsDrifting;

        /// <summary>The hop is in the air, or has just landed and is waiting on the stick.</summary>
        public bool IsDriftArmed => drift.IsArmed;
        public int DriftDirection => drift.Direction;
        public float DriftCharge => drift.Charge;
        public DriftChargeStage DriftStage => handling == null
            ? DriftChargeStage.None
            : drift.GetStage(handling.CreateDriftTuning());

        /// <summary>The tier the current exit boost was released at, for VFX and HUD.</summary>
        public DriftChargeStage DriftBoostStage => drift.BoostStage;
        public bool DriftBoostActive => drift.BoostRemaining > 0f;
        public bool IsStartBoostActive => raceStartBoostRemaining > 0f;
        public bool IsTrackBoostActive => trackBoostRemaining > 0f;

        public bool TryApplyTrackBoost(float speedGain, float duration)
        {
            if (!canDrive || !grounded || heat.IsBurnedOut || speedGain <= 0f || duration <= 0f
                || float.IsNaN(speedGain) || float.IsInfinity(speedGain)
                || float.IsNaN(duration) || float.IsInfinity(duration)) return false;
            pendingTrackBoost = Mathf.Max(pendingTrackBoost, Mathf.Min(speedGain, 10f));
            trackBoostRemaining = Mathf.Max(trackBoostRemaining, Mathf.Min(duration, 3f));
            return true;
        }
        public bool IsStartSkidding => raceStartSkidRemaining > 0f;
        public int StartSkidDirection => handling == null || Mathf.Sin(raceStartSkidElapsed
            * handling.startSkidSwerveFrequency * Mathf.PI * 2f) >= 0f ? 1 : -1;

        public void Configure(WalkerHandlingSettings settings, SlipperHeatSettings slipperHeat, Transform visuals)
        {
            handling = settings;
            heatSettings = slipperHeat;
            visualRoot = visuals;
            ResolveStats();
        }

        /// <summary>Applies the result of character selection without replacing the racer.</summary>
        public void ApplyProfile(GrannyRacerProfile selectedProfile)
        {
            profile = selectedProfile;
            ResolveStats();
        }

        public void SetCanDrive(bool value)
        {
            canDrive = value;
        }

        public void BeginSessionTuning()
        {
            if (originalHandling != null || handling == null) return;
            originalHandling = handling;
            handling = Instantiate(handling);
            handling.name = "Session handling (not saved)";
        }

        public void RefreshHandling() => ResolveStats();

        public void RestoreSessionTuning()
        {
            if (originalHandling == null) return;
            var previous = handling;
            handling = originalHandling;
            originalHandling = null;
            Destroy(previous);
            ResolveStats();
        }

        private void OnDestroy()
        {
            if (originalHandling != null) Destroy(handling);
        }

        public void ApplyRaceStart(RaceStartOutcome outcome)
        {
            raceStartBoostRemaining = 0f;
            raceStartSkidRemaining = 0f;
            raceStartSkidElapsed = 0f;
            pendingRaceStartImpulse = 0f;
            if (handling == null) return;

            switch (outcome)
            {
                case RaceStartOutcome.Skid:
                    raceStartSkidRemaining = handling.startSkidDuration;
                    break;
                case RaceStartOutcome.Boost:
                    raceStartBoostRemaining = handling.startBoostDuration;
                    pendingRaceStartImpulse = handling.startBoostSpeed;
                    break;
                case RaceStartOutcome.Turbo:
                    raceStartBoostRemaining = handling.startTurboDuration;
                    pendingRaceStartImpulse = handling.startTurboSpeed;
                    break;
            }
        }

        private void Awake()
        {
            body = GetComponent<Rigidbody>();
            inputSource = GetComponent<PlayerRacerInput>();
            spawnPosition = transform.position;
            spawnRotation = transform.rotation;
            visualBaseRotation = visualRoot == null ? Quaternion.identity : visualRoot.localRotation;
            ResolveStats();
        }

        private void Update()
        {
            input = inputSource == null ? default : inputSource.Sample();
            BoostPressedThisFrame = canDrive && input.BoostPressed;
            SteeringInput = input.Steer;
            if (canDrive && input.JumpPressed && handling != null)
            {
                jumpRequestRemaining = handling.jumpInputBuffer;
            }

            if (jumpPresentationRemaining > 0f)
            {
                jumpPresentationRemaining -= Time.deltaTime;
            }
            if (canDrive && input.Reset)
            {
                ResetToSpawn();
            }

            if (heatSettings != null)
            {
                IsBoosting = canDrive && input.Boost && !heat.IsBurnedOut;
                heat.Tick(Time.deltaTime, IsBoosting, input.BoostPressed, heatSettings.heatPerSecond,
                    heatSettings.coolingDelay, heatSettings.coolingPerSecond,
                    heatSettings.replacementDuration, heatSettings.replacementTapReduction,
                    heatSettings.postReplacementHeat);
                // The frame that reaches 100% must stop the rocket, too.
                IsBoosting &= !heat.IsBurnedOut;
            }

            if (visualRoot != null && handling != null)
            {
                if (wobbleRemaining > 0f) wobbleRemaining -= Time.deltaTime;
                var wobble = wobbleRemaining > 0f
                    ? Mathf.Sin(Time.time * 24f) * handling.wobbleDegrees
                        * (wobbleRemaining / Mathf.Max(0.01f, handling.wobbleDuration))
                    : 0f;
                var slipperShuffle = heat.IsBurnedOut ? Mathf.Sin(Time.time * 31f) * 7f : 0f;
                var target = visualBaseRotation * Quaternion.Euler(0f, 0f,
                    -input.Steer * handling.visualLeanDegrees + wobble)
                    * Quaternion.Euler(slipperShuffle, 0f, 0f);
                visualRoot.localRotation = Quaternion.Slerp(visualRoot.localRotation, target, handling.visualLeanSpeed * Time.deltaTime);
            }
        }

        private void FixedUpdate()
        {
            if (handling == null)
            {
                return;
            }

            itemSlowRemaining = Mathf.Max(0f, itemSlowRemaining - Time.fixedDeltaTime);
            itemProtectionRemaining = Mathf.Max(0f, itemProtectionRemaining - Time.fixedDeltaTime);
            if (pendingItemSlow > 0f)
            {
                var velocityBeforeHit = body.linearVelocity;
                body.linearVelocity = new Vector3(velocityBeforeHit.x * pendingItemSlow,
                    velocityBeforeHit.y, velocityBeforeHit.z * pendingItemSlow);
                pendingItemSlow = 0f;
            }

            if (canDrive)
            {
                overturnedSeconds = Vector3.Dot(transform.up, Vector3.up) < 0.15f
                    ? overturnedSeconds + Time.fixedDeltaTime : 0f;
                if (body.position.y < spawnPosition.y - handling.recoveryDropDistance
                    || overturnedSeconds >= handling.overturnedRecoverySeconds)
                {
                    ResetToSpawn();
                    return;
                }
            }

            if (jumpRequestRemaining > 0f)
            {
                jumpRequestRemaining -= Time.fixedDeltaTime;
            }

            grounded = Physics.SphereCast(transform.position + transform.up * 0.1f, handling.groundProbeRadius,
                -transform.up, out var groundHit, handling.groundProbeDistance, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore);
            IsOffRoad = grounded && (offRoadLayers.value & (1 << groundHit.collider.gameObject.layer)) != 0;

            var velocity = body.linearVelocity;
            if (pendingTrackBoost > 0f)
            {
                if (!heat.IsBurnedOut)
                {
                    var gain = Mathf.Min(pendingTrackBoost, Mathf.Max(0f, stats.BoostMaximumSpeed - Vector3.Dot(velocity, transform.forward)));
                    body.AddForce(transform.forward * gain, ForceMode.VelocityChange);
                }
                pendingTrackBoost = 0f;
            }
            if (trackBoostRemaining > 0f) trackBoostRemaining = Mathf.Max(0f, trackBoostRemaining - Time.fixedDeltaTime);
            var forwardSpeed = Vector3.Dot(velocity, transform.forward);
            var lateralSpeed = Vector3.Dot(velocity, transform.right);
            var startSkidding = raceStartSkidRemaining > 0f;

            if (pendingRaceStartImpulse > 0f)
            {
                body.AddForce(transform.forward * pendingRaceStartImpulse, ForceMode.VelocityChange);
                pendingRaceStartImpulse = 0f;
            }
            if (raceStartBoostRemaining > 0f)
            {
                raceStartBoostRemaining = Mathf.Max(0f, raceStartBoostRemaining - Time.fixedDeltaTime);
            }
            if (startSkidding)
            {
                raceStartSkidRemaining = Mathf.Max(0f, raceStartSkidRemaining - Time.fixedDeltaTime);
                raceStartSkidElapsed += Time.fixedDeltaTime;
            }

            if (grounded && canDrive && jumpRequestRemaining > 0f)
            {
                body.AddForce(transform.up * handling.jumpVelocityChange, ForceMode.VelocityChange);
                jumpRequestRemaining = 0f;
                jumpPresentationRemaining = 0.12f;
                grounded = false;
                // The hop only arms the drift. Which way she drifts — or whether she drifts at
                // all — is decided when the slippers touch back down, so the whole hop reads as
                // a hop and the slide starts on the landing.
                drift.TryArm(handling.CreateDriftTuning(), Mathf.Abs(forwardSpeed));
            }

            TickDrift(Mathf.Abs(forwardSpeed));

            if (!grounded)
            {
                // The drift survives a hop or a bump, so the pose holds while airborne.
                IsSkidding = drift.IsDrifting;
                return;
            }

            var brakeSlide = canDrive && WalkerHandlingMath.ShouldSkid(forwardSpeed, input.Brake,
                input.Steer, handling.skidMinimumSpeed, handling.skidMinimumBrake,
                handling.skidMinimumSteer);
            IsSkidding = brakeSlide || drift.IsDrifting || startSkidding;
            var driveInput = canDrive ? WalkerHandlingMath.DriveInput(input.Throttle, input.Brake, forwardSpeed) : 0f;

            var acceleration = driveInput >= 0f
                ? (IsBoosting ? stats.BoostAcceleration : stats.Acceleration)
                : stats.ReverseAcceleration;
            var speedLimit = driveInput >= 0f
                ? (IsBoosting ? stats.BoostMaximumSpeed : stats.MaximumSpeed)
                : stats.MaximumReverseSpeed;
            if (startSkidding && driveInput >= 0f)
            {
                acceleration *= handling.startSkidAccelerationScale;
                speedLimit *= handling.startSkidSpeedScale;
            }
            if ((drift.BoostRemaining > 0f || raceStartBoostRemaining > 0f || trackBoostRemaining > 0f) && driveInput >= 0f)
            {
                // The exit boost is worth nothing if the normal cap claws the speed straight
                // back, so it raises the ceiling for as long as it lasts.
                speedLimit = Mathf.Max(speedLimit, stats.BoostMaximumSpeed);
            }
            else if (IsOffRoad && !IsBoosting)
            {
                speedLimit *= offRoadSpeedScale;
            }
            // A reduced acceleration ceiling alone never slowed an already-fast racer.
            // Burnout wins over start, drift and track boosts, and preserves forward motion.
            var deceleration = IsOffRoad ? handling.braking : handling.boostReleaseDeceleration;
            if (heat.IsBurnedOut && heatSettings != null)
            {
                speedLimit = Mathf.Min(speedLimit, stats.MaximumSpeed * heatSettings.burnoutSpeedScale);
                deceleration = heatSettings.burnoutDeceleration;
            }
            if (itemSlowRemaining > 0f)
            {
                speedLimit = Mathf.Min(speedLimit, stats.MaximumSpeed * .62f);
                deceleration = handling.braking;
            }
            if (forwardSpeed > speedLimit && driveInput >= 0f)
                body.AddForce(-transform.forward * Mathf.Min(deceleration,
                    (forwardSpeed - speedLimit) / Time.fixedDeltaTime), ForceMode.Acceleration);
            if (Mathf.Abs(forwardSpeed) < speedLimit || Mathf.Sign(driveInput) != Mathf.Sign(forwardSpeed))
            {
                body.AddForce(transform.forward * (driveInput * acceleration), ForceMode.Acceleration);
            }

            if (canDrive && input.Brake > 0f && forwardSpeed > 0.5f)
            {
                body.AddForce(-transform.forward * (input.Brake * handling.braking), ForceMode.Acceleration);
            }
            else if (Mathf.Approximately(driveInput, 0f) && Mathf.Abs(forwardSpeed) > 0.1f
                && drift.BoostRemaining <= 0f && trackBoostRemaining <= 0f)
            {
                // The collider is frictionless so PhysX cannot cancel the drive force, so the
                // coast-down has to be applied explicitly.
                var resistance = Mathf.Min(handling.rollingResistance,
                    Mathf.Abs(forwardSpeed) / Time.fixedDeltaTime);
                body.AddForce(-transform.forward * (Mathf.Sign(forwardSpeed) * resistance),
                    ForceMode.Acceleration);
            }

            var grip = IsBoosting ? stats.LateralGrip * handling.boostGripScale : stats.LateralGrip;
            if (heatSettings != null && HeatStage == SlipperHeatStage.Critical)
                grip *= heatSettings.criticalGripScale;
            if (drift.IsDrifting) grip *= handling.driftGripScale;
            else if (brakeSlide || startSkidding) grip *= handling.skidGripScale;
            body.AddForce(-transform.right * (lateralSpeed * grip), ForceMode.Acceleration);
            body.AddForce(-transform.up * handling.downforce, ForceMode.Acceleration);

            var steeringScale = WalkerHandlingMath.SteeringScale(Mathf.Abs(forwardSpeed),
                handling.steeringFalloffSpeed, handling.topSpeedSteeringScale);
            var direction = forwardSpeed < -0.2f ? -1f : 1f;
            var steer = canDrive ? input.Steer : 0f;
            if (startSkidding)
            {
                steer = Mathf.Clamp(input.Steer * 0.25f
                    + StartSkidDirection * handling.startSkidSteerStrength, -1f, 1f);
            }
            else if (drift.IsDrifting)
            {
                // Blended in over the engage ramp rather than swapped in on the landing frame:
                // a player who turned in gently would otherwise be snapped to the drift's full
                // bias in a single physics step.
                var driftSteer = WalkerHandlingMath.DriftSteer(drift.Direction, input.Steer,
                    handling.driftSteerBias, handling.driftInwardSteerControl,
                    handling.driftCounterSteerControl, handling.driftMinimumHold);
                steer = Mathf.Lerp(input.Steer, driftSteer, drift.EngageWeight);
                // A drifted corner has to out-turn a gripped one or there is no reason to drift.
                steeringScale *= Mathf.Lerp(1f, handling.driftSteeringScale, drift.EngageWeight);
            }

            var yaw = canDrive
                ? steer * direction * handling.steeringDegreesPerSecond * steeringScale * Time.fixedDeltaTime
                : 0f;
            body.MoveRotation(body.rotation * Quaternion.Euler(0f, yaw, 0f));

            var uprightAxis = Vector3.Cross(transform.up, Vector3.up);
            body.AddTorque(uprightAxis * handling.uprightStrength - body.angularVelocity * handling.uprightDamping,
                ForceMode.Acceleration);
        }

        private void TickDrift(float speed)
        {
            var tuning = handling.CreateDriftTuning();
            drift.Tick(tuning, Time.fixedDeltaTime, canDrive && input.JumpHeld, grounded, speed,
                input.Steer);

            var impulse = drift.ConsumeBoostImpulse();
            if (impulse > 0f && !heat.IsBurnedOut)
            {
                body.AddForce(transform.forward * impulse, ForceMode.VelocityChange);
            }
        }

        private void ResolveStats()
        {
            if (handling == null)
            {
                stats = default;
                return;
            }

            var baseStats = new GrannyRacerStats(handling.acceleration,
                handling.reverseAcceleration, handling.boostAcceleration,
                handling.maximumSpeed, handling.maximumReverseSpeed,
                handling.boostMaximumSpeed, handling.lateralGrip);
            var multipliers = profile == null
                ? GrannyStatMultipliers.Balanced
                : profile.CreateMultipliers();
            stats = GrannyRacerStats.Resolve(baseStats, multipliers);
        }

        public void ResetToSpawn()
        {
            itemSlowRemaining = 0f;
            pendingItemSlow = 0f;
            itemProtectionRemaining = 2f;
            trackBoostRemaining = 0f;
            pendingTrackBoost = 0f;
            overturnedSeconds = 0f;
            body.position = spawnPosition;
            body.rotation = spawnRotation;
            body.linearVelocity = Vector3.zero;
            body.angularVelocity = Vector3.zero;
            drift.Reset();
            IsSkidding = false;
            raceStartBoostRemaining = 0f;
            raceStartSkidRemaining = 0f;
            raceStartSkidElapsed = 0f;
            pendingRaceStartImpulse = 0f;
        }

        public void SetResetPose(Vector3 position, Quaternion rotation)
        {
            spawnPosition = position;
            spawnRotation = rotation;
        }

        public void ResetForRace(Vector3 position, Quaternion rotation)
        {
            SetResetPose(position, rotation);
            heat.Reset();
            drift.Reset();
            ResetToSpawn();
        }

        private void OnCollisionEnter(Collision collision)
        {
            if (handling == null || heatSettings == null) return;
            var impact = collision.relativeVelocity.magnitude;
            if (impact < handling.collisionHeatVelocity) return;
            heat.AddCollisionHeat(heatSettings.collisionHeat, heatSettings.replacementDuration);
            wobbleRemaining = handling.wobbleDuration;
        }
    }
}
