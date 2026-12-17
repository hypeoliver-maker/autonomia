using UnityEngine;

namespace Autonomia
{
    /// <summary>Survival health: 10 hearts = 20 half-heart points. Damage is never reduced.</summary>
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

        /// <summary>Takes damage in half-hearts. Ignored while dev mode (creative) is on.</summary>
        public void Damage(int points)
        {
            if (IsDead || points <= 0) return;
            if (Controller != null && Controller.DevMode) return;
            Current = Mathf.Max(0, Current - points);
            sinceDamage = 0f;
            regenTimer = 0f;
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
            regenTimer += Time.deltaTime;
            if (regenTimer >= 2f)
            {
                regenTimer = 0f;
                Current++;
            }
        }
    }
}
