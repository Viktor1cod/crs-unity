using System.Linq;
using CRS.Core;
using CRS.Core.Cars;
using CRS.Core.Economy;
using CRS.Core.Repairs;
using CRS.Core.Selling;
using CRS.Game;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.EventSystems;
using UnityEngine.UI;

namespace CRS.Game.UI
{
    /// <summary>
    /// Main 2D screen: money, day, garage, the listing board and buying cars.
    /// Builds its own Canvas on game start, no scene setup needed.
    /// The listing details overlay lives in MarketScreen.Details.cs,
    /// the garage car screen (repairs and selling) in MarketScreen.Workshop.cs.
    /// </summary>
    public sealed partial class MarketScreen : MonoBehaviour
    {
        private enum Tab { Market, Garage }

        private const float ReferenceWidth = 1280f;
        private const float ReferenceHeight = 720f;
        /// <summary>Below this logical width cards switch to a two-row phone layout.</summary>
        private const float CompactWidth = 1000f;
        private const float ToastSeconds = 2.5f;
        private const float RestartConfirmSeconds = 4f;

        private GameSession session;
        private Language lang;
        private Tab tab = Tab.Market;
        private bool compact;
        private int lastScreenWidth, lastScreenHeight;

        private Transform canvasRoot;
        private CRS.Game.World.WorldPrototype district;
        private OwnedCar drivingCar;
        private GameObject districtReturn;
        private Text districtReturnLabel;
        private Text moneyText, garageText, dayText, langLabel, marketTabLabel, garageTabLabel, nextDayLabel, toastText;
        private Image marketTabImage, garageTabImage;
        private GameObject toastPanel;
        private RectTransform listContent;
        private SmoothScrollRect scroll;
        private float toastHideAt;
        private float restartConfirmUntil;

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        private static void Bootstrap()
        {
            if (FindAnyObjectByType<MarketScreen>() != null) return;
            var go = new GameObject(nameof(MarketScreen));
            DontDestroyOnLoad(go);
            go.AddComponent<MarketScreen>();
        }

        private void Awake()
        {
            PlatformRuntime.EnsureCreated();
            lang = (Language)PlayerPrefs.GetInt("crs.language", PlatformRuntime.RussianByDefault ? (int)Language.Ru : (int)Language.En);
            session = SaveStorage.Load() ?? GameSession.NewGame(System.Environment.TickCount);
            if (session.District != null)
            {
                drivingCar = session.Player.Garage.FirstOrDefault(c => c.ListingId == session.District.selectedListingId);
                if (session.District.selectedListingId != 0 && drivingCar == null) session.District.hasPosition = false;
            }
            Ui.LoadFont();
            EnsureEventSystem();
            Build();
            BuildDetails();
            toastPanel.transform.SetAsLastSibling();
            Redraw(resetScroll: true);
        }

        private void Start() => OpenDistrict();
        private void OnApplicationFocus(bool focused) { if (!focused && session != null) SaveGame(); }
        private void OnApplicationPause(bool paused) { if (paused && session != null) SaveGame(); }

        private void Update()
        {
            if (Screen.width != lastScreenWidth || Screen.height != lastScreenHeight)
            {
                Redraw(resetScroll: false);
                if (IsDetailsOpen) RedrawDetails(resetScroll: false);
            }
            if (toastPanel.activeSelf && Time.unscaledTime >= toastHideAt) toastPanel.SetActive(false);
            if (restartConfirmUntil > 0 && Time.unscaledTime >= restartConfirmUntil)
            {
                restartConfirmUntil = 0;
                if (tab == Tab.Garage) Redraw(resetScroll: false);
            }
        }

        // ---------- construction ----------

        private static void EnsureEventSystem()
        {
            if (FindAnyObjectByType<EventSystem>() != null) return;
            var go = new GameObject("EventSystem", typeof(EventSystem));
            DontDestroyOnLoad(go);
#if ENABLE_INPUT_SYSTEM
            var module = go.AddComponent<UnityEngine.InputSystem.UI.InputSystemUIInputModule>();
            module.AssignDefaultActions();
#else
            go.AddComponent<StandaloneInputModule>();
#endif
        }

