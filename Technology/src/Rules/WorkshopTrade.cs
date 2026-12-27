using System;
using System.Collections.Generic;

namespace OverhaulTechnology.Rules
{
    /// <summary>Craftsmen is the hidden shop every town has. It replaces the game's "artisans", who make every grade everywhere.</summary>
    public enum ShopKind { Smithy, Weaponsmith, Armourer, Bowyer, Weaver, Tannery, Brewery, Silversmith, Craftsmen }

    public readonly struct Amount
    {
        public readonly Good Good;
        public readonly float Count;
        public Amount(Good good, float count) { Good = good; Count = count; }
    }

    /// <summary>One way to work: materials for one piece, its labour, and the tier of craft it takes (0 = anyone).</summary>
    public sealed class Recipe
    {
        public readonly ShopKind Kind;
        public readonly Good Makes;
        public readonly CraftField Field;
        public readonly int Tier;
        public readonly float Labour;
        public readonly IReadOnlyList<Amount> Uses;
        public Recipe(ShopKind kind, Good makes, CraftField field, int tier, float labour, params Amount[] uses)
        {
            Kind = kind; Makes = makes; Field = field; Tier = tier; Labour = labour; Uses = uses;
        }

        public float Cost(Market market)
        {
            float cost = 0f;
            foreach (Amount use in Uses) cost += use.Count * market.Price(use.Good);
            return cost;
        }

        /// <summary>What one unit of labour brings after materials and piece wages, before upkeep, at today's prices.</summary>
        public float Margin(Market market) => (market.Price(Makes) * Tuning.ShopSellsAt - Cost(market)) / Labour - Tuning.PieceWage(Tier);
    }

    public sealed class Order
    {
        public Good Good;
        public float Wanted, Made, PriceEach;
        public int DaysLeft;
        public string Buyer;
        public bool Done => Made >= Wanted - 0.001f;
    }

    public enum ShopState { Working, NoMaterials, NothingPays, TownInRuins, Closed }

    public enum OrderRefusal { None, WrongShop, TownCannotMakeIt, BadOrder, Closed }

    public sealed class Workshop
    {
        public readonly string Id;
        public string Owner;
        public bool PlayerOwned;
        public ShopKind Kind { get; private set; }
        /// <summary>What the player told it to make, or null to let the shop choose what pays best.</summary>
        public Good? Choice { get; private set; }
        public ShopState State { get; private set; }
        public float Capital;
        /// <summary>Average profit per day over about the last month.</summary>
        public float Profit { get; private set; }
        public Good? Making { get; private set; }
        public float MadeToday { get; private set; }
        public int LosingDays { get; private set; }
        public int DaysHere { get; private set; }
        public readonly List<Order> Orders = new List<Order>();

        public Workshop(string id, ShopKind kind, string owner, bool playerOwned, float capital)
        {
            Id = id; Kind = kind; Owner = owner; PlayerOwned = playerOwned; Capital = capital;
        }

        /// <summary>Back from a save. Today's work is not kept: the next day finds it again.</summary>
        internal void Restore(Good? choice, float profit, int losingDays, int daysHere, bool closed)
        {
            Choose(choice); Profit = profit; LosingDays = Math.Max(0, losingDays); DaysHere = Math.Max(0, daysHere);
            State = closed ? ShopState.Closed : ShopState.Working;
        }

        public bool Runs(Recipe recipe) => Kind == ShopKind.Craftsmen || recipe.Kind == Kind;

        /// <summary>False when this shop doesn't make such goods. What the town can't make now may be chosen, and waits.</summary>
        public bool Choose(Good? good)
        {
            if (good.HasValue && !Any(good.Value)) return false;
            Choice = good;
            return true;
        }

        public OrderRefusal Place(Order order, SettlementState town)
        {
            if (State == ShopState.Closed) return OrderRefusal.Closed;
            if (order == null || !(order.Wanted > 0f) || !(order.PriceEach >= 0f) || order.DaysLeft <= 0) return OrderRefusal.BadOrder;
            if (!Any(order.Good)) return OrderRefusal.WrongShop;
            foreach (Recipe r in Tuning.Recipes)
                if (r.Makes == order.Good && Runs(r) && town.MakeTier(r.Field) < r.Tier) return OrderRefusal.TownCannotMakeIt;
            Orders.Add(order);
            return OrderRefusal.None;
        }

