using UnityEngine;

namespace Autonomia
{
    /// <summary>One enemy's attack: a wind-up you can see, then the blow. Damage in half-hearts, times in seconds.</summary>
    public sealed class EnemyStrike
    {
        /// <summary>From the first sign of the attack to the moment it lands. This is your time to get away.</summary>
        public float Windup;
        /// <summary>At least this long from the start of one attack to the start of the next.</summary>
        public float Every;
        /// <summary>It begins an attack this close, and the blow lands if you are still within Reach at the end.</summary>
        public float Start, Reach;
        public int Damage;
        public float Push;
        /// <summary>The share of plain armor this goes through as if it was not there (0 = none). Power armor stops it all the same.</summary>
        public float Pierce;
    }

    /// <summary>
    /// Every number of the combat update (22 Dec 2026) in one place: stamina, the step dodge, what each weapon costs to swing
    /// and how each enemy attacks. The stamina rules are Valheim's: it fills faster the emptier it is, and only after a
    /// moment without using any. Walking, jumping and digging are free. The stamina skill makes everything here cheaper (Skills/).
    /// The game check "-combattest" fights every enemy in every gear and prints who wins (Combat/CombatTests.cs).
    /// </summary>
    public static class CombatSettings
    {
        // ---- stamina -------------------------------------------------------------------------------------------------
        /// <summary>Without food. Food adds to it (Items/Meals.cs).</summary>
        public static float BaseStamina = 50f;
        /// <summary>Points a second with a full bar, and how many more with an empty one: 6 + 6 x the empty share.</summary>
        public static float Regen = 6f, RegenWhenEmpty = 6f;
        /// <summary>Nothing comes back for this long after an attack or a dodge.</summary>
        public static float RegenDelay = 1f;
        /// <summary>Points a second while sprinting. Out of breath you walk, and can sprint again once this much is back.</summary>
        public static float SprintStamina = 3f, SprintAgain = 10f;

        // ---- a sword held up: right mouse button (Oliver, 23 Dec 2026) ------------------------------------------------
        /// <summary>Only a sword can block. A block takes this share off every enemy hit, and you walk slower behind it.</summary>
        public static bool CanBlock(ushort held) => held == (ushort)ItemId.IronSword || held == (ushort)ItemId.RubySword || held == (ushort)ItemId.DiamondSword;
        public static float BlockTakes = 0.25f, BlockPace = 0.6f;

        // ---- the dodge: sword up + walking any way + Space -----------------------------------------------------------
        // A big quick step with a little jump, three blocks the way you walk (Oliver, 25 Dec 2026, like Valheim's roll). Nothing can
        // hit you while you are in it, and whatever was already swinging at you when you stepped misses.
        public static float DashDistance = 3f, DashTime = 0.28f, DashHop = 4.4f;
        public static float DashStamina = 15f;
        /// <summary>Nothing can hit you for this long from the start of a dodge.</summary>
        public static float DashSafe = 0.5f;
        public static float DashEvery = 0.6f;
        /// <summary>A Space pressed this long before you land (or before the last dodge is over) still counts, and so does one just
        /// after you stepped off an edge: you should not have to be exact.</summary>
        public static float DashEarly = 0.2f, DashLate = 0.15f;

        // ---- your attacks --------------------------------------------------------------------------------------------
        /// <summary>Stamina of one hit with this in hand. Heavy things cost more.</summary>
        public static float AttackStamina(ushort held)
        {
            switch ((ItemId)held)
            {
                case ItemId.FlintKnife: return 6f;
                case ItemId.FlintAxe: return 12f;
                case ItemId.IronSword: case ItemId.RubySword: case ItemId.DiamondSword: return 12f;
                case ItemId.IronAxe: case ItemId.RubyAxe: return 14f;
                case ItemId.IronPickaxe: case ItemId.RubyPickaxe: return 14f;
                case ItemId.Chainsaw: return 5f;      // the motor does the work
                case ItemId.QuantumDrill: return 5f;
                case ItemId.PowerClaw: return PowerSuit.StrikeStamina;
                default: return 5f;                   // a fist, or anything that is no weapon
            }
        }