        private void Build()
        {
            var canvasGo = new GameObject("Canvas", typeof(RectTransform), typeof(Canvas), typeof(CanvasScaler), typeof(GraphicRaycaster));
            canvasGo.transform.SetParent(transform, false);
            canvasRoot = canvasGo.transform;
            canvasGo.GetComponent<Canvas>().renderMode = RenderMode.ScreenSpaceOverlay;
            var scaler = canvasGo.GetComponent<CanvasScaler>();
            scaler.uiScaleMode = CanvasScaler.ScaleMode.ScaleWithScreenSize;
            scaler.referenceResolution = new Vector2(ReferenceWidth, ReferenceHeight);
            scaler.screenMatchMode = CanvasScaler.ScreenMatchMode.MatchWidthOrHeight;
            scaler.matchWidthOrHeight = 0.5f;

            var background = Ui.CreateImage("Background", canvasRoot, Theme.Background);
            Ui.Stretch(background.rectTransform);
            Ui.Vertical(background.gameObject, 12, new RectOffset(24, 24, 16, 16));

            // Keep money and language on their own row so narrow screens stay readable.
            var top = Ui.CreateRect("TopRow", background.transform);
            Ui.Horizontal(top.gameObject, 20);
            moneyText = Ui.CreateText("Money", top, 40, Theme.Money, FontStyle.Bold);
            Ui.Layout(moneyText, minWidth: 180);
            Ui.Layout(Ui.CreateRect("Spacer", top), flexibleWidth: 1);
            Ui.CreateButton("Language", top, 22, Theme.Tab, ToggleLanguage, out langLabel);

            var stats = Ui.CreateRect("StatsRow", background.transform);
            Ui.Horizontal(stats.gameObject, 20);
            dayText = Ui.CreateText("Day", stats, 24, Theme.Text);
            Ui.Layout(dayText, flexibleWidth: 1);
            garageText = Ui.CreateText("Garage", stats, 24, Theme.Muted);

            // Tabs and the next day button
            var tabs = Ui.CreateRect("Tabs", background.transform);
            Ui.Horizontal(tabs.gameObject, 12);
            marketTabImage = (Image)Ui.CreateButton("MarketTab", tabs, 26, Theme.Accent, () => SwitchTab(Tab.Market), out marketTabLabel).targetGraphic;
            garageTabImage = (Image)Ui.CreateButton("GarageTab", tabs, 26, Theme.Tab, () => SwitchTab(Tab.Garage), out garageTabLabel).targetGraphic;
            Ui.Layout(Ui.CreateRect("Spacer", tabs), flexibleWidth: 1);
            Ui.CreateButton("NextDay", tabs, 22, Theme.Buy, OnNextDay, out nextDayLabel);

            districtReturn = Ui.CreateButton("Return to district", background.transform, 22, Theme.Accent,
                ReturnToDistrict, out districtReturnLabel).gameObject;
            districtReturn.SetActive(false);
            mainTutorial = CreateTutorialBanner(background.transform);
            CreateScrollList(background.transform, out scroll, out listContent);

            // Toast at the bottom, above everything
            var toast = Ui.CreateImage("Toast", canvasRoot, Theme.Toast);
            toast.raycastTarget = false;
            var toastRect = toast.rectTransform;
            toastRect.anchorMin = new Vector2(0, 0);
            toastRect.anchorMax = new Vector2(1, 0);
            toastRect.pivot = new Vector2(0.5f, 0);
            toastRect.offsetMin = new Vector2(48, 32);
            toastRect.offsetMax = new Vector2(-48, 104);
            toastText = Ui.CreateText("Text", toast.transform, 24, Theme.Text, FontStyle.Normal, TextAnchor.MiddleCenter);
            Ui.Stretch(toastText.rectTransform, 16, 8, 16, 8);
            toastPanel = toast.gameObject;
            toastPanel.SetActive(false);
        }

