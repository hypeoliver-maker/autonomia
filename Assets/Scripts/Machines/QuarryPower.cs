using System.Collections.Generic;
using UnityEngine;

namespace Autonomia
{
    public sealed partial class Machines
    {
        readonly List<BlockEntity> readyQuarries = new List<BlockEntity>();

        // Direct output uses the same admission, reservation, transit, rerouting
        // and save code as the pump. Never transfer straight into an adjacent crate.
        void TickQuarryOutput(BlockEntity e, float dt)
        {
            var q = e.Quarry;
            bool loaded = Quarry.Loaded(VoxelWorld.Instance,e.Pos,q.Forward,q.Span);
            q.RefreshRig(loaded);
            if (!loaded || !q.Started || q.Paused || moving.Count >= MaxInFlight || (q.ExportDelay -= dt) > 0) return;
            q.ExportDelay = q.Advanced ? .2f : .5f;   // the advanced one digs 2.5 blocks a second: its pipe must keep up
            bool connected = false;
            foreach (var side in Sides)
                if (pipes.Contains(e.Pos + side)) { connected = true; break; }
            if (!connected) return;
            // Rotate the starting slot, bounding unsuccessful searches on blocked networks.
            int searches = 0;
            for (int i=0; i<e.Slots.Length; i++)
            {
                int slot = q.NextOutput;
                q.NextOutput = (slot+1)%e.Slots.Length;
                var one = e.Slots[slot];
                if (one.IsEmpty) continue;
                one.count = 1;
                var route = Routing.Find(e.Pos,one,true);
                if (route != null)
                {
                    Dispatch(new PumpJob { Source = e, Slot = slot, Item = one, Route = route });
                    return;
                }
                if (++searches == 3) break;
            }
        }

        float QuarryDemand(Network network)
        {
            readyQuarries.Clear();
            float total = 0f;
            foreach (var e in network.Members)
                if (Quarry.IsController(e.Type) && e.Quarry != null && e.Quarry.Prepare(e,VoxelWorld.Instance))
                { readyQuarries.Add(e); e.PowerWantW = e.Quarry.PowerDraw; total += e.PowerWantW; }   // PowerWantW: for the grid monitor
            return total;
        }

        // Furnaces and pumps have already reserved their share. Rotate the first
        // claimant so a single wire cannot starve the same controller forever.
        float AllocateQuarries(Network network, List<BlockEntity> batteries, float supply, float reserved, float dt)
        {
            int count = readyQuarries.Count;
            if (count == 0) return 0f;
            foreach (var b in batteries)
                supply += Mathf.Min(RateW(b.Type),b.Energy*3600f/dt);
            float budget = Mathf.Max(0,Mathf.Min(supply,network.CapacityW)-reserved);
            float used = 0f;
            for (int i=0; i<count; i++)
            {
                var e = readyQuarries[(i+network.FirstQuarry)%count];
                float got = e.Quarry.DrawPower(e,Mathf.Max(0,budget-used),dt);
                e.PowerW = got;   // for the grid monitor (scaled by the network's share after the tick)
                used += got;
            }
            network.QuarryTime += dt;
            if (network.QuarryTime >= Quarry.Seconds)   // whose turn comes first moves on once a second
            {
                network.QuarryTime %= Quarry.Seconds;
                network.FirstQuarry = (network.FirstQuarry+1)%count;
            }
            return used;
        }
    }

    public sealed partial class Quarry
    {
        // Hold partial deliveries in Wh. Never run on a disconnected network.
        // On a weak supply wait until the remaining stroke can be covered.
        internal float DrawPower(BlockEntity e, float available, float dt)
        {
            AvailableW = available;
            if (available <= 0f) { Status = "No power"; return 0f; }
            float watts = PowerDraw;
            float remaining = StrokeSeconds - Stroke;
            float time = Mathf.Min(dt,remaining);
            float neededWh = watts*time/3600f;
            float draw = Mathf.Min(watts,available);
            if (draw < watts && e.Energy + .000001f < (watts-draw)*remaining/3600f)
            {
                Status = "Insufficient power";
                InputW = Mathf.Min(draw,(BufferWh-e.Energy)*3600f/dt);
                e.Energy = Mathf.Min(BufferWh,e.Energy+InputW*dt/3600f);
                return InputW;
            }
            // Only pay for the time actually spent drilling. Use accumulated
            // charge first when the live network cannot sustain a full stroke.
            InputW = draw*time/dt;
            e.Energy = Mathf.Max(0,e.Energy+InputW*dt/3600f-neededWh);
            Moving = true;
            Status = "Running";
            Stroke += time;
            if (Stroke >= StrokeSeconds-.00001f)
            {
                if (!Extract(e,VoxelWorld.Instance)) { Stroke = 0; Moving = false; }
            }
            return InputW;
        }
    }
}