        // ---- the enemies ---------------------------------------------------------------------------------------------
        // Slow, big blows you can see coming (Oliver, 23 Dec 2026). Each hurts as much more as it comes less often, so a fight costs
        // you what it did before: damage / Every is the same. No blow kills a player with all their hearts (PlayerHealth.Survivable).
        //
        // Which tier an enemy belongs to (Oliver, 26 Dec 2026), checked by "-combattest duel" and written down in README.md:
        //   0  wolves: the only thing out there meant for somebody with a flint axe
        //   1  goblins: iron sword and iron or ruby armor. The spider huntress alone, the blindhorn
        //   1+ bears, always: claws go through all armor but power armor
        //   2  spider nests and the hardened goblins of the regular stone: some of the kit of tier 2, and hard even then
        //   3  rotjaws, the Stalker, the moon
        /// <summary>Spear goblin: draws the spear far back, then one long thrust.</summary>
        public static readonly EnemyStrike Spear = new EnemyStrike { Windup = 0.75f, Every = 1.6f, Start = 2.4f, Reach = 2.75f, Damage = 16, Push = 5f };
        /// <summary>Hit in the middle of a thrust, it is thrown back only this share.</summary>
        public static float SpearFooting = 0.2f;
        /// <summary>Elite goblin: lifts its sword over its head, waits, and brings it down.</summary>
        public static readonly EnemyStrike Elite = new EnemyStrike { Windup = 1.05f, Every = 1.9f, Start = 2f, Reach = 2.5f, Damage = 18, Push = 8f };
        /// <summary>Orc brute: the slowest and the heaviest of all. It hits everybody in front of it.</summary>
        public static readonly EnemyStrike Brute = new EnemyStrike { Windup = 1.5f, Every = 3.1f, Start = 2.7f, Reach = 3.3f, Damage = 23, Push = 13f };
        /// <summary>Now and then (this share of its swings) the brute has not finished: the ball comes back from the side (Oliver, 26 Dec 2026, after
        /// Valheim). It starts so many seconds after the first blow, is quicker and hurts less; after it the brute needs a longer breath.
        /// It strides into the first blow (Oliver, 26 Dec 2026): for its last moment, at this many times its walk, straight ahead and no longer turning.
        /// So the second one comes from further forward.</summary>
        public static float BruteStepTime = 0.35f, BruteStep = 1.6f;
        public static float BruteAgain = 0.35f, BruteAgainAfter = 0.2f;
        public static readonly EnemyStrike BruteBackhand = new EnemyStrike { Windup = 0.75f, Every = 2.8f, Start = 5.5f, Reach = 3.4f, Damage = 16, Push = 11f };
        /// <summary>Share of its speed it keeps coming at you with during the wind-up (and Run, for a spider).</summary>
        public static float SpearPace = 0.8f, SpiderPace = 0.6f;
        /// <summary>Bow and crossbow goblins: lift and aim, then let go. Every = the reload. The bow is the common one, the crossbow is rare and hurts twice as much.</summary>
        public static readonly EnemyStrike Bow = new EnemyStrike { Windup = 0.5f, Every = 2f, Start = 22f, Reach = 22f, Damage = 5, Push = 2f };
        public static readonly EnemyStrike Crossbow = new EnemyStrike { Windup = 0.5f, Every = 2f, Start = 22f, Reach = 22f, Damage = 9, Push = 3f };
        /// <summary>A wounded spear goblin's rock (its wind-up is in SpearmanBrain).</summary>
        public static int RockDamage = 4;
        /// <summary>A TNT goblin's blast right beside you; less further away, nothing from 5 blocks.</summary>
        public static float TntDamage = 17f;
        /// <summary>The goblins of the regular stone (tier 2: camps, mines, mazes, search parties down there): this many times the health and the damage.
        /// You know them by their iron helmets.</summary>
        public static float HardenedHealth = 1.4f, HardenedDamage = 1.3f;
        /// <summary>Spider: hisses, head up and forelegs back, then bites. One bite of a leap, and a web, hurt less.</summary>
        public static readonly EnemyStrike Spider = new EnemyStrike { Windup = 0.85f, Every = 1.5f, Start = 1.65f, Reach = 1.9f, Damage = 16, Push = 3f };
        public static int SpiderLeapDamage = 8, WebDamage = 3;
        /// <summary>The small hunting spider bites and leaps like the big one, for less.</summary>
        public static int ScoutDamage = 10, ScoutLeapDamage = 6;
        /// <summary>The hunting spider's long leap (Oliver, 26 Dec 2026, after the big stinger of Satisfactory): from this near to this far it stops, crouches
        /// for so many seconds, and flies at where you will be. Step aside while it is in the air; then it needs a moment to get up.</summary>
        public static float PounceNear = 4.5f, PounceFar = 12.5f, PounceCrouch = 0.6f, PounceSpeed = 13.5f, PounceRest = 0.9f, PounceEvery = 5f;
        public static int PounceDamage = 10;
        /// <summary>A nest takes turns: how many come in at once, and the time between two bites of all of them.</summary>
        public static int NestBiters = 2;
        public static float NestBiteGap = 2.5f;
        /// <summary>Wolf: crouches back with its teeth bare, then snaps.</summary>
        public static readonly EnemyStrike Wolf = new EnemyStrike { Windup = 0.6f, Every = 1.8f, Start = 1.52f, Reach = 1.9f, Damage = 8, Push = 4f };
        /// <summary>The beast master's dire wolf (Oliver, 25 Dec 2026): bites like a wolf, twice as hard, but half the health.</summary>
        public static readonly EnemyStrike DireWolf = new EnemyStrike { Windup = 0.6f, Every = 1.8f, Start = 1.62f, Reach = 2f, Damage = 19, Push = 5f };
        /// <summary>Bear: lifts one paw, holds it, and swipes. Its claws go through most of any plain armor, so it is a threat to the end:
        /// until you wear power armor (Oliver, 26 Dec 2026).</summary>
        public static readonly EnemyStrike Bear = new EnemyStrike { Windup = 1.05f, Every = 1.8f, Start = 2.05f, Reach = 2.4f, Damage = 22, Push = 8f, Pierce = 0.7f };
        /// <summary>Polar bear, only in the snowy north (Oliver, 26 Dec 2026): bigger, stronger and quicker to strike than a brown bear.</summary>
        public static readonly EnemyStrike PolarBear = new EnemyStrike { Windup = 0.95f, Every = 1.7f, Start = 2.6f, Reach = 3.05f, Damage = 29, Push = 11f, Pierce = 0.8f };
        /// <summary>The moon's aliens meet you in the best armor there is: their weapons do this many times a goblin's damage.</summary>
        public static int AlienDamage = 2;
        /// <summary>... and they take this many times what a goblin does: a power claw used to need one blow.</summary>
        public static float AlienHealth = 2.5f;

