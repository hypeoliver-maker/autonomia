using System;
using UnityEngine;

namespace Autonomia
{
    /// <summary>What one kind of food does while it lasts. Health in half-hearts.</summary>
    public sealed class FoodStats
    {
        public int Health;       // more hearts
        public float Stamina;    // a longer stamina bar
        public float Heal;       // half-hearts healed every 10 seconds
        public float Minutes;
        public FoodStats(int health, float stamina, float heal, float minutes) { Health = health; Stamina = stamina; Heal = heal; Minutes = minutes; }
    }

    /// <summary>Something you ate and how many seconds of it are left (saved, and sent to the host).</summary>
    [Serializable]
    public struct Meal
    {
        public ushort id;
        public float left;
    }

    /// <summary>
    /// The food system (Oliver, 22 Dec 2026: no hunger to keep up, like Valheim). You never starve. You can have three
    /// different foods in you at once; each gives more hearts, more stamina and healing for a while, and gets weaker
    /// as it runs out. Better cooking gives more. You can eat the same thing again once it is half gone. Dying empties you.
    /// </summary>
    public static class Meals
    {
        public const int Slots = 3;
        /// <summary>A food can be topped up, or make room for another, below this share of its time.</summary>
        public const float EatAgain = 0.5f;

        /// <summary>Every food's numbers: hearts (halves), stamina, healing per 10 s, minutes. Null if you can't eat it.</summary>
        public static FoodStats Of(ushort id)
        {
            switch ((ItemId)id)
            {
                // Raw meat: better than nothing.
                case ItemId.RawFish: case ItemId.RawChicken: case ItemId.RawMeat: return Raw;
                // Picked from the ground: a little stamina.
                case ItemId.Berries: return Berries;
                case ItemId.CaveMushroom: return Mushroom;
                case ItemId.RoastedMushroom: return RoastedMushroom;
                case ItemId.Kale: return Kale;
                case ItemId.Onion: return Onion;
                case ItemId.Beetroot: return Beetroot;
                case ItemId.Beans: return Beans;
                // From the fire.
                case ItemId.CookedFish: return CookedFish;
                case ItemId.CookedChicken: return CookedChicken;
                case ItemId.CookedMeat: return CookedMeat;
                case ItemId.Bread: return Bread;
                // Real cooking.
                case ItemId.GardenSalad: return GardenSalad;
                case ItemId.ChickenSoup: return ChickenSoup;
                case ItemId.FishAndGreens: return FishAndGreens;
                case ItemId.HeartyStew: return HeartyStew;
                case ItemId.HunterSandwich: return HunterSandwich;
                case ItemId.Cheeseburger: return Cheeseburger;   // dev mode only
            }
            return null;
        }

        //                                                       hearts/2  stamina  heal/10 s  minutes
        static readonly FoodStats Raw            = new FoodStats( 1,  3f, 0f,  5f);
        static readonly FoodStats Berries        = new FoodStats( 1, 10f, 1f,  8f);
        static readonly FoodStats Mushroom       = new FoodStats( 2,  8f, 1f,  8f);   // from the caves: a snack for miners
        static readonly FoodStats RoastedMushroom= new FoodStats( 3, 14f, 1f, 12f);
        static readonly FoodStats Kale           = new FoodStats( 1,  9f, 1f,  8f);
        static readonly FoodStats Onion          = new FoodStats( 1, 11f, 1f,  8f);
        static readonly FoodStats Beetroot       = new FoodStats( 1, 13f, 1f, 10f);
        static readonly FoodStats Beans          = new FoodStats( 2,  9f, 1f, 10f);
        static readonly FoodStats CookedFish     = new FoodStats( 3, 12f, 1f, 12f);
        static readonly FoodStats CookedChicken  = new FoodStats( 4,  6f, 2f, 12f);
        static readonly FoodStats CookedMeat     = new FoodStats( 5,  5f, 1f, 14f);
        static readonly FoodStats Bread          = new FoodStats( 3, 18f, 1f, 18f);
        static readonly FoodStats GardenSalad    = new FoodStats( 2, 28f, 1f, 18f);
        static readonly FoodStats ChickenSoup    = new FoodStats( 7, 10f, 4f, 20f);
        static readonly FoodStats FishAndGreens  = new FoodStats( 5, 24f, 2f, 20f);
        static readonly FoodStats HeartyStew     = new FoodStats(10,  8f, 2f, 25f);
        static readonly FoodStats HunterSandwich = new FoodStats( 8, 20f, 3f, 25f);
        static readonly FoodStats Cheeseburger   = new FoodStats(20, 50f, 10f, 30f);

