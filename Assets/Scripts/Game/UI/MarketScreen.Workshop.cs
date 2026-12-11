using System.Collections.Generic;
using CRS.Core;
using CRS.Core.Cars;
using CRS.Core.Economy;
using CRS.Core.Repairs;
using CRS.Core.Selling;
using UnityEngine;
using UnityEngine.Events;
using UnityEngine.UI;

namespace CRS.Game.UI
{
    /// <summary>
    /// Garage car overlay: selling, value of the car, repairs, washing, polishing and diagnostics.
    /// Shares the details panel with the listing screen.
    /// </summary>
    public sealed partial class MarketScreen
    {
        /// <summary>The player chose to keep the rolled-back odometer reading in the ad.</summary>
        private bool hideRealMileage;
        private enum WorkshopView { All, Repair, Wash, Handover }
        private WorkshopView workshopView;

        /// <summary>The player knows the odometer was rolled back and can choose what the ad says.</summary>
        private static bool CanStateRealMileage(OwnedCar owned) =>
            owned.Report.HistoryChecked && owned.Car.IsOdometerRolledBack;

        private bool StatesRealMileage(OwnedCar owned) => CanStateRealMileage(owned) && !hideRealMileage;

        private void OpenWorkshop(OwnedCar owned)
        {
            workshopView = WorkshopView.All;
            hideRealMileage = false;
            openOwned = owned;
            openListing = null;
            detailsPanel.SetActive(true);
            RedrawDetails(resetScroll: true);
        }

