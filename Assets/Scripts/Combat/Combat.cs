using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Combat rules. Health is in half-hearts everywhere (the player has 20). Damage the player deals
    /// depends on what they hold: fist 1 heart, flint axe or iron pickaxe 3, iron axe 5, iron sword 6.
    /// Hits push the target back. After being hit the player can't be hit again for half a second.
    /// </summary>
    public static class Combat
    {
        public const float AttackReach = 3.5f;
        public const float AttackCooldown = 0.45f;

        /// <summary>Damage (half-hearts) dealt with this item in hand.</summary>
        public static int WeaponDamage(ushort held)
        {
            switch ((ItemId)held)
            {
                case ItemId.DiamondSword: return TitaniumSettings.SwordDamage;
                case ItemId.RubySword: return 14;
                case ItemId.IronSword: return 12;
                case ItemId.RubyAxe: return 11;
                case ItemId.IronAxe: return 10;
                case ItemId.FlintAxe: return 6;
                case ItemId.FlintKnife: return 5;   // the first weapon: quick to make, better than a fist
                case ItemId.IronPickaxe: return 6;
                case ItemId.RubyPickaxe: return 7;
                case ItemId.QuantumDrill: return 40;
                case ItemId.PowerClaw: return PowerSuit.ClawDamage;
                case ItemId.Chainsaw: return Chainsaw.Damage;
                default: return 2;
            }
        }

        /// <summary>Damage of the thing in hand as it is now: a chainsaw only bites with power in its battery.</summary>
        public static int DamageOf(ItemStack held, bool dev = false) =>
            held.IsEmpty ? WeaponDamage(0) : PowerSuit.IsClaw(held.id) ? PowerSuit.Damage(held, dev) : held.id == (ushort)ItemId.Chainsaw ? (dev || held.ChargeWh >= Chainsaw.HitWh ? Chainsaw.Damage : Chainsaw.EmptyDamage) : WeaponDamage(held.id);

        /// <summary>Ray against a box (min..max). Returns the distance along the ray, or -1.</summary>
        public static float RayBox(Vector3 origin, Vector3 dir, Vector3 min, Vector3 max)
        {
            float t0 = 0f, t1 = float.MaxValue;
            for (int a = 0; a < 3; a++)
            {
                if (Mathf.Abs(dir[a]) < 1e-6f)
                {
                    if (origin[a] < min[a] || origin[a] > max[a]) return -1f;
                    continue;
                }
                float inv = 1f / dir[a];
                float ta = (min[a] - origin[a]) * inv, tb = (max[a] - origin[a]) * inv;
                if (ta > tb) { float t = ta; ta = tb; tb = t; }
                t0 = Mathf.Max(t0, ta);
                t1 = Mathf.Min(t1, tb);
                if (t0 > t1) return -1f;
            }
            return t0;
        }
    }

    /// <summary>A red flash at the screen edges when the player gets hurt by an enemy.</summary>
    public sealed class CombatHud : MonoBehaviour
    {
        Texture2D vignette;

        void OnGUI()
        {
            var gm = GameManager.Instance;
            if (gm == null || !gm.InGame || gm.Player == null) return;
            DrawPack(gm);
            float t = Time.time - gm.Player.Health.LastHurtTime;
            if (Time.time - gm.Player.Health.LastBlock < 0.8f) { DrawBlock("Blocked", Time.time - gm.Player.Health.LastBlock); return; }
            if (Time.time - gm.Player.Health.LastDodge < 0.8f) DrawBlock("Dodged", Time.time - gm.Player.Health.LastDodge);
            if (t > 0.45f) return;
            if (vignette == null) vignette = MakeVignette();
            GUI.color = new Color(1f, 1f, 1f, 1f - t / 0.45f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), vignette);
            GUI.color = Color.white;
        }

        static GUIStyle blockStyle;
        /// <summary>The Brawler blocked a hit (Classes/), or a step dodge made one miss: a gold word under the crosshair.</summary>
        static void DrawBlock(string word, float t)
        {
            float s = UiKit.S, k = 1f - Mathf.Clamp01((t - 0.35f) / 0.45f);
            blockStyle ??= new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            blockStyle.fontSize = Mathf.RoundToInt((22f + 10f * Mathf.Max(0f, 1f - t / 0.12f)) * s);
            var r = new Rect(Screen.width / 2f - 150f * s, Screen.height / 2f + (34f - 14f * t) * s, 300f * s, 40f * s);
            blockStyle.normal.textColor = new Color(0f, 0f, 0f, 0.7f * k);
            GUI.Label(new Rect(r.x + 1.5f * s, r.y + 1.5f * s, r.width, r.height), word, blockStyle);
            blockStyle.normal.textColor = Glass.A(Glass.Gold, k);
            GUI.Label(r, word, blockStyle);
        }

        /// <summary>The worn pack's fuel or power, bottom right (Items/Packs.cs).</summary>
        static void DrawPack(GameManager gm)
        {
            if (gm.Local == null || gm.Paused) return;
            string text = Packs.Describe(gm.Local.Equip[(int)EquipSlot.Pack], out float left);
            if (text == null) return;
            var r = new Rect(Screen.width - 232f, Screen.height - 70f, 216f, 40f);
            Glass.Box(r, Glass.A(Glass.Fill, 0.6f), 10f);
            Glass.Ring(r, Glass.A(Glass.Cyan, 0.45f), 1.3f, 10f);
            Glass.Box(new Rect(r.x + 8f, r.yMax - 12f, r.width - 16f, 6f), new Color(0f, 0.05f, 0.1f, 0.7f), 3f);
            Glass.Box(new Rect(r.x + 8f, r.yMax - 12f, (r.width - 16f) * Mathf.Clamp01(left), 6f), left > 0.2f ? Glass.Gold : Glass.Red, 3f);
            GUI.color = Color.white;
            var style = new GUIStyle(GUI.skin.label) { fontSize = 13, fontStyle = FontStyle.Bold };
            style.normal.textColor = Color.white;
            GUI.Label(new Rect(r.x + 6f, r.y + 2f, r.width - 12f, 22f), text, style);
        }

        static Texture2D MakeVignette()
        {
            const int N = 64;
            var tex = new Texture2D(N, N, TextureFormat.RGBA32, false) { wrapMode = TextureWrapMode.Clamp };
            for (int y = 0; y < N; y++)
                for (int x = 0; x < N; x++)
                {
                    float dx = (x - N / 2f) / (N / 2f), dy = (y - N / 2f) / (N / 2f);
                    float d = Mathf.Sqrt(dx * dx + dy * dy);
                    tex.SetPixel(x, y, new Color(0.75f, 0f, 0f, Mathf.Clamp01((d - 0.55f) * 1.6f) * 0.75f));
                }
            tex.Apply();
            return tex;
        }
    }
}
