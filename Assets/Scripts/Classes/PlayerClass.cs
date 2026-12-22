using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>What you do for a living, picked once when you enter a world for the first time. Saved by number: new ones only at the end.</summary>
    public enum PlayerClass : byte { Survivor, Engineer, Miner, Brawler }

    /// <summary>Every number of the classes in one place (Oliver, 22 Dec 2026). The class screen writes its texts from these, so they always agree.</summary>
    public static class ClassSettings
    {
        /// <summary>Every class but the Survivor starts at this level in one skill.</summary>
        public const int HeadStart = 25;

        // ---- Engineer: excels at crafting, weak in a fight -----------------------------------------------------------
        /// <summary>Its special trait: this chance that anything it crafts comes out double. Flat: nothing makes it better.</summary>
        public static float DoubleCraft = 0.10f;
        /// <summary>Chance that a knife or saw is not worn by a recipe.</summary>
        public static float ToolSpared = 0.5f;
        /// <summary>Enemies that have not noticed it yet see it from this share of the usual way off.</summary>
        public static float EngineerSeen = 0.8f;
        public static float EngineerDamage = 0.8f;
        public static int EngineerHealth = -4;      // half-hearts

        // ---- Miner: sees in the dark, short of breath ----------------------------------------------------------------
        /// <summary>Its special trait: a cool light only the Miner sees, this many blocks round, and this much less of the night.</summary>
        public static float SightRadius = 34f, SightNight = 0.38f;
        public static Color SightColour = new Color(0.46f, 0.56f, 0.70f);
        public static float DigSpeed = 1.2f;        // rock and ore
        public static float MinerStamina = 0.6f, MinerRecovery = 0.65f;

        // ---- Brawler: excels in a fight, hungry and slow -------------------------------------------------------------
        /// <summary>Its special trait: this chance to block a hit completely, and the chance below half health.</summary>
        public static float Block = 0.15f, BlockWhenLow = 0.30f;
        public static float BrawlerDamage = 1.2f;
        public static int BrawlerHealth = 6;        // half-hearts
        public static float BrawlerHunger = 1.4f;   // food runs out this much faster
        public static float BrawlerRun = 0.85f;     // sprinting only
    }

    /// <summary>One line on the class screen.</summary>
    public sealed class Trait
    {
        public enum Kind { Special, Good, Bad }
        public readonly Kind Type;
        public readonly string Name, Text;
        public Trait(Kind type, string name, string text) { Type = type; Name = name; Text = text; }
    }

    /// <summary>What a class is called and what it can and cannot do, for the class screen.</summary>
    public sealed class ClassInfo
    {
        public PlayerClass Id;
        public string Name, About;
        public Skill? HeadStart;
        public Trait[] Traits;
    }

    /// <summary>
    /// What the classes do. Each question takes the player or its class; a Survivor (and any old world) gets the answer that changes nothing.
    /// Crafting, blows and blocked hits are decided by the host, "as" the player who did it, like the skills (Skills/Skills.cs).
    /// Health, stamina, food, speed and night sight belong to your own game.
    /// </summary>
    public static class Classes
    {
        public static readonly PlayerClass[] All = { PlayerClass.Survivor, PlayerClass.Engineer, PlayerClass.Miner, PlayerClass.Brawler };

        /// <summary>From a save or a message: an unknown number is a Survivor.</summary>
        public static PlayerClass From(int id) => id >= 0 && id < All.Length ? (PlayerClass)id : PlayerClass.Survivor;

        static PlayerClass Mine => GameManager.Instance?.Local?.Class ?? PlayerClass.Survivor;
        static PlayerState Doer { get { var gm = GameManager.Instance; return gm == null ? null : gm.Acting ?? gm.Local; } }

        static string Pct(float share) => Mathf.RoundToInt(Mathf.Abs(share) * 100f) + "%";
        static string Hearts(int halves) => (Mathf.Abs(halves) * 0.5f).ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + " hearts";

        static ClassInfo[] infos;
        public static ClassInfo Info(PlayerClass c) => (infos ??= Describe())[(int)c];

        static ClassInfo[] Describe()
        {
            const Trait.Kind Special = Trait.Kind.Special, Good = Trait.Kind.Good, Bad = Trait.Kind.Bad;
            string start = "starts at level " + ClassSettings.HeadStart;
            return new[]
            {
                new ClassInfo
                {
                    Id = PlayerClass.Survivor, Name = "Survivor",
                    About = "You washed up here with two hands and no plan. Whatever you become, you will have earned all of it.",
                    Traits = new Trait[0],
                },
                new ClassInfo
                {
                    Id = PlayerClass.Engineer, Name = "Engineer", HeadStart = Skill.Sneaking,
                    About = "If it has bolts, you can build it. If it has teeth, you would rather be somewhere else.",
                    Traits = new[]
                    {
                        new Trait(Special, "Spare parts", Pct(ClassSettings.DoubleCraft) + " chance that anything you craft comes out double"),
                        new Trait(Good, "Careful hands", "knives and saws last twice as long in recipes"),
                        new Trait(Good, "Easy to miss", "enemies notice you from " + Pct(1f - ClassSettings.EngineerSeen) + " less far"),
                        new Trait(Good, "Light feet", "Sneaking " + start),
                        new Trait(Bad, "Weak arm", "-" + Pct(1f - ClassSettings.EngineerDamage) + " damage"),
                        new Trait(Bad, "Fragile", "-" + Hearts(ClassSettings.EngineerHealth)),
                    },
                },
                new ClassInfo
                {
                    Id = PlayerClass.Miner, Name = "Miner", HeadStart = Skill.Mining,
                    About = "Raised underground, where the lamp oil always ran out first. The dark is home. The stairs are not.",
                    Traits = new[]
                    {
                        new Trait(Special, "Night eyes", "you see in the dark, at night and in caves"),
                        new Trait(Good, "Pick hand", "digs rock and ore " + Pct(ClassSettings.DigSpeed - 1f) + " faster"),
                        new Trait(Good, "Old trade", "Mining " + start),
                        new Trait(Bad, "Short of breath", "-" + Pct(1f - ClassSettings.MinerStamina) + " stamina"),
                        new Trait(Bad, "Coal lungs", "stamina comes back " + Pct(1f - ClassSettings.MinerRecovery) + " slower"),
                    },
                },
                new ClassInfo
                {
                    Id = PlayerClass.Brawler, Name = "Brawler", HeadStart = Skill.Combat,
                    About = "You have been hit by everything there is, and most of it regretted it. Dinner had better be big.",
                    Traits = new[]
                    {
                        new Trait(Special, "Iron guard", Pct(ClassSettings.Block) + " chance to block a hit, " + Pct(ClassSettings.BlockWhenLow) + " below half health"),
                        new Trait(Good, "Hard hitter", "+" + Pct(ClassSettings.BrawlerDamage - 1f) + " damage"),
                        new Trait(Good, "Thick skin", "+" + Hearts(ClassSettings.BrawlerHealth)),
                        new Trait(Good, "Old fighter", "Combat " + start),
                        new Trait(Bad, "Big appetite", "food runs out " + Pct(ClassSettings.BrawlerHunger - 1f) + " faster"),
                        new Trait(Bad, "Heavy boots", "runs " + Pct(1f - ClassSettings.BrawlerRun) + " slower"),
                    },
                },
            };
        }

        /// <summary>The first time a player enters a world with this class.</summary>
        public static void GiveHeadStart(PlayerClass c, SkillSet skills)
        {
            if (Info(c).HeadStart is Skill s && skills.Level(s) < ClassSettings.HeadStart) skills.SetLevel(s, ClassSettings.HeadStart);
        }

        // ---- your own game -------------------------------------------------------------------------------------------

        /// <summary>Half-hearts more or less than anyone else.</summary>
        public static int Health(PlayerClass c) => c == PlayerClass.Engineer ? ClassSettings.EngineerHealth : c == PlayerClass.Brawler ? ClassSettings.BrawlerHealth : 0;
        public static int MyHealth => Health(Mine);
        /// <summary>Times the sprint speed.</summary>
        public static float RunSpeed => Mine == PlayerClass.Brawler ? ClassSettings.BrawlerRun : 1f;
        /// <summary>Times the whole stamina bar, and how fast it fills.</summary>
        public static float Stamina => Mine == PlayerClass.Miner ? ClassSettings.MinerStamina : 1f;
        public static float Recovery => Mine == PlayerClass.Miner ? ClassSettings.MinerRecovery : 1f;
        /// <summary>How fast food runs out.</summary>
        public static float Hunger => Mine == PlayerClass.Brawler ? ClassSettings.BrawlerHunger : 1f;
        /// <summary>Times the digging speed.</summary>
        public static float DigSpeed(BlockType block) => Mine == PlayerClass.Miner && Mining.IsRock(BlockInfo.BaseOre(block)) ? ClassSettings.DigSpeed : 1f;
        /// <summary>You see in the dark (Lighting/LightSystem.cs and Weather/WeatherSystem.cs show it).</summary>
        public static bool NightEyes => Mine == PlayerClass.Miner;

        // ---- the host ------------------------------------------------------------------------------------------------

        /// <summary>Times the damage of the player being acted for.</summary>
        public static float Damage(PlayerClass c) => c == PlayerClass.Engineer ? ClassSettings.EngineerDamage : c == PlayerClass.Brawler ? ClassSettings.BrawlerDamage : 1f;

        /// <summary>How far away calm enemies notice this class, as a share of the usual distance.</summary>
        public static float SeenFrom(PlayerClass c) => c == PlayerClass.Engineer ? ClassSettings.EngineerSeen : 1f;

        public static float BlockChance(PlayerClass c, int health, int cap) =>
            c != PlayerClass.Brawler ? 0f : health * 2 < cap ? ClassSettings.BlockWhenLow : ClassSettings.Block;

        /// <summary>Does this hit bounce off?</summary>
        public static bool Blocks(PlayerClass c, int health, int cap) => Random.value < BlockChance(c, health, cap);

        /// <summary>The recipe being made now does not wear its knife or saw.</summary>
        public static bool SparesTool() => Doer != null && Doer.Class == PlayerClass.Engineer && Random.value < ClassSettings.ToolSpared;

        /// <summary>How many of these crafts come out double for this player.</summary>
        public static int LuckyCrafts(PlayerClass c, Recipe recipe, int crafts)
        {
            if (c != PlayerClass.Engineer || recipe == null || !CanDouble(recipe)) return 0;
            int n = 0;
            for (int i = 0; i < crafts; i++) if (Random.value < ClassSettings.DoubleCraft) n++;
            return n;
        }

        // ---- which recipes can come out double -----------------------------------------------------------------------

        static HashSet<Recipe> circles;

        /// <summary>
        /// Not the recipes you can turn back again (ingots to a block and back): going round in circles would make things out of nothing.
        /// </summary>
        public static bool CanDouble(Recipe r)
        {
            if (circles == null)
            {
                circles = new HashSet<Recipe>();
                var leads = new Dictionary<ushort, List<ushort>>();
                void Edge(ushort from, ushort to) { if (!leads.TryGetValue(from, out var l)) leads[from] = l = new List<ushort>(); l.Add(to); }
                foreach (var x in Recipes.All) foreach (ushort i in Uses(x)) Edge(i, x.Output);
                foreach (var x in Recipes.Smelting) Edge(x.Input, x.Output);
                foreach (var x in Recipes.All)
                {
                    var seen = new HashSet<ushort> { x.Output };
                    var next = new Stack<ushort>(seen);
                    while (next.Count > 0)
                        if (leads.TryGetValue(next.Pop(), out var l)) foreach (ushort to in l) if (seen.Add(to)) next.Push(to);
                    foreach (ushort i in Uses(x)) if (seen.Contains(i)) { circles.Add(x); break; }
                }
            }
            return !circles.Contains(r);
        }

        /// <summary>What a recipe uses up (not the knife or saw).</summary>
        static IEnumerable<ushort> Uses(Recipe r)
        {
            if (r.Pattern == null) { foreach (ushort i in r.Ingredients) if (!ItemInfo.IsCraftingTool(i)) yield return i; }
            else foreach (var kv in r.Key) if (kv.Key != '.' && !ItemInfo.IsCraftingTool(kv.Value)) yield return kv.Value;
        }
    }
}
