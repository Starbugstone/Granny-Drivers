namespace GrannyRacer.Racing
{
    public static class RacePositionMath
    {
        public static int GetPosition(int racerIndex, RaceProgress[] progress, float[] fractions, int[] finishPlaces)
        {
            if (progress == null || racerIndex < 0 || racerIndex >= progress.Length) return 0;
            if (finishPlaces.Length > racerIndex && finishPlaces[racerIndex] > 0) return finishPlaces[racerIndex];
            var position = 1;
            var own = progress[racerIndex].OrderedProgress + fractions[racerIndex];
            for (var i = 0; i < progress.Length; i++)
            {
                if (i == racerIndex) continue;
                var other = progress[i].OrderedProgress + fractions[i];
                if (finishPlaces[i] > 0 || other > own || (other == own && i < racerIndex)) position++;
            }
            return position;
        }
        public static int GetPosition(int racerIndex, RaceProgress[] progressByRacer)
        {
            if (progressByRacer == null || racerIndex < 0 || racerIndex >= progressByRacer.Length) return 0;
            var position = 1;
            var ownProgress = progressByRacer[racerIndex].OrderedProgress;
            for (var i = 0; i < progressByRacer.Length; i++)
            {
                if (i != racerIndex && progressByRacer[i].OrderedProgress > ownProgress) position++;
            }

            return position;
        }
    }
}
