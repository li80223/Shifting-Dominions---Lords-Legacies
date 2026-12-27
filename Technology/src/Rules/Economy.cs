using System;
using System.Collections.Generic;

namespace OverhaulTechnology.Rules
{
    /// <summary>Goods by group. Gear comes in three grades: plain (tiers 1 and 2), good (3 and 4) and fine (5 and 6).</summary>
    public enum Good
    {
        Food, Drink, Ore, Wood, Fibre, Hides, Horses, Cloth, Leather, Tools, Luxury,
        PlainWeapons, GoodWeapons, FineWeapons, PlainArmour, GoodArmour, FineArmour, PlainBows, GoodBows, FineBows
    }

    public readonly struct GoodInfo
    {
        /// <summary>Its usual price, and what 1,000 prosperity use per day in peace.</summary>
        public readonly float Value, Need;
        /// <summary>The lowest and highest price, as a share of the value.</summary>
        public readonly float Low, High;
        /// <summary>Part of the stock that rots, rusts or is lost each day.</summary>
        public readonly float Spoils;
        public readonly bool IsGear;
        public GoodInfo(float value, float need, float low, float high, float spoils, bool isGear)
        {
            Value = value; Need = need; Low = low; High = high; Spoils = spoils; IsGear = isGear;
        }
    }

    /// <summary>One town's shelves and prices.</summary>
    public sealed class Market
    {
        public static readonly int Goods = Enum.GetValues(typeof(Good)).Length;
        private readonly float[] _stock = new float[Goods], _price = new float[Goods], _need = new float[Goods], _workNeed = new float[Goods], _coming = new float[Goods];

        public Market()
        {
            for (int g = 0; g < Goods; g++) _price[g] = Tuning.Info((Good)g).Value;
        }

        public float Stock(Good good) => _stock[(int)good];
        public float Price(Good good) => _price[(int)good];
        /// <summary>Price as a share of the usual one.</summary>
        public float Dearness(Good good) => Price(good) / Tuning.Info(good).Value;
        /// <summary>What people and workshops would use per day if they could.</summary>
        public float Need(Good good) => _need[(int)good] + _workNeed[(int)good];
        /// <summary>On the way here with caravans, so that they don't all bring the same.</summary>
        public float Coming(Good good) => _coming[(int)good];
        /// <summary>The stock at which a good has its usual price.</summary>
        public float Enough(Good good) => Need(good) * Tuning.EnoughDays;

        public void Add(Good good, float amount) { if (amount > 0f) _stock[(int)good] += amount; }
        /// <summary>Takes at most what is there, and says how much that was.</summary>
        public float Take(Good good, float amount)
        {
            float taken = Math.Max(0f, Math.Min(amount, _stock[(int)good]));
            _stock[(int)good] -= taken;
            return taken;
        }
        public void Expect(Good good, float amount) => _coming[(int)good] = Math.Max(0f, _coming[(int)good] + amount);

        /// <summary>The workshops' wish for materials today. It moves prices and is never eaten by the people.</summary>
        public void SetWorkNeed(Good good, float perDay) => _workNeed[(int)good] = Math.Max(0f, perDay);

        /// <summary>
        /// The people use goods for a day. War is 0 in peace and 1 in a great war: it raises the need for gear and horses.
        /// Dear goods are used less, food hardly so. Returns the share of the food they wanted and got.
        /// </summary>
        public float Consume(float prosperity, float war)
        {
            float fed = 1f;
            for (int g = 0; g < Goods; g++)
            {
                var good = (Good)g;
                GoodInfo info = Tuning.Info(good);
                float need = info.Need * prosperity / 1000f * (info.IsGear || good == Good.Horses ? 1f + war * Tuning.WarNeed : 1f);
                _need[g] = need;
                float wish = need * (float)Math.Pow(Dearness(good), good == Good.Food ? -Tuning.FoodThrift : -Tuning.Thrift);
                float got = Take(good, wish);
                if (good == Good.Food && need > 0f) fed = Math.Min(1f, got / (need * Tuning.LeanFood));
                _stock[g] *= 1f - info.Spoils;
            }
            return fed;
        }

        /// <summary>Prices follow need and stock, a step each day.</summary>
        public void Reprice()
        {
            for (int g = 0; g < Goods; g++)
            {
                var good = (Good)g;
                GoodInfo info = Tuning.Info(good);
                float low = info.Low, high = info.High;
                if (info.IsGear && Tuning.Choice.NarrowGearPrices) { low = 0.8f; high = 1.3f; }
                float enough = Enough(good);
                float wanted = enough <= 0f ? low : (float)Math.Pow(enough / Math.Max(_stock[g], enough * 0.001f), Tuning.PriceCurve);
                wanted = info.Value * Math.Max(low, Math.Min(high, wanted));
                _price[g] += (wanted - _price[g]) * Tuning.PriceStep;
            }
        }
    }