        /// <summary>A vertical list that fills the remaining height of its parent column.</summary>
        private static void CreateScrollList(Transform parent, out SmoothScrollRect scrollRect, out RectTransform content)
        {
            var scrollArea = Ui.CreateRect("Scroll", parent);
            Ui.Layout(scrollArea, flexibleHeight: 1);
            scrollRect = scrollArea.gameObject.AddComponent<SmoothScrollRect>();
            var viewport = Ui.CreateImage("Viewport", scrollArea, new Color(0, 0, 0, 0));
            Ui.Stretch(viewport.rectTransform);
            viewport.gameObject.AddComponent<RectMask2D>();

            content = Ui.CreateRect("Content", viewport.transform);
            content.anchorMin = new Vector2(0, 1);
            content.anchorMax = new Vector2(1, 1);
            content.pivot = new Vector2(0.5f, 1);
            content.anchoredPosition = Vector2.zero;
            content.sizeDelta = Vector2.zero;
            Ui.Vertical(content.gameObject, 12);
            content.gameObject.AddComponent<ContentSizeFitter>().verticalFit = ContentSizeFitter.FitMode.PreferredSize;

            scrollRect.viewport = viewport.rectTransform;
            scrollRect.content = content;
            scrollRect.horizontal = false;
            scrollRect.vertical = true;
            scrollRect.movementType = ScrollRect.MovementType.Elastic;
            scrollRect.inertia = true;
            scrollRect.decelerationRate = 0.1f;
        }

        // ---------- drawing ----------

        private void Redraw(bool resetScroll)
        {
            lastScreenWidth = Screen.width;
            lastScreenHeight = Screen.height;
            compact = LogicalWidth() < CompactWidth;

            districtReturn.SetActive(district != null);
            districtReturnLabel.text = lang == Language.Ru ? "Вернуться в район" : "Return to district";
            var player = session.Player;
            moneyText.text = MoneyFormat.Format(player.Money);
            dayText.text = UiText.Format("top.day", lang, session.Day) + " · " +
                           UiText.Format("top.reputation", lang, session.Reputation);
            garageText.text = UiText.Format("top.garage", lang, player.Garage.Count, player.GarageCapacity);
            langLabel.text = UiText.Get("lang.switch", lang);
            marketTabLabel.text = UiText.Get("tab.market", lang);
            int claims = session.OpenClaims.Count();
            garageTabLabel.text = UiText.Get("tab.garage", lang) + (claims > 0 ? $" ({claims}!)" : string.Empty);
            nextDayLabel.text = UiText.Get("btn.next_day", lang);
            marketTabImage.color = tab == Tab.Market ? Theme.Accent : Theme.Tab;
            garageTabImage.color = tab == Tab.Garage ? Theme.Accent : Theme.Tab;

            ClearChildren(listContent);
            if (tab == Tab.Garage)
            {
                Ui.CreateButton("Sound", listContent, 20, Theme.Tab, () => { PlatformRuntime.Instance.ToggleSound(); Redraw(false); }, out var soundLabel);
                soundLabel.text = lang == Language.Ru ? (PlatformRuntime.Instance.Muted ? "Звук: выкл." : "Звук: вкл.") : (PlatformRuntime.Instance.Muted ? "Sound: off" : "Sound: on");
                Ui.CreateButton("District", listContent, 22, Theme.Accent, OpenDistrict, out var districtLabel);
                ResolveDrivingCar();
                districtLabel.text = drivingCar == null
                    ? (lang == Language.Ru ? "Поехать на стартовой машине" : "Drive the starter car")
                    : (lang == Language.Ru ? "Поехать: " : "Drive: ") + drivingCar.Car.Title(lang);
            }
            if (tab == Tab.Market)
            {
                if (session.Market.Listings.Count == 0) AddNote(listContent, UiText.Get("market.empty", lang));
                foreach (var listing in session.Market.Listings) AddListingCard(listing);
            }
            else
            {
                foreach (var claim in session.OpenClaims.ToList()) AddClaimCard(claim);
                if (player.Garage.Count == 0)
                {
                    AddNote(listContent, UiText.Get("garage.empty", lang));
                }
                else
                {
                    foreach (var owned in player.Garage) AddGarageCard(owned);
                }
                AddUpgradeCard();
                AddRestartButton();
            }

            RefreshTutorial();
            if (resetScroll) scroll.ScrollToTop();
        }