        private void RedrawWorkshop(bool resetScroll)
        {
            var owned = openOwned;
            var car = owned.Car;
            var player = session.Player;

            detailsMoneyText.text = MoneyFormat.Format(player.Money);
            backLabel.text = workshopView == WorkshopView.All ? UiText.Get("btn.back", lang)
                : lang == Language.Ru ? "Вернуться в район" : "Return to district";
            ClearChildren(detailsContent);

            if (workshopView == WorkshopView.Handover)
            {
                AddSection(lang == Language.Ru ? "Передача автомобиля" : "Vehicle handover");
                AddLine(car.Title(lang), Theme.Text);
                AddLine(lang == Language.Ru
                    ? "Подтвердите предложение покупателя. До подтверждения машина и деньги остаются у вас. Возврат в район отменяет только встречу."
                    : "Confirm a buyer offer to hand over the car. Until then, you keep the vehicle. Returning to the district cancels only this meeting.", Theme.Muted);
                var pendingSale = session.SaleFor(owned);
                if (pendingSale == null)
                    AddLine(lang == Language.Ru ? "Машина не выставлена на продажу. Создайте объявление в гараже." : "This car is not listed. Create an ad in your garage.", Theme.Muted);
                else AddSaleSection(owned, pendingSale);
                return;
            }
            long valueNow = Workshop.EstimateNow(owned);
            if (workshopView == WorkshopView.All)
            {
                var sale = session.SaleFor(owned);
                long marketPrice = SalePricing.PriceAt(car, 0, StatesRealMileage(owned));
                if (sale == null)
                    AddCard(detailsContent, owned.ListingId, car, GarageDetails(owned), null,
                        MoneyFormat.Format(valueNow),
                        UiText.Format("sale.list_btn", lang, MoneyFormat.Format(marketPrice)), Theme.Buy, true,
                        () => OnList(owned, marketPrice));
                else
                    AddCard(detailsContent, owned.ListingId, car, GarageDetails(owned), null,
                        MoneyFormat.Format(sale.AskingPrice),
                        UiText.Get("sale.unlist", lang), Theme.Tab, true,
                        () => OnUnlist(owned));

                AddSaleSection(owned, sale);

            }
            else
            {
                string place = workshopView == WorkshopView.Repair
                    ? (lang == Language.Ru ? "СТО" : "Workshop")
                    : (lang == Language.Ru ? "Автомойка" : "Car wash");
                AddCard(detailsContent, owned.ListingId, car, GarageDetails(owned), null,
                    MoneyFormat.Format(valueNow), place, Theme.Tab, false, null);
            }

            // Value
            AddSection(UiText.Get("section.value", lang));
            AddLine(UiText.Format("value.now", lang, MoneyFormat.Format(valueNow)), Theme.Money);
            if (!owned.Report.DiagnosticsDone) AddLine(UiText.Get("value.now_note", lang), Theme.Muted);
            long fullRepair = Workshop.FullRepairQuote(owned);
            if (fullRepair > 0)
                AddLine(UiText.Format("value.after", lang, MoneyFormat.Format(fullRepair),
                    MoneyFormat.Format(Workshop.EstimateAfterRepairs(owned))), Theme.Text);
            AddLine(UiText.Format("value.invested", lang, MoneyFormat.Format(owned.TotalCost),
                MoneyFormat.Format(owned.PurchasePrice), MoneyFormat.Format(owned.Invested)), Theme.Muted);

            if (workshopView != WorkshopView.Wash)
            {
                // Repairs
                AddSection(UiText.Get("section.repair", lang));
                foreach (var component in Car.Components)
                {
                    var part = component;
                    bool canRepair = Workshop.CanRepair(owned, part);
                    long quote = Workshop.Quote(owned, part);
                    int shown = owned.KnowsDefects(part) ? car.TrueCondition(part) : car.VisibleCondition(part);
                    AddRepairRow(UiText.Get(UiText.ComponentKey(part), lang), shown,
                        canRepair ? UiText.Format("repair.btn", lang, MoneyFormat.Format(quote)) : UiText.Get("repair.ok", lang),
                        canRepair, player.Money >= quote, () => OnRepair(owned, part));
                }
                foreach (var defect in car.HiddenDefects)
                {
                    if (!owned.KnowsDefects(defect.Component)) continue;
                    AddLine(UiText.Format("defect.line", lang,
                        UiText.Get(UiText.ComponentKey(defect.Component), lang),
                        UiText.Get("severity." + defect.Severity, lang),
                        MoneyFormat.Format(defect.RepairCost)), Theme.Warning);
                }

            }

            // Detailing and checks
            if (workshopView != WorkshopView.Repair)
            {
                AddSection(UiText.Get("section.care", lang));
                AddCheckRow(UiText.Get("care.wash", lang), null, Theme.Money,
                    UiText.Format("care.btn", lang, MoneyFormat.Format(RepairPricing.WashPrice)),
                    car.IsWashed, () => OnCare(UiText.Get("care.wash", lang), Workshop.Wash(player, owned), RepairPricing.WashPrice));
                long polishPrice = RepairPricing.PolishPrice(car);
                AddCheckRow(UiText.Get("care.polish", lang), null, Theme.Money,
                    UiText.Format("care.btn", lang, MoneyFormat.Format(polishPrice)),
                    car.IsPolished, () => OnCare(UiText.Get("care.polish", lang), Workshop.Polish(player, owned), polishPrice));

            }

            if (workshopView != WorkshopView.Wash)
            {
                long diagnosticsPrice = Workshop.DiagnosticsPrice(owned);
                DiagnosticsResult(car, owned.Report, out string diagText, out Color diagColor);
                AddCheckRow(UiText.Get("check.diag", lang), diagText, diagColor,
                    UiText.Format("check.diag_btn", lang, MoneyFormat.Format(diagnosticsPrice)),
                    owned.Report.DiagnosticsDone,
                    () => OnCare(UiText.Get("check.diag", lang), Workshop.Diagnose(player, owned), diagnosticsPrice));

            }

            RefreshTutorial();
            if (resetScroll) detailsScroll.ScrollToTop();
        }

        // ---------- selling ----------

        private void AddSaleSection(OwnedCar owned, SaleListing sale)
        {
            AddSection(UiText.Get("section.sale", lang));

            if (sale == null)
            {
                bool real = StatesRealMileage(owned);
                AddLine(UiText.Format("sale.market", lang, MoneyFormat.Format(SalePricing.MarketValue(owned.Car, real))), Theme.Money);
                if (CanStateRealMileage(owned)) AddMileageChoice(owned);
                AddLine(UiText.Get("sale.hint", lang), Theme.Muted);
                AddPriceButtons(owned);
                return;
            }

            AddLine(UiText.Format("sale.listed", lang, MoneyFormat.Format(sale.AskingPrice)), Theme.Text);
            if (sale.Offers.Count == 0)
            {
                AddLine(UiText.Get("sale.no_offers", lang), Theme.Muted);
                return;
            }

            // Copy: buttons below change the list while it is drawn again.
            foreach (var offer in new List<BuyerOffer>(sale.Offers)) AddBuyerCard(owned, sale, offer);
            AddLine(UiText.Get("sale.offer_note", lang), Theme.Muted);
        }

