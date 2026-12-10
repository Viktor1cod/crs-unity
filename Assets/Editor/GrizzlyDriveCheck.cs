using System;
using System.IO;
using System.Reflection;
using CRS.Game.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace CRS.Editor
{
    public static class GrizzlyDriveCheck
    {
        private const BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;
        private static WorldPrototype world;
        private static VehicleMotion motion;
        private static Rigidbody body;
        private static Vector3 start;
        private static Quaternion wheelStart;
        private static double since;
        private static int phase;
        public static void Run()
        {
            SessionState.SetBool("GrizzlyHadSave", PlayerPrefs.HasKey("crs.save"));
            SessionState.SetString("GrizzlyPreviousSave", PlayerPrefs.GetString("crs.save", ""));
            EditorSceneManager.OpenScene(EditorBuildSettings.scenes[0].path);
            SessionState.SetBool("GrizzlyDriveCheck", true);
            EditorApplication.isPlaying = true;
        }
        [InitializeOnLoadMethod] private static void Register()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("GrizzlyDriveCheck", false)) return;
                SessionState.SetBool("GrizzlyDriveCheck", false);
                since = EditorApplication.timeSinceStartup; phase = 0;
                EditorApplication.update += Tick;
            };
        }
        private static void Input(string name, bool value) => typeof(WorldPrototype).GetField(name, Flags).SetValue(world, value);
        private static void Assert(bool value, string error) { if (!value) throw new Exception(error); }
        private static void Tick()
        {
            try
            {
                double elapsed = EditorApplication.timeSinceStartup - since;
                if (phase == 0)
                {
                    world = UnityEngine.Object.FindAnyObjectByType<WorldPrototype>();
                    if (world == null) { Assert(elapsed < 30, "World did not start"); return; }
                    world.SetVehicle(null, CRS.Core.Cars.Language.Ru);
                    motion = world.GetComponentInChildren<VehicleMotion>();
                    Assert(motion != null, "Starter pickup missing");
                    Assert(motion.Wheels.Length == 4 && motion.Steering.Length == 2, "Wheel rig missing");
                    body = motion.transform.parent.GetComponent<Rigidbody>();
                    world.RestoreState(null); start = body.position; wheelStart = motion.Wheels[0].localRotation;
                    Input("forward", true); phase = 1; since = EditorApplication.timeSinceStartup;
                }
                else if (phase == 1 && elapsed > 1)
                {
                    Assert(Vector3.Distance(start, body.position) > 1, "Pickup did not drive");
                    Assert(Quaternion.Angle(wheelStart, motion.Wheels[0].localRotation) > 1, "Wheels did not rotate");
                    Input("right", true); phase = 2; since = EditorApplication.timeSinceStartup;
                }
                else if (phase == 2 && elapsed > .4)
                {
                    Assert(Quaternion.Angle(Quaternion.identity, motion.Steering[0].localRotation) > 10, "Front wheels did not steer");
                    Assert(Quaternion.Angle(Quaternion.identity, motion.Body.localRotation) > .1f, "Body did not react");
                    Input("right", false); Input("brake", true); phase = 3; since = EditorApplication.timeSinceStartup;
                }
                else if (phase == 3 && elapsed > 1)
                {
                    Assert(body.linearVelocity.magnitude < .1f, "Brake failed");
                    wheelStart = motion.Wheels[0].localRotation; phase = 4; since = EditorApplication.timeSinceStartup;
                }
                else if (phase == 4 && elapsed > .4)
                {
                    Assert(Quaternion.Angle(wheelStart, motion.Wheels[0].localRotation) < .1f, "Wheels spin while stopped");
                    Input("forward", false); Input("brake", false); world.RestoreState(null);
                    start = body.position; Input("reverse", true); phase = 5; since = EditorApplication.timeSinceStartup;
                }
                else if (phase == 5 && elapsed > .5)
                {
                    Assert(body.position.z < start.z - .1f, "Reverse failed"); Input("reverse", false);
                    Capture(); Finish(null);
                }
            }
            catch (Exception e) { Finish(e); }
        }
        private static void Capture()
        {
            var go = new GameObject("Pickup verification camera"); var cam = go.AddComponent<Camera>();
            cam.transform.position = body.position + new Vector3(-5, 3, 5);
            cam.transform.LookAt(body.position + Vector3.up * .25f); cam.orthographic = true; cam.orthographicSize = 2.8f;
            var rt = new RenderTexture(1200, 800, 24); cam.targetTexture = rt; cam.Render();
            var previous = RenderTexture.active; RenderTexture.active = rt;
            var image = new Texture2D(1200, 800, TextureFormat.RGB24, false); image.ReadPixels(new Rect(0,0,1200,800),0,0); image.Apply();
            Directory.CreateDirectory("Builds"); File.WriteAllBytes("Builds/GrizzlyInGame.png", image.EncodeToPNG());
            RenderTexture.active = previous; cam.targetTexture = null; rt.Release();
            UnityEngine.Object.DestroyImmediate(image); UnityEngine.Object.DestroyImmediate(rt); UnityEngine.Object.DestroyImmediate(go);
        }
        private static void Finish(Exception error)
        {
            if (world != null) UnityEngine.Object.DestroyImmediate(world.gameObject);
            if (SessionState.GetBool("GrizzlyHadSave", false)) PlayerPrefs.SetString("crs.save", SessionState.GetString("GrizzlyPreviousSave", ""));
            else PlayerPrefs.DeleteKey("crs.save");
            PlayerPrefs.Save();
            EditorApplication.update -= Tick; Directory.CreateDirectory("Builds");
            File.WriteAllText("Builds/GrizzlyDriveCheck.txt", error == null ? "PASS: starter pickup; forward; reverse; wheel spin; steering; body lean; braking; stationary wheels." : error.ToString());
            if (error != null) Debug.LogException(error);
            EditorApplication.Exit(error == null ? 0 : 1);
        }
    }
}