        private static void ClearChildren(Transform parent)
        {
            for (int i = parent.childCount - 1; i >= 0; i--)
            {
                var child = parent.GetChild(i).gameObject;
                child.SetActive(false);
                Destroy(child);
            }
        }

        /// <summary>The seller type is not shown: the player reads it from the ad text.</summary>
        private string ListingDetails(Listing listing) =>
            $"{MoneyFormat.Number(listing.Car.DisplayedMileage)} {UiText.Get("unit.km", lang)}";

        private void AddListingCard(Listing listing)
        {
            AddCard(listContent, listing.Id, listing.Car, ListingDetails(listing), listing.Description(lang),
                MoneyFormat.Format(session.PriceFor(listing)),
                UiText.Get("btn.inspect", lang), Theme.Accent, true,
                () => OpenDetails(listing));
        }

        private string GarageDetails(OwnedCar owned)
        {
            string details = $"{MoneyFormat.Number(owned.Car.DisplayedMileage)} {UiText.Get("unit.km", lang)} · " +
                             UiText.Format("garage.bought_for", lang, MoneyFormat.Format(owned.PurchasePrice));
            if (owned.Report.DiagnosticsDone)
                details += " · " + UiText.Format("garage.issues", lang, owned.Car.HiddenDefects.Count);

            var sale = session.SaleFor(owned);
            if (sale != null)
            {
                details += "\n" + UiText.Format("sale.on_sale", lang, MoneyFormat.Format(sale.AskingPrice));
                if (sale.Offers.Count > 0) details += " · " + UiText.Format("sale.offers", lang, sale.Offers.Count);
            }
            return details;
        }

        private void AddGarageCard(OwnedCar owned)
        {
            var sale = session.SaleFor(owned);
            bool hasOffers = sale != null && sale.Offers.Count > 0;
            AddCard(listContent, owned.ListingId, owned.Car, GarageDetails(owned), null,
                MoneyFormat.Format(sale != null ? sale.AskingPrice : Workshop.EstimateNow(owned)),
                UiText.Get("btn.workshop", lang), hasOffers ? Theme.Buy : Theme.Accent, true,
                () => OpenWorkshop(owned));
            Ui.CreateButton("Drive owned car", listContent, 22, Theme.Accent,
                () => DriveOwnedCar(owned), out var driveLabel);
            driveLabel.text = (lang == Language.Ru ? "Поехать: " : "Drive: ") + owned.Car.Title(lang);
        }

        private void ResolveDrivingCar()
        {
            if (!session.Player.Owns(drivingCar)) drivingCar = session.Player.Garage.FirstOrDefault();
        }

        private void DriveOwnedCar(OwnedCar owned)
        {
            if (!session.Player.Owns(owned)) return;
            drivingCar = owned;
            OpenDistrict();
        }