        /// <summary>Quick prices around the market value, like the haggling buttons.</summary>
        private void AddPriceButtons(OwnedCar owned)
        {
            var prices = new List<long>();
            foreach (int step in SalePricing.PriceSteps)
            {
                long price = SalePricing.PriceAt(owned.Car, step, StatesRealMileage(owned));
                if (!prices.Contains(price)) prices.Add(price);
            }

            // Phones: two rows of three buttons, so the labels stay readable.
            int perRow = compact ? 3 : prices.Count;
            for (int start = 0; start < prices.Count; start += perRow)
            {
                var row = Ui.CreateRect("Prices", detailsContent);
                var layout = Ui.Horizontal(row.gameObject, 10);
                layout.childForceExpandWidth = true;
                for (int i = start; i < prices.Count && i < start + perRow; i++)
                {
                    long price = prices[i];
                    var button = Ui.CreateButton("Price", row, 22, Theme.Tab, () => OnList(owned, price), out var label);
                    label.text = MoneyFormat.Format(price);
                    Ui.Layout(button, minWidth: 100, minHeight: 56);
                }
            }
        }

        /// <summary>One buyer: what was said, then sell / ask for more / decline.</summary>
        private void AddBuyerCard(OwnedCar owned, SaleListing sale, BuyerOffer offer)
        {
            var card = Ui.CreateImage("Buyer", detailsContent, Theme.Card);
            Ui.Vertical(card.gameObject, 8, Ui.Pad(16));

            string opening = UiText.Format(offer.PhraseKey, lang, MoneyFormat.Format(offer.OpeningPrice));
            Ui.CreateText("Opening", card.transform, 22, offer.FoundProblems ? Theme.Warning : Theme.Text,
                FontStyle.Normal, TextAnchor.UpperLeft).text = UiText.Format("sale.buyer", lang, opening);

            foreach (var turn in offer.Turns)
            {
                Ui.CreateText("You", card.transform, 22, Theme.Muted, FontStyle.Normal, TextAnchor.UpperLeft).text =
                    UiText.Format("sale.you", lang, MoneyFormat.Format(turn.Demand));
                string reply = UiText.Format(turn.PhraseKey, lang, MoneyFormat.Format(turn.Price));
                Ui.CreateText("Reply", card.transform, 22,
                    turn.Reaction == BuyerReaction.Agreed ? Theme.Money : Theme.Text,
                    FontStyle.Normal, TextAnchor.UpperLeft).text = UiText.Format("sale.buyer", lang, reply);
            }

            // Sell and decline
            var main = Ui.CreateRect("Main", card.transform);
            Ui.Horizontal(main.gameObject, 10);
            var sell = Ui.CreateButton("Sell", main, 22, Theme.Buy, () => OnSell(owned, offer), out var sellLabel);
            sellLabel.text = workshopView == WorkshopView.Handover
                ? (lang == Language.Ru ? "Передать за " : "Hand over for ") + MoneyFormat.Format(offer.Price)
                : (lang == Language.Ru ? "К месту передачи · " : "Drive to handover · ") + MoneyFormat.Format(offer.Price);
            Ui.Layout(sell, minWidth: 200, preferredWidth: 0, flexibleWidth: 1, minHeight: 56);
            var decline = Ui.CreateButton("Decline", main, 22, Theme.Tab, () => OnDecline(owned, offer), out var declineLabel);
            declineLabel.text = UiText.Get("sale.decline", lang);
            Ui.Layout(decline, minWidth: 140, minHeight: 56);

            // Ask for more: +5%, +10%, +15% of the offer, never above the asking price
            var asks = new List<long>();
            foreach (int step in new[] { 5, 10, 15 })
            {
                double raw = offer.Price * (1 + step / 100.0);
                long ask = PriceMath.RoundToMarket((long)System.Math.Round(raw), CarValuation.MarketStep(raw));
                if (ask > sale.AskingPrice) ask = sale.AskingPrice;
                if (ask > offer.Price && !asks.Contains(ask)) asks.Add(ask);
            }
            if (asks.Count == 0) return;

            var row = Ui.CreateRect("Asks", card.transform);
            var layout = Ui.Horizontal(row.gameObject, 10);
            layout.childForceExpandWidth = true;
            foreach (long amount in asks)
            {
                long ask = amount;
                var button = Ui.CreateButton("Ask", row, 20, Theme.Accent, () => OnAsk(owned, offer, ask), out var label);
                label.text = UiText.Format("sale.ask_btn", lang, MoneyFormat.Format(ask));
                Ui.Layout(button, minWidth: 100, minHeight: 52);
            }
        }

