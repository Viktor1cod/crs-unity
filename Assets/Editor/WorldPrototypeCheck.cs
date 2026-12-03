using System;
using System.IO;
using System.Linq;
using System.Reflection;
using CRS.Game.UI;
using CRS.Game.World;
using UnityEditor;
using UnityEngine;

namespace CRS.Editor
{
    public static class WorldPrototypeCheck
    {
        private static WorldPrototype world;
        private static MarketScreen screen;
        private static Rigidbody car;
        private static Vector3 start;
        private static double started;
        private static bool checkingBrake;
        private static float drivenDistance;
        private static readonly BindingFlags Flags = BindingFlags.Instance | BindingFlags.NonPublic;

        [MenuItem("CRS/Check district in Play Mode _F8")]
        public static void Run()
        {
            if (!EditorApplication.isPlaying) { Debug.LogError("Enter Play Mode before checking district."); return; }
            try
            {
                screen = UnityEngine.Object.FindAnyObjectByType<MarketScreen>();
                if (screen == null) throw new Exception("Trade screen missing");
                typeof(MarketScreen).GetMethod("OpenDistrict", Flags).Invoke(screen, null);
                world = UnityEngine.Object.FindAnyObjectByType<WorldPrototype>();
                car = (Rigidbody)typeof(WorldPrototype).GetField("car", Flags).GetValue(world);
                start = car.position;
                typeof(WorldPrototype).GetField("forward", Flags).SetValue(world, true);
                checkingBrake = false;
                started = EditorApplication.timeSinceStartup;
                EditorApplication.update += Tick;
            }
            catch (Exception e) { Finish("FAIL: " + e); }
        }

        // Run with -batchmode -executeMethod CRS.Editor.WorldPrototypeCheck.RunMarketBatch.
        public static void RunMarketBatch()
        {
            SessionState.SetBool("CRS.MarketBatch", true);
            EditorApplication.isPlaying = true;
        }