        /// <summary>
        /// Wide: [photo | info | price + button] in one row.
        /// Compact (phones): [photo | info] on top, [price ... button] below.
        /// </summary>
        private void AddCard(Transform parent, int seed, Car car, string details, string description,
            string price, string actionLabel, Color actionColor, bool interactable, UnityAction onAction)
        {
            var card = Ui.CreateImage("Card", parent, Theme.Card);
            Transform row;
            if (compact)
            {
                Ui.Vertical(card.gameObject, 12, Ui.Pad(16));
                row = Ui.CreateRect("Top", card.transform);
                Ui.Horizontal(row.gameObject, 16, null, TextAnchor.UpperLeft);
            }
            else
            {
                Ui.Horizontal(card.gameObject, 20, Ui.Pad(16), TextAnchor.UpperLeft);
                row = card.transform;
            }

            // Photo
            float photoWidth = compact ? 150 : 220;
            float photoHeight = photoWidth * 2f / 3f;
            var frame = Ui.CreateImage("Photo", row, Theme.PhotoBackground);
            frame.raycastTarget = false;
            Ui.Layout(frame, minWidth: photoWidth, preferredWidth: photoWidth, minHeight: photoHeight, preferredHeight: photoHeight);
            var picture = Ui.CreateImage("Car", frame.transform, Color.white);
            picture.sprite = CarSprites.Get(car.Model, seed);
            picture.preserveAspect = true;
            picture.raycastTarget = false;
            Ui.Stretch(picture.rectTransform, 4, 4, 4, 4);

            // Title, details, seller text
            var info = Ui.CreateRect("Info", row);
            Ui.Vertical(info.gameObject, 6);
            Ui.Layout(info, minWidth: 160, preferredWidth: 0, flexibleWidth: 1);
            Ui.CreateText("Title", info, 30, Theme.Text, FontStyle.Bold, TextAnchor.UpperLeft).text = car.Title(lang);
            Ui.CreateText("Details", info, 22, Theme.Muted, FontStyle.Normal, TextAnchor.UpperLeft).text = details;
            if (!string.IsNullOrEmpty(description))
                Ui.CreateText("Description", info, 22, Theme.Text, FontStyle.Normal, TextAnchor.UpperLeft).text = description;

            // Price and action
            var actions = Ui.CreateRect("Actions", compact ? card.transform : row);
            if (compact)
            {
                Ui.Horizontal(actions.gameObject, 16);
            }
            else
            {
                Ui.Vertical(actions.gameObject, 12, null, TextAnchor.UpperRight);
                Ui.Layout(actions, minWidth: 220, preferredWidth: 220);
            }

            var priceText = Ui.CreateText("Price", actions, 34, Theme.Money, FontStyle.Bold,
                compact ? TextAnchor.MiddleLeft : TextAnchor.MiddleRight);
            priceText.text = price;
            if (compact) Ui.Layout(priceText, flexibleWidth: 1);

            var button = Ui.CreateButton("Action", actions, 24, actionColor, onAction ?? (() => { }), out var label);
            label.text = actionLabel;
            button.interactable = interactable;
            Ui.Layout(button, minWidth: 180, minHeight: 56);
        }

        private void AddNote(Transform parent, string text)
        {
            var note = Ui.CreateText("Note", parent, 24, Theme.Muted, FontStyle.Normal, TextAnchor.MiddleCenter);
            note.text = text;
            Ui.Layout(note, minHeight: 80);
        }

        // ---------- tutorial ----------

        private sealed class TutorialBanner
        {
            public GameObject Root;
            public Text Text;
            public Text ButtonLabel;
        }

        private TutorialBanner mainTutorial, detailsTutorial;

        /// <summary>A hint strip between the header and the list. Hidden when there is nothing to say.</summary>
        private TutorialBanner CreateTutorialBanner(Transform parent)
        {
            var image = Ui.CreateImage("Tutorial", parent, Theme.Tutorial);
            Ui.Horizontal(image.gameObject, 16, Ui.Pad(14));
            var text = Ui.CreateText("Text", image.transform, 22, Theme.Text, FontStyle.Normal, TextAnchor.MiddleLeft);
            Ui.Layout(text, minWidth: 160, preferredWidth: 0, flexibleWidth: 1);
            Ui.CreateButton("Close", image.transform, 20, Theme.Tab, OnTutorialButton, out var label);
            image.gameObject.SetActive(false);
            return new TutorialBanner { Root = image.gameObject, Text = text, ButtonLabel = label };
        }

        private void RefreshTutorial()
        {
            var step = Tutorial.Step(session, openListing, openOwned);
            foreach (var banner in new[] { mainTutorial, detailsTutorial })
            {
                if (banner == null) continue;
                banner.Root.SetActive(step != TutorialStep.None);
                if (step == TutorialStep.None) continue;
                banner.Text.text = UiText.Get(Tutorial.TextKey(step), lang);
                banner.ButtonLabel.text = UiText.Get(step == TutorialStep.Done ? "tutorial.ok" : "tutorial.skip", lang);
            }
        }

        private void OnTutorialButton()
        {
            session.FinishTutorial();
            SaveGame();
            RefreshTutorial();
        }

