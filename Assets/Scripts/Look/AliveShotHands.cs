using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;

namespace Autonomia
{
    // The hands: sheets of pictures of every movement, taken while the player really does it, and the rules for the arms.
    public sealed partial class AliveShot
    {
        const int FrameW = 480, FrameH = 270;
        readonly List<Color32[]> film = new List<Color32[]>();
        HandMotion hands; HandView single; ToolView tool; DrillView drill;
        int looked; float worstArm; string worstAt = ""; int inPicture; string pictureAt = "";
        string scene = "";

        void Frame()
        {
            var cam = Camera.main;
            var rt = RenderTexture.GetTemporary(FrameW, FrameH, 24, RenderTextureFormat.ARGB32, RenderTextureReadWrite.Default, 4);
            var was = cam.targetTexture; var active = RenderTexture.active;
            cam.targetTexture = rt; cam.Render();
            RenderTexture.active = rt;
            var tex = new Texture2D(FrameW, FrameH, TextureFormat.RGB24, false);
            tex.ReadPixels(new Rect(0, 0, FrameW, FrameH), 0, 0);
            film.Add(tex.GetPixels32());
            cam.targetTexture = was; RenderTexture.active = active;
            Destroy(tex); RenderTexture.ReleaseTemporary(rt);
        }

        void Sheet(string name, int cols)
        {
            int rows = (film.Count + cols - 1) / cols;
            var sheet = new Texture2D(cols * FrameW, rows * FrameH, TextureFormat.RGB24, false);
            for (int i = 0; i < film.Count; i++) sheet.SetPixels32(i % cols * FrameW, (rows - 1 - i / cols) * FrameH, FrameW, FrameH, film[i]);
            sheet.Apply();
            File.WriteAllBytes(Path.Combine(Folder, name + ".png"), sheet.EncodeToPNG());
            Destroy(sheet); film.Clear();
        }

        /// <summary>An arm never ends in the picture: its shoulder is behind you or outside the widest view, and its two bones keep their length.</summary>
        void LookAtArms()
        {
            void One(ArmRig a, string which)
            {
                if (a == null || !a.Shown) return;
                looked++;
                Vector3 s = a.ShoulderAt, e = a.ElbowAt;
                float off = Mathf.Max(0f, (e - s).magnitude / Arms.UpperLength - Arms.Stretch);
                if (off > worstArm) { worstArm = off; worstAt = scene + " " + which; }
                float half = Mathf.Tan(55f * Mathf.Deg2Rad);   // 110 degrees, the widest the settings go
                bool outside = s.z < 0.05f || Mathf.Abs(s.y / s.z) > half || Mathf.Abs(s.x / s.z) > half * 1.78f;
                if (!outside) { inPicture++; pictureAt = scene + " " + which + " " + s.ToString("F2"); }
            }
            One(single.RightArm, "right"); One(single.LeftHand?.Arm, "left"); One(tool.RightArm, "tool right"); One(tool.LeftHand?.Arm, "tool left"); One(drill.LeftHand?.Arm, "drill left"); One(drill.RightHand?.Arm, "drill right");
        }

        IEnumerator Film(string what, int count, float every)
        {
            scene = what;
            float next = 0f, t = 0f;
            for (int i = 0; i < count;)
            {
                yield return new WaitForEndOfFrame();
                LookAtArms();
                if (t >= next) { Frame(); i++; next += every; }
                t += Time.deltaTime;
            }
        }

        IEnumerator Watch(float seconds) { for (float t = 0f; t < seconds; t += Time.deltaTime) { yield return new WaitForEndOfFrame(); LookAtArms(); } }

        void Hold(ushort id, int count = 5) { gm.Inventory.Slots[0] = id == 0 ? default : ItemStack.Of((ItemId)id, count); gm.Inventory.Selected = 0; }
        bool LeftOut => single.LeftHand.Shown || tool.LeftHand.Shown;

