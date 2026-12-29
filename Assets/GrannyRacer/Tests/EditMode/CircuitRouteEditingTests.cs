using System;
using GrannyRacer.Editor;
using GrannyRacer.Racing;
using NUnit.Framework;
using UnityEditor;
using UnityEngine;

namespace GrannyRacer.Tests.EditMode
{
    public sealed class CircuitRouteEditingTests
    {
        private CircuitRecipe recipe;

        [SetUp]
        public void Setup()
        {
            recipe = ScriptableObject.CreateInstance<CircuitRecipe>();
            recipe.controlPoints = CircuitLayout.Square();
            recipe.controlPoints[8].checkpoint = false;
            recipe.drivewayShortcut = true;
        }

        [TearDown]
        public void Cleanup()
        {
            Undo.ClearUndo(recipe);
            UnityEngine.Object.DestroyImmediate(recipe);
        }

        [TestCase(0)]
        [TestCase(5)]
        [TestCase(7)]
        [TestCase(10)]
        [TestCase(19)]
        public void InsertionKeepsBothShortcutMouthsOnTheSamePhysicalPoints(int after)
        {
            var start = recipe.controlPoints[recipe.shortcutStartControl];
            var end = recipe.controlPoints[recipe.shortcutEndControl];
            var finish = recipe.controlPoints[0];
            var gates = CircuitRouteEditing.CountCheckpoints(recipe.controlPoints);
            var count = recipe.controlPoints.Length;
            var index = CircuitRouteEditing.InsertAfter(recipe, after);
            Assert.That(recipe.controlPoints.Length, Is.EqualTo(count + 1));
            Assert.That(recipe.controlPoints[0], Is.EqualTo(finish));
            Assert.That(recipe.controlPoints[recipe.shortcutStartControl], Is.EqualTo(start));
            Assert.That(recipe.controlPoints[recipe.shortcutEndControl], Is.EqualTo(end));
            Assert.That(recipe.controlPoints[index].checkpoint, Is.False);
            Assert.That(CircuitRouteEditing.CountCheckpoints(recipe.controlPoints), Is.EqualTo(gates));
            Assert.DoesNotThrow(() => CircuitLayout.ValidateShortcut(recipe));
        }

        [Test]
        public void InsertAtSeamThenDeleteRestoresTheEntireAuthoredRoute()
        {
            var original = (TrackWaypoint[])recipe.controlPoints.Clone();
            var index = CircuitRouteEditing.InsertAfter(recipe, original.Length - 1);
            Assert.That(recipe.controlPoints[index].position,
                Is.EqualTo((original[original.Length - 1].position + original[0].position) * .5f));
            CircuitRouteEditing.RemoveAt(recipe, index);
            CollectionAssert.AreEqual(original, recipe.controlPoints);
            Assert.DoesNotThrow(() => CircuitLayout.Bake(recipe));
        }

        [TestCase(1)]
        [TestCase(7)]
        [TestCase(19)]
        public void DeletionKeepsShortcutMouthsOnTheSamePhysicalPoints(int index)
        {
            var start = recipe.controlPoints[recipe.shortcutStartControl];
            var end = recipe.controlPoints[recipe.shortcutEndControl];
            CircuitRouteEditing.RemoveAt(recipe, index);
            Assert.That(recipe.controlPoints[recipe.shortcutStartControl], Is.EqualTo(start));
            Assert.That(recipe.controlPoints[recipe.shortcutEndControl], Is.EqualTo(end));
            Assert.DoesNotThrow(() => CircuitLayout.ValidateShortcut(recipe));
        }

        [TestCase(0)]
        [TestCase(5)]
        [TestCase(10)]
        public void ProtectedPointDeletionLeavesRecipeUnchanged(int index)
        {
            var before = EditorJsonUtility.ToJson(recipe);
            Assert.Throws<ArgumentException>(() => CircuitRouteEditing.RemoveAt(recipe, index));
            Assert.That(EditorJsonUtility.ToJson(recipe), Is.EqualTo(before));
        }