        [InitializeOnLoadMethod]
        private static void RegisterBatchCheck()
        {
            EditorApplication.playModeStateChanged += state =>
            {
                if (state != PlayModeStateChange.EnteredPlayMode || !SessionState.GetBool("CRS.MarketBatch", false)) return;
                SessionState.SetBool("CRS.MarketBatch", false);
                EditorApplication.delayCall += () =>
                {
                    try
                    {
                        CheckMarket();
                        EditorApplication.Exit(File.ReadAllText("Builds/MarketJourneyCheck.txt").StartsWith("PASS:") ? 0 : 1);
                    }
                    catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); }
                };
            };
        }

        [MenuItem("CRS/Check district market in Play Mode")]
        public static void CheckMarket()
        {
            if (!EditorApplication.isPlaying) { Debug.LogError("Enter Play Mode first."); return; }
            var marketScreen = UnityEngine.Object.FindAnyObjectByType<MarketScreen>();
            var sessionField = typeof(MarketScreen).GetField("session", Flags);
            var original = sessionField.GetValue(marketScreen);
            var drivingField = typeof(MarketScreen).GetField("drivingCar", Flags);
            var originalDriving = drivingField.GetValue(marketScreen);
            bool hadSave = PlayerPrefs.HasKey("crs.save");
            string saved = PlayerPrefs.GetString("crs.save", "");
            WorldPrototype district = null;
            string result;
            try
            {
                var session = CRS.Core.Economy.GameSession.NewGame(731);
                sessionField.SetValue(marketScreen, session);
                typeof(MarketScreen).GetMethod("OpenDistrict", Flags).Invoke(marketScreen, null);
                district = UnityEngine.Object.FindAnyObjectByType<WorldPrototype>();
                if (district.CurrentVehicle != null) throw new Exception("Empty garage did not use starter car");
                var body = (Rigidbody)typeof(WorldPrototype).GetField("car", Flags).GetValue(district);
                var visit = typeof(WorldPrototype).GetMethod("VisitMarket", Flags);
                var resume = typeof(MarketScreen).GetMethod("ReturnToDistrict", Flags);
                var canvas = (Transform)typeof(MarketScreen).GetField("canvasRoot", Flags).GetValue(marketScreen);
                visit.Invoke(district, null);
                if (!district.gameObject.activeSelf) throw new Exception("Market opened away from its parking bay");
                body.position = new Vector3(22, .65f, -27);
                body.rotation = Quaternion.Euler(0, 90, 0);
                body.linearVelocity = Vector3.right * 5;
                visit.Invoke(district, null);
                if (!district.gameObject.activeSelf) throw new Exception("Market opened while driving");
                body.linearVelocity = Vector3.zero;
                var position = body.position; var rotation = body.rotation;
                visit.Invoke(district, null);
                if (district.gameObject.activeSelf || !canvas.gameObject.activeSelf || !marketScreen.enabled)
                    throw new Exception("Market transition failed");
                if (!ReferenceEquals(session, sessionField.GetValue(marketScreen))) throw new Exception("Session replaced");
                var listing = session.Market.Listings.First(l => session.PriceFor(l) <= session.Player.Money);
                typeof(MarketScreen).GetMethod("OpenDetails", Flags).Invoke(marketScreen, new object[] { listing });
                typeof(MarketScreen).GetMethod("CloseDetails", Flags).Invoke(marketScreen, null);
                resume.Invoke(marketScreen, null);
                if (!district.gameObject.activeSelf || canvas.gameObject.activeSelf || body.position != position || Quaternion.Angle(body.rotation, rotation) > .01f)
                    throw new Exception("Return lost position or rotation");
                visit.Invoke(district, null);
                long money = session.Player.Money, price = session.PriceFor(listing);
                typeof(MarketScreen).GetMethod("OnBuy", Flags).Invoke(marketScreen, new object[] { listing });
                if (session.Player.Garage.Count != 1 || session.Player.Money != money - price) throw new Exception("Purchase failed");
                resume.Invoke(marketScreen, null);
                if (body.position != position || body.linearVelocity.sqrMagnitude > .001f || session.Player.Garage.Count != 1)
                    throw new Exception("Return after purchase lost state");
                if (district.CurrentVehicle != session.Player.Garage[0]) throw new Exception("Purchased car was not selected");
                var loaded = CRS.Game.SaveStorage.Load();
                if (loaded == null || loaded.Player.Money != session.Player.Money || loaded.Player.Garage.Count != 1)
                    throw new Exception("Purchase was not saved");
                visit.Invoke(district, null);
                var first = session.Player.Garage[0];
                session.Player.Earn(1000000);
                var secondListing = session.Market.Listings.First();
                typeof(MarketScreen).GetMethod("OnBuy", Flags).Invoke(marketScreen, new object[] { secondListing });
                var second = session.Player.Garage.Last();
                typeof(MarketScreen).GetMethod("DriveOwnedCar", Flags).Invoke(marketScreen, new object[] { second });
                if (district.CurrentVehicle != second || body.position != position) throw new Exception("Selected car/position lost");
                visit.Invoke(district, null);
                var blockedListing = session.Market.Listings.First();
                long before = session.Player.Money;
                typeof(MarketScreen).GetMethod("OnBuy", Flags).Invoke(marketScreen, new object[] { blockedListing });
                if (session.Player.Garage.Count != 2 || session.Player.Money != before) throw new Exception("Full garage accepted purchase");
                session.Player.RemoveCar(second);
                resume.Invoke(marketScreen, null);
                if (district.CurrentVehicle != first) throw new Exception("Removed car remained selected");
                visit.Invoke(district, null);
                session.Player.RemoveCar(first);
                session.Player.Spend(session.Player.Money);
                typeof(MarketScreen).GetMethod("OnBuy", Flags).Invoke(marketScreen, new object[] { blockedListing });
                if (session.Player.Garage.Count != 0 || session.Player.Money != 0) throw new Exception("Unaffordable purchase accepted");
                resume.Invoke(marketScreen, null);
                if (district.CurrentVehicle != null) throw new Exception("Starter fallback failed");
                result = "PASS: vehicle selection; removed car fallback; empty/full garage; insufficient funds; distance/speed guards; inspection cancel; repeated entry; shared session; purchase; saved progress; position/rotation restored.";
            }
            catch (Exception e) { result = "FAIL: " + e; }
            finally
            {
                sessionField.SetValue(marketScreen, original);
                drivingField.SetValue(marketScreen, originalDriving);
                if (district != null) district.Exit();
                if (hadSave) PlayerPrefs.SetString("crs.save", saved); else PlayerPrefs.DeleteKey("crs.save");
                PlayerPrefs.Save();
            }
            Directory.CreateDirectory("Builds");
            File.WriteAllText("Builds/MarketJourneyCheck.txt", result);
            Debug.Log(result);
        }

        private static void Tick()
        {
            if (EditorApplication.timeSinceStartup - started < (checkingBrake ? 1 : 2)) return;
            try
            {
                if (world == null || car == null) throw new Exception("District missing");
                if (!checkingBrake)
                {
                    drivenDistance = Vector3.Distance(start, car.position);
                    if (drivenDistance < 1) throw new Exception("Car did not move: " + drivenDistance);
                    // Brake must take priority even when the accelerator remains held.
                    typeof(WorldPrototype).GetField("brake", Flags).SetValue(world, true);
                    checkingBrake = true;
                    started = EditorApplication.timeSinceStartup;
                    return;
                }
                if (car.linearVelocity.magnitude > .1f) throw new Exception("Brake did not stop the car");
                typeof(WorldPrototype).GetMethod("ResetCar", Flags).Invoke(world, null);
                if (Vector3.Distance(start, car.position) > .1f) throw new Exception("Reset failed");
                typeof(WorldPrototype).GetMethod("Close", Flags).Invoke(world, null);
                var canvas = (Transform)typeof(MarketScreen).GetField("canvasRoot", Flags).GetValue(screen);
                if (!screen.enabled || !canvas.gameObject.activeSelf) throw new Exception("Trade screen was not restored");
                Finish("PASS: district opened; car moved " + drivenDistance.ToString("F1") + " m; brake stopped the car with accelerator held; reset returned to spawn; trade screen restored.");
            }
            catch (Exception e) { Finish("FAIL: " + e); }
        }

        private static void Finish(string result)
        {
            EditorApplication.update -= Tick;
            Directory.CreateDirectory("Builds");
            File.WriteAllText("Builds/WorldCheck.txt", result);
            Debug.Log(result);
        }
    }
}