        /// <summary>A cheated buyer came back: pay him back or refuse.</summary>
        private void AddClaimCard(Claim claim)
        {
            var card = Ui.CreateImage("Claim", listContent, Theme.Card);
            Ui.Vertical(card.gameObject, 8, Ui.Pad(16));

            Ui.CreateText("Title", card.transform, 26, Theme.Danger, FontStyle.Bold, TextAnchor.UpperLeft).text =
                UiText.Format("claim.title", lang, claim.Car.Title(lang));

            string reason = claim.OdometerFraud && claim.Defects > 0 ? "claim.reason.both"
                : claim.OdometerFraud ? "claim.reason.odometer" : "claim.reason.defects";
            Ui.CreateText("Text", card.transform, 22, Theme.Text, FontStyle.Normal, TextAnchor.UpperLeft).text =
                UiText.Format(reason, lang, MoneyFormat.Format(claim.Amount));
            Ui.CreateText("Deadline", card.transform, 20, Theme.Muted, FontStyle.Normal, TextAnchor.UpperLeft).text =
                UiText.Format("claim.deadline", lang, claim.Deadline);

            var row = Ui.CreateRect("Buttons", card.transform);
            Ui.Horizontal(row.gameObject, 10);
            bool canPay = session.Player.Money >= claim.Amount;
            var pay = Ui.CreateButton("Pay", row, 22, canPay ? Theme.Buy : Theme.Disabled, () => OnPayClaim(claim), out var payLabel);
            payLabel.text = UiText.Format("claim.pay", lang, MoneyFormat.Format(claim.Amount), Reputation.ClaimPaid);
            Ui.Layout(pay, minWidth: 200, preferredWidth: 0, flexibleWidth: 1, minHeight: 56);
            var refuse = Ui.CreateButton("Refuse", row, 22, Theme.Danger, () => OnRefuseClaim(claim), out var refuseLabel);
            refuseLabel.text = UiText.Format("claim.refuse", lang, Reputation.ClaimRefused);
            Ui.Layout(refuse, minWidth: 200, preferredWidth: 0, flexibleWidth: 1, minHeight: 56);
        }

        private void OnPayClaim(Claim claim)
        {
            switch (session.PayClaim(claim))
            {
                case ClaimResult.Paid:
                    ShowToast(UiText.Format("toast.claim_paid", lang, MoneyFormat.Format(claim.Amount)));
                    break;
                case ClaimResult.NotEnoughMoney:
                    ShowToast(UiText.Format("toast.no_money", lang, MoneyFormat.Format(claim.Amount - session.Player.Money)));
                    break;
            }
            SaveGame();
            Redraw(resetScroll: false);
        }

        private void OnRefuseClaim(Claim claim)
        {
            if (session.RefuseClaim(claim) == ClaimResult.Refused) ShowToast(UiText.Get("toast.claim_refused", lang));
            SaveGame();
            Redraw(resetScroll: false);
        }

        /// <summary>The next garage size: price, what it gives and why it may be locked.</summary>
        private void AddUpgradeCard()
        {
            var next = session.NextGarageUpgrade;
            var card = Ui.CreateImage("Upgrade", listContent, Theme.Card);
            Ui.Horizontal(card.gameObject, 16, Ui.Pad(16));

            var texts = Ui.CreateRect("Texts", card.transform);
            Ui.Vertical(texts.gameObject, 4);
            Ui.Layout(texts, minWidth: 160, preferredWidth: 0, flexibleWidth: 1);

            if (next == null)
            {
                Ui.CreateText("Title", texts, 24, Theme.Text, FontStyle.Bold, TextAnchor.UpperLeft).text =
                    UiText.Get("upgrade.max", lang);
                return;
            }

            Ui.CreateText("Title", texts, 24, Theme.Text, FontStyle.Bold, TextAnchor.UpperLeft).text =
                UiText.Format("upgrade.title", lang, next.Capacity);
            Ui.CreateText("Gives", texts, 22, Theme.Muted, FontStyle.Normal, TextAnchor.UpperLeft).text =
                UiText.Format("upgrade.gives", lang, GarageUpgrades.BoardSize(next.Capacity),
                    MoneyFormat.Format(GarageUpgrades.DailyRent(next.Capacity)));

            var state = session.CanUpgradeGarage();
            if (state == UpgradeResult.LowReputation)
                Ui.CreateText("Need", texts, 22, Theme.Warning, FontStyle.Normal, TextAnchor.UpperLeft).text =
                    UiText.Format("upgrade.need_rep", lang, next.MinReputation);

            bool available = state == UpgradeResult.Success;
            var button = Ui.CreateButton("Buy", card.transform, 22, available ? Theme.Buy : Theme.Disabled, OnUpgrade, out var label);
            label.text = UiText.Format("upgrade.btn", lang, MoneyFormat.Format(next.Price));
            button.interactable = state != UpgradeResult.LowReputation;
            Ui.Layout(button, minWidth: 200, minHeight: 56);
        }