        /// <summary>One day's work. Labour 1 is a full crew. Wages are paid whether or not there is work; finished orders are returned.</summary>
        public List<Order> Work(SettlementState town, Market market, float labour = 1f)
        {
            var finished = new List<Order>();
            Making = null; MadeToday = 0f;
            if (State == ShopState.Closed) return finished;
            DaysHere++;
            float left = Tuning.ShopLabour * labour * (1f - town.Devastation), before = left, balance = 0f;
            bool starved = false;
            foreach (Order order in Orders)
            {
                Recipe r = Find(order.Good, town);
                if (r == null) continue; // the town lost the craft: the order waits, and may run out
                float made = Make(r, market, ref left, order.Wanted - order.Made, ref balance, ref starved);
                order.Made += made;
                balance += made * order.PriceEach;
            }
            if (Choice.HasValue)
            {
                Recipe r = Find(Choice.Value, town);
                if (r != null)
                {   // Two steps: "balance += ... ref balance" would forget what the materials cost.
                    float made = Make(r, market, ref left, float.MaxValue, ref balance, ref starved);
                    balance += Sell(r, market, made);
                }
            }
            else
            {
                var tried = new HashSet<Recipe>();
                while (left > 0.001f)
                {
                    Recipe best = null;
                    foreach (Recipe r in Tuning.Recipes)
                        if (Runs(r) && !tried.Contains(r) && town.MakeTier(r.Field) >= r.Tier && r.Margin(market) > 0f
                            && (best == null || r.Margin(market) > best.Margin(market))) best = r;
                    if (best == null) break;
                    tried.Add(best);
                    // No more than the town will want: a full shelf sells nothing.
                    float room = market.Enough(best.Makes) * Tuning.ShopFills - market.Stock(best.Makes);
                    float made = Make(best, market, ref left, room, ref balance, ref starved);
                    balance += Sell(best, market, made);
                }
            }
            finished.AddRange(Orders.FindAll(o => o.Done));
            foreach (Order order in Orders) order.DaysLeft--;
            Orders.RemoveAll(o => o.Done || o.DaysLeft <= 0);

            balance -= Tuning.ShopWages * labour;
            Capital += balance;
            Profit += (balance - Profit) / Math.Min(DaysHere, Tuning.ShopMonth);
            LosingDays = Profit < 0f ? LosingDays + 1 : 0;
            State = left < before ? ShopState.Working : town.Devastation > 0.9f ? ShopState.TownInRuins : starved ? ShopState.NoMaterials : ShopState.NothingPays;
            return finished;
        }

        /// <summary>Materials it would use in a full day, for the demand that sets prices.</summary>
        public void AddNeed(SettlementState town, Market market, float[] need, float labour = 1f)
        {
            if (State == ShopState.Closed) return;
            var lines = new List<Recipe>();
            foreach (Recipe r in Tuning.Recipes)
                if (Runs(r) && town.MakeTier(r.Field) >= r.Tier && (Choice.HasValue ? r.Makes == Choice.Value : r.Margin(market) > 0f)) lines.Add(r);
            foreach (Recipe r in lines)
                foreach (Amount use in r.Uses)
                {
                    // Never more than the town needs of the product: otherwise full shops would ask for ore they won't touch.
                    float pieces = Tuning.ShopLabour * labour * (1f - town.Devastation) / lines.Count / r.Labour;
                    if (!Choice.HasValue) pieces = Math.Min(pieces, market.Need(r.Makes) * Tuning.ShopFills);
                    need[(int)use.Good] += pieces * use.Count;
                }
        }

        /// <summary>
        /// What an AI owner does after a bad season: changes to the trade that pays best here, or closes when the money is gone.
        /// The player's shops are the player's: this never touches them. Returns what happened, or null.
        /// </summary>
        public string OwnerDecides(SettlementState town, Market market)
        {
            if (PlayerOwned || Kind == ShopKind.Craftsmen) return null;
            bool losing = LosingDays >= Tuning.ShopPatience;
            // Owners look around once a month, so that high profits draw others into the same trade.
            if (State != ShopState.Closed && !losing && (DaysHere == 0 || DaysHere % Tuning.ShopMonth != 0)) return null;
            ShopKind best = Kind;
            float bestProfit = 0f;
            foreach (Recipe r in Tuning.Recipes)
            {
                if (town.MakeTier(r.Field) < r.Tier) continue;
                float room = Math.Max(0f, market.Enough(r.Makes) - market.Stock(r.Makes)) / Tuning.ShopMonth + market.Need(r.Makes) * 0.25f;
                float profit = r.Margin(market) * Math.Min(Tuning.ShopLabour, room * r.Labour) * (1f - town.Devastation) - Tuning.ShopWages;
                if (profit > bestProfit) { bestProfit = profit; best = r.Kind; }
            }
            if (State == ShopState.Closed)
            {
                if (bestProfit < Tuning.ShopOpensAt) return null;
                Start(best); Capital = Tuning.ShopCapital; State = ShopState.Working;
                return "opened";
            }
            if (!losing && (best == Kind || Capital < Tuning.ShopChangeCost || bestProfit < Profit + Tuning.ShopTempted)) return null;
            if (Capital < Tuning.ShopChangeCost)
            {
                State = ShopState.Closed; Orders.Clear(); Making = null; Profit = 0f;
                return "closed";
            }
            if (best == Kind) { LosingDays = 0; return null; }
            Capital -= Tuning.ShopChangeCost;
            Start(best);
            return "changed";
        }