        /// <summary>
        /// The moral choice: state the mileage from the records (honest, cheaper)
        /// or keep the odometer reading (more money, the buyer may come back with a claim).
        /// </summary>
        private void AddMileageChoice(OwnedCar owned)
        {
            var car = owned.Car;
            AddCheckRow(UiText.Get("sale.mileage_title", lang),
                UiText.Format(hideRealMileage ? "sale.mileage_odometer" : "sale.mileage_real", lang,
                    MoneyFormat.Number(hideRealMileage ? car.DisplayedMileage : car.RealMileage)),
                hideRealMileage ? Theme.Warning : Theme.Money,
                UiText.Get(hideRealMileage ? "sale.mileage_to_real" : "sale.mileage_to_odometer", lang),
                false, () =>
                {
                    hideRealMileage = !hideRealMileage;
                    RedrawDetails(resetScroll: false);
                });
        }

        private void OnList(OwnedCar owned, long price)
        {
            if (session.ListForSale(owned, price, StatesRealMileage(owned)) == ListResult.Success)
                ShowToast(UiText.Format("toast.listed", lang, MoneyFormat.Format(price)));
            SaveGame();
            Redraw(resetScroll: false);
            RedrawDetails(resetScroll: false);
        }

        private void OnUnlist(OwnedCar owned)
        {
            if (session.Unlist(owned)) ShowToast(UiText.Get("toast.unlisted", lang));
            SaveGame();
            Redraw(resetScroll: false);
            RedrawDetails(resetScroll: false);
        }

        private void OnAsk(OwnedCar owned, BuyerOffer offer, long amount)
        {
            var sale = session.SaleFor(owned);
            if (sale == null || !sale.Contains(offer) || amount <= offer.Price) return;

            var turn = session.Counter(owned, offer, amount);
            if (turn.Reaction == BuyerReaction.Left)
                ShowToast(UiText.Format("sale.buyer", lang, UiText.Format(turn.PhraseKey, lang, MoneyFormat.Format(turn.Price))));
            SaveGame();
            Redraw(resetScroll: false);
            RedrawDetails(resetScroll: false);
        }

        private void OnDecline(OwnedCar owned, BuyerOffer offer)
        {
            if (session.Decline(owned, offer)) ShowToast(UiText.Get("toast.buyer_left", lang));
            SaveGame();
            Redraw(resetScroll: false);
            RedrawDetails(resetScroll: false);
        }

        private void OnSell(OwnedCar owned, BuyerOffer offer)
        {
            var sale = session.SaleFor(owned);
            if (!session.Player.Owns(owned) || sale == null || offer == null || offer.HasLeft || !sale.Contains(offer)) return;
            if (workshopView != WorkshopView.Handover)
            {
                drivingCar = owned;
                if (district == null) OpenDistrict(); else ReturnToDistrict();
                if (district != null) { district.PlanHandover(); SaveGame(); }
                return;
            }
            if (district == null || !district.CanHandover(owned))
            {
                ShowToast(lang == Language.Ru ? "Остановитесь на парковке передачи на продаваемой машине." : "Park the car being sold at the handover point.");
                return;
            }
            var record = session.Sell(owned, offer);
            if (record == null)
            {
                RedrawDetails(resetScroll: false);
                return;
            }

            PlatformRuntime.Instance.SaleSound();
            ResolveDrivingCar();
            district.SetVehicle(drivingCar, lang);
            district.RestoreState(null);
            SaveGame();
            ShowToast(UiText.Format("toast.sold", lang, record.Car.Title(lang),
                MoneyFormat.Format(record.SalePrice), MoneyFormat.Format(record.Profit)));
            // Continue at the garage in another owned car, or the starter if none remain.
            CloseDetails();
        }