    public sealed class Caravan
    {
        /// <summary>The town it is in or left, and the one it is going to.</summary>
        public int From, To;
        /// <summary>0 when it stands in To, ready to trade.</summary>
        public float DaysLeft;
        public readonly float[] Cargo = new float[Market.Goods];
        public float Paid, Profit;
        public int Trips;
        public Caravan(int at) { From = To = at; }
    }

    /// <summary>
    /// What a caravan buys and where it takes it. Roads are Map's: the days come from outside and are never shortened here.
    /// Longer roads are answered by bigger loads or more caravans.
    /// </summary>
    public static class Caravans
    {
        public static float Load => Tuning.CaravanLoad * (Tuning.Choice.LongRoads == LongRoadAnswer.BiggerLoads ? Tuning.LongRoadFactor : 1f);
        public static float Purse => Tuning.CaravanPurse * (Tuning.Choice.LongRoads == LongRoadAnswer.BiggerLoads ? Tuning.LongRoadFactor : 1f);
        public static int Count(int usual) => (int)Math.Round(usual * (Tuning.Choice.LongRoads == LongRoadAnswer.MoreCaravans ? Tuning.LongRoadFactor : 1f));

        public static void Sell(Caravan c, Market here)
        {
            float earned = 0f;
            for (int g = 0; g < Market.Goods; g++)
            {
                if (c.Cargo[g] <= 0f) continue;
                here.Expect((Good)g, -c.Cargo[g]);
                here.Add((Good)g, c.Cargo[g]);
                earned += c.Cargo[g] * here.Price((Good)g);
                c.Cargo[g] = 0f;
            }
            c.Profit += earned - c.Paid;
            c.Paid = 0f;
        }

        /// <summary>A robbed caravan never arrives: nobody should wait for its goods.</summary>
        public static void Rob(Caravan c, Market goal)
        {
            for (int g = 0; g < Market.Goods; g++) { goal.Expect((Good)g, -c.Cargo[g]); c.Cargo[g] = 0f; }
            c.Profit -= c.Paid;
            c.Paid = 0f;
        }

        /// <summary>Loads up and sets out for the town that pays best per day on the road. Stays, and returns false, when none pays.</summary>
        public static bool SetOut(Caravan c, IReadOnlyList<Market> towns, IReadOnlyList<int> known, Func<int, int, float> days)
        {
            int here = c.To, best = -1;
            float bestPerDay = Tuning.CaravanDailyCost;
            foreach (int to in known)
            {
                if (to == here) continue;
                float perDay = Fill(towns[here], towns[to], null, out _) / (days(here, to) + Tuning.CaravanStay);
                if (perDay > bestPerDay) { bestPerDay = perDay; best = to; }
            }
            if (best < 0) return false;
            Fill(towns[here], towns[best], c.Cargo, out c.Paid);
            for (int g = 0; g < Market.Goods; g++) towns[best].Expect((Good)g, c.Cargo[g]);
            c.From = here; c.To = best; c.DaysLeft = days(here, best) + Tuning.CaravanStay; c.Trips++;
            return true;
        }

        /// <summary>The best load for one road, and what it should earn. Buys it when cargo is given.</summary>
        private static float Fill(Market from, Market to, float[] cargo, out float paid)
        {
            float room = Load, purse = Purse, gain = 0f;
            paid = 0f;
            int done = 0;
            while (room > 0.01f && purse > 0.01f)
            {
                int best = -1;
                float bestGain = 0f;
                for (int g = 0; g < Market.Goods; g++)
                {
                    if ((done & (1 << g)) != 0) continue;
                    float each = to.Price((Good)g) - from.Price((Good)g);
                    // By share of the purse or of the room, whichever runs out first.
                    float worth = each * Math.Min(Purse / from.Price((Good)g), Load);
                    if (each > Tuning.CaravanMargin * from.Price((Good)g) && worth > bestGain) { best = g; bestGain = worth; }
                }
                if (best < 0) break;
                done |= 1 << best;
                var good = (Good)best;
                float price = from.Price(good);
                float spare = from.Stock(good) - from.Enough(good) * Tuning.CaravanLeaves;
                float wanted = to.Enough(good) * Tuning.CaravanFills - to.Stock(good) - to.Coming(good);
                float amount = Math.Min(Math.Min(spare, wanted), Math.Min(room, purse / price));
                if (amount <= 0f) continue;
                if (cargo != null) cargo[best] = from.Take(good, amount);
                room -= amount; purse -= amount * price; paid += amount * price;
                gain += amount * (to.Price(good) - price);
            }
            return gain;
        }
    }
}
