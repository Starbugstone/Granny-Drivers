using UnityEngine;

namespace GrannyRacer.Racing
{
    public enum RaceItem { None, TeaBoost, Umbrella, WoolTrap }

    /// <summary>One held item. Active effects do not create a second inventory slot.</summary>
    public sealed class RaceItemInventory
    {
        public RaceItem Held { get; private set; }
        public float HeldSeconds { get; private set; }
        public float Cooldown { get; private set; }
        public float ShieldRemaining { get; private set; }

        public bool TryCollect(RaceItem item)
        {
            if (item == RaceItem.None || Held != RaceItem.None || Cooldown > 0f) return false;
            Held = item; HeldSeconds = 0f;
            return true;
        }

        public bool TryConsume(RaceItem expected)
        {
            if (expected == RaceItem.None || Held != expected || Cooldown > 0f) return false;
            Held = RaceItem.None; HeldSeconds = 0f; Cooldown = .75f;
            if (expected == RaceItem.Umbrella) ShieldRemaining = 4f;
            return true;
        }

        public bool TryBlock()
        {
            if (ShieldRemaining <= 0f) return false;
            ShieldRemaining = 0f;
            return true;
        }

        public void Tick(float deltaTime)
        {
            if (deltaTime <= 0f) return;
            if (Held != RaceItem.None) HeldSeconds += deltaTime;
            Cooldown = Mathf.Max(0f, Cooldown - deltaTime);
            ShieldRemaining = Mathf.Max(0f, ShieldRemaining - deltaTime);
        }

        public void Reset()
        {
            Held = RaceItem.None; HeldSeconds = 0f; Cooldown = 0f; ShieldRemaining = 0f;
        }
    }
}
