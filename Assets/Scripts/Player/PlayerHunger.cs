using UnityEngine;

namespace Autonomia
{
    /// <summary>Hunger: 10 drumsticks = 20 points. Drains over time (faster when sprinting); starving hurts slowly.</summary>
    public sealed class PlayerHunger : MonoBehaviour
    {
        public const int Max = 20;
        public int Current { get; private set; } = Max;

        PlayerController controller;
        float drain, tick;

        // Not in Awake: PlayerController's [RequireComponent] adds this component (and runs its Awake)
        // before the PlayerController itself exists, so the lookup has to wait until it is there.
        void Start() => controller = GetComponent<PlayerController>();

        public void Set(int v) { Current = Mathf.Clamp(v, 0, Max); drain = tick = 0f; }
        public void Restore(int v) => Set(Current + v);

        float exhaustion;

        /// <summary>Hard work (crafting) costs food: every 1 point of exhaustion takes half a drumstick.</summary>
        public void Exhaust(float points)
        {
            exhaustion += points;
            while (exhaustion >= 1f) { exhaustion -= 1f; if (Current > 0) Current--; }
        }

        void Update()
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (controller == null || controller.Health == null) return;
            if (controller.Frozen || controller.DevMode || controller.Health.IsDead) return;
            bool sprinting = Input.GetKey(Keys.Of(KeyCode.LeftShift));
            drain += Time.deltaTime * (sprinting ? 2.5f : 1f) * Classes.Hunger;
            if (drain >= 25f) { drain = 0f; if (Current > 0) Current--; }

            tick += Time.deltaTime;
            if (tick < 4f) return;
            tick = 0f;
            if (Current == 0) { if (controller.Health.Current > 2) controller.Health.Damage(1); }
            else if (Current >= 18) controller.Health.Heal(1);
        }
    }
}
