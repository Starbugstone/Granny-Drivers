using System;
using GrannyRacer.Input;
using GrannyRacer.Walker;
using UnityEngine;
using UnityEngine.SceneManagement;

namespace GrannyRacer.Racing
{
    public enum RaceState
    {
        Countdown,
        Racing,
        Finished,
        Paused,
        Selecting
    }

    [DefaultExecutionOrder(-900)]
    public sealed class RaceController : MonoBehaviour
    {
        [SerializeField] private ArcadeWalkerController[] racers = Array.Empty<ArcadeWalkerController>();
        [SerializeField] private Vector3[] startPositions = Array.Empty<Vector3>();
        [SerializeField] private Vector3[] startForwards = Array.Empty<Vector3>();
        [SerializeField] private int playerRacerIndex;
        [SerializeField] private PlayerRacerInput playerInput;
        [SerializeField, Min(2)] private int checkpointCount = 8;
        [SerializeField, Min(1)] private int lapTarget = 3;
        [SerializeField, Min(0f)] private float countdownDuration = 3f;
        [SerializeField] private TrackDefinition track;
        [SerializeField] private bool requireCharacterSelection;
        private bool selectionConfirmed;
        private float[] sectorFractions = Array.Empty<float>();
        private int[] finishPlaces = Array.Empty<int>();
        private float[] finishTimes = Array.Empty<float>();
        private int finishers;
        public RaceRoute Route { get; private set; }
        public ArcadeWalkerController[] Racers => racers;
        public int PlayerIndex => playerRacerIndex;
        public bool PlayerFinished => progressByRacer.Length > 0 && PlayerProgress.IsFinished;
        public TrackDefinition Track => track;
        public event Action RaceReset;
        public void ConfigureRosterRace(TrackDefinition route, bool selection)
        { track = route; requireCharacterSelection = selection; }
        public void ConfirmCharacterSelection()
        {
            if (State != RaceState.Selecting) return;
            selectionConfirmed = true;
            StartRace();
        }
        public int GetExpectedCheckpoint(int index) => progressByRacer[index].ExpectedCheckpoint;
        public int GetLastCheckpoint(int index) => progressByRacer[index].LastCheckpoint;
        public bool HasFinished(int index) => progressByRacer.Length > index && progressByRacer[index].IsFinished;
        public float GetFinishTime(int index) => finishTimes[index];
        public int GetPosition(int index) => RacePositionMath.GetPosition(index, progressByRacer, sectorFractions, finishPlaces);

        [Header("Race start")]
        [Tooltip("The perfect window ends as this number appears on the countdown.")]
        [SerializeField, Min(0f)] private float perfectStartEndsAt = 2f;
        [SerializeField, Min(0f)] private float perfectStartWindow = 0.75f;
        [SerializeField, Range(0.01f, 1f)] private float startThrottleThreshold = 0.5f;
        [SerializeField, Min(0f)] private float startFeedbackDuration = 1.25f;

        private RaceProgress[] progressByRacer = Array.Empty<RaceProgress>();
        private float countdownRemaining;
        private RaceState stateBeforePause;
        private Vector3 expectedTrackDirection;
        private float wrongWayTime;
        private float raceElapsed;
        private float startFeedbackRemaining;
        private readonly RaceStartModel raceStart = new RaceStartModel();
        [SerializeField] private string circuitName = "QUIET SUNDAY / ROCKET CLUB";
        private float sectorStartedAt;
        private float checkpointFeedbackRemaining;

        private ArcadeWalkerController PlayerRacer => racers[playerRacerIndex];
        private RaceProgress PlayerProgress => progressByRacer[playerRacerIndex];

