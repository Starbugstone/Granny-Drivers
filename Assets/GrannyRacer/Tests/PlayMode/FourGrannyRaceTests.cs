using System.Collections;
using GrannyRacer.Input;
using GrannyRacer.Racing;
using GrannyRacer.Walker;
using NUnit.Framework;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;
using UnityEngine.SceneManagement;
using UnityEngine.TestTools;

namespace GrannyRacer.Tests.PlayMode
{
    public sealed class FourGrannyRaceTests
    {
        private RaceController race;
        private GrannyRaceSession session;
        private Gamepad pad;
        [UnitySetUp] public IEnumerator Load()
        {
            Time.timeScale = 1;
            yield return SceneManager.LoadSceneAsync("Circuit_SuburbSquare");
            yield return null;
            race = Object.FindAnyObjectByType<RaceController>();
            session = race.GetComponent<GrannyRaceSession>();
        }
        [UnityTearDown] public IEnumerator Cleanup()
        {
            Time.timeScale = 1;
            if (pad != null) InputSystem.RemoveDevice(pad);
            yield return null;
        }

        [UnityTest] public IEnumerator SelectionReservesTheChosenGrannyAndEveryModelKeepsFacialAnimation()
        {
            Assert.That(race.State, Is.EqualTo(RaceState.Selecting));
            Assert.That(race.RacerCount, Is.EqualTo(4));
            for (var selected = 0; selected < 4; selected++)
            {
                session.ApplySelection(selected);
                Assert.That(race.Racers[0].Profile, Is.SameAs(session.Roster[selected]));
                for (var seat = 0; seat < 4; seat++)
                {
                    var walker = race.Racers[seat];
                    for (var other = 0; other < seat; other++) Assert.That(walker.Profile, Is.Not.SameAs(race.Racers[other].Profile));
                    Assert.That(walker.CanDrive, Is.False);
                    var animator = walker.GetComponentInChildren<Animator>();
                    var face = animator.transform.Find("CHR_Granny_Face").GetComponent<SkinnedMeshRenderer>();
                    animator.Play("Base Layer.Boost", 0, .5f); animator.Update(0);
                    Assert.That(face.GetBlendShapeWeight(face.sharedMesh.GetBlendShapeIndex("Delighted")), Is.GreaterThan(80));
                    Assert.That(face.bounds.size.magnitude, Is.InRange(.1f, 2f));
                }
            }
            yield return null;
        }

