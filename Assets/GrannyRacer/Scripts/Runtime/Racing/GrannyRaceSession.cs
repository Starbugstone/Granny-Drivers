using GrannyRacer.Walker;
using UnityEngine;
using UnityEngine.InputSystem;

namespace GrannyRacer.Racing
{
    public sealed class GrannyRaceSession : MonoBehaviour
    {
        [SerializeField] private RaceController race;
        [SerializeField] private GrannyRoster roster;
        private GrannyAppearance[] appearances;
        private TextMesh[] names;
        private AiRacerInput[] brains;
        private RaceItemSystem items;
        private Transform cameraTransform;
        private int selected;
        private static string rememberedCharacter = "agnes";
        private bool debugVisible;
        private GUIStyle titleStyle, bodyStyle, smallStyle, buttonStyle;
        public int SelectedIndex => selected;
        public GrannyRoster Roster => roster;
        public void Configure(RaceController controller, GrannyRoster cast) { race = controller; roster = cast; }

        private void Start()
        {
            if (roster == null || !roster.IsValid() || race.RacerCount != roster.Count)
                throw new System.InvalidOperationException("A roster race requires four unique granny profiles and four racer seats.");
            appearances = new GrannyAppearance[4]; names = new TextMesh[4]; brains = new AiRacerInput[4];
            items = GetComponent<RaceItemSystem>();
            var camera = UnityEngine.Camera.main; cameraTransform = camera == null ? null : camera.transform;
            for (var i = 0; i < 4; i++)
            {
                appearances[i] = race.Racers[i].GetComponent<GrannyAppearance>();
                brains[i] = race.Racers[i].GetComponent<AiRacerInput>();
                var obj = new GameObject("Granny name"); obj.transform.SetParent(race.Racers[i].transform, false);
                obj.transform.localPosition = new Vector3(0, 1.8f, 0);
                names[i] = obj.AddComponent<TextMesh>(); names[i].anchor = TextAnchor.MiddleCenter;
                names[i].fontSize = 48; names[i].characterSize = .035f;
            }
            for (var i = 0; i < roster.Count; i++) if (roster[i].CharacterId == rememberedCharacter) selected = i;
            ApplySelection(selected);
        }

        public void ApplySelection(int index)
        {
            if (race.State != RaceState.Selecting || index < 0 || index >= roster.Count) return;
            selected = index;
            rememberedCharacter = roster[index].CharacterId;
            for (var seat = 0; seat < race.RacerCount; seat++)
            {
                var profile = roster[GrannyRoster.ProfileForSeat(selected, seat, roster.Count)];
                race.Racers[seat].ApplyProfile(profile);
                appearances[seat]?.Apply(profile);
                names[seat].text = profile.DisplayName; names[seat].color = profile.Colour;
            }
        }

        private void Update()
        {
            var keyboard = Keyboard.current; var pad = Gamepad.current;
            if (keyboard != null && keyboard.f2Key.wasPressedThisFrame) debugVisible = !debugVisible;
            if (race.State != RaceState.Selecting) return;
            var delta = 0;
            if ((keyboard != null && (keyboard.rightArrowKey.wasPressedThisFrame || keyboard.dKey.wasPressedThisFrame))
                || (pad != null && pad.dpad.right.wasPressedThisFrame)) delta++;
            if ((keyboard != null && (keyboard.leftArrowKey.wasPressedThisFrame || keyboard.aKey.wasPressedThisFrame))
                || (pad != null && pad.dpad.left.wasPressedThisFrame)) delta--;
            if (delta != 0) ApplySelection((selected + delta + roster.Count) % roster.Count);
            if ((keyboard != null && keyboard.enterKey.wasPressedThisFrame) || (pad != null && pad.buttonSouth.wasPressedThisFrame))
                race.ConfirmCharacterSelection();
        }

        private void LateUpdate()
        {
            if (cameraTransform == null || names == null) return;
            for (var i = 0; i < names.Length; i++) names[i].transform.rotation = cameraTransform.rotation;
        }

        private void Styles()
        {
            if (titleStyle != null) return;
            titleStyle = new GUIStyle(GUI.skin.label) { fontSize = 28, fontStyle = FontStyle.Bold, wordWrap = true };
            bodyStyle = new GUIStyle(GUI.skin.label) { fontSize = 18, wordWrap = true };
            smallStyle = new GUIStyle(bodyStyle) { fontSize = 14 };
            buttonStyle = new GUIStyle(GUI.skin.button) { fontSize = 18, fontStyle = FontStyle.Bold, wordWrap = true };
            titleStyle.normal.textColor = bodyStyle.normal.textColor = smallStyle.normal.textColor = new Color(.97f, .93f, .82f);
        }

        private void OnGUI()
        {
            if (roster == null || race == null || names == null) return;
            Styles();
            var old = GUI.matrix;
            var scale = Mathf.Min(Screen.width / 1280f, Screen.height / 720f);
            GUI.matrix = Matrix4x4.TRS(new Vector3((Screen.width - 1280f * scale) * .5f,
                (Screen.height - 720f * scale) * .5f, 0), Quaternion.identity, Vector3.one * scale);
            if (race.State == RaceState.Selecting) DrawSelection();
            else
            {
                DrawItem();
                if (race.State == RaceState.Finished) DrawResults();
                else if (debugVisible) DrawDebug();
            }
            GUI.matrix = old;
        }

