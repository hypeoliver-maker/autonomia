using UnityEngine;

namespace Autonomia
{
    /// <summary>What this game's own player has eaten, running out over time and healing slowly (rules in Items/Meals.cs).</summary>
    public sealed class PlayerFood : MonoBehaviour
    {
        public readonly Meal[] Meals = new Meal[Autonomia.Meals.Slots];
        PlayerController controller;
        float healed;

        public int HealthBonus => Autonomia.Meals.Health(Meals);
        public float StaminaBonus => Autonomia.Meals.Stamina(Meals);

        public bool Eat(ushort id) => Autonomia.Meals.Eat(Meals, id);
        public void Clear() { System.Array.Clear(Meals, 0, Meals.Length); healed = 0f; }
        public void Load(Meal[] saved) { Autonomia.Meals.Load(Meals, saved); healed = 0f; }

        void Update()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Paused && !Net.Online) return;
            Tick(Time.deltaTime);
        }

        public void Tick(float dt)
        {
            if (controller == null) controller = GetComponent<PlayerController>();
            if (controller == null || controller.Health == null || controller.DevMode || controller.Health.IsDead) return;
            healed += Autonomia.Meals.Healing(Meals) * dt;
            if (healed >= 1f) { int n = Mathf.FloorToInt(healed); healed -= n; controller.Health.Heal(n); }
            for (int i = 0; i < Meals.Length; i++)
            {
                if (Meals[i].left <= 0f) continue;
                Meals[i].left -= dt * Classes.Hunger;   // a Brawler is hungry sooner (Classes/)
                if (Meals[i].left <= 0f) Meals[i] = default;
            }
        }
    }
}