        [UnityTest] public IEnumerator ControllerSelectsAndStartsWithoutMouse()
        {
            session.ApplySelection(0);
            pad = InputSystem.AddDevice<Gamepad>();
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.DpadRight));
            yield return null; yield return null;
            Assert.That(session.SelectedIndex, Is.EqualTo(1));
            InputSystem.QueueStateEvent(pad, new GamepadState()); yield return null;
            InputSystem.QueueStateEvent(pad, new GamepadState().WithButton(GamepadButton.South));
            yield return null; yield return null;
            Assert.That(race.State, Is.EqualTo(RaceState.Countdown));
        }

        [UnityTest] public IEnumerator ThreeAiRacersCompleteAnOrderedLapAndUseCollectedItems() => DriveAiLap("Circuit_SuburbSquare");
        [UnityTest] public IEnumerator AiNavigatesMapleGardens() => DriveAiLap("Circuit_MapleGardens");
        [UnityTest] public IEnumerator AiNavigatesSchoolRun() => DriveAiLap("Circuit_SchoolRun");

        private IEnumerator DriveAiLap(string sceneName)
        {
            if (SceneManager.GetActiveScene().name != sceneName)
            {
                yield return SceneManager.LoadSceneAsync(sceneName); yield return null;
                race = Object.FindAnyObjectByType<RaceController>(); session = race.GetComponent<GrannyRaceSession>();
            }
            session.ApplySelection(0); race.ConfirmCharacterSelection();
            Time.timeScale = 4;
            while (race.State == RaceState.Countdown) yield return null;
            var completed = new bool[4]; var deadline = Time.time + 150;
            var last = new int[4]; var passed = new int[4];
            var brains = new AiRacerInput[4];
            for (var i = 1; i < 4; i++) brains[i] = race.Racers[i].GetComponent<AiRacerInput>();
            while (Time.time < deadline && !(completed[1] && completed[2] && completed[3]))
            {
                for (var i = 1; i < 4; i++)
                {
                    var checkpoint = race.GetLastCheckpoint(i);
                    if (checkpoint != last[i]) { passed[i]++; last[i] = checkpoint; }
                    if (passed[i] >= race.CheckpointCount) completed[i] = true;
                    Assert.That(race.Racers[i].transform.position.y, Is.GreaterThan(-1f));
                }
                yield return null;
            }
            for (var i = 1; i < 4; i++)
            {
                Debug.Log($"[AI LAP] {sceneName} {race.Racers[i].Profile.DisplayName}: gates={passed[i]} resets={brains[i].Recoveries} state={brains[i].DrivingState} target={brains[i].TargetSpeed} speed={race.Racers[i].Speed} road={brains[i].RoadDistance} pos={race.Racers[i].transform.position} next={race.GetExpectedCheckpoint(i)} reason={brains[i].RecoveryReason}");
                Assert.That(completed[i], Is.True, $"AI seat {i} failed to complete all ordered gates on {sceneName}.");
                Assert.That(brains[i].Recoveries, Is.LessThanOrEqualTo(3), "AI should not rely on repeated recovery to race.");
            }
            var items = race.GetComponent<RaceItemSystem>();
            Debug.Log($"[AI ITEMS] pickups={items.PickupsCollected} uses={items.ItemsUsed} hits={items.TrapHits}");
            Assert.That(items.PickupsCollected, Is.GreaterThan(0));
            Assert.That(items.ItemsUsed, Is.GreaterThan(0));
        }

        [UnityTest] public IEnumerator ItemsCannotBeUsedBeforeGoAndRestartClearsInventory()
        {
            var items = race.GetComponent<RaceItemSystem>();
            items.Inventory(0).TryCollect(RaceItem.Umbrella);
            Assert.That(items.TryUse(0), Is.False);
            race.ConfirmCharacterSelection();
            Assert.That(items.Inventory(0).Held, Is.EqualTo(RaceItem.None));
            while (race.State == RaceState.Countdown) yield return null;
            yield return new WaitForFixedUpdate();
            items.Inventory(0).TryCollect(RaceItem.Umbrella);
            Assert.That(items.TryUse(0), Is.True);
            Assert.That(items.Inventory(0).Held, Is.EqualTo(RaceItem.None));
            Assert.That(items.Inventory(0).ShieldRemaining, Is.GreaterThan(0));
            race.TogglePause(); var shield = items.Inventory(0).ShieldRemaining;
            yield return new WaitForSecondsRealtime(.2f);
            Assert.That(items.Inventory(0).ShieldRemaining, Is.EqualTo(shield));
            race.TogglePause(); race.StartRace();
            Assert.That(items.Inventory(0).ShieldRemaining, Is.Zero);
        }

        [UnityTest] public IEnumerator FinishedOpponentStaysStoppedAfterPause()
        {
            race.ConfirmCharacterSelection();
            while (race.State == RaceState.Countdown) yield return null;
            var gates = new RaceCheckpoint[race.CheckpointCount];
            foreach (var gate in Object.FindObjectsByType<RaceCheckpoint>()) gates[gate.Index] = gate;
            var opponent = race.Racers[1];
            for (var lap = 0; lap < race.LapTarget; lap++)
            {
                for (var i = 1; i < gates.Length; i++) race.TryPassCheckpoint(i, gates[i].transform, opponent);
                race.TryPassCheckpoint(0, gates[0].transform, opponent);
            }
            Assert.That(race.GetPosition(1), Is.EqualTo(1));
            race.TogglePause(); race.TogglePause();
            Assert.That(opponent.CanDrive, Is.False);
            for (var lap = 0; lap < race.LapTarget; lap++)
            {
                for (var i = 1; i < gates.Length; i++) race.TryPassCheckpoint(i, gates[i].transform, race.Racers[0]);
                race.TryPassCheckpoint(0, gates[0].transform, race.Racers[0]);
            }
            Assert.That(race.State, Is.EqualTo(RaceState.Finished));
            var trailingPlace = race.GetPosition(2);
            race.Racers[2].GetComponent<Rigidbody>().position = race.Route.Sample(10, out _, out _) + Vector3.up;
            race.Racers[3].GetComponent<Rigidbody>().position = race.Route.Sample(30, out _, out _) + Vector3.up;
            yield return new WaitForFixedUpdate(); yield return new WaitForFixedUpdate();
            Assert.That(race.GetPosition(2), Is.EqualTo(trailingPlace), "Results must not reorder while trailing racers coast after the player's finish.");
        }

        [UnityTest] public IEnumerator WoolHitsAnUnshieldedRacerButUmbrellaBlocksTheNextTrap()
        {
            race.ConfirmCharacterSelection();
            while (race.State == RaceState.Countdown) yield return null;
            for (var i = 1; i < 4; i++)
            {
                race.Racers[i].GetComponent<AiRacerInput>().enabled = false;
                race.Racers[i].SetInputSource(null);
            }
            var items = race.GetComponent<RaceItemSystem>();
            var owner = race.Racers[0]; var victim = race.Racers[1];
            var centre = race.Route.Sample(35, out var forward, out _);
            var ownerBody = owner.GetComponent<Rigidbody>(); var victimBody = victim.GetComponent<Rigidbody>();
            ownerBody.position = centre + Vector3.up * .7f; ownerBody.rotation = Quaternion.LookRotation(forward);
            ownerBody.linearVelocity = Vector3.zero;
            victimBody.position = centre - forward * 5f + Vector3.up * .7f;
            victimBody.rotation = ownerBody.rotation; victimBody.linearVelocity = Vector3.zero;
            yield return new WaitForSeconds(.2f);
            Assert.That(items.Inventory(0).TryCollect(RaceItem.WoolTrap), Is.True);
            Assert.That(items.TryUse(0), Is.True);
            victimBody.position = ownerBody.position - forward * 2.6f;
            yield return new WaitForSeconds(.75f);
            Assert.That(victim.ItemSlowRemaining, Is.GreaterThan(0));
            yield return new WaitForSeconds(3f);
            Assert.That(items.Inventory(1).TryCollect(RaceItem.Umbrella), Is.True);
            Assert.That(items.TryUse(1), Is.True);
            Assert.That(items.Inventory(0).TryCollect(RaceItem.WoolTrap), Is.True);
            Assert.That(items.TryUse(0), Is.True);
            victimBody.position = ownerBody.position - forward * 2.6f;
            yield return new WaitForSeconds(.75f);
            Assert.That(items.Inventory(1).ShieldRemaining, Is.Zero, "The shield must be consumed by one actual trap contact.");
            Assert.That(victim.ItemSlowRemaining, Is.Zero);
        }

        [UnityTest] public IEnumerator BlockedAiRecoversWithoutGrantingCheckpointProgress()
        {
            race.ConfirmCharacterSelection();
            while (race.State == RaceState.Countdown) yield return null;
            var ai = race.Racers[1].GetComponent<AiRacerInput>();
            var body = race.Racers[1].GetComponent<Rigidbody>();
            var previous = body.constraints; body.constraints = RigidbodyConstraints.FreezeAll;
            yield return new WaitForSeconds(6f);
            body.constraints = previous;
            Assert.That(ai.Recoveries, Is.GreaterThan(0));
            Assert.That(race.GetExpectedCheckpoint(1), Is.EqualTo(1));
            Assert.That(race.Racers[1].ItemProtectionRemaining, Is.GreaterThan(0));
        }
    }
}
