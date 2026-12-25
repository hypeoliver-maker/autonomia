using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    /// <summary>What the power claw does with the mouse besides plain digging: whole veins, and the power punch (numbers in PowerSuit.cs).</summary>
    public sealed partial class BlockInteraction
    {
        /// <summary>The blocks the thing in hand would take if you dug here now, the one you aim at first.</summary>
        void Cells(VoxelWorld world, Vector3Int cell, List<Vector3Int> into)
        {
            var st = gm.Inventory.SelectedStack;
            var mode = DrillModes.For(st);
            if (mode != DrillMode.Vein) { DrillModes.Cells(cell, breakNormal, LookDir, mode, into); return; }
            if (cell == veinAt && Time.frameCount - veinFrame < 20 && veinSize == PowerSuit.VeinSize(st)) { into.Clear(); into.AddRange(vein); return; }   // the outlines ask every frame
            PowerSuit.VeinCells(world, cell, PowerSuit.VeinSize(st), into);
            veinAt = cell; veinFrame = Time.frameCount; veinSize = PowerSuit.VeinSize(st);
            vein.Clear(); vein.AddRange(into);
        }
        readonly List<Vector3Int> vein = new List<Vector3Int>();
        Vector3Int veinAt = new Vector3Int(int.MinValue, 0, 0);
        int veinFrame, veinSize;

        /// <summary>The rest of the vein. The first block is gone already, so its kind is told.</summary>
        void BreakVein(VoxelWorld world, Vector3Int first, BlockType kind, ushort held)
        {
            PowerSuit.VeinCells(world, first, PowerSuit.VeinSize(gm.Inventory.SelectedStack), modeCells, kind);
            veinAt = new Vector3Int(int.MinValue, 0, 0);
            TakeCells(world, first, held);
        }

        // ---- the power punch ----------------------------------------------------------------------------------------------

        float punchAt = -10f;

        /// <summary>Right click with a claw that has the punch switched on: at somebody in reach, or into the air. Not at a block, that is for placing and opening.</summary>
        bool TryPunch(Vector3 origin, Vector3 dir, bool hitBlock)
        {
            var st = gm.Inventory.SelectedStack;
            if (!PowerSuit.IsClaw(st.id) || PowerSuit.Working(st, Upgrade.Punch) == 0) return false;
            if (hitBlock && !Targets(origin, dir)) return false;
            if (Time.time - punchAt < PowerSuit.PunchEvery) return true;
            if (!Dev && st.ChargeWh < PowerSuit.PunchWh * PowerSuit.Thrift(st)) { Message("Not enough power for a punch"); return true; }
            if (!player.Stamina.TrySpend(PowerSuit.PunchStamina)) return true;
            punchAt = Time.time;
            SwingTimer = 0.25f;
            if (Net.IsClient) { DeepSound.Punch(origin + dir * 1.5f); NetClient.SendAct(ActKind.Punch, Vector3Int.zero, Vector3Int.zero, false); }
            else Punch(null, origin, dir);
            return true;
        }

        static bool InFront(Vector3 origin, Vector3 dir, Vector3 middle)
        {
            Vector3 to = middle - origin;
            float far = to.magnitude;
            return far < 1.2f || far <= PowerSuit.PunchReach && Vector3.Dot(to / far, dir) > 0.6f;
        }

        /// <summary>Is there anybody the punch would hit?</summary>
        static bool Targets(Vector3 origin, Vector3 dir)
        {
            foreach (var g in Goblin.All) if (g != null && g.Health > 0 && InFront(origin, dir, g.transform.position + Vector3.up)) return true;
            foreach (var a in WildAnimal.All) if (a != null && a.Health > 0 && a.Fish == null && InFront(origin, dir, a.transform.position + Vector3.up * .5f)) return true;
            foreach (var d in DeepMob.All) if (d.Health > 0 && !d.Gentle && InFront(origin, dir, d.transform.position + Vector3.up * .9f)) return true;
            foreach (var h in Blindhorn.All) if (InFront(origin, dir, h.transform.position + Vector3.up * .8f)) return true;
            foreach (var f in LavaFrog.All) if (InFront(origin, dir, f.transform.position + Vector3.up * .3f)) return true;
            return false;
        }

        /// <summary>The blow itself, where the world is run. who: a friend, or null for this game's own player.</summary>
        void Punch(PlayerState who, Vector3 origin, Vector3 dir)
        {
            var st = gm.Inventory.SelectedStack;
            int level = PowerSuit.IsClaw(st.id) ? PowerSuit.Working(st, Upgrade.Punch) : 0;
            float cost = PowerSuit.PunchWh * PowerSuit.Thrift(st);
            if (level == 0 || !Dev && st.ChargeWh < cost) return;
            if (who != null)
            {
                if (Time.time - who.PunchedAt < PowerSuit.PunchEvery * 0.8f) return;
                who.PunchedAt = Time.time;
            }
            if (!Dev) gm.Inventory.Slots[gm.Inventory.Selected].ChargeWh -= cost;
            DeepSound.Punch(origin + dir * 1.5f);
            int damage = PowerSuit.PunchDamage[Mathf.Clamp(level, 0, PowerSuit.PunchDamage.Length - 1)];
            Vector3 push = new Vector3(dir.x, 0f, dir.z).normalized * PowerSuit.PunchPush + Vector3.up * (PowerSuit.PunchPush * 0.45f);
            int Blow() => Skills.Strike(damage, true);
            foreach (var g in Goblin.All.ToArray()) if (g != null && g.Health > 0 && InFront(origin, dir, g.transform.position + Vector3.up)) g.Hurt(Blow(), push * 1.6f);
            foreach (var a in WildAnimal.All.ToArray()) if (a != null && a.Health > 0 && a.Fish == null && InFront(origin, dir, a.transform.position + Vector3.up * .5f)) a.Hurt(Blow());
            foreach (var d in DeepMob.All.ToArray()) if (d != null && d.Health > 0 && !d.Gentle && InFront(origin, dir, d.transform.position + Vector3.up * .9f)) { d.Shove(push); d.Hurt(Blow(), origin); }
            foreach (var h in Blindhorn.All.ToArray()) if (h != null && InFront(origin, dir, h.transform.position + Vector3.up * .8f)) h.Hurt(Blow(), origin);
            foreach (var f in LavaFrog.All.ToArray()) if (f != null && InFront(origin, dir, f.transform.position + Vector3.up * .3f)) f.Hurt(Blow());
        }

        void StrikeDeep(DeepMob mob, Vector3 from)
        {
            ushort held = gm.Inventory.SelectedId;
            mob.Hurt(Skills.Strike(Combat.DamageOf(gm.Inventory.SelectedStack, Dev), !mob.Gentle), from);
            WearWeapon(held);
        }

        /// <summary>Tests: the left mouse button is held down for digging.</summary>
        internal static bool TestDig;
        /// <summary>Tests: a right click with the claw.</summary>
        internal bool PunchClickForTest() { punchAt = -10f; return TryPunch(player.CameraPivot.position, player.CameraPivot.forward, false); }
        /// <summary>Tests: a punch now, whatever you did before.</summary>
        internal void PunchForTest() { punchAt = -10f; Punch(null, player.CameraPivot.position, player.CameraPivot.forward); }
    }
}
