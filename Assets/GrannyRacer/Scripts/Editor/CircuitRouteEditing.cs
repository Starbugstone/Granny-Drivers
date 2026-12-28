using System;
using GrannyRacer.Racing;
using UnityEngine;

namespace GrannyRacer.Editor
{
    /// <summary>Recipe edits shared by the window and scene handles. The caller owns Undo and saving.</summary>
    public static class CircuitRouteEditing
    {
        public static int InsertAfter(CircuitRecipe recipe, int index)
        {
            var points = Points(recipe, index);
            if (points.Length >= 4096) throw new ArgumentException("A circuit supports at most 4096 control points.");
            var next = points[(index + 1) % points.Length];
            var inserted = new TrackWaypoint((points[index].position + next.position) * .5f,
                (points[index].width + next.width) * .5f, false);
            inserted.position.y = 0;
            var result = new TrackWaypoint[points.Length + 1];
            Array.Copy(points, 0, result, 0, index + 1);
            result[index + 1] = inserted;
            Array.Copy(points, index + 1, result, index + 2, points.Length - index - 1);
            recipe.controlPoints = result;
            if (recipe.shortcutStartControl > index) recipe.shortcutStartControl++;
            if (recipe.shortcutEndControl > index) recipe.shortcutEndControl++;
            return index + 1;
        }

        public static void RemoveAt(CircuitRecipe recipe, int index)
        {
            var points = Points(recipe, index);
            if (index == 0) throw new ArgumentException("Point zero is the finish and cannot be deleted. Move it instead.");
            if (points.Length <= 4) throw new ArgumentException("Keep at least four route points.");
            if (recipe.drivewayShortcut && (index == recipe.shortcutStartControl || index == recipe.shortcutEndControl))
                throw new ArgumentException("This point is a shortcut mouth. Disable or move the shortcut before deleting it.");
            if (points[index].checkpoint && CountCheckpoints(points) <= 4)
                throw new ArgumentException("Keep at least four checkpoints, including the finish.");
            var result = new TrackWaypoint[points.Length - 1];
            Array.Copy(points, 0, result, 0, index);
            Array.Copy(points, index + 1, result, index, points.Length - index - 1);
            recipe.controlPoints = result;
            if (recipe.shortcutStartControl > index) recipe.shortcutStartControl--;
            if (recipe.shortcutEndControl > index) recipe.shortcutEndControl--;
            recipe.shortcutStartControl = Mathf.Min(recipe.shortcutStartControl, result.Length - 1);
            recipe.shortcutEndControl = Mathf.Min(recipe.shortcutEndControl, result.Length - 1);
        }

        public static void SetPoint(CircuitRecipe recipe, int index, Vector3 position, float width, bool checkpoint)
        {
            var points = Points(recipe, index);
            if (!CircuitLayout.Finite(position.x) || !CircuitLayout.Finite(position.y) || !CircuitLayout.Finite(position.z)
                || !CircuitLayout.Finite(width) || width < 6 || width > 18)
                throw new ArgumentException("Use finite coordinates and a road width of 6–18 m.");
            if (index == 0 && !checkpoint) throw new ArgumentException("Point zero must remain the finish checkpoint.");
            if (points[index].checkpoint && !checkpoint && CountCheckpoints(points) <= 4)
                throw new ArgumentException("Keep at least four checkpoints, including the finish.");
            if (checkpoint && recipe.drivewayShortcut && index > recipe.shortcutStartControl && index < recipe.shortcutEndControl)
                throw new ArgumentException("A checkpoint here would be skipped by the shortcut. Place it at or after the merge.");
            position.y = 0;
            points[index] = new TrackWaypoint(position, width, checkpoint);
        }

        public static int CountCheckpoints(TrackWaypoint[] points)
        {
            var count = 0;
            if (points != null)
                for (var i = 0; i < points.Length; i++) if (points[i].checkpoint) count++;
            return count;
        }

        private static TrackWaypoint[] Points(CircuitRecipe recipe, int index)
        {
            if (recipe == null || recipe.controlPoints == null || index < 0 || index >= recipe.controlPoints.Length)
                throw new ArgumentException("Select a route point first.");
            return recipe.controlPoints;
        }
    }
}
