using UnityEngine;

namespace Autonomia
{
    /// <summary>Survival health: 10 hearts = 20 half-heart points, and more while good food lasts (Items/Meals.cs). Worn armor (Items/Armor.cs) takes a share off enemy hits, falls and lava.</summary>
    public sealed class PlayerHealth : MonoBehaviour
    {
        /// <summary>Without food.</summary>
        public const int Max = 20;
        /// <summary>With what your class adds or takes away, and what you have eaten.</summary>
        public int Cap => Max + Classes.MyHealth + (Controller != null && Controller.Food != null ? Controller.Food.HealthBonus : 0);

        public int Current { get; private set; } = Max;
        public bool IsDead => Current <= 0;

        PlayerController controller;
        float sinceDamage;
        float regenTimer;
        float armorCarry = 0.5f;   // the fraction of a half-heart the armor left over (Armor.Reduce)

        // Looked up when needed: PlayerController's [RequireComponent] adds this component before the
        // PlayerController exists, so a lookup in Awake would always find nothing.
        PlayerController Controller => controller != null ? controller : (controller = GetComponent<PlayerController>());

        /// <summary>What this game's own player wears (null with no game: the batch checks).</summary>
        static ItemStack[] Worn => GameManager.Instance?.Local?.Equip;

        /// <summary>Takes damage in half-hearts. Ignored while dev mode (creative) is on. armored: the worn armor takes its share off first (falls, lava).</summary>
        public void Damage(int points, bool armored = false)
        {
            if (IsDead || points <= 0 || RocketRide.Flying && Controller != null) return;   // nothing gets at you in the air
            if (Controller != null && Controller.DevMode || GameManager.Instance != null && GameManager.Instance.Choosing) return;
            if (armored) points = Armor.Reduce(points, Worn, ref armorCarry);
            Current = Mathf.Max(0, Current - points);
            if (Current <= 0) Sfx.Death(); else Sfx.Hurt();
            sinceDamage = 0f;
            regenTimer = 0f;
        }

        /// <summary>When the player was last hurt by an enemy (the HUD flashes red).</summary>
        public float LastHurtTime { get; private set; } = -10f;
        /// <summary>When a Brawler last blocked a hit completely (Combat HUD).</summary>
        public float LastBlock { get; private set; } = -10f;

        /// <summary>When the energy shield of the power armor last took part of a hit (DeepDark/DeepHud.cs).</summary>
        public float LastShield { get; private set; } = -10f;

        /// <summary>A hit bounced off: the class's own trait. On a joined game the host decides it.</summary>
        public void Blocked()
        {
            LastHurtTime = LastBlock = Time.time;   // the same half second of rest as after a hit
            Sfx.Blocked();
        }
        /// <summary>What is left of a hit taken behind a raised sword.</summary>
        public static int Behind(int points) => Mathf.Max(1, Mathf.RoundToInt(points * (1f - CombatSettings.BlockTakes)));

        /// <summary>When a blow last missed you because of a step dodge.</summary>
        public float LastDodge { get; private set; } = -10f;

        /// <summary>No single blow of an enemy kills somebody who had all their hearts: half a heart is left, and a moment to get away.</summary>
        public static int Survivable(int points, int current, int cap) => current >= cap && points >= current ? Mathf.Max(1, current - 1) : points;

        /// <summary>
        /// A hit from an enemy: damage plus a push away from 'from'. After a hit there is half a second
        /// where further hits do nothing. Returns false if it didn't land (dev mode, dead, just hit).
        /// </summary>
        public bool Hit(int points, Vector3 from, float push, bool force = false, float age = 0f, float pierce = 0f)
        {
            if (IsDead || points <= 0 || RocketRide.Flying) return false;
            if (Controller != null && Controller.DevMode) return false;
            // A step dodge: whatever was swinging at you then misses. A joined game decides that itself, when it sees the blow land.
            if (Controller != null && Controller.Dodged(age)) { LastDodge = Time.time; Sfx.Dodged(); return false; }
            if (!force && Time.time - LastHurtTime < 0.5f) return false;   // force: a joined game applying the host's hit (the host kept the half second)
            if (!force && Classes.Blocks(GameManager.Instance?.Local?.Class ?? PlayerClass.Survivor, Current, Cap)) { Blocked(); return false; }
            LastHurtTime = Time.time;
            if (Controller != null && Controller.Blocking) { Sfx.SwordBlock(); if (!force) points = Behind(points); }
            // A joined game applies the host's hit as it is (force): the host already took the block and the armor off.
            var worn = Worn;
            if (PowerSuit.Worn(worn, Upgrade.Shield) > 0) LastShield = Time.time;
            Damage(force ? points : Survivable(PowerSuit.Shielded(Armor.Reduce(points, worn, ref armorCarry, pierce), worn), Current, Cap));
            Vector3 away = transform.position - from; away.y = 0f;
            if (Controller != null) Controller.Knockback(away.normalized * push + Vector3.up * Mathf.Min(push, 5f));
            return true;
        }

        public void Heal(int points) { if (!IsDead) Current = Mathf.Min(Cap, Current + points); }

        public void SetCurrent(int v) => Current = Mathf.Clamp(v, 1, Cap);

        public void Respawn()
        {
            Current = Cap;
            armorCarry = 0.5f;
            sinceDamage = 0f;
            regenTimer = 0f;
        }

        void Update()
        {
            if (IsDead) return;
            int cap = Cap;
            if (Current >= cap) { Current = cap; return; }   // the food wore off: the extra hearts go with it
            sinceDamage += Time.deltaTime;
            if (sinceDamage < 8f) return;          // slow healing after a calm moment; food does most of it
            regenTimer += Time.deltaTime * (Home.Cosy(transform.position) ? 2.5f : 1f);   // a lit hearth does you good
            if (regenTimer >= 4f)
            {
                regenTimer = 0f;
                Current++;
            }
        }
    }
}