        // ---------- repairs ----------

        private void AddRepairRow(string name, int value, string buttonLabel, bool canRepair, bool affordable,
            UnityAction onClick)
        {
            var row = Ui.CreateRect("Repair", detailsContent);
            Ui.Horizontal(row.gameObject, 16);

            float labelWidth = compact ? 150 : 240;
            var label = Ui.CreateText("Name", row, 22, Theme.Text);
            label.text = name;
            Ui.Layout(label, minWidth: labelWidth, preferredWidth: labelWidth);

            var bar = Ui.CreateImage("Bar", row, Theme.Tab);
            bar.raycastTarget = false;
            Ui.Layout(bar, minWidth: 60, preferredWidth: 0, flexibleWidth: 1, minHeight: 16, preferredHeight: 16);
            var fill = Ui.CreateImage("Fill", bar.transform, Theme.Condition(value));
            fill.raycastTarget = false;
            var fillRect = fill.rectTransform;
            fillRect.anchorMin = Vector2.zero;
            fillRect.anchorMax = new Vector2(Mathf.Clamp01(value / 100f), 1f);
            fillRect.offsetMin = Vector2.zero;
            fillRect.offsetMax = Vector2.zero;

            var percent = Ui.CreateText("Value", row, 22, Theme.Muted, FontStyle.Normal, TextAnchor.MiddleRight);
            percent.text = value + "%";
            Ui.Layout(percent, minWidth: 64, preferredWidth: 64);

            Color color = !canRepair ? Theme.Disabled : affordable ? Theme.Accent : Theme.Tab;
            var button = Ui.CreateButton("Fix", row, 20, color, onClick, out var buttonText);
            buttonText.text = buttonLabel;
            button.interactable = canRepair;
            Ui.Layout(button, minWidth: compact ? 170 : 220, minHeight: 52);
        }

        private void OnRepair(OwnedCar owned, CarComponent component)
        {
            var player = session.Player;
            string part = UiText.Get(UiText.ComponentKey(component), lang);
            long moneyBefore = player.Money;
            long quote = Workshop.Quote(owned, component);

            switch (Workshop.Repair(player, owned, component))
            {
                case RepairResult.Success:
                    PlatformRuntime.Instance.RepairSound();
                    ShowToast(UiText.Format("toast.repaired", lang, part, MoneyFormat.Format(moneyBefore - player.Money)));
                    break;
                case RepairResult.FixedHiddenProblem:
                    PlatformRuntime.Instance.RepairSound();
                    ShowToast(UiText.Format("toast.hidden_fixed", lang, part, MoneyFormat.Format(moneyBefore - player.Money)));
                    break;
                case RepairResult.HiddenProblemFound:
                    ShowToast(UiText.Format("toast.hidden_found", lang, part,
                        MoneyFormat.Format(Workshop.Quote(owned, component))));
                    break;
                case RepairResult.NotEnoughMoney:
                    ShowToast(UiText.Format("toast.no_money", lang, MoneyFormat.Format(quote - player.Money)));
                    break;
            }
            SaveGame();
            Redraw(resetScroll: false);
            RedrawDetails(resetScroll: false);
        }

        private void OnCare(string what, RepairResult result, long price)
        {
            switch (result)
            {
                case RepairResult.Success:
                    PlatformRuntime.Instance.RepairSound();
                    ShowToast(UiText.Format("toast.done", lang, what));
                    break;
                case RepairResult.NotEnoughMoney:
                    ShowToast(UiText.Format("toast.no_money", lang, MoneyFormat.Format(price - session.Player.Money)));
                    break;
            }
            SaveGame();
            Redraw(resetScroll: false);
            RedrawDetails(resetScroll: false);
        }
    }
}