        private void OnUpgrade()
        {
            var next = session.NextGarageUpgrade;
            switch (session.UpgradeGarage())
            {
                case UpgradeResult.Success:
                    ShowToast(UiText.Format("toast.upgraded", lang, session.Player.GarageCapacity));
                    break;
                case UpgradeResult.NotEnoughMoney:
                    ShowToast(UiText.Format("toast.no_money", lang, MoneyFormat.Format(next.Price - session.Player.Money)));
                    break;
            }
            SaveGame();
            Redraw(resetScroll: false);
        }

        /// <summary>Starting over is at the bottom of the garage and needs a second tap.</summary>
        private void AddRestartButton()
        {
            var row = Ui.CreateRect("Restart", listContent);
            Ui.Horizontal(row.gameObject, 0, new RectOffset(0, 0, 24, 0), TextAnchor.MiddleCenter);
            bool confirming = restartConfirmUntil > 0;
            var button = Ui.CreateButton("Button", row, 20, confirming ? Theme.Danger : Theme.Tab, OnRestart, out var label);
            label.text = UiText.Get(confirming ? "btn.restart_confirm" : "btn.restart", lang);
            Ui.Layout(button, minHeight: 48);
        }

        // ---------- actions ----------

        /// <summary>Progress is saved right after every action of the player.</summary>
        private void SaveGame()
        {
            bool lostCar = drivingCar != null && !session.Player.Owns(drivingCar);
            ResolveDrivingCar();
            if (district != null) session.District = district.CaptureState();
            if (session.District == null) session.District = new CRS.Core.Saves.DistrictData();
            session.District.selectedListingId = drivingCar?.ListingId ?? 0;
            if (lostCar) session.District.hasPosition = false;
            SaveStorage.Save(session);
        }

        private void OnRestart()
        {
            if (restartConfirmUntil <= 0)
            {
                restartConfirmUntil = Time.unscaledTime + RestartConfirmSeconds;
                Redraw(resetScroll: false);
                return;
            }

            restartConfirmUntil = 0;
            if (district != null) district.Exit();
            session = GameSession.NewGame(System.Environment.TickCount);
            drivingCar = null;
            SaveGame();
            tab = Tab.Market;
            ShowToast(UiText.Get("toast.restarted", lang));
            Redraw(resetScroll: true);
            OpenDistrict();
        }

        private void OnBuy(Listing listing)
        {
            long price = session.PriceFor(listing);
            switch (session.Buy(listing))
            {
                case PurchaseResult.Success:
                    PlatformRuntime.Instance.PurchaseSound();
                    SaveGame();
                    ShowToast(UiText.Format("toast.bought", lang, listing.Car.Title(lang), MoneyFormat.Format(price)));
                    CloseDetails();
                    break;
                case PurchaseResult.NotEnoughMoney:
                    ShowToast(UiText.Format("toast.no_money", lang, MoneyFormat.Format(price - session.Player.Money)));
                    break;
                case PurchaseResult.GarageFull:
                    ShowToast(UiText.Get("toast.garage_full", lang));
                    break;
                case PurchaseResult.SellerRefused:
                    ShowToast(UiText.Get("toast.seller_refused", lang));
                    break;
                default:
                    ShowToast(UiText.Get("toast.unavailable", lang));
                    break;
            }
        }