        public static EnemyStrike Of(GoblinKind kind) => kind == GoblinKind.Elite ? Elite : kind == GoblinKind.Brute ? Brute : kind == GoblinKind.Crossbowman ? Crossbow : kind == GoblinKind.Bowman ? Bow : Spear;

        // ---- how much they take (half-hearts; your weapons: Combat.WeaponDamage) -------------------------------------
        public static int SpearHealth = 54, BowHealth = 22, BomberHealth = 16, WizardHealth = 16, EliteHealth = 108, BruteHealth = 240, BeastMasterHealth = 44;
        public static int BearHealth = 200, PolarBearHealth = 250, WolfHealth = 26, DireWolfHealth = 13, SpiderHealth = 48, ScoutHealth = 32;
        /// <summary>How far your hits throw them back: 1 = as before this update.</summary>
        public static float GoblinFooting = 0.55f, EliteFooting = 0.25f, BruteFooting = 0.04f;

        // ---- the animals' attack clock -------------------------------------------------------------------------------
        // Bears, wolves and spiders count an attack from 0 to 1; the blow lands at Contact in every one of them.
        public const float Contact = 0.55f;
        public static float ClockSeconds(EnemyStrike s) => s.Windup / Contact;

        static float Smooth(float x) { x = Mathf.Clamp01(x); return x * x * (3f - 2f * x); }
        /// <summary>The wind-up pose: quickly up, held, and gone as the blow falls.</summary>
        public static float Raised(float attack) => attack <= 0f ? 0f : Smooth(attack / 0.2f) * (1f - Smooth((attack - 0.46f) / 0.09f));
        /// <summary>The blow itself: fully out at Contact, then back.</summary>
        public static float Blow(float attack) => attack <= 0f ? 0f : Smooth((attack - 0.46f) / 0.09f) * (1f - Smooth((attack - 0.62f) / 0.38f));
    }
}
