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
                var existing = UnityEngine.Object.FindAnyObjectByType<WorldPrototype>();
                if (existing == null) throw new Exception("Game did not start in district");
                existing.Exit();
                drivingField.SetValue(marketScreen, null);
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
                CheckWorldSave(marketScreen, district, body, session);
                CheckServices(marketScreen, district, body, session);
                body.position = position; body.rotation = rotation;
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
                body.position = new Vector3(22, .65f, 27);
                typeof(WorldPrototype).GetMethod("VisitNearby", Flags).Invoke(district, null);
                if (!district.gameObject.activeSelf) throw new Exception("Starter car entered paid service");
                typeof(WorldPrototype).GetMethod("VisitTrading", Flags).Invoke(district, null);
                CheckHandover(marketScreen, district, body);
                var restart = typeof(MarketScreen).GetMethod("OnRestart", Flags);
                restart.Invoke(marketScreen, null); restart.Invoke(marketScreen, null);
                district = (WorldPrototype)typeof(MarketScreen).GetField("district", Flags).GetValue(marketScreen);
                if (district == null || !district.gameObject.activeSelf || district.CurrentVehicle != null)
                    throw new Exception("New game did not restart in world");
                var fresh = CRS.Game.SaveStorage.Load();
                if (fresh.Player.Garage.Count != 0 || fresh.District.x != -40 || fresh.District.z != -35)
                    throw new Exception("New game kept old world progress");
                result = "PASS: handover route, cancellation, reload, exact payment, duplicate/remote/wrong-car guards, replacement and starter; world-first startup; new game reset; saved selection/position; paused save; unsafe position fallback; garage/workshop/wash transitions; service filters; repair/diagnose/wash/polish; repeat-click protection; saved service state; vehicle selection; removed car fallback; empty/full garage; insufficient funds; distance/speed guards; inspection cancel; repeated entry; shared session; purchase; saved progress; position/rotation restored.";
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

        private static void CheckHandover(MarketScreen screen, WorldPrototype district, Rigidbody body)
        {
            var session = CRS.Core.Economy.GameSession.NewGame(918);
            session.Player.Earn(1000000);
            var cars = session.Market.Listings.Take(2).Select((l, i) => new CRS.Core.Economy.OwnedCar(9100+i, l.Car, 1000)).ToArray();
            foreach (var owned in cars)
            {
                session.Player.AddCar(owned);
                session.ListForSale(owned, CRS.Core.Selling.SalePricing.PriceAt(owned.Car, -10));
            }
            for (int day = 0; day < 60 && cars.Any(c => session.SaleFor(c).Offers.Count == 0); day++) session.NextDay();
            if (cars.Any(c => session.SaleFor(c).Offers.Count == 0)) throw new Exception("Handover fixture has no buyers");
            var sessionField = typeof(MarketScreen).GetField("session", Flags);
            var drivingField = typeof(MarketScreen).GetField("drivingCar", Flags);
            var sell = typeof(MarketScreen).GetMethod("OnSell", Flags);
            var trade = typeof(WorldPrototype).GetMethod("VisitTrading", Flags);
            var visit = typeof(WorldPrototype).GetMethod("VisitNearby", Flags);
            var close = typeof(MarketScreen).GetMethod("CloseDetails", Flags);
            var resume = typeof(MarketScreen).GetMethod("ReturnToDistrict", Flags);
            var open = typeof(MarketScreen).GetMethod("OpenWorkshop", Flags);
            var view = typeof(MarketScreen).GetField("workshopView", Flags);
            sessionField.SetValue(screen, session); drivingField.SetValue(screen, cars[0]);
            district.SetVehicle(cars[0], CRS.Core.Cars.Language.Ru); district.RestoreState(null);
            var first = cars[0]; var offer = session.SaleFor(first).Offers[0];
            long money = session.Player.Money;
            trade.Invoke(district, null); open.Invoke(screen, new object[] { first });
            sell.Invoke(screen, new object[] { first, offer });
            if (!district.gameObject.activeSelf || !district.HeadingToHandover || session.Player.Money != money || !session.Player.Owns(first))
                throw new Exception("Route sold car before handover");
            // A stale/forged confirmation screen cannot sell remotely.
            view.SetValue(screen, Enum.Parse(view.FieldType, "Handover"));
            sell.Invoke(screen, new object[] { first, offer });
            if (session.Player.Money != money || !session.Player.Owns(first)) throw new Exception("Remote handover accepted");
            resume.Invoke(screen, null);
            body.position = WorldPrototype.HandoverPoint; body.linearVelocity = Vector3.forward * 3;
            visit.Invoke(district, null);
            if (!district.gameObject.activeSelf) throw new Exception("Handover opened while moving");
            body.linearVelocity = Vector3.zero; visit.Invoke(district, null);
            if (district.gameObject.activeSelf || view.GetValue(screen).ToString() != "Handover") throw new Exception("Handover screen did not open");
            sell.Invoke(screen, new object[] { cars[1], session.SaleFor(cars[1]).Offers[0] });
            if (session.Player.Garage.Count != 2 || session.Player.Money != money) throw new Exception("Wrong car handed over");
            close.Invoke(screen, null);
            if (!district.gameObject.activeSelf || session.Player.Garage.Count != 2 || session.Player.Money != money) throw new Exception("Cancel changed sale");
            district.CancelHandover();
            if (CRS.Game.SaveStorage.Load().District.handoverTarget) throw new Exception("Route cancellation not saved");
            district.PlanHandover();
            // Reload the actual save, including buyer offers and the route/parked position.
            session = CRS.Game.SaveStorage.Load(); sessionField.SetValue(screen, session);
            first = session.Player.Garage.First(c => c.ListingId == 9100);
            drivingField.SetValue(screen, first); district.SetVehicle(first, CRS.Core.Cars.Language.Ru); district.RestoreState(session.District);
            if (!district.HeadingToHandover || !district.CanHandover(first)) throw new Exception("Handover route/position lost after reload");
            var staleRoute = district.CaptureState(); staleRoute.selectedListingId = 99999;
            district.RestoreState(staleRoute);
            if (district.HeadingToHandover) throw new Exception("Route restored for a missing car");
            district.RestoreState(session.District);
            offer = session.SaleFor(first).Offers[0]; long price = offer.Price;
            visit.Invoke(district, null); sell.Invoke(screen, new object[] { first, offer });
            sell.Invoke(screen, new object[] { first, offer });
            if (session.Player.Money != money + price || session.Player.Garage.Count != 1 || district.CurrentVehicle == null || district.CurrentVehicle.ListingId != 9101)
                throw new Exception("Handover payment, duplicate protection or replacement car failed");
            if (!district.gameObject.activeSelf || district.HeadingToHandover || body.position != new Vector3(-40,.65f,-35)) throw new Exception("Post-sale return failed");
            var saved = CRS.Game.SaveStorage.Load();
            if (saved.Player.Money != session.Player.Money || saved.Player.Garage.Count != 1 || saved.District.selectedListingId != 9101)
                throw new Exception("Completed sale not saved");
            var last = session.Player.Garage[0]; offer = session.SaleFor(last).Offers[0]; price = offer.Price; money = session.Player.Money;
            trade.Invoke(district, null); open.Invoke(screen, new object[] { last }); sell.Invoke(screen, new object[] { last, offer });
            body.position = WorldPrototype.HandoverPoint; body.linearVelocity = Vector3.zero;
            visit.Invoke(district, null); sell.Invoke(screen, new object[] { last, offer });
            if (session.Player.Garage.Count != 0 || session.Player.Money != money + price || district.CurrentVehicle != null)
                throw new Exception("Last car sale did not use starter");
            body.position = WorldPrototype.HandoverPoint; visit.Invoke(district, null);
            if (!district.gameObject.activeSelf) throw new Exception("Starter entered handover");
            saved = CRS.Game.SaveStorage.Load();
            if (saved.Player.Garage.Count != 0 || saved.District.selectedListingId != 0 || saved.District.handoverTarget) throw new Exception("Empty garage sale save invalid");
        }

        private static void CheckWorldSave(MarketScreen screen, WorldPrototype district, Rigidbody body,
            CRS.Core.Economy.GameSession session)
        {
            var save = typeof(MarketScreen).GetMethod("SaveGame", Flags);
            body.position = new Vector3(-40, .65f, 20);
            body.rotation = Quaternion.Euler(0, 130, 0);
            save.Invoke(screen, null);
            var loaded = CRS.Game.SaveStorage.Load();
            if (loaded.District.selectedListingId != district.CurrentVehicle.ListingId) throw new Exception("Selected car not saved");
            district.RestoreState(null);
            district.RestoreState(loaded.District);
            if (body.position != new Vector3(-40, .65f, 20) || Quaternion.Angle(body.rotation, Quaternion.Euler(0, 130, 0)) > .01f)
                throw new Exception("World position not restored");
            typeof(WorldPrototype).GetMethod("VisitTrading", Flags).Invoke(district, null);
            save.Invoke(screen, null);
            loaded = CRS.Game.SaveStorage.Load();
            if (loaded.District.x != -40 || loaded.District.z != 20) throw new Exception("Paused world position lost");
            typeof(MarketScreen).GetMethod("ReturnToDistrict", Flags).Invoke(screen, null);
            foreach (var state in new[] {
                new CRS.Core.Saves.DistrictData { hasPosition = true, x = 22, z = 17 }, // inside workshop
                new CRS.Core.Saves.DistrictData { hasPosition = true, x = 999, z = 0 },
                new CRS.Core.Saves.DistrictData { hasPosition = true, x = float.NaN, z = 0 },
                new CRS.Core.Saves.DistrictData { hasPosition = true, x = -40, z = 20, yaw = float.PositiveInfinity } })
            {
                district.RestoreState(state);
                if (body.position != new Vector3(-40, .65f, -35)) throw new Exception("Unsafe position accepted");
            }
        }

        private static void CheckServices(MarketScreen screen, WorldPrototype district, Rigidbody body,
            CRS.Core.Economy.GameSession session)
        {
            var owned = session.Player.Garage[0];
            var visit = typeof(WorldPrototype).GetMethod("VisitNearby", Flags);
            var close = typeof(MarketScreen).GetMethod("CloseDetails", Flags);
            var resume = typeof(MarketScreen).GetMethod("ReturnToDistrict", Flags);
            var content = (Transform)typeof(MarketScreen).GetField("detailsContent", Flags).GetValue(screen);
            Func<UnityEngine.UI.Button[]> buttons = () => content.GetComponentsInChildren<UnityEngine.UI.Button>();
            body.position = new Vector3(-22, .65f, 27);
            body.linearVelocity = Vector3.right * 5;
            visit.Invoke(district, null);
            if (!district.gameObject.activeSelf) throw new Exception("Service opened while driving");
            body.linearVelocity = Vector3.zero;
            visit.Invoke(district, null);
            if (district.gameObject.activeSelf || buttons().Any(b => b.name == "Fix")) throw new Exception("Wash transition/filter failed");
            var wash = buttons().First(b => b.name == "Do");
            session.Player.Spend(session.Player.Money);
            wash.onClick.Invoke();
            if (owned.Car.IsWashed || session.Player.Money != 0) throw new Exception("Free wash without funds");
            session.Player.Earn(1000000);
            wash = buttons().First(b => b.name == "Do");
            long before = session.Player.Money;
            wash.onClick.Invoke(); wash.onClick.Invoke();
            if (!owned.Car.IsWashed || before - session.Player.Money != CRS.Core.Repairs.RepairPricing.WashPrice)
                throw new Exception("Wash price or duplicate charge");
            var polish = buttons().Last(b => b.name == "Do");
            before = session.Player.Money;
            polish.onClick.Invoke(); polish.onClick.Invoke();
            if (!owned.Car.IsPolished || before - session.Player.Money != CRS.Core.Repairs.RepairPricing.PolishPrice(owned.Car))
                throw new Exception("Polish price or duplicate charge");
            close.Invoke(screen, null);
            if (!district.gameObject.activeSelf || body.position != new Vector3(-22, .65f, 27)) throw new Exception("Wash return failed");
            body.position = new Vector3(22, .65f, 27);
            visit.Invoke(district, null);
            if (district.gameObject.activeSelf || buttons().Count(b => b.name == "Do") != 1) throw new Exception("Workshop transition/filter failed");
            var diagnose = buttons().Single(b => b.name == "Do");
            before = session.Player.Money;
            diagnose.onClick.Invoke(); diagnose.onClick.Invoke();
            if (!owned.Report.DiagnosticsDone || before - session.Player.Money != CRS.Core.Repairs.Workshop.DiagnosticsPrice(owned))
                throw new Exception("Diagnostics price or duplicate charge");
            var part = CRS.Core.Cars.Car.Components.First(c => CRS.Core.Repairs.Workshop.CanRepair(owned, c));
            long quote = CRS.Core.Repairs.Workshop.Quote(owned, part);
            var repair = buttons().First(b => b.name == "Fix" && b.interactable);
            before = session.Player.Money;
            repair.onClick.Invoke(); repair.onClick.Invoke();
            if (CRS.Core.Repairs.Workshop.CanRepair(owned, part) || before - session.Player.Money != quote)
                throw new Exception("Repair price or duplicate charge");
            close.Invoke(screen, null);
            if (!district.gameObject.activeSelf || body.position != new Vector3(22, .65f, 27)) throw new Exception("Workshop return failed");
            body.position = new Vector3(-22, .65f, -27);
            visit.Invoke(district, null);
            if (district.gameObject.activeSelf || typeof(MarketScreen).GetField("tab", Flags).GetValue(screen).ToString() != "Garage")
                throw new Exception("Garage transition failed");
            resume.Invoke(screen, null);
            var loaded = CRS.Game.SaveStorage.Load();
            var saved = loaded.Player.Garage[0];
            if (loaded.Player.Money != session.Player.Money || !saved.Car.IsWashed || !saved.Car.IsPolished ||
                !saved.Report.DiagnosticsDone || CRS.Core.Repairs.Workshop.CanRepair(saved, part)) throw new Exception("Service state not saved");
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