        IEnumerator Hands()
        {
            if (!Meadow(24, out var m)) { Check(false, "a meadow for the hands"); yield break; }
            var w = gm.World; var me = gm.Player;
            hold = false;
            day.timeOfDay = 0.42f;
            me.Teleport(new Vector3(m.x + .5f, m.y + 4, m.z + .5f));
            yield return new WaitForSeconds(2f);
            for (int x = -5; x <= 5; x++) for (int z = -26; z <= 26; z++) { for (int y = 1; y < 8; y++) w.SetBlock(m.x + x, m.y + y, m.z + z, BlockType.Air); w.SetBlock(m.x + x, m.y, m.z + z, BlockType.Grass); }
            gm.SetDevMode(false);
            var keys = new HashSet<KeyCode>();
            PlayerController.TestHeld = keys; PlayerController.TestDown = new HashSet<KeyCode>();
            hands = me.GetComponent<HandMotion>(); single = me.GetComponent<HandView>(); tool = me.GetComponent<ToolView>(); drill = me.GetComponent<DrillView>();
            float slider = GameSettings.CameraMotion, sway = GameSettings.HandSway;
            GameSettings.CameraMotion = 0.5f; GameSettings.HandSway = 1f;
            void Stand() { keys.Clear(); me.Teleport(new Vector3(m.x + .5f, m.y + 1.01f, m.z - 20.5f)); me.Yaw = 0; me.Pitch = 4f; me.Health.Heal(999); }

            // Everything at rest, then the idle scenes.
            Stand();
            var things = new[] { (ushort)0, (ushort)ItemId.IronSword, (ushort)ItemId.Ruby, (ushort)BlockType.Planks, (ushort)ItemId.IronPickaxe, (ushort)ItemId.Hammer, (ushort)ItemId.BasicDrill, (ushort)ItemId.Chainsaw, (ushort)ItemId.PowerClaw };
            foreach (var id in things) { Hold(id, 1); yield return Watch(1.1f); yield return Film("rest " + (id < 256 ? ((BlockType)id).ToString() : ((ItemId)id).ToString()), 1, 1f); }
            Check(!single.LeftHand.Shown, "standing still with nothing to do: the left hand is away");
            Sheet("hands-rest", 4);
            var scenes = new (Fidget what, ushort id)[]
            {
                (Fidget.Look, (ushort)ItemId.Ruby), (Fidget.Edge, (ushort)ItemId.IronSword), (Fidget.Twirl, (ushort)ItemId.RubySword), (Fidget.Flip, (ushort)ItemId.FlintKnife), (Fidget.Warm, (ushort)BlockType.Torch),
                (Fidget.Lift, (ushort)BlockType.Lantern), (Fidget.Smell, (ushort)ItemId.CookedChicken), (Fidget.Toss, (ushort)BlockType.Planks), (Fidget.Palm, 0), (Fidget.Stretch, 0),
                (Fidget.Brush, (ushort)ItemId.IronPickaxe), (Fidget.Shoulder, (ushort)ItemId.IronAxe), (Fidget.Wipe, (ushort)ItemId.BasicDrill), (Fidget.Wipe, (ushort)ItemId.PowerClaw),
            };
            foreach (var (what, id) in scenes)
            {
                Hold(id, 1);
                yield return Watch(1.1f);
                hands.Begin(what);
                yield return Film(what.ToString(), 12, Fidgets.Length(what) / 12f);
                Sheet("idle-" + what + (id == (ushort)ItemId.PowerClaw ? "-claw" : ""), 4);
                yield return Watch(0.6f);
                Check(hands.Idle == Fidget.None, what + ": is over by itself");
            }
            // By itself after a while; gone as soon as you walk.
            Hold((ushort)ItemId.Ruby, 1);
            yield return Watch(1f);
            float waited = 0f;
            while (hands.Idle == Fidget.None && waited < 30f) { waited += Time.deltaTime; yield return null; }
            bool byItself = hands.Idle == Fidget.Look;
            float star = 0f;
            while (!single.Shines && star < 6f) { star += Time.deltaTime; yield return null; }
            bool shone = single.Shines;
            Hold((ushort)ItemId.IronPickaxe, 1); yield return Watch(0.3f);
            Check(shone && !single.Shines, $"the star on the ruby ({star:F1} s) goes when you change to a pickaxe");
            Hold((ushort)ItemId.Ruby, 1); yield return Watch(1f); hands.Begin(Fidget.Look); yield return null;
            Check(byItself, $"a ruby is looked at after standing still ({waited:F1} s)");
            yield return Watch(1.5f);
            keys.Add(KeyCode.W);
            yield return Watch(0.7f);
            Check(hands.Idle == Fidget.None, "walking off ends it at once");
            Stand();

            // Running, with one hand and with two.
            foreach (var (name, id) in new[] { ("fists", (ushort)0), ("sword", (ushort)ItemId.IronSword), ("block", (ushort)BlockType.Planks), ("pickaxe", (ushort)ItemId.IronPickaxe), ("drill", (ushort)ItemId.BasicDrill), ("claw", (ushort)ItemId.PowerClaw) })
            {
                Stand(); Hold(id, 1);
                yield return Watch(0.9f);
                keys.Add(KeyCode.W); keys.Add(KeyCode.LeftShift);
                yield return Watch(0.7f);
                yield return Film("run " + name, 4, 0.11f);
                if (id == (ushort)ItemId.PowerClaw)   // one hand in the claw: the other one swings into the picture and out again
                {
                    float high = -9f, low = 9f;
                    for (float t = 0f; t < 1.2f; t += Time.deltaTime) { yield return null; float y = drill.LeftHand.At.y; high = Mathf.Max(high, y); low = Mathf.Min(low, y); }
                    Check(high > -0.36f && high - low > 0.05f, $"running with the claw: the left arm swings from {low:F2} up to {high:F2}");
                    continue;
                }
                Check(hands.Run > 0.9f && (id == (ushort)ItemId.BasicDrill || LeftOut), "running with " + name + ": both arms");
            }
            Sheet("hands-run", 4);
            Stand(); gm.SetDevMode(true); DrillView.TestPull = true;   // no battery needed
            yield return Watch(0.6f); yield return Film("claw tears", 8, 0.07f);
            DrillView.TestPull = false; gm.SetDevMode(false);
            Sheet("hands-claw", 4);
            Stand();
            yield return Watch(0.8f);

            // Blows: three different cuts, fists in turns, the tools.
            Hold((ushort)ItemId.IronSword, 1); yield return Watch(0.02f);
            yield return Film("draw", 4, 0.08f);
            yield return Watch(0.6f);
            var cuts = new HashSet<int>(); float leaned = 0f;
            for (int k = 0; k < 3; k++)
            {
                single.StrikeNow = true; yield return null;
                scene = "cut " + k;
                for (int i = 0, n = 0; n < 400 && i < 4; n++) { yield return new WaitForEndOfFrame(); LookAtArms(); if (single.Cut >= 0) cuts.Add(single.Cut); leaned = Mathf.Max(leaned, Mathf.Abs(HandMotion.Roll)); if (n % 4 == 1) { Frame(); i++; } }
                while (single.Cut >= 0) { leaned = Mathf.Max(leaned, Mathf.Abs(HandMotion.Roll)); yield return null; }
            }
            Check(cuts.Count == 3, "a sword has three different cuts, " + cuts.Count);
            Check(leaned > 0.2f && leaned < 2f, $"the camera leans a little with them: {leaned:F2} degrees");
            Sheet("hands-sword", 4);
            yield return Watch(1.5f);
            Check(Mathf.Abs(HandMotion.Roll) < 0.02f && Mathf.Abs(HandMotion.Pitch) < 0.02f && Mathf.Abs(HandMotion.Drop) < 0.002f, "and stands straight again");
            GameSettings.CameraMotion = 0f; HandMotion.Kick(3f, 3f, 0.1f); float most = 0f;
            for (float t = 0f; t < 0.5f; t += Time.deltaTime) { yield return null; most = Mathf.Max(most, Mathf.Abs(HandMotion.Roll) + Mathf.Abs(HandMotion.Pitch) + Mathf.Abs(HandMotion.Drop)); }
            Check(most == 0f, "the slider at 0: the camera never moves");
            GameSettings.CameraMotion = 0.5f;

            // Behind the raised sword, eating, landing, falling, on a ladder.
            keys.Add(KeyCode.Mouse1); yield return Watch(0.5f); yield return Film("block", 1, 1f);
            Check(me.Blocking && single.LeftHand.Shown, "blocking: the left hand is behind the blade");
            keys.Clear(); yield return Watch(0.4f);
            Hold((ushort)ItemId.CookedChicken, 3); yield return Watch(0.8f);
            HandMotion.Ate((ushort)ItemId.CookedChicken); yield return Watch(0.22f); yield return Film("eat", 3, 0.13f);
            Hold((ushort)BlockType.Planks, 5); yield return Watch(1f);
            me.Teleport(new Vector3(m.x + .5f, m.y + 13f, m.z - 20.5f)); yield return Watch(0.72f); yield return Film("fall", 1, 1f);
            Check(hands.Fall > 0.5f, "a long fall: the arms go up");
            float land = 0f;
            for (float t = 0f; t < 3f && land == 0f; t += Time.deltaTime) { yield return null; land = hands.Land; }
            yield return Watch(0.07f); yield return Film("land", 1, 1f);
            Check(hands.Land > 0.3f && HandMotion.Drop < 0f, $"a hard landing bends you: {hands.Land:F2}, {HandMotion.Drop:F2}");
            me.Health.Heal(999); yield return Watch(1f);
            for (int y = 1; y < 14; y++) { w.SetBlock(m.x, m.y + y, m.z - 10, BlockType.Stone); ushort rung = HomeBlocks.State(HomeBlocks.Wood(0, HomeBlocks.Ladder), 0, 0); Home.Set(m.x, m.y + y, m.z - 11, rung); w.SetBlock(m.x, m.y + y, m.z - 11, HomeBlocks.TypeOf(rung)); }
            yield return new WaitForSeconds(0.6f);
            me.Teleport(new Vector3(m.x + .5f, m.y + 1.01f, m.z - 10.6f)); me.Yaw = 0; me.Pitch = -10f; keys.Add(KeyCode.W);
            yield return Watch(0.8f);
            yield return Film("ladder", 4, 0.13f);
            Check(hands.Climb > 0.9f && !single.RightArm.Shown && single.LeftHand.Shown, "on a ladder: both hands on the rungs, the block is put away");
            keys.Clear();
            Stand();
            yield return Watch(1.2f);
            Check(hands.Climb == 0f && single.RightArm.Shown, "and taken out again below");
            Sheet("hands-more", 4);

            foreach (var id in new[] { (ushort)ItemId.IronPickaxe, (ushort)ItemId.Hammer })
            {
                Hold(id, 1); yield return Watch(1f);
                tool.StrikeNow = true;
                yield return Film("swing", 8, 0.05f);
            }
            Sheet("hands-tools", 4);

            // Five frames a second: a blow or a block that gives way may not throw the tool out of the picture.
            float far = 0f;
            foreach (var id in new[] { (ushort)ItemId.IronPickaxe, (ushort)ItemId.Hammer, (ushort)ItemId.BasicDrill })
            {
                Hold(id, 1); yield return Watch(1f);
                scene = "slow frames"; Time.captureDeltaTime = 0.2f;
                bool drilling = id == (ushort)ItemId.BasicDrill;
                if (drilling) drill.KickNow = true; else tool.StrikeNow = true;
                for (int i = 0; i < 40; i++)
                {
                    yield return new WaitForEndOfFrame(); LookAtArms();
                    if (i == 39) Frame();
                    foreach (var a in drilling ? new[] { drill.RightHand.Arm, drill.LeftHand.Arm } : new[] { tool.RightArm, tool.LeftHand.Arm }) far = Mathf.Max(far, a.Shown ? a.ShoulderAt.magnitude : 99f);
                }
                Time.captureDeltaTime = 0f;
            }
            Sheet("hands-slow", 3);
            Check(far < 1.5f, $"the tools stay in your hands through slow frames (a shoulder at most {far:F2} away)");
            Debug.Log($"[Alive] looked at {looked} arms");
            Check(looked > 1000 && inPicture == 0, $"no arm ever ends in the picture ({inPicture} did) {pictureAt}");
            Check(worstArm < 0.004f, $"the arms keep their length ({worstArm:F4}) {worstAt}");
            Check(!gm.Dead, "and you lived through all of it");
            GameSettings.CameraMotion = slider; GameSettings.HandSway = sway;
            PlayerController.TestHeld = PlayerController.TestDown = null;
            gm.SetDevMode(true); hold = true;
        }
    }
}
