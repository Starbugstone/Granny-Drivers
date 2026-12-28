using System;
using UnityEngine;

namespace GrannyRacer.Racing
{
    [Serializable]
    public sealed class AiPersonality
    {
        [Range(0f, 1f)] public float aggression = .5f;
        [Range(0f, 1f)] public float riskTolerance = .5f;
        [Range(.55f, .95f)] public float heatCeiling = .8f;
        [Range(0f, 1f)] public float obstacleCaution = .6f;
        [Range(0f, 1f)] public float defensiveness = .5f;
        [Range(0f, 1f)] public float overtakeBias = .5f;
        [Range(0f, .4f)] public float errorRate = .08f;
        [Range(.1f, .5f)] public float decisionInterval = .18f;
        [Range(.85f, 1f)] public float pace = .98f;
    }
}