        /// <summary>The player changes the trade, and pays for it. False when it can't be paid.</summary>
        public bool Convert(ShopKind kind)
        {
            if (kind == Kind || kind == ShopKind.Craftsmen || Kind == ShopKind.Craftsmen || Capital < Tuning.ShopChangeCost) return false;
            Capital -= Tuning.ShopChangeCost;
            Start(kind);
            return true;
        }

        /// <summary>What it would fetch: the building, its money, and a year's hope of profit.</summary>
        public float Worth => Math.Max(0f, Tuning.ShopBuilding + Capital + Math.Max(0f, Profit) * 84f);

        private void Start(ShopKind kind) { Kind = kind; Choice = null; Orders.Clear(); LosingDays = 0; Profit = 0f; DaysHere = 0; }

        private float Make(Recipe r, Market market, ref float left, float most, ref float balance, ref bool starved)
        {
            float byMaterial = float.MaxValue;
            foreach (Amount use in r.Uses) byMaterial = Math.Min(byMaterial, market.Stock(use.Good) / use.Count);
            float wish = Math.Min(left / r.Labour, most);
            float pieces = Math.Max(0f, Math.Min(wish, byMaterial));
            if (wish > 0f && byMaterial < wish * 0.5f) starved = true;
            if (pieces <= 0f) return 0f;
            foreach (Amount use in r.Uses) balance -= market.Take(use.Good, use.Count * pieces) * market.Price(use.Good);
            left -= pieces * r.Labour;
            balance -= pieces * r.Labour * Tuning.PieceWage(r.Tier);
            if (Making == null) { Making = r.Makes; MadeToday = pieces; }
            return pieces;
        }

        private static float Sell(Recipe r, Market market, float pieces)
        {
            market.Add(r.Makes, pieces);
            return pieces * market.Price(r.Makes) * Tuning.ShopSellsAt;
        }

        private bool Any(Good good) { foreach (Recipe r in Tuning.Recipes) if (r.Makes == good && Runs(r)) return true; return false; }

        private Recipe Find(Good good, SettlementState town)
        {
            foreach (Recipe r in Tuning.Recipes) if (r.Makes == good && Runs(r) && town.MakeTier(r.Field) >= r.Tier) return r;
            return null;
        }
    }

    /// <summary>One thing a shop could make, for a menu.</summary>
    public sealed class ShopChoiceRow
    {
        public Good Good;
        public bool CanMake;
        public int NeedsTier, TownTier;
        /// <summary>Per day with a full crew and enough materials, after wages.</summary>
        public float ExpectedProfit;
        public bool MaterialsHere;
    }

    /// <summary>One line of the workshop list: plain data, no game types and no text to translate.</summary>
    public sealed class ShopRow
    {
        public string Id, Town, Owner;
        public bool Yours;
        public ShopKind Kind;
        public ShopState State;
        public Good? Making;
        public float MadePerDay, Profit, Capital, Worth;
        public int OpenOrders;
        public IReadOnlyList<ShopChoiceRow> Choices;

        public static ShopRow Of(Workshop shop, SettlementState town, Market market)
        {
            var choices = new List<ShopChoiceRow>();
            foreach (Recipe r in Tuning.Recipes)
            {
                if (!shop.Runs(r)) continue;
                bool here = true;
                foreach (Amount use in r.Uses) here &= market.Stock(use.Good) >= use.Count;
                choices.Add(new ShopChoiceRow
                {
                    Good = r.Makes, NeedsTier = r.Tier, TownTier = town.MakeTier(r.Field), CanMake = town.MakeTier(r.Field) >= r.Tier, MaterialsHere = here,
                    ExpectedProfit = r.Margin(market) * Tuning.ShopLabour * (1f - town.Devastation) - Tuning.ShopWages
                });
            }
            return new ShopRow
            {
                Id = shop.Id, Town = town.Id, Owner = shop.Owner, Yours = shop.PlayerOwned, Kind = shop.Kind, State = shop.State, Making = shop.Making,
                MadePerDay = shop.MadeToday, Profit = shop.Profit, Capital = shop.Capital, Worth = shop.Worth, OpenOrders = shop.Orders.Count, Choices = choices
            };
        }
    }
}