        public static bool IsFood(ushort id) => Of(id) != null;
        public static float FullSeconds(ushort id) => (Of(id)?.Minutes ?? 0f) * 60f;

        /// <summary>One number for how good a food is: 0 for things you can't eat.</summary>
        public static int Quality(ushort id) { var f = Of(id); return f == null ? 0 : Mathf.Max(1, Mathf.RoundToInt(f.Health + f.Stamina / 3f + f.Heal)); }

        /// <summary>How much of a food still works: nearly all of it for most of its time, then it drops away (Valheim's curve).</summary>
        public static float Strength(Meal m)
        {
            float full = FullSeconds(m.id);
            return full <= 0f || m.left <= 0f ? 0f : Mathf.Pow(Mathf.Clamp01(m.left / full), 0.3f);
        }

        public static float Share(Meal m) { float full = FullSeconds(m.id); return full <= 0f ? 0f : Mathf.Clamp01(m.left / full); }

        public static int Health(Meal[] meals) { float n = 0f; if (meals != null) foreach (var m in meals) if (m.left > 0f && Of(m.id) is FoodStats f) n += f.Health * Strength(m); return Mathf.RoundToInt(n); }
        public static float Stamina(Meal[] meals) { float n = 0f; if (meals != null) foreach (var m in meals) if (m.left > 0f && Of(m.id) is FoodStats f) n += f.Stamina * Strength(m); return n; }
        /// <summary>Half-hearts a second.</summary>
        public static float Healing(Meal[] meals) { float n = 0f; if (meals != null) foreach (var m in meals) if (m.left > 0f && Of(m.id) is FoodStats f) n += f.Heal * 0.1f; return n; }

        /// <summary>The slot this food would go in, or -1 and why not.</summary>
        static int SlotFor(Meal[] meals, ushort id, out string why)
        {
            why = null;
            if (!IsFood(id)) { why = ""; return -1; }
            for (int i = 0; i < Slots; i++)
                if (meals[i].left > 0f && meals[i].id == id)
                {
                    if (id == (ushort)ItemId.Cheeseburger || Share(meals[i]) < EatAgain) return i;
                    why = "You just had " + ItemInfo.Name(id).ToLowerInvariant() + ". Try something else";
                    return -1;
                }
            for (int i = 0; i < Slots; i++) if (meals[i].left <= 0f) return i;
            int worst = -1; float least = id == (ushort)ItemId.Cheeseburger ? 2f : EatAgain;
            for (int i = 0; i < Slots; i++) if (Share(meals[i]) < least) { least = Share(meals[i]); worst = i; }
            if (worst < 0) why = "You are full";
            return worst;
        }

        public static bool CanEat(Meal[] meals, ushort id, out string why) => SlotFor(meals, id, out why) >= 0;

        public static bool Eat(Meal[] meals, ushort id)
        {
            int slot = SlotFor(meals, id, out _);
            if (slot < 0) return false;
            meals[slot] = new Meal { id = id, left = FullSeconds(id) };
            return true;
        }

        /// <summary>Copies saved meals in (null, a wrong length or an unknown food: that slot is empty).</summary>
        public static void Load(Meal[] into, Meal[] saved)
        {
            for (int i = 0; i < Slots; i++)
            {
                into[i] = saved != null && i < saved.Length && IsFood(saved[i].id) ? saved[i] : default;
                into[i].left = Mathf.Clamp(into[i].left, 0f, FullSeconds(into[i].id));
            }
        }

        /// <summary>For the tooltip: "+4 hearts, +8 stamina, heals 1 heart every 10 s, 25 min".</summary>
        public static string Describe(ushort id)
        {
            var f = Of(id);
            if (f == null) return null;
            string s = $"+{f.Health * 0.5f:0.#} {(f.Health == 2 ? "heart" : "hearts")}, +{f.Stamina:0} stamina";
            if (f.Heal > 0f) s += $"\nHeals {f.Heal * 0.5f:0.#} {(f.Heal == 2f ? "heart" : "hearts")} every 10 s";
            return s + $"\nLasts {f.Minutes:0} min";
        }
    }
}
