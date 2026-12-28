using System;
using System.IO;
using GrannyRacer.Input;
using GrannyRacer.Racing;
using GrannyRacer.Walker;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using Object = UnityEngine.Object;

namespace GrannyRacer.Editor
{
    public static class GrannyRosterInstaller
    {
        public const string RosterPath = "Assets/GrannyRacer/Settings/Roster/FourGrannies.asset";
        private const string Folder = "Assets/GrannyRacer/Settings/Roster";
        private const string BaseModel = "Assets/GrannyRacer/Art/Imported/Models/Granny/Granny_Walker.fbx";

        [MenuItem("Granny Racer/Roster/Install Four Granny Race")]
        public static void Install()
        {
            if (!Application.isBatchMode && !EditorSceneManager.SaveCurrentModifiedScenesIfUserWantsTo()) return;
            CreateRoster();
            foreach (var destination in NeighborhoodTourBuilder.Destinations())
            {
                var scene = EditorSceneManager.OpenScene(destination.scenePath);
                var race = Object.FindAnyObjectByType<RaceController>();
                var road = GameObject.Find("Generated Road");
                if (race == null || road == null) throw new InvalidDataException("Circuit is missing race or generated road: " + destination.scenePath);
                var meshPath = AssetDatabase.GetAssetPath(road.GetComponent<MeshFilter>().sharedMesh);
                var track = AssetDatabase.LoadAssetAtPath<TrackDefinition>(Path.GetDirectoryName(meshPath).Replace('\\', '/') + "/Track.asset");
                if (track == null) throw new InvalidDataException("Generated track definition missing for " + destination.scenePath);
                ConfigureScene(race, track);
                EditorSceneManager.MarkSceneDirty(scene);
                if (!EditorSceneManager.SaveScene(scene)) throw new IOException("Could not save roster race: " + scene.path);
            }
            AssetDatabase.SaveAssets();
            Debug.Log("[GrannyRacer] Four-granny roster installed in all three tour circuits. Human playtest pending.");
        }

        public static GrannyRoster CreateRoster()
        {
            Directory.CreateDirectory(Folder); AssetDatabase.Refresh();
            var roster = AssetDatabase.LoadAssetAtPath<GrannyRoster>(RosterPath);
            if (roster != null) return roster;
            var entries = new GrannyRacerProfile[4];
            entries[0] = Profile("agnes", "Agnes ‘All-Rounder’", "BALANCED", "Steady hands. Strong tea. Ready for anything.",
                new Color(.9f, .4f, .6f), 1f, 1f, 1f, new AiPersonality());
            entries[1] = Profile("mabel", "Mabel ‘Leadfoot’", "TOP SPEED", "Lives for the straight. Brakes for very little.",
                new Color(1f, .4f, .2f), .92f, .92f, 1.12f,
                new AiPersonality { aggression = .85f, riskTolerance = .9f, heatCeiling = .92f,
                    obstacleCaution = .35f, defensiveness = .25f, overtakeBias = .95f, errorRate = .14f, decisionInterval = .22f });
            entries[2] = Profile("dot", "Dot ‘Quickstep’", "ACCELERATION", "First off the line. First in the biscuit queue.",
                new Color(.15f, .85f, .7f), 1.15f, 1.02f, .93f,
                new AiPersonality { aggression = .65f, riskTolerance = .6f, heatCeiling = .83f,
                    obstacleCaution = .6f, defensiveness = .45f, overtakeBias = .85f, errorRate = .07f, decisionInterval = .14f });
            entries[3] = Profile("pearl", "Pearl ‘Railgrip’", "HANDLING", "An immaculate line. An unforgiving umbrella.",
                new Color(.75f, .55f, 1f), .94f, 1.16f, .96f,
                new AiPersonality { aggression = .3f, riskTolerance = .35f, heatCeiling = .73f,
                    obstacleCaution = .9f, defensiveness = .95f, overtakeBias = .3f, errorRate = .03f, decisionInterval = .16f });
            roster = ScriptableObject.CreateInstance<GrannyRoster>(); roster.Configure(entries);
            AssetDatabase.CreateAsset(roster, RosterPath); AssetDatabase.SaveAssets(); return roster;
        }

