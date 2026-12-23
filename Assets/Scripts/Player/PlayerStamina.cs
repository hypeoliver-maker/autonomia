using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Stamina: attacks and the dash use it (numbers in Combat/CombatSettings.cs, food makes the bar longer). Too little
    /// left and you can't. It lives on each player's own game; the host never needs it.
    /// </summary>
    public sealed class PlayerStamina : MonoBehaviour
    {
        PlayerController controller;
        float rested;

        public float Current { get; private set; } = 50f;
        public float Cap => CombatSettings.BaseStamina + (controller != null && controller.Food != null ? controller.Food.StaminaBonus : 0f);
        /// <summary>When you last tried something you were too tired for (the bar blinks).</summary>
        public float TiredAt { get; private set; } = -10f;

        void Awake() => controller = GetComponent<PlayerController>();

        public void Refill() { if (controller == null) controller = GetComponent<PlayerController>(); Current = Cap; rested = 99f; }

        /// <summary>Uses that much, or nothing at all if there isn't enough. Free in dev mode.</summary>
        public bool TrySpend(float points)
        {
            if (controller != null && controller.DevMode) return true;
            if (Current < points) { TiredAt = Time.time; return false; }
            Current -= points;
            rested = 0f;
            return true;
        }

        public static float RegenAt(float current, float cap) => CombatSettings.Regen + CombatSettings.RegenWhenEmpty * (1f - Mathf.Clamp01(current / cap));

        void Update()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            float cap = Cap;
            rested += Time.deltaTime;
            if (rested >= CombatSettings.RegenDelay) Current += RegenAt(Current, cap) * Time.deltaTime;
            Current = Mathf.Clamp(Current, 0f, cap);
        }
    }
}
