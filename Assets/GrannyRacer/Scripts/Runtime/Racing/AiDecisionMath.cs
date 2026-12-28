using UnityEngine;

namespace GrannyRacer.Racing
{
    public static class AiDecisionMath
    {
        public static float Steering(float angleDegrees, float slipDegrees, float speed,
            float distance, float availableYaw)
        {
            var yaw = 2f * Mathf.Max(speed, 8f) * Mathf.Sin((angleDegrees - slipDegrees * .65f) * Mathf.Deg2Rad)
                / Mathf.Max(3f, distance) * Mathf.Rad2Deg;
            return Mathf.Clamp(yaw / Mathf.Max(1f, availableYaw), -1f, 1f);
        }

        public static bool Cooling(bool wasCooling, float heat, float ceiling, bool burnedOut)
        {
            if (burnedOut || heat >= ceiling) return true;
            return heat > .28f && wasCooling;
        }

        public static bool ShouldUseItem(RaceItem item, bool incomingThreat, bool pursuer,
            float straightSpeed, float cruiseSpeed, float heat, bool grounded, bool recovering,
            float heldSeconds, AiPersonality personality, bool replacementPickupAhead = false)
        {
            if (recovering || !grounded) return false;
            if (heldSeconds >= 8f && replacementPickupAhead
                && (item == RaceItem.Umbrella || item == RaceItem.WoolTrap)) return true;
            switch (item)
            {
                case RaceItem.TeaBoost:
                    return heat < personality.heatCeiling && straightSpeed > cruiseSpeed + 2f;
                case RaceItem.Umbrella:
                    return incomingThreat || (pursuer && heldSeconds > 2f && personality.defensiveness > .65f);
                case RaceItem.WoolTrap:
                    return pursuer && heldSeconds > Mathf.Lerp(1.5f, .3f, personality.aggression);
                default: return false;
            }
        }
    }
}