        private static GrannyRacerProfile Profile(string id, string name, string speciality, string description,
            Color colour, float acceleration, float grip, float speed, AiPersonality personality)
        {
            var path = Folder + "/Granny_" + id + ".asset";
            var profile = AssetDatabase.LoadAssetAtPath<GrannyRacerProfile>(path);
            if (profile != null) return profile;
            profile = ScriptableObject.CreateInstance<GrannyRacerProfile>();
            profile.ConfigureRosterEntry(id, name, speciality, description, colour, acceleration, grip, speed,
                personality, AssetDatabase.LoadAssetAtPath<GameObject>(BaseModel));
            AssetDatabase.CreateAsset(profile, path); return profile;
        }

        public static void ConfigureScene(RaceController race, TrackDefinition track)
        {
            var roster = CreateRoster();
            var player = race.Racers[0];
            var racers = new ArcadeWalkerController[4]; racers[0] = player;
            for (var i = 1; i < racers.Length; i++)
            {
                if (race.RacerCount == 4) racers[i] = race.Racers[i];
                else
                {
                    racers[i] = Object.Instantiate(player, player.transform.parent);
                    racers[i].name = "AI Granny " + i;
                    CloneSkidMarks(racers[i], i);
                }
                var input = racers[i].GetComponent<PlayerRacerInput>(); if (input != null) input.enabled = false;
                var audio = racers[i].GetComponent<ArcadeAudioPresentation>(); if (audio != null) audio.enabled = false;
                var voice = racers[i].GetComponent<GrannyRacer.Audio.GrannyVoice>(); if (voice != null) voice.enabled = false;
                var ai = racers[i].GetComponent<AiRacerInput>(); if (ai == null) ai = racers[i].gameObject.AddComponent<AiRacerInput>();
                ai.Configure(race, i);
            }
            var forward = (track.Waypoints[1].position - track.Waypoints[0].position).normalized;
            var right = Vector3.Cross(Vector3.up, forward);
            var positions = new Vector3[4]; var forwards = new Vector3[4];
            for (var i = 0; i < racers.Length; i++)
            {
                positions[i] = track.Waypoints[0].position + Vector3.up * .9f - forward * (2f + i / 2 * 3f)
                    + right * (i % 2 == 0 ? -1.1f : 1.1f);
                forwards[i] = forward;
                racers[i].transform.SetPositionAndRotation(positions[i], Quaternion.LookRotation(forward));
                racers[i].ApplyProfile(roster[i]);
                if (racers[i].GetComponent<GrannyAppearance>() == null) racers[i].gameObject.AddComponent<GrannyAppearance>();
            }
            race.Configure(racers, positions, forwards, 0, player.GetComponent<PlayerRacerInput>(), race.CheckpointCount, track.Laps);
            race.ConfigureRosterRace(track, true);
            var session = race.GetComponent<GrannyRaceSession>(); if (session == null) session = race.gameObject.AddComponent<GrannyRaceSession>();
            session.Configure(race, roster);
            var items = race.GetComponent<RaceItemSystem>(); if (items == null) items = race.gameObject.AddComponent<RaceItemSystem>();
            items.Configure(race);
        }

        private static void CloneSkidMarks(ArcadeWalkerController clone, int seat)
        {
            var vfx = clone.GetComponent<WalkerVfxPresentation>(); if (vfx == null) return;
            var serial = new SerializedObject(vfx); var marks = serial.FindProperty("skidMarks");
            var parent = new GameObject("AI " + seat + " Skid Marks").transform;
            for (var i = 0; i < marks.arraySize; i++)
            {
                var original = marks.GetArrayElementAtIndex(i).objectReferenceValue as TrailRenderer;
                if (original == null) continue;
                marks.GetArrayElementAtIndex(i).objectReferenceValue = Object.Instantiate(original, parent);
            }
            serial.ApplyModifiedPropertiesWithoutUndo();
        }
    }
}
