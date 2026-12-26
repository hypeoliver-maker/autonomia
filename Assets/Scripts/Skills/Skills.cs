using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>What you get better at by doing it. Saved by position: new ones only at the end.</summary>
    public enum Skill { Combat, Stamina, Running, Sneaking, Mining, Harvesting }

    /// <summary>
    /// Every number of the skills in one place. Everything goes in a straight line from level 0 to level 100.
    /// The level curve is Valheim's; "only rock nobody placed counts" and the double drops are mcMMO's.
    /// </summary>
    public static class SkillSettings
    {
        public const int MaxLevel = 100;
        /// <summary>A sound and a notification every so many levels.</summary>
        public const int Milestone = 5;

        // ---- what a level 100 player gets (level 0: nothing) ---------------------------------------------------------
        public static float CombatDamage = 0.5f;      // this much more damage
        public static float StaminaSaved = 0.4f;      // everything that costs stamina costs this much less
        public static float RunFaster = 0.25f;        // sprinting only
        public static float MiningDouble = 0.275f;    // chance of a second drop
        public static float HarvestDouble = 0.5f;     // chance of a second crop, and per piece of raw rubber

        /// <summary>Crouched, enemies that have not noticed you yet see you only this share of the usual way off.</summary>
        public static float SneakSeen = 0.75f, SneakSeenBest = 0.35f;

        // ---- experience ----------------------------------------------------------------------------------------------
        public static float HitEnemy = 3f, HitAnimal = 1f;
        public static float PerStamina = 0.05f;       // per point used
        public static float RunSecond = 0.25f;
        public static float SneakSecond = 0.1f;       // on the move, nobody near
        public static float SneakNearSecond = 1f;     // an enemy would have seen you standing up
        public static float MineStone = 0.5f, MineOre = 3f, MineWideStone = 0.1f;   // the extra stone of a drill's wide modes counts for little
        public static float PickCrop = 2f, TapRubber = 2f;

        /// <summary>Dying loses this much of the experience in every skill (Oliver, 26 Dec 2026).</summary>
        public static float LostOnDeath = 0.33f;

        /// <summary>A level takes this many times what it takes in Valheim: a skill is the work of a whole game (Oliver, 26 Dec 2026).</summary>
        public const float Slower = 5f;

        /// <summary>Experience from this level to the next: Valheim's 0.5 x (level + 1)^1.5 + 0.5, times Slower. About 1,950 to level 20, 18,000 to 50, 101,000 to 100.</summary>
        public static float ToNext(int level) => Slower * (0.5f * Mathf.Pow(level + 1, 1.5f) + 0.5f);
    }

    /// <summary>One player's skills: experience per skill, and the level that makes.</summary>
    public sealed class SkillSet
    {
        public static readonly int Count = System.Enum.GetValues(typeof(Skill)).Length;

        static readonly float[] Needed = BuildNeeded();
        static float[] BuildNeeded()
        {
            var a = new float[SkillSettings.MaxLevel + 1];
            for (int i = 1; i < a.Length; i++) a[i] = a[i - 1] + SkillSettings.ToNext(i - 1);
            return a;
        }

        /// <summary>All the experience it takes to reach this level.</summary>
        public static float ExperienceFor(int level) => Needed[Mathf.Clamp(level, 0, SkillSettings.MaxLevel)];

        readonly float[] xp = new float[Count];
        /// <summary>Goes up with every change, so the host knows when to tell a friend.</summary>
        public int Version { get; private set; }

        public int Level(Skill s)
        {
            int i = System.Array.BinarySearch(Needed, xp[(int)s]);
            return i >= 0 ? i : ~i - 1;
        }

        /// <summary>How far from this level to the next, 0 to 1. Full at the last level.</summary>
        public float Progress(Skill s)
        {
            int level = Level(s);
            return level >= SkillSettings.MaxLevel ? 1f : Mathf.Clamp01((xp[(int)s] - Needed[level]) / (Needed[level + 1] - Needed[level]));
        }

        /// <summary>This share of the experience in every skill is gone (dying).</summary>
        public void Lose(float share)
        {
            for (int i = 0; i < xp.Length; i++) xp[i] *= 1f - Mathf.Clamp01(share);
            Version++;
        }

        /// <summary>0 at level 0, 1 at level 100.</summary>
        public float Share(Skill s) => Level(s) / (float)SkillSettings.MaxLevel;

        public void Add(Skill s, float amount)
        {
            if (!(amount > 0f)) return;
            xp[(int)s] = Mathf.Min(xp[(int)s] + amount, Needed[SkillSettings.MaxLevel]);
            Version++;
        }

        public float[] Export() => (float[])xp.Clone();

        /// <summary>From a save or the host. Older worlds have none: everything starts at 0.</summary>
        public void Import(float[] from)
        {
            for (int i = 0; i < xp.Length; i++)
                xp[i] = from != null && i < from.Length && from[i] > 0f ? Mathf.Min(from[i], Needed[SkillSettings.MaxLevel]) : 0f;
            Version++;
        }

        public void SetLevel(Skill s, int level) { xp[(int)s] = ExperienceFor(level); Version++; }
    }

    /// <summary>
    /// What the skills do. The host (or single player) owns them: mining, harvesting and hits run there "as" the player who
    /// did it (GameManager.ActAs), so they find the right skills by themselves. Running and stamina are used on your own game,
    /// which has a copy from the host.
    /// </summary>
    public static class Skills
    {
        static PlayerState Doer { get { var gm = GameManager.Instance; return gm == null ? null : gm.Acting ?? gm.Local; } }
        static SkillSet Mine => GameManager.Instance?.Local.Skills;

        static bool Learns(PlayerState p) => p != null && Net.IsAuthority && !IsDev(p);
        static bool IsDev(PlayerState p) => p.IsLocal ? GameManager.Instance.Player.DevMode : p.DevMode;

        // ---- your own game ---------------------------------------------------------------------------------------

        /// <summary>Times the sprint speed.</summary>
        public static float RunSpeed => 1f + SkillSettings.RunFaster * (Mine?.Share(Skill.Running) ?? 0f);
        /// <summary>Times the stamina anything costs.</summary>
        public static float StaminaCost => 1f - SkillSettings.StaminaSaved * (Mine?.Share(Skill.Stamina) ?? 0f);
        /// <summary>You used this much stamina. The host turns it into experience (SkillTicker).</summary>
        public static void StaminaUsed(float points) { var gm = GameManager.Instance; if (gm != null) gm.Local.StaminaUsed += points; }

        // ---- the host --------------------------------------------------------------------------------------------

        /// <summary>The player being acted for hit something: what that hit does, and what they learn from it.</summary>
        public static int Strike(int damage, bool enemy)
        {
            var p = Doer;
            if (p == null) return damage;
            int dealt = Mathf.Max(damage > 0 ? 1 : 0, Mathf.RoundToInt(damage * (1f + SkillSettings.CombatDamage * p.Skills.Share(Skill.Combat)) * Classes.Damage(p.Class) * PowerSuit.Strength(p.Equip)));
            if (Learns(p)) p.Skills.Add(Skill.Combat, enemy ? SkillSettings.HitEnemy : SkillSettings.HitAnimal);
            return dealt;
        }

        /// <summary>
        /// A block was dug and its drops were added to 'drops' from index 'from' on. 'natural': nobody ever changed that block
        /// (VoxelWorld.HasEdit), so placing a block and digging it up again gives nothing extra.
        /// </summary>
        public static void Mined(BlockType type, bool natural, List<ItemStack> drops, int from, bool wide = false)
        {
            var p = Doer;
            if (!natural || !Learns(p) || !Mining.IsRock(type)) return;
            bool ore = BlockInfo.IsOre(type);
            if (Random.value < SkillSettings.MiningDouble * p.Skills.Share(Skill.Mining))
                for (int i = from; i < drops.Count; i++) { var d = drops[i]; d.count *= 2; drops[i] = d; }
            p.Skills.Add(Skill.Mining, ore ? SkillSettings.MineOre : wide ? SkillSettings.MineWideStone : SkillSettings.MineStone);
        }

        /// <summary>A ripe crop was picked: perhaps the crop twice (not its seeds).</summary>
        public static void Harvested(BlockType crop, List<ItemStack> drops, int from)
        {
            var p = Doer;
            if (!Learns(p) || !Crops.IsCrop(crop) || !Crops.IsRipe(crop)) return;
            if (Random.value < SkillSettings.HarvestDouble * p.Skills.Share(Skill.Harvesting))
                for (int i = from; i < drops.Count; i++) { var d = drops[i]; if (!Crops.IsSeed(d.id)) { d.count *= 2; drops[i] = d; } }
            p.Skills.Add(Skill.Harvesting, SkillSettings.PickCrop);
        }

        /// <summary>Raw rubber taken from a tap: how much you get for it.</summary>
        public static int Tapped(int pieces)
        {
            var p = Doer;
            if (!Learns(p)) return pieces;
            float chance = SkillSettings.HarvestDouble * p.Skills.Share(Skill.Harvesting);
            int got = pieces;
            for (int i = 0; i < pieces; i++) if (Random.value < chance) got++;
            p.Skills.Add(Skill.Harvesting, SkillSettings.TapRubber * pieces);
            return got;
        }

        /// <summary>How far away calm enemies notice this player, as a share of the usual distance.</summary>
        public static float SeenFrom(SkillSet skills, bool crouching) =>
            crouching ? Mathf.Lerp(SkillSettings.SneakSeen, SkillSettings.SneakSeenBest, skills.Share(Skill.Sneaking)) : 1f;
    }

    /// <summary>Twice a second, on the host: what every player learns from running, sneaking and using stamina.</summary>
    public sealed class SkillTicker : MonoBehaviour
    {
        const float Every = 0.5f;
        float timer;
        readonly List<WorldPlayer> players = new List<WorldPlayer>();

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || !Net.IsAuthority || Time.timeScale == 0f) return;
            if ((timer += Time.deltaTime) < Every) return;
            float dt = Mathf.Min(timer, 1f);
            timer = 0f;
            players.Clear();
            players.AddRange(WorldPlayers.All());
            foreach (var who in players) Tick(gm.World, who, who.Remote ?? gm.Local, dt);
        }

        public static void Tick(VoxelWorld world, WorldPlayer who, PlayerState p, float dt)
        {
            float used = p.StaminaUsed - p.StaminaCounted;
            p.StaminaCounted = p.StaminaUsed;
            Vector3 step = who.Feet - p.SkillFeet; step.y = 0f;
            p.SkillFeet = who.Feet;
            if (who.Ignored || p.Ride != 0) return;
            if (used > 0f) p.Skills.Add(Skill.Stamina, Mathf.Min(used, 100f) * SkillSettings.PerStamina);
            float speed = step.magnitude / dt;
            if (speed > 40f) return;   // teleported
            if (p.Sprinting && speed > 2f) p.Skills.Add(Skill.Running, SkillSettings.RunSecond * dt);
            if (!p.Crouching) return;
            if (Unseen(world, who)) p.Skills.Add(Skill.Sneaking, SkillSettings.SneakNearSecond * dt);
            else if (speed > 0.5f) p.Skills.Add(Skill.Sneaking, SkillSettings.SneakSecond * dt);
        }

        /// <summary>An enemy with a clear line to this player would have noticed them standing up, and none has.</summary>
        static bool Unseen(VoxelWorld world, WorldPlayer who)
        {
            bool near = false;
            foreach (var g in Goblin.All)
            {
                if (g == null || g.Health <= 0) continue;
                float d = (g.transform.position - who.Feet).magnitude;
                if (g.Aware) { if (d < 24f) return false; continue; }
                near |= d <= g.NoticeRange && Goblin.Sees(world, g.transform.position + Vector3.up * 1.45f, who.Eye);
            }
            foreach (var a in WildAnimal.All)
            {
                if (a == null || a.Health <= 0 || a.Fish != null) continue;
                float d = (a.transform.position - who.Feet).magnitude;
                if (a.Aware) { if (d < 24f) return false; continue; }
                near |= d <= a.NoticeRange && a.CanSee(world, who.Eye);
            }
            return near;
        }
    }
}
