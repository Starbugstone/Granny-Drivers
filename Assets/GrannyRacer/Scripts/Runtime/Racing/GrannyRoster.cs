using System;
using GrannyRacer.Walker;
using UnityEngine;

namespace GrannyRacer.Racing
{
    [CreateAssetMenu(menuName = "Granny Racer/Four Granny Roster")]
    public sealed class GrannyRoster : ScriptableObject
    {
        [SerializeField] private GrannyRacerProfile[] grannies = Array.Empty<GrannyRacerProfile>();
        public int Count => grannies.Length;
        public GrannyRacerProfile this[int index] => grannies[index];

        // Seat zero is always the player. Every other profile occurs exactly once.
        public static int ProfileForSeat(int selected, int seat, int count)
        {
            if (count < 1 || selected < 0 || selected >= count || seat < 0 || seat >= count)
                throw new ArgumentOutOfRangeException();
            if (seat == 0) return selected;
            return seat - 1 < selected ? seat - 1 : seat;
        }

        public bool IsValid()
        {
            if (grannies.Length != 4) return false;
            for (var i = 0; i < grannies.Length; i++)
            {
                if (grannies[i] == null || string.IsNullOrEmpty(grannies[i].CharacterId)) return false;
                for (var j = 0; j < i; j++)
                    if (grannies[i].CharacterId == grannies[j].CharacterId) return false;
            }
            return true;
        }
#if UNITY_EDITOR
        public void Configure(GrannyRacerProfile[] entries) => grannies = entries;
#endif
    }
}
