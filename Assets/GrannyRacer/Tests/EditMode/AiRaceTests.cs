using GrannyRacer.Racing;
using NUnit.Framework;
using UnityEngine;

namespace GrannyRacer.Tests.EditMode
{
    public sealed class AiRaceTests
    {
        [Test] public void EverySelectionAssignsExactlyFourDifferentGrannies()
        {
            for (var selected = 0; selected < 4; selected++)
            {
                var seen = new bool[4];
                for (var seat = 0; seat < 4; seat++)
                {
                    var profile = GrannyRoster.ProfileForSeat(selected, seat, 4);
                    Assert.That(seen[profile], Is.False); seen[profile] = true;
                    if (seat == 0) Assert.That(profile, Is.EqualTo(selected));
                }
            }
        }

        [Test] public void FullSlotRejectsPickupWithoutReplacingHeldItem()
        {
            var inventory = new RaceItemInventory();
            Assert.That(inventory.TryCollect(RaceItem.WoolTrap), Is.True);
            Assert.That(inventory.TryCollect(RaceItem.TeaBoost), Is.False);
            Assert.That(inventory.Held, Is.EqualTo(RaceItem.WoolTrap));
            Assert.That(inventory.TryConsume(RaceItem.TeaBoost), Is.False);
            Assert.That(inventory.TryConsume(RaceItem.WoolTrap), Is.True);
            Assert.That(inventory.Held, Is.EqualTo(RaceItem.None));
            Assert.That(inventory.TryCollect(RaceItem.TeaBoost), Is.False);
            inventory.Tick(.8f);
            Assert.That(inventory.TryCollect(RaceItem.TeaBoost), Is.True);
        }

        [Test] public void ShieldBlocksOnceAndResetClearsEveryItemState()
        {
            var inventory = new RaceItemInventory();
            inventory.TryCollect(RaceItem.Umbrella); inventory.TryConsume(RaceItem.Umbrella);
            Assert.That(inventory.Held, Is.EqualTo(RaceItem.None));
            Assert.That(inventory.TryBlock(), Is.True); Assert.That(inventory.TryBlock(), Is.False);
            inventory.Tick(1); inventory.TryCollect(RaceItem.TeaBoost); inventory.Reset();
            Assert.That(inventory.Held, Is.EqualTo(RaceItem.None));
            Assert.That(inventory.Cooldown, Is.Zero); Assert.That(inventory.ShieldRemaining, Is.Zero);
        }

        [Test] public void CoolingHasHysteresisAndBurnoutAlwaysWins()
        {
            Assert.That(AiDecisionMath.Cooling(false, .81f, .8f, false), Is.True);
            Assert.That(AiDecisionMath.Cooling(true, .6f, .8f, false), Is.True);
            Assert.That(AiDecisionMath.Cooling(true, .2f, .8f, false), Is.False);
            Assert.That(AiDecisionMath.Cooling(false, 0f, .8f, true), Is.True);
        }

        [Test] public void AiSavesItemsUntilAnAppropriateOpportunity()
        {
            var ai = new AiPersonality();
            Assert.That(AiDecisionMath.ShouldUseItem(RaceItem.TeaBoost, false, false, 15, 24, .2f, true, false, 10, ai), Is.False);
            Assert.That(AiDecisionMath.ShouldUseItem(RaceItem.TeaBoost, false, false, 35, 24, .2f, true, false, 10, ai), Is.True);
            Assert.That(AiDecisionMath.ShouldUseItem(RaceItem.Umbrella, true, false, 20, 24, .2f, true, false, 10, ai), Is.True);
            Assert.That(AiDecisionMath.ShouldUseItem(RaceItem.WoolTrap, false, false, 30, 24, .2f, true, false, 10, ai), Is.False);
            Assert.That(AiDecisionMath.ShouldUseItem(RaceItem.WoolTrap, false, true, 30, 24, .2f, true, false, 10, ai), Is.True);
            Assert.That(AiDecisionMath.ShouldUseItem(RaceItem.WoolTrap, false, true, 30, 24, .2f, false, false, 10, ai), Is.False);
            Assert.That(AiDecisionMath.ShouldUseItem(RaceItem.Umbrella, false, false, 30, 24, .2f, true, false, 10, ai, true), Is.True);
            Assert.That(AiDecisionMath.ShouldUseItem(RaceItem.Umbrella, false, false, 30, 24, .2f, true, false, 1, ai, true), Is.False);
        }

        [Test] public void ArcDistanceWrapsAndSectorProgressCannotSkipGates()
        {
            var route = Square();
            Assert.That(route.Length, Is.EqualTo(80f));
            Assert.That(route.Sample(85, out _, out _), Is.EqualTo(new Vector3(0, 0, 5)));
            Assert.That(route.Project(new Vector3(2, 0, 10), out var distance), Is.EqualTo(10));
            Assert.That(distance, Is.EqualTo(2));
            Assert.That(route.SectorFraction(new Vector3(0, 0, 10), 0), Is.EqualTo(.5f).Within(.001f));
            Assert.That(route.SectorFraction(new Vector3(20, 0, 0), 0), Is.LessThan(1f));
        }

        [Test] public void BrakingPreviewSlowsBeforeTightCorner()
        {
            var route = Square();
            Assert.That(route.CornerSpeed(15, 35, 18, 23), Is.LessThan(20));
            Assert.That(AiDecisionMath.Steering(30, 0, 20, 10, 100), Is.GreaterThan(0));
            Assert.That(AiDecisionMath.Steering(-30, 0, 20, 10, 100), Is.LessThan(0));
        }

        [Test] public void PositionUsesSectorFractionAndPermanentFinishOrder()
        {
            var racers = new[] { new RaceProgress(4, 1), new RaceProgress(4, 1), new RaceProgress(4, 1) };
            var fractions = new[] { .8f, .9f, .5f }; var places = new int[3];
            Assert.That(RacePositionMath.GetPosition(0, racers, fractions, places), Is.EqualTo(2));
            places[2] = 1;
            Assert.That(RacePositionMath.GetPosition(2, racers, fractions, places), Is.EqualTo(1));
            Assert.That(RacePositionMath.GetPosition(0, racers, fractions, places), Is.EqualTo(3));
        }

        private static RaceRoute Square() => new RaceRoute(new[]
        {
            new TrackWaypoint(Vector3.zero, 8, true), new TrackWaypoint(new Vector3(0, 0, 20), 8, true),
            new TrackWaypoint(new Vector3(20, 0, 20), 8, true), new TrackWaypoint(new Vector3(20, 0, 0), 8, true)
        });
    }
}