        private void OnNextDay()
        {
            DayReport report = session.NextDay();
            SaveGame();
            string text = UiText.Format("toast.next_day", lang, report.Day, MoneyFormat.Format(report.RentPaid), report.NewBuyers);
            if (report.NewClaims > 0) text += "\n" + UiText.Format("toast.claims", lang, report.NewClaims);
            if (report.ExpiredClaims > 0) text += "\n" + UiText.Format("toast.claims_expired", lang, report.ExpiredClaims);
            ShowToast(text);

            // Yesterday's listings are gone, so a listing screen cannot stay open.
            if (openListing != null) CloseDetails();
            else if (IsDetailsOpen) RedrawDetails(resetScroll: false);
            Redraw(resetScroll: true);
        }

        private void SwitchTab(Tab next)
        {
            tab = next;
            Redraw(resetScroll: true);
        }

        private void OpenDistrict()
        {
            if (district != null) { ReturnToDistrict(); return; }
            try
            {
                district = CRS.Game.World.WorldPrototype.Open(() =>
                {
                    district = null;
                    canvasRoot.gameObject.SetActive(true);
                    enabled = true;
                    Redraw(resetScroll: false);
                }, OpenDistrictMarket, OpenDistrictService);
                ResolveDrivingCar();
                district.SetVehicle(drivingCar, lang);
                district.RestoreState(session.District);
                district.SetCheckpoint(SaveGame);
                SaveGame();
                // Hide the trading screen only after the district has initialized successfully.
                canvasRoot.gameObject.SetActive(false);
                enabled = false;
            }
            catch (System.Exception exception)
            {
                Debug.LogException(exception);
                ShowToast(lang == Language.Ru
                    ? "Не удалось открыть район. Попробуйте обновить страницу."
                    : "Could not open the district. Try refreshing the page.");
            }
        }

        private void OpenDistrictMarket(CRS.Game.World.WorldPrototype world)
        {
            district = world;
            workshopView = WorkshopView.All;
            openListing = null; openOwned = null;
            detailsPanel.SetActive(false);
            tab = Tab.Market;
            canvasRoot.gameObject.SetActive(true);
            enabled = true;
            Redraw(resetScroll: true);
        }

        private void OpenDistrictService(CRS.Game.World.WorldPrototype world, int location)
        {
            OpenDistrictMarket(world);
            tab = Tab.Garage;
            Redraw(resetScroll: true);
            if (location == 0) return;
            var owned = world.CurrentVehicle;
            if (!session.Player.Owns(owned)) { ReturnToDistrict(); return; }
            OpenWorkshop(owned);
            workshopView = location == 4 ? WorkshopView.Handover : location == 2 ? WorkshopView.Repair : WorkshopView.Wash;
            RedrawDetails(resetScroll: true);
        }

        private void ReturnToDistrict()
        {
            if (district == null) return;
            workshopView = WorkshopView.All;
            SaveGame();
            openListing = null; openOwned = null;
            detailsPanel.SetActive(false);
            ResolveDrivingCar();
            district.SetVehicle(drivingCar, lang);
            if (!district.gameObject.activeSelf) district.Resume();
            canvasRoot.gameObject.SetActive(false);
            enabled = false;
        }

        private void ToggleLanguage()
        {
            lang = lang == Language.Ru ? Language.En : Language.Ru;
            PlayerPrefs.SetInt("crs.language", (int)lang);
            PlayerPrefs.Save();
            Redraw(resetScroll: false);
            if (IsDetailsOpen) RedrawDetails(resetScroll: false);
        }

        private void ShowToast(string text)
        {
            toastText.text = text;
            toastPanel.SetActive(true);
            toastHideAt = Time.unscaledTime + ToastSeconds;
        }

        /// <summary>Canvas width in reference units, as CanvasScaler computes it with match = 0.5.</summary>
        private static float LogicalWidth()
        {
            float scale = Mathf.Sqrt(Screen.width / ReferenceWidth * (Screen.height / ReferenceHeight));
            return scale > 0 ? Screen.width / scale : ReferenceWidth;
        }
    }
}