        public RaceState State { get; private set; }
        public bool ExternalMenuOpen { get; set; }
        public int CurrentLap => progressByRacer.Length == 0 ? 1 : Mathf.Min(PlayerProgress.CompletedLaps + 1, lapTarget);
        public int LapTarget => lapTarget;
        public int Position => GetPosition(playerRacerIndex);
        public int RacerCount => racers.Length;
        public float CountdownRemaining => countdownRemaining;
        public bool IsWrongWay { get; private set; }
        public float FinishTime { get; private set; }
        public float ElapsedTime => raceElapsed;
        public bool IsInitialized { get; private set; }
        public RaceStartOutcome StartOutcome { get; private set; }
        public float StartFeedbackRemaining => startFeedbackRemaining;
        public string CircuitName => circuitName;
        public int NextCheckpoint => progressByRacer.Length == 0 ? 1 : PlayerProgress.ExpectedCheckpoint;
        public int CheckpointCount => checkpointCount;
        public float LastSectorTime { get; private set; }
        public float CheckpointFeedbackRemaining => checkpointFeedbackRemaining;
        public void SetCircuitName(string value) => circuitName = value;

        public void Configure(ArcadeWalkerController[] raceRacers, Vector3[] gridPositions,
            Vector3[] gridForwards, int playerIndex, PlayerRacerInput input, int checkpoints, int laps)
        {
            racers = raceRacers;
            startPositions = gridPositions;
            startForwards = gridForwards;
            playerRacerIndex = playerIndex;
            playerInput = input;
            checkpointCount = checkpoints;
            lapTarget = laps;
        }

        private void Awake()
        {
            if (track != null) Route = new RaceRoute(track.Waypoints);
            StartRace();
        }

        private void FixedUpdate()
        {
            if (Route == null || !IsInitialized || State != RaceState.Racing) return;
            for (var i = 0; i < racers.Length; i++)
                sectorFractions[i] = Route.SectorFraction(racers[i].transform.position, progressByRacer[i].LastCheckpoint);
        }

        private void Update()
        {
            var throttle = 0f;
            if (playerInput != null)
            {
                var input = playerInput.Sample();
                throttle = input.Throttle;
                if (input.Pause && State != RaceState.Selecting) TogglePause();
                if (State == RaceState.Finished && !ExternalMenuOpen && (input.BoostPressed || input.Reset))
                {
                    RestartScene();
                    return;
                }
            }

            if (State == RaceState.Countdown)
            {
                raceStart.Tick(countdownRemaining, throttle, perfectStartEndsAt,
                    perfectStartWindow, startThrottleThreshold);
                countdownRemaining -= Time.deltaTime;
                if (countdownRemaining <= 0f)
                {
                    countdownRemaining = 0f;
                    State = RaceState.Racing;
                    SetAllCanDrive(true);
                    StartOutcome = raceStart.Resolve(throttle, startThrottleThreshold);
                    PlayerRacer.ApplyRaceStart(StartOutcome);
                    startFeedbackRemaining = startFeedbackDuration;
                }
            }
            else if (State == RaceState.Racing)
            {
                if (startFeedbackRemaining > 0f) startFeedbackRemaining -= Time.deltaTime;
                raceElapsed += Time.deltaTime;
                if (checkpointFeedbackRemaining > 0f) checkpointFeedbackRemaining -= Time.deltaTime;
                var headingDot = Vector3.Dot(PlayerRacer.transform.forward, expectedTrackDirection);
                wrongWayTime = headingDot < -0.35f && PlayerRacer.Speed > 2f
                    ? wrongWayTime + Time.deltaTime
                    : 0f;
                IsWrongWay = wrongWayTime >= 1.5f;
            }
        }

