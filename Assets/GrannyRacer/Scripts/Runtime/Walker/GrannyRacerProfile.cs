using UnityEngine;

namespace GrannyRacer.Walker
{
    /// <summary>
    /// Selectable character data layered over the shared walker handling. Keeping character
    /// identity separate from the controller lets every granny use the same racer prefab.
    /// </summary>
    [CreateAssetMenu(menuName = "Granny Racer/Granny Racer Profile", fileName = "GrannyProfile_Balanced")]
    public sealed class GrannyRacerProfile : ScriptableObject
    {
        [SerializeField] private string displayName = "Balanced Granny";
        [SerializeField] private string characterId = "agnes";
        [SerializeField] private string speciality = "Balanced";
        [SerializeField, TextArea] private string description;
        [SerializeField] private Color colour = new Color(.5f, .15f, .3f);
        [SerializeField] private GameObject model;
        [SerializeField] private Texture2D portrait;
        [SerializeField] private int raceNumber = 7;
        [SerializeField] private GrannyRacer.Racing.AiPersonality personality = new GrannyRacer.Racing.AiPersonality();

        [Header("Driving stat multipliers")]
        [Tooltip("Forward, reverse, and boost acceleration relative to the base walker.")]
        [Range(0.5f, 1.5f)] [SerializeField] private float acceleration = 1f;

        [Tooltip("Lateral grip relative to the base walker. Lower values slide more.")]
        [Range(0.5f, 1.5f)] [SerializeField] private float adherence = 1f;

        [Tooltip("Forward, reverse, and boost speed limits relative to the base walker.")]
        [Range(0.5f, 1.5f)] [SerializeField] private float maximumSpeed = 1f;

        public string DisplayName => displayName;
        public string CharacterId => characterId;
        public string Speciality => speciality;
        public string Description => description;
        public Color Colour => colour;
        public GameObject Model => model;
        public Texture2D Portrait => portrait;
        public int RaceNumber => raceNumber;
        public GrannyRacer.Racing.AiPersonality Personality => personality;
        public float Acceleration => acceleration;
        public float Adherence => adherence;
        public float MaximumSpeed => maximumSpeed;

        public GrannyStatMultipliers CreateMultipliers()
        {
            return new GrannyStatMultipliers(acceleration, adherence, maximumSpeed);
        }

#if UNITY_EDITOR
        public void ConfigureRosterEntry(string id, string title, string role, string biography,
            Color tint, float accel, float grip, float speed, GrannyRacer.Racing.AiPersonality ai,
            GameObject visualModel)
        {
            characterId = id; displayName = title; speciality = role; description = biography;
            colour = tint; acceleration = accel; adherence = grip; maximumSpeed = speed;
            personality = ai; model = visualModel;
            raceNumber = id == "mabel" ? 12 : id == "dot" ? 23 : id == "pearl" ? 31 : 7;
        }
        public void SetModel(GameObject value) => model = value;
        public void SetPortrait(Texture2D value) => portrait = value;
        public void SetRaceNumber(int value) => raceNumber = value;
#endif
    }
}
