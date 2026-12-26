using System;
using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Everything that belongs to one player rather than to the world: inventory and hotbar, the item on the cursor,
    /// the hand and workbench crafting grids, the open panel, where they stand and look, crouch, dev mode and drill mode.
    /// Every game has one for its own player (GameManager.Local). The host also keeps one for each connected friend
    /// and runs their requests "as" that player (GameManager.ActAs), so the existing game code serves everyone.
    /// </summary>
    public sealed class PlayerState
    {
        public readonly bool IsLocal;
        public ulong ClientId;            // Netcode client id (host side, remote players only)
        public string Id = "";            // stable id across sessions (saved), see NetSession.PlayerId
        public string Name = "Player";

        /// <summary>How they look (Appearance.Pack) and what they do (Classes/). Look 0: not chosen yet, a friend who is still at the character screen.</summary>
        public int LookPacked;
        public PlayerClass Class;
        /// <summary>The look to show: the chosen one, or one that always belongs to this player's id (worlds from before there was a choice).</summary>
        public Appearance Appearance => Appearance.Of(LookPacked, Id);
        /// <summary>Host: a new friend picks a look and a class first; until then nothing notices or hurts them.</summary>
        public bool Choosing;

        public readonly Inventory Inventory = new Inventory();
        public ItemStack Held;            // the stack on the mouse cursor while a panel is open
        // Host only. A guest may reconnect with no room for their saved cursor and grid items.
        internal readonly System.Collections.Generic.List<ItemStack> PendingReturns = new System.Collections.Generic.List<ItemStack>();
        public readonly ItemStack[] Grid2 = new ItemStack[4];   // inventory crafting grid
        public readonly ItemStack[] Grid3 = new ItemStack[9];   // crafting table grid
        public readonly ItemStack[] Grid4 = new ItemStack[16];  // 4x4 crafting table grid (industrial tier 2)
        public readonly ItemStack[] Grid5 = new ItemStack[25];  // 5x5 crafting table grid (tier 3, DeepDark/)
        /// <summary>What is worn, one stack per EquipSlot (head, torso, legs and feet, back pack, wristwatch). See Items/Armor.cs.</summary>
        public readonly ItemStack[] Equip = new ItemStack[Armor.SlotCount];

        /// <summary>Combat, stamina, running, sneaking, mining, harvesting (Skills/Skills.cs). The host's copy counts; a joined game gets it sent.</summary>
        public readonly SkillSet Skills = new SkillSet();
        /// <summary>Stamina used since the game started, how much of it the host has turned into experience, and where they stood then.</summary>
        public float StaminaUsed, StaminaCounted;
        public Vector3 SkillFeet;
        public int SentSkills;            // host: the SkillSet.Version this friend last got

        public UiScreen Screen;
        public Vector3Int OpenEntity;     // the block entity whose panel is open (Screen == Machine)

        // Remote players: last reported pose and state (the local player reads these from PlayerController instead).
        public Vector3 Position;
        public float Yaw, Pitch;
        public bool Crouching, DevMode, Sprinting;
        /// <summary>Their sword is up (right mouse button held).</summary>
        public bool Blocking;
        /// <summary>The arm is hitting, digging or using something: the others see it swing.</summary>
        public bool Swinging;
        /// <summary>The jetpack or hoverpack is thrusting (the local controller, or a friend's pose). Items/Packs.cs burns fuel and power for it.</summary>
        public bool Thrusting;
        /// <summary>In a rocket: 0 no, 1 sitting in a standing one, 2 flying (Rocket/RocketRide.cs).</summary>
        public byte Ride;
        /// <summary>The anchor this player's next zip line cable starts from (ZipLine/), and what a friend was last told.</summary>
        public Vector3Int? ZipStart, SentZipStart;
        public int SentZips;
        public int SentGraves;            // host: the GraveSystem.Version this friend last got
        /// <summary>Host: this friend is on the way in a rocket. They are saved here, beside where it lands.</summary>
        public Vector3? FlightTo;
        /// <summary>Night vision is switched on (DeepDark/PowerSuit.cs).</summary>
        public bool NightSight;
        internal float PunchedAt = -10f;     // their last power punch (DeepDark/ClawActions.cs)
        internal Vector3 SuitFeet;           // where they stood at the suit's last step
        internal float Air = 1f;             // breath left on the moon, 0 to 1 (DeepDark/MoonDanger.cs)
        public float PackClock, ThrustTime;   // host side: time since the pack was last charged, and thrust time in that window
        public int Health = PlayerHealth.Max;
        /// <summary>What they have eaten (Items/Meals.cs).</summary>
        public readonly Meal[] Meals = new Meal[Autonomia.Meals.Slots];
        /// <summary>Host: ignore what this friend's pose says about food until then (the message that they ate is still on its way).</summary>
        public float MealsUntil;
        /// <summary>Host: the fraction of a half-heart their armor left over (Armor.Reduce).</summary>
        public float ArmorCarry = 0.5f;
        public DrillMode Drill;
        public bool Dead;
        /// <summary>The bed this player wakes up in after dying, and whether they lie in it now (Home/Sleep.cs).</summary>
        public bool HasBed, Sleeping;
        public Vector3Int Bed;
        public float SleepSince;

        // Host side bookkeeping for remote players.
        public int AckSeq;                // the last UI op the host applied for this player
        public int SentHash;              // hash of the inventory the client last got
        public float NextEntitySync;
        public bool PebbleClick;          // a right click was used up by Use (no placing until the button is pressed again)
        public bool Welcomed;
        /// <summary>Host: when an enemy last hurt this friend (half a second of safety after a hit, as for the host).</summary>
        public float LastHurt = -10f;
        /// <summary>Host: this friend was sent bolts last time (so one empty message follows when they are gone).</summary>
        public bool BoltsShown;
        /// <summary>Host: what this friend knows of the machines near them (Machines/MachinesNet.cs) and which chunks' liquid levels.</summary>
        public readonly System.Collections.Generic.Dictionary<int, int> SentPipeItems = new System.Collections.Generic.Dictionary<int, int>();
        public readonly System.Collections.Generic.Dictionary<Vector3Int, int> SentLooks = new System.Collections.Generic.Dictionary<Vector3Int, int>();
        public readonly System.Collections.Generic.HashSet<int> LevelChunks = new System.Collections.Generic.HashSet<int>();
        /// <summary>Host: the drops this friend has been told about, as last sent (only changes are sent).</summary>
        public readonly System.Collections.Generic.Dictionary<int, (Vector3 pos, int count, ushort item, bool moving)> SentDrops =
            new System.Collections.Generic.Dictionary<int, (Vector3, int, ushort, bool)>();

        public PlayerState(bool isLocal) { IsLocal = isLocal; }

        /// <summary>Where the eyes are (remote players).</summary>
        public Vector3 Eye => Position + Vector3.up * (Crouching ? 1.32f : 1.62f);

        /// <summary>Look direction from yaw and pitch (remote players).</summary>
        public Vector3 Look => Quaternion.Euler(Pitch, Yaw, 0f) * Vector3.forward;

        public void ClearUi()
        {
            Held = default;
            Array.Clear(Grid2, 0, Grid2.Length);
            Array.Clear(Grid3, 0, Grid3.Length);
            Array.Clear(Grid4, 0, Grid4.Length);
            Array.Clear(Grid5, 0, Grid5.Length);
            Screen = UiScreen.None;
        }

        /// <summary>A cheap fingerprint of inventory, cursor and grids, so the host only sends what changed.</summary>
        public int StateHash()
        {
            unchecked
            {
                int h = 17;
                foreach (var s in Inventory.Slots) h = h * 31 + Hash(s);
                h = h * 31 + Hash(Held);
                foreach (var s in Grid2) h = h * 31 + Hash(s);
                foreach (var s in Grid3) h = h * 31 + Hash(s);
                foreach (var s in Grid4) h = h * 31 + Hash(s);
                foreach (var s in Grid5) h = h * 31 + Hash(s);
                foreach (var s in Equip) h = h * 31 + Hash(s);
                return h;
            }
        }

        static int Hash(ItemStack s) { unchecked { return s.IsEmpty ? 0 : (s.id * 7919) ^ (s.count * 104729) ^ (s.wear * 31) ^ (s.mods * 15485863); } }
    }

    /// <summary>
    /// Saved per player by the host, so a friend who rejoins gets their inventory and position back.
    /// The host's own player stays in the old top-level save fields (older saves keep loading).
    /// </summary>
    [Serializable]
    public class PlayerSave
    {
        public string id, name;
        public float x, y, z, yaw;
        public int health, hunger, selected;
        public bool dev;
        public ItemStack[] items;
        public ItemStack[] pendingReturns; // guest's unreturned cursor and grid stacks (older saves: null)
        public ItemStack[] equip;   // worn gear (older saves: null)
        public bool hasBed;
        public int bedX, bedY, bedZ;
        public float[] skills;      // experience per Skill (older saves: null)
        public int look, playerClass;   // Appearance.Pack and PlayerClass (older saves: 0, a Survivor whose look follows from the id)
        public bool choosing;       // left before picking them
        public Meal[] meals;        // eaten food and seconds left (older saves: null)
    }
}