        public void StartRace()
        {
            ValidateConfiguration();
            Time.timeScale = 1f;
            progressByRacer = new RaceProgress[racers.Length];
            sectorFractions = new float[racers.Length];
            finishPlaces = new int[racers.Length];
            finishTimes = new float[racers.Length];
            finishers = 0;
            for (var i = 0; i < racers.Length; i++)
            {
                progressByRacer[i] = new RaceProgress(checkpointCount, lapTarget);
                var forward = startForwards[i].sqrMagnitude > 0.001f ? startForwards[i].normalized : Vector3.forward;
                racers[i].ResetForRace(startPositions[i], Quaternion.LookRotation(forward, Vector3.up));
            }

            countdownRemaining = countdownDuration;
            raceElapsed = 0f;
            sectorStartedAt = 0f;
            LastSectorTime = 0f;
            checkpointFeedbackRemaining = 0f;
            FinishTime = 0f;
            wrongWayTime = 0f;
            IsWrongWay = false;
            StartOutcome = RaceStartOutcome.None;
            startFeedbackRemaining = 0f;
            raceStart.Reset();
            State = requireCharacterSelection && !selectionConfirmed ? RaceState.Selecting : RaceState.Countdown;
            expectedTrackDirection = startForwards[playerRacerIndex].normalized;
            SetAllCanDrive(false);
            IsInitialized = true;
            RaceReset?.Invoke();
        }

        public bool TryPassCheckpoint(int index, Transform checkpoint, ArcadeWalkerController racer, Transform safeReset = null)
        {
            if (State != RaceState.Racing) return false;
            var racerIndex = IndexOfRacer(racer);
            if (racerIndex < 0 || !progressByRacer[racerIndex].TryPassCheckpoint(index)) return false;

            racers[racerIndex].SetResetPose(safeReset == null ? checkpoint.position + Vector3.up * 0.9f : safeReset.position,
                safeReset == null ? checkpoint.rotation : safeReset.rotation);
            if (racerIndex == playerRacerIndex)
            {
                LastSectorTime = raceElapsed - sectorStartedAt;
                sectorStartedAt = raceElapsed;
                checkpointFeedbackRemaining = 1.5f;
            }
            if (progressByRacer[racerIndex].IsFinished)
            {
                finishPlaces[racerIndex] = ++finishers;
                finishTimes[racerIndex] = raceElapsed;
                racers[racerIndex].SetCanDrive(false);
                if (racerIndex == playerRacerIndex)
                {
                    FinishTime = raceElapsed;
                    State = RaceState.Finished;
                    SetAllCanDrive(false);
                }
                else if (HaveAllRacersFinished()) State = RaceState.Finished;
            }
            else if (racerIndex == playerRacerIndex)
            {
                expectedTrackDirection = checkpoint.forward;
            }

            return true;
        }

        public void TogglePause()
        {
            if (State == RaceState.Selecting || State == RaceState.Finished) return;
            if (State == RaceState.Paused)
            {
                State = stateBeforePause;
                Time.timeScale = 1f;
                SetAllCanDrive(State == RaceState.Racing);
                return;
            }

            stateBeforePause = State;
            State = RaceState.Paused;
            Time.timeScale = 0f;
            SetAllCanDrive(false);
        }

        public void RestartScene()
        {
            Time.timeScale = 1f;
            SceneManager.LoadScene(SceneManager.GetActiveScene().buildIndex);
        }

        private int IndexOfRacer(ArcadeWalkerController racer)
        {
            for (var i = 0; i < racers.Length; i++)
            {
                if (racers[i] == racer) return i;
            }

            return -1;
        }

        private void SetAllCanDrive(bool canDrive)
        {
            for (var i = 0; i < racers.Length; i++)
                racers[i].SetCanDrive(canDrive && !progressByRacer[i].IsFinished);
        }

        private bool HaveAllRacersFinished()
        {
            for (var i = 0; i < progressByRacer.Length; i++)
            {
                if (!progressByRacer[i].IsFinished) return false;
            }

            return true;
        }

        private void ValidateConfiguration()
        {
            if (racers.Length == 0 || racers.Length != startPositions.Length || racers.Length != startForwards.Length)
            {
                throw new InvalidOperationException("Race requires matching racer and spawn-grid arrays.");
            }

            if (playerRacerIndex < 0 || playerRacerIndex >= racers.Length)
            {
                throw new InvalidOperationException("Player racer index is outside the configured racer grid.");
            }
        }
    }
}