        [Test]
        public void CheckpointInsideShortcutAndMissingFinishAreRejectedWithoutMutation()
        {
            var before = EditorJsonUtility.ToJson(recipe);
            Assert.Throws<ArgumentException>(() => CircuitRouteEditing.SetPoint(recipe, 8, recipe.controlPoints[8].position, 12, true));
            Assert.Throws<ArgumentException>(() => CircuitRouteEditing.SetPoint(recipe, 0, Vector3.zero, 12, false));
            Assert.That(EditorJsonUtility.ToJson(recipe), Is.EqualTo(before));
        }

        [Test]
        public void LastFourCheckpointsCannotBeRemovedOrDisabled()
        {
            recipe.drivewayShortcut = false;
            for (var i = 0; i < recipe.controlPoints.Length; i++) recipe.controlPoints[i].checkpoint = i < 4;
            Assert.Throws<ArgumentException>(() => CircuitRouteEditing.RemoveAt(recipe, 2));
            Assert.Throws<ArgumentException>(() => CircuitRouteEditing.SetPoint(recipe, 2, Vector3.zero, 12, false));
            Assert.That(CircuitRouteEditing.CountCheckpoints(recipe.controlPoints), Is.EqualTo(4));
        }

        [Test]
        public void PositionEditsStayPlanarAndPreserveOtherRoutePoints()
        {
            var neighbour = recipe.controlPoints[2];
            CircuitRouteEditing.SetPoint(recipe, 1, new Vector3(80, 9, -100), 15, false);
            Assert.That(recipe.controlPoints[1].position, Is.EqualTo(new Vector3(80, 0, -100)));
            Assert.That(recipe.controlPoints[1].width, Is.EqualTo(15));
            Assert.That(recipe.controlPoints[2], Is.EqualTo(neighbour));
        }

        [TestCase(float.NaN)]
        [TestCase(float.PositiveInfinity)]
        [TestCase(5)]
        [TestCase(19)]
        public void InvalidPointEditsLeaveRecipeUnchanged(float width)
        {
            var before = EditorJsonUtility.ToJson(recipe);
            Assert.Throws<ArgumentException>(() => CircuitRouteEditing.SetPoint(recipe, 1, Vector3.zero, width, false));
            Assert.That(EditorJsonUtility.ToJson(recipe), Is.EqualTo(before));
        }

        [Test]
        public void UndoRedoRestoresTopologyAndShortcutReferencesTogether()
        {
            var before = EditorJsonUtility.ToJson(recipe);
            Undo.RecordObject(recipe, "Insert circuit point");
            CircuitRouteEditing.InsertAfter(recipe, 1);
            Undo.FlushUndoRecordObjects();
            var after = EditorJsonUtility.ToJson(recipe);
            Assert.That(after, Is.Not.EqualTo(before));
            Undo.PerformUndo();
            Assert.That(EditorJsonUtility.ToJson(recipe), Is.EqualTo(before));
            Undo.PerformRedo();
            Assert.That(EditorJsonUtility.ToJson(recipe), Is.EqualTo(after));
        }

        [TestCase(false)]
        [TestCase(true)]
        public void NeighborhoodTemplatesAreValidWithTheInstalledDefaultPalette(bool school)
        {
            recipe.controlPoints = CircuitLayout.Neighborhood(school);
            recipe.drivewayShortcut = false;
            recipe.palette = CircuitSceneBuilder.DefaultPalette();
            var points = CircuitLayout.Bake(recipe);
            Assert.That(CircuitRouteEditing.CountCheckpoints(points), Is.GreaterThanOrEqualTo(4));
            Assert.DoesNotThrow(() => CircuitSceneBuilder.ValidateAssets(recipe, points));
        }

        [Test]
        public void UnsavedRecipeCannotModifyGeneratedAssetsOrBuildSettings()
        {
            var before = EditorBuildSettings.scenes;
            var exception = Assert.Throws<ArgumentException>(() => CircuitSceneBuilder.Build(recipe, CircuitSceneBuilder.DefaultScenePath));
            Assert.That(exception.Message, Is.EqualTo("Save the recipe as a project asset before building."));
            var after = EditorBuildSettings.scenes;
            Assert.That(after.Length, Is.EqualTo(before.Length));
            for (var i = 0; i < before.Length; i++)
            {
                Assert.That(after[i].path, Is.EqualTo(before[i].path));
                Assert.That(after[i].enabled, Is.EqualTo(before[i].enabled));
            }
        }
    }
}
