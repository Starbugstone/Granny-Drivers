#if UNITY_EDITOR || DEVELOPMENT_BUILD
using System;
using System.Collections;
using System.IO;
using GrannyRacer.Racing;
using UnityEngine;

namespace GrannyRacer.UI
{
    /// <summary>Opt-in screenshots of the real player UI and imported, animated roster.</summary>
    public sealed class RosterReviewCapture : MonoBehaviour
    {
        private string output;
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Launch()
        {
            if (Application.isEditor) return;
            var args = Environment.GetCommandLineArgs();
            for (var i = 0; i < args.Length - 1; i++)
                if (args[i] == "-roster-review")
                {
                    var capture = new GameObject("Roster review capture").AddComponent<RosterReviewCapture>();
                    capture.output = args[i + 1]; return;
                }
        }

        private IEnumerator Start()
        {
            Directory.CreateDirectory(output);
            Application.runInBackground = true;
            yield return null; yield return null;
            var race = FindAnyObjectByType<RaceController>();
            var session = race.GetComponent<GrannyRaceSession>();
            var camera = UnityEngine.Camera.main;
            session.ApplySelection(0);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "Selection.png"));
            yield return new WaitForEndOfFrame();
            for (var i = 0; i < 4; i++)
            {
                session.ApplySelection(i);
                yield return new WaitForEndOfFrame();
                var walker = race.Racers[0];
                var position = walker.transform.position;
                var cameraPosition = camera.transform.position; var cameraRotation = camera.transform.rotation;
                camera.transform.position = position + walker.transform.forward * 3.7f + walker.transform.right * 1.4f + Vector3.up * 1.4f;
                camera.transform.LookAt(position + Vector3.up * .35f);
                Capture(camera, Path.Combine(output, session.Roster[i].CharacterId + "_Unity.png"));
                camera.transform.SetPositionAndRotation(cameraPosition, cameraRotation);
            }
            session.ApplySelection(0);
            race.ConfirmCharacterSelection();
            while (race.State == RaceState.Countdown) yield return null;
            yield return new WaitForSeconds(2f);
            yield return new WaitForEndOfFrame();
            ScreenCapture.CaptureScreenshot(Path.Combine(output, "RaceStart.png"));
            yield return new WaitForEndOfFrame();
            File.WriteAllText(Path.Combine(output, "complete.json"), "{\"automatedCapture\":true,\"humanPlaytested\":false,\"characters\":4}");
            Application.Quit();
        }

        private static void Capture(UnityEngine.Camera camera, string path)
        {
            var target = RenderTexture.GetTemporary(900, 900, 24, RenderTextureFormat.ARGB32);
            var oldTarget = camera.targetTexture; var oldActive = RenderTexture.active;
            var texture = new Texture2D(900, 900, TextureFormat.RGB24, false);
            try
            {
                camera.targetTexture = target; camera.Render(); RenderTexture.active = target;
                texture.ReadPixels(new Rect(0, 0, 900, 900), 0, 0); texture.Apply();
                File.WriteAllBytes(path, texture.EncodeToPNG());
            }
            finally
            {
                camera.targetTexture = oldTarget; RenderTexture.active = oldActive;
                RenderTexture.ReleaseTemporary(target); Destroy(texture);
            }
        }
    }
}
#endif
