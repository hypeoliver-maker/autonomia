using UnityEngine;

namespace Autonomia
{
    /// <summary>Survival health: 10 hearts = 20 half-heart points. Worn armor (Items/Armor.cs) takes a share off enemy hits, falls and lava.</summary>
    public sealed class PlayerHealth : MonoBehaviour
    {
        public const int Max = 20;

        public int Current { get; private set; } = Max;
        public bool IsDead => Current <= 0;

        PlayerController controller;
        float sinceDamage;
        float regenTimer;

        // Looked up when needed: PlayerController's [RequireComponent] adds this component before the
        // PlayerController exists, so a lookup in Awake would always find nothing.
        PlayerController Controller => controller != null ? controller : (controller = GetComponent<PlayerController>());

        /// <summary>What this game's own player wears (null with no game: the batch checks).</summary>
        static ItemStack[] Worn => GameManager.Instance?.Local?.Equip;

        /// <summary>Takes damage in half-hearts. Ignored while dev mode (creative) is on. armored: the worn armor takes its share off first (falls, lava; hunger does not use it).</summary>
        public void Damage(int points, bool armored = false)
        {
            if (IsDead || points <= 0 || RocketRide.Flying && Controller != null) return;   // nothing gets at you in the air
            if (Controller != null && Controller.DevMode) return;
            if (armored) points = Armor.Reduce(points, Worn);
            Current = Mathf.Max(0, Current - points);
            if (Current <= 0) Sfx.Death(); else Sfx.Hurt();
            sinceDamage = 0f;
            regenTimer = 0f;
        }

        /// <summary>When the player was last hurt by an enemy (the HUD flashes red).</summary>
        public float LastHurtTime { get; private set; } = -10f;

        /// <summary>
        /// A hit from an enemy: damage plus a push away from 'from'. After a hit there is half a second
        /// where further hits do nothing. Returns false if it didn't land (dev mode, dead, just hit).
        /// </summary>
        public bool Hit(int points, Vector3 from, float push, bool force = false)
        {
            if (IsDead || points <= 0 || RocketRide.Flying) return false;
            if (Controller != null && Controller.DevMode) return false;
            if (!force && Time.time - LastHurtTime < 0.5f) return false;   // force: a joined game applying the host's hit (the host kept the half second)
            LastHurtTime = Time.time;
            // A joined game applies the host's hit as it is (force): the host already took the armor off.
            Damage(force ? points : Armor.Reduce(points, Worn));
            Vector3 away = transform.position - from; away.y = 0f;
            if (Controller != null) Controller.Knockback(away.normalized * push + Vector3.up * Mathf.Min(push, 5f));
            return true;
        }

        public void Heal(int points) { if (!IsDead) Current = Mathf.Min(Max, Current + points); }

        public void SetCurrent(int v) => Current = Mathf.Clamp(v, 1, Max);

        public void Respawn()
        {
            Current = Max;
            sinceDamage = 0f;
            regenTimer = 0f;
        }

        void Update()
        {
            if (IsDead || Current >= Max) return;
            sinceDamage += Time.deltaTime;
            if (sinceDamage < 8f) return;          // slow natural regeneration after a calm moment
            regenTimer += Time.deltaTime * (Home.Cosy(transform.position) ? 2.5f : 1f);   // a lit hearth does you good
            if (regenTimer >= 2f)
            {
                regenTimer = 0f;
                Current++;
            }
        }
    }
}