        private void DrawSelection()
        {
            Box(new Rect(30, 35, 1220, 645), new Color(.035f, .075f, .1f, .97f));
            GUI.Label(new Rect(60, 58, 1150, 46), "CHOOSE YOUR GRANNY", titleStyle);
            GUI.Label(new Rect(60, 106, 1150, 34), "Four grannies. One cup to win. The other three will race you.", bodyStyle);
            for (var i = 0; i < roster.Count; i++)
            {
                var profile = roster[i]; var x = 60 + i * 295;
                Box(new Rect(x, 155, 275, 373), i == selected ? new Color(.08f, .3f, .3f) : new Color(.075f, .13f, .16f));
                Box(new Rect(x, 165, 275, 7), profile.Colour);
                GUI.Label(new Rect(x + 16, 181, 245, 74), profile.DisplayName, titleStyle);
                if (profile.Portrait != null) GUI.DrawTexture(new Rect(x + 16, 250, 243, 155), profile.Portrait, ScaleMode.ScaleToFit);
                GUI.Label(new Rect(x + 16, 410, 245, 30), $"#{profile.RaceNumber:00}  {profile.Speciality}", bodyStyle);
                GUI.Label(new Rect(x + 16, 450, 245, 74), $"ACCELERATION  {profile.Acceleration:0.00}×\nGRIP                     {profile.Adherence:0.00}×\nTOP SPEED          {profile.MaximumSpeed:0.00}×", smallStyle);
                if (GUI.Button(new Rect(x, 535, 275, 42), selected == i ? "SELECTED" : "Choose granny", buttonStyle)) ApplySelection(i);
            }
            GUI.Label(new Rect(60, 590, 715, 30), roster[selected].Description, smallStyle);
            GUI.Label(new Rect(60, 627, 715, 36), "← / → or D-pad to choose   •   Enter / A to race", bodyStyle);
            if (GUI.Button(new Rect(835, 592, 380, 58), "RACE AS " + roster[selected].DisplayName, buttonStyle)) race.ConfirmCharacterSelection();
        }

        private void DrawItem()
        {
            if (items == null) return;
            var inventory = items.Inventory(race.PlayerIndex);
            Box(new Rect(420, 24, 440, 82), new Color(.035f, .075f, .1f, .92f));
            var label = inventory.Held == RaceItem.None ? "ITEM SLOT EMPTY" : inventory.Held == RaceItem.TeaBoost ? "TEA BOOST"
                : inventory.Held == RaceItem.Umbrella ? "UMBRELLA SHIELD" : "WOOL TRAP";
            GUI.Label(new Rect(438, 31, 405, 34), label, titleStyle);
            GUI.Label(new Rect(438, 71, 405, 28), items.FeedbackRemaining > 0 ? items.LastFeedback
                : inventory.Held == RaceItem.None ? "Collect a gold box" : "F / LB to use  •  one item slot", smallStyle);
            if (inventory.ShieldRemaining > 0)
                GUI.Label(new Rect(450, 111, 400, 30), $"UMBRELLA  {inventory.ShieldRemaining:0.0}s", bodyStyle);
        }

        private void DrawResults()
        {
            Box(new Rect(24, 185, 342, 330), new Color(.035f, .075f, .1f, .95f));
            GUI.Label(new Rect(42, 204, 310, 38), "RACE ORDER", titleStyle);
            for (var place = 1; place <= race.RacerCount; place++)
                for (var seat = 0; seat < race.RacerCount; seat++)
                {
                    if (race.GetPosition(seat) != place) continue;
                    GUI.Label(new Rect(42, 255 + (place - 1) * 57, 308, 54), $"{place}. {race.Racers[seat].Profile.DisplayName}\n"
                        + (race.HasFinished(seat) ? $"{race.GetFinishTime(seat):0.00}s" : "Still on course at your finish"), smallStyle);
                }
        }

        private void DrawDebug()
        {
            Box(new Rect(24, 185, 354, 335), new Color(.035f, .075f, .1f, .93f));
            GUI.Label(new Rect(40, 197, 322, 32), "AI TELEMETRY / F2", bodyStyle);
            for (var i = 1; i < brains.Length; i++)
            {
                var ai = brains[i]; if (ai == null) continue;
                GUI.Label(new Rect(40, 235 + (i - 1) * 88, 322, 85), $"{race.Racers[i].Profile.DisplayName}: {ai.DrivingState}\n"
                    + $"Target {ai.TargetSpeed:0.0} m/s  Heat {race.Racers[i].Heat:P0}  Lane {ai.LaneOffset:0.0}\n"
                    + $"Stuck {ai.StuckSeconds:0.0}s  Resets {ai.Recoveries}  Item target {ai.ItemTarget}", smallStyle);
            }
        }
        private static void Box(Rect rect, Color colour)
        { var old = GUI.color; GUI.color = colour; GUI.DrawTexture(rect, Texture2D.whiteTexture); GUI.color = old; }
    }
}
