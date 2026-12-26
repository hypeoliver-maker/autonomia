using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// Native 32 px icons of the older things: tools, food, pipes, cables, lamps, wooden pieces and small plants. They took the
    /// place of the 16 px pictures that were blown up to double size. The house style: one thin dark edge (Bake in Parts.cs puts
    /// it on), light from the upper left, four or five flat tones, and tools that lean to the upper right.
    /// </summary>
    public static partial class ItemIcons
    {
        sealed partial class Parts
        {
            /// <summary>Draws one of these icons into ink. False if the name is something else.</summary>
            bool Sharp(string name)
            {
                System.Array.Clear(ink, 0, ink.Length);
                switch (name)
                {
                    // tools
                    case "Stick": case "LooseStick": StickIcon(); break;
                    case "FlintAxe": AxeIcon(0x2b2d35, 0x474b55, 0x666b77, 0xb9bdc2, true); break;
                    case "IronAxe": AxeIcon(0x525a66, 0x828d9a, 0xb4bfc8, 0xf1f6f6, false); break;
                    case "RubyAxe": AxeIcon(0x68102a, 0xa81634, 0xe02a48, 0xff9aa2, false); break;
                    case "IronPickaxe": PickIcon(0x525a66, 0x828d9a, 0xb4bfc8, 0xf1f6f6); break;
                    case "RubyPickaxe": PickIcon(0x68102a, 0xa81634, 0xe02a48, 0xff9aa2); break;
                    case "IronSword": SwordIcon(0x7a8592, 0xb4bfc8, 0xf4f9f9, 0x8a5a1c, 0xe0a53c); break;
                    case "RubySword": SwordIcon(0x8e1230, 0xd8233f, 0xff9aa2, 0x8a5a1c, 0xe0a53c); break;
                    case "DiamondSword": SwordIcon(0x4f9fb8, 0x86d6e8, 0xf0ffff, 0x3d3670, 0x7c6cd6); break;
                    case "Hammer": HammerIcon(); break;
                    case "Chisel": ChiselIcon(); break;
                    case "FlintKnife": KnifeIcon(true); break;
                    case "FlintKnifeHead": KnifeIcon(false); break;
                    case "FlintSaw": SawIcon(0x2b2d35, 0x474b55, 0x666b77, 0xc9c6ba); break;
                    case "IronSaw": SawIcon(0x525a66, 0x93a0ac, 0xc3ced4, 0xf6fbfb); break;
                    case "RubySaw": SawIcon(0x68102a, 0xb81a38, 0xe83a55, 0xffb0b4); break;
                    case "SapphireSaw": SawIcon(0x141254, 0x2450c4, 0x4d8aff, 0xb5e4ff); break;
                    case "QuantumDrill":
                        Drill(0x7a35c0, 0xd59bff); Box(5, 11, 8, 3, 0x1c5f70); Box(6, 11, 6, 2, 0x5ff2f2); Box(5, 25, 6, 1, 0x5ff2f2); break;
                    case "TreeTap": case "TreeTapBlock": TapIcon(0x7a2c1a, 0xb8492c, 0xe07a50, false); break;
                    case "AutoTreeTap": TapIcon(0x3a424e, 0x6b7884, 0xa9b7bf, true); break;
                    case "RecipeBook": BookIcon(); break;
                    case "LanternHelmet": LampHelmet(); break;
                    // stones
                    case "Flint": case "FlintPebble": FlintIcon(); break;
                    case "IronPebble": PebbleIcon(); break;
                    case "RoofSpike": SpikeIcon(); break;
                    // food
                    case "Berries": BerriesIcon(); break;
                    case "RawChicken": Drumstick(0xb8605c, 0xdb8a82, 0xf3b0a4, 0xffdcd0); break;
                    case "CookedChicken": Drumstick(0x6e3512, 0x9c521c, 0xc87a30, 0xf2b866); break;
                    case "RawMeat": Steak(0x8e1f22, 0xc23a38, 0xde5f56, 0xf3d9c4, false); break;
                    case "CookedMeat": Steak(0x40200f, 0x6b381a, 0x8f5228, 0xc48a4c, true); break;
                    case "RawFish": FishIcon(0x1c5a66, 0x2f8a92, 0x5cbdbb, 0xdff0dc, 0xf0a04a); break;
                    case "CookedFish": FishIcon(0x6e2f10, 0xa8521c, 0xd98434, 0xf9d08a, 0x8a3d14); break;
                    case "Dough": DoughIcon(); break;
                    case "Bread": BreadIcon(); break;
                    case "Cheeseburger": BurgerIcon(); break;
                    case "HunterSandwich": SandwichIcon(); break;
                    case "GardenSalad": BowlIcon(0x3a7a2a, 0x5fae3e, 0x9bd860, 0xc22f52, 0xf7efdc); break;
                    case "ChickenSoup": BowlIcon(0xb87a1c, 0xe8b23c, 0xffdc7c, 0xfaeacb, 0xd8602c); break;
                    case "HeartyStew": BowlIcon(0x4a2210, 0x7c3f1c, 0xa8622e, 0xd08a48, 0x6fa03c); break;
                    case "FishAndGreens": PlateIcon(); break;
                    // parts, pipes and cables
                    case "SiliconWafer": WaferIcon(); break;
                    case "TinWire": WireLoop(0x647e9c, 0xb9d3dc, 0xf9fcff); break;
                    case "SilverWire": WireLoop(0x5c6874, 0xc3ced8, 0xffffff); WireTie(0x7a4fb0, 0xb48be6); break;
                    case "NickelWire": WireLoop(0x41483c, 0x9ca593, 0xeaf0df); break;
                    case "CopperWire": CableIcon(0x793020, 0xd66a38, 0xffb981, 0x5b6571, 0xb3c3c6); break;
                    case "InsulatedCopperWire": CableIcon(0x24242c, 0x41414d, 0x77778a, 0xa8492a, 0xf09a5c); break;
                    case "TitaniumCable": CableIcon(0x3a3180, 0x6c5fc8, 0xb0a6ff, 0x7b84a8, 0xe2e8f8); break;
                    case "GoldCable": CableIcon(0x874719, 0xdc9020, 0xffe27a, 0x3a3d46, 0x8a8d96); break;
                    case "CarbonFiber": FiberIcon(); break;
                    case "TransportPipe": PipeIcon(0x434956, 0x7d8996, 0xc0ced2, 0x35505c, 0x8fc0cc); PipeItem(0x8a4a20, 0xe37c3f, 0xffc08a); break;
                    case "ValvePipe":
                        PipeIcon(0x24406a, 0x3f6ca8, 0x8fb8e8, 0x2f4a66, 0x8fb8d8);
                        Face(0x8a4210, 12, 11, 21, 16, 12, 21); Face(0xffa03c, 13, 13, 19, 16, 13, 19); Box(21, 12, 2, 8, 0xffa03c); break;   // one way only
                    case "SortingPipe":
                        PipeIcon(0x14525c, 0x2492a0, 0x7fe0e6, 0x1f4a52, 0x8fd8dc);
                        Box(9, 14, 4, 4, 0xe0442e); Box(9, 14, 4, 1, 0xff9a80); Box(14, 14, 4, 4, 0xf0c03a); Box(14, 14, 4, 1, 0xfff0a0); Box(19, 14, 4, 4, 0x5fb84a); Box(19, 14, 4, 1, 0xb4f090); break;
                    case "GoldPipe": PipeIcon(0x874719, 0xdc9020, 0xffe27a, 0x5e4a24, 0xe0c890); PipeItem(0x9a6a14, 0xffcf4a, 0xfff6d0); break;
                    case "TeleportPipe": PipeIcon(0x3c2070, 0x7040c0, 0xc8a0ff, 0x24163e, 0x8a70c0); Portal(0x1a7f8c, 0x5ff2f2, 0xf0ffff); break;
                    case "TeleportCable":
                        PipeIcon(0x3c2070, 0x7040c0, 0xc8a0ff, 0x24163e, 0x8a70c0);
                        Box(6, 15, 20, 3, 0xb96813); Box(6, 15, 20, 1, 0xffd24a); Portal(0x1a7f8c, 0x5ff2f2, 0xf0ffff); break;
                    case "FluidPipe":
                        PipeIcon(0x793020, 0xc06a34, 0xffb981, 0x4a4a48, 0xc8d4cc);
                        Box(6, 15, 20, 5, 0x1f5fa8); Box(6, 15, 20, 1, 0x8fd0ff); Box(6, 16, 20, 2, 0x3a8ad8); Box(10, 17, 2, 1, 0xc8ecff); Box(18, 18, 2, 1, 0x8fd0ff); break;
                    case "FluidTank": TankIcon(); break;
                    // lamps and iron work
                    case "Torch": TorchIcon(); break;
                    case "Lantern": LanternIcon(); break;
                    case "Anvil": AnvilIcon(); break;
                    case "RelicOfWar": RelicIcon(); break;
                    // wooden pieces
                    case "WoodDoor": DoorIcon(); break;
                    case "WoodFence": FenceIcon(false); break;
                    case "WoodGate": FenceIcon(true); break;
                    case "WoodRoof": RoofIcon(); break;
                    // small plants: they stand in the world as crossed leaves, so a cube told nothing
                    case "TallGrass": GrassIcon(0x2f5a22, 0x4f8a30, 0x86bf4c); break;
                    case "Flower": FlowerIcon(16f, 10f, 5.2f, 0xa81e3a, 0xe8405a, 0xff9aa2); break;
                    case "Wildflowers":
                        FlowerIcon(9f, 13f, 3.6f, 0x4a3aa8, 0x8470e8, 0xc8bcff); FlowerIcon(23f, 14f, 3.6f, 0xb8b0a0, 0xf4f0e4, 0xffffff); FlowerIcon(16f, 7f, 3.8f, 0xb87a10, 0xf6c234, 0xfff0a0); break;
                    case "Reeds": ReedsIcon(); break;
                    case "SaplingOak": SaplingIcon(0x24501e, 0x3f7a2c, 0x62a53e, 0xa4d868); break;
                    case "SaplingRubber": SaplingIcon(0x4a5a14, 0x74881e, 0xa3b832, 0xdbe878); break;
                    case "SaplingPine": PineIcon(); break;
                    default: return false;
                }
                return true;
            }

            // ---- helpers ------------------------------------------------------------------------

            /// <summary>A filled shape in a frame turned 45 degrees round (ox, oy): a runs to the upper right, b to the upper left.</summary>
            void Tilt(int c, float ox, float oy, params float[] ab)
            {
                for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    float dx = x + .5f - ox, dy = y + .5f - oy;
                    float a = (dx - dy) * .7071f, b = (-dx - dy) * .7071f;
                    bool inside = false;
                    for (int i = 0, j = ab.Length - 2; i < ab.Length; j = i, i += 2)
                        if ((ab[i + 1] > b) != (ab[j + 1] > b) && a < ab[i] + (b - ab[i + 1]) * (ab[j] - ab[i]) / (ab[j + 1] - ab[i + 1])) inside = !inside;
                    if (inside) Dot(x, y, c);
                }
            }

            /// <summary>A round wooden shaft, lit along its upper left side.</summary>
            void Shaft(float ax, float ay, float bx, float by)
            {
                Stroke(ax, ay, bx, by, 1.8f, 0x5f3f22);
                Stroke(ax - .5f, ay - .5f, bx - .5f, by - .5f, 1.1f, 0x94683a);
                Stroke(ax - 1f, ay - 1f, bx - 1f, by - 1f, .5f, 0xc4935a);
            }

            /// <summary>The upper or the lower half of a ball.</summary>
            void Half(float cx, float cy, float rx, float ry, bool upper, int dark, int mid, int face, int light)
            {
                for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    float u = (x + .5f - cx) / rx, v = (y + .5f - cy) / ry;
                    if (u * u + v * v > 1f || (v > 0f) == upper) continue;
                    float lit = u * .7f + v * (upper ? .6f : .5f);
                    Dot(x, y, lit > .42f ? dark : lit > .1f ? mid : lit > -.62f ? face : light);
                }
            }

            // ---- tools --------------------------------------------------------------------------

            void StickIcon()
            {
                Shaft(6f, 27f, 26f, 7f);
                Stroke(17f, 15f, 14.5f, 10.5f, 1.1f, 0x7c5530); Stroke(16.5f, 14f, 14f, 10f, .5f, 0xc4935a);   // the stump of a twig
                Dot(10, 22, 0x5f3f22); Dot(11, 21, 0x5f3f22); Dot(21, 11, 0x5f3f22); Dot(22, 10, 0x5f3f22);
            }

            void AxeIcon(int dark, int shade, int face, int light, bool flint)
            {
                Shaft(6f, 28f, 26f, 8f);
                Tilt(dark, 22f, 12f, -4f,-3.6f, 3.4f,-3.6f, 3.4f,2f, 6f,7.5f, 4f,10f, -2f,11.4f, -7.5f,10.4f, -9.5f,8f, -4f,2f);
                Tilt(shade, 22f, 12f, -3.6f,-2.2f, 3.4f,-2.2f, 3.4f,2f, 6f,7.5f, 4f,10f, -2f,11.4f, -7.5f,10.4f, -9f,8f, -3.6f,2f);
                Tilt(face, 22f, 12f, -1f,-2.2f, 3.4f,-2.2f, 3.4f,2f, 6f,7.5f, 4f,10f, -2f,11.4f, -5f,10.8f, -1.6f,3f);
                Tilt(light, 22f, 12f, 4.6f,6f, 6f,7.5f, 4f,10f, -2f,11.4f, -7.5f,10.4f, -9.2f,8f, -6.5f,8.4f, -2f,9.2f, 3f,8f);
                if (flint)
                {
                    Tilt(dark, 22f, 12f, 1f,5f, 2f,5f, 0f,8f, -1f,8f); Tilt(shade, 22f, 12f, 1f,1f, 3f,1f, 2f,4f);
                    Stroke(20f, 9.5f, 24.5f, 14f, 1f, 0xb59a63); Stroke(24.5f, 9.5f, 20f, 14f, 1f, 0xd9c08a);   // tied on with cord
                }
                else Tilt(light, 22f, 12f, 2.4f,-2.2f, 3.4f,-2.2f, 3.4f,2f, 4.4f,4.5f, 3.4f,4.5f, 2.4f,2f);
            }

            void PickIcon(int dark, int shade, int face, int light)
            {
                Shaft(6f, 28f, 24f, 10f);
                Tilt(dark, 22.5f, 9.5f, -7.5f,14f, -2f,11f, 2f,6f, 3.6f,2f, 3.6f,-2f, 2f,-6f, -2f,-11f, -7.5f,-14f, -4.4f,-9f, -2f,-5f, -1.4f,-2.6f, -1.4f,2.6f, -2f,5f, -4.4f,9f);
                Tilt(shade, 22.5f, 9.5f, -7.5f,14f, -2f,11f, 2f,6f, 3.6f,2f, 3.6f,-2f, 2f,-6f, -2f,-11f, -7.5f,-14f, -3.6f,-9.4f, -.6f,-5f, 0f,0f, -.6f,5f, -3.6f,9.4f);
                Tilt(face, 22.5f, 9.5f, -7.5f,14f, -2f,11f, 2f,6f, 3.6f,2f, 3.6f,-2.6f, 1.6f,-2.6f, .6f,5f, -3f,10f);
                Tilt(light, 22.5f, 9.5f, -7.5f,14f, -2f,11f, 2f,6f, 3.6f,2f, 3.6f,-2.6f, 2.4f,-2.6f, 2.2f,2f, .6f,5.6f, -3f,10.6f);
                Tilt(dark, 22.5f, 9.5f, -1.8f,-2.8f, 1f,-2.8f, 1f,-1.6f, -1.8f,-1.6f);
            }

            void SwordIcon(int shade, int face, int light, int guardDark, int guard)
            {
                Tilt(0x4a2f1c, 11f, 21f, -8.5f,-1.8f, 0f,-1.8f, 0f,1.8f, -8.5f,1.8f);
                Tilt(0x94683a, 11f, 21f, -8.5f,0f, 0f,0f, 0f,1.8f, -8.5f,1.8f);
                Dot(6, 25, 0x4a2f1c); Dot(8, 23, 0x4a2f1c); Dot(5, 24, 0x4a2f1c); Dot(7, 22, 0x4a2f1c);
                Ball(4.5f, 27.5f, 2.6f, 2.6f, guardDark, guardDark, guard, Glint);
                Tilt(shade, 11f, 21f, 0f,-2.9f, 20f,-2.9f, 24.5f,0f, 0f,0f);
                Tilt(face, 11f, 21f, 0f,0f, 24.5f,0f, 20f,2.9f, 0f,2.9f);
                Tilt(light, 11f, 21f, 1f,1.5f, 21f,1.5f, 20f,2.9f, 1f,2.9f);
                Tilt(guardDark, 11f, 21f, -1.6f,-7f, 1.6f,-7f, 1.6f,7f, -1.6f,7f);
                Tilt(guard, 11f, 21f, 0f,-6.4f, 1.6f,-6.4f, 1.6f,7f, -.8f,7f);
                Box(10, 20, 2, 2, light);
            }

            void HammerIcon()
            {
                Shaft(6f, 28f, 22f, 12f);
                Tilt(0x434956, 21f, 11f, -4.6f,-9.4f, 4.6f,-9.4f, 4.6f,-3f, 3.4f,-2f, 3.4f,3f, 4.6f,4f, 4.6f,9.4f, -4.6f,9.4f, -4.6f,4f, -3.4f,3f, -3.4f,-2f, -4.6f,-3f);
                Tilt(0x8792a0, 21f, 11f, -1f,-9.4f, 4.6f,-9.4f, 4.6f,-3f, 3.4f,-2f, 3.4f,3f, 4.6f,4f, 4.6f,9.4f, -3f,9.4f, -3f,4f, -1f,3f);
                Tilt(0xc3ced4, 21f, 11f, 2f,-9.4f, 4.6f,-9.4f, 4.6f,-3f, 3.4f,-2f, 3.4f,3f, 4.6f,4f, 4.6f,9.4f, 1.6f,9.4f, 1.6f,3f, 2f,-3f);
                Tilt(0xf1f6f6, 21f, 11f, -3f,8f, 4.6f,8f, 4.6f,9.4f, -3f,9.4f);
                Tilt(0x2b303a, 21f, 11f, -3.4f,-1.4f, 3.4f,-1.4f, 3.4f,-.4f, -3.4f,-.4f);
            }

            void ChiselIcon()
            {
                Tilt(0x5f3f22, 16f, 16f, -14f,-2.8f, -2f,-2.4f, -2f,2.4f, -14f,2.8f);
                Tilt(0x94683a, 16f, 16f, -14f,-.6f, -2f,-.6f, -2f,2.4f, -14f,2.8f);
                Tilt(0xc4935a, 16f, 16f, -13f,1.2f, -2f,1f, -2f,2.4f, -13f,2.8f);
                Tilt(0xb96813, 16f, 16f, -3f,-3f, 0f,-3f, 0f,3f, -3f,3f); Tilt(0xffc539, 16f, 16f, -3f,0f, 0f,0f, 0f,3f, -3f,3f);
                Tilt(0x5b6571, 16f, 16f, 0f,-1.6f, 6f,-1.8f, 9f,-3f, 15f,-3f, 13f,3f, 9f,3f, 6f,1.8f, 0f,1.6f);
                Tilt(0xaab6bf, 16f, 16f, 0f,0f, 14f,0f, 13f,3f, 9f,3f, 6f,1.8f, 0f,1.6f);
                Tilt(0xf4f9f9, 16f, 16f, 12.4f,-3f, 15f,-3f, 13f,3f, 11.2f,3f);
            }

            void KnifeIcon(bool whole)
            {
                float ox = whole ? 14f : 10.5f, oy = whole ? 18f : 21.5f;
                if (whole)
                {
                    Shaft(6f, 27f, 13f, 20f);
                    Stroke(11f, 18f, 14f, 21f, 1.2f, 0xb59a63); Stroke(12.5f, 16.5f, 15.5f, 19.5f, 1.2f, 0xd9c08a);
                }
                else Tilt(0x474b55, ox, oy, -5f,-1.6f, 0f,-2f, 0f,2f, -5f,1.6f);
                Tilt(0x2b2d35, ox, oy, 0f,-2.4f, 4f,-4f, 11f,-3.4f, 19f,0f, 0f,0f);
                Tilt(0x5a5f6b, ox, oy, 0f,-1f, 19f,0f, 11f,3.4f, 4f,4f, 0f,2.4f);
                Tilt(0x8b909a, ox, oy, 4f,0f, 9f,0f, 8f,2.4f, 5f,2.4f); Tilt(0x474b55, ox, oy, 9f,-1f, 14f,0f, 11f,2f);
                Tilt(0xd4d2c8, ox, oy, 1f,1.8f, 4f,2.8f, 11f,2.2f, 19f,-.4f, 11f,3.6f, 4f,4.2f, 1f,3f);
            }

            void SawIcon(int dark, int shade, int face, int light)
            {
                for (int i = 0; i < 6; i++) Face(light, 2 + i * 3,20, 5 + i * 3,20, 5 + i * 3,23, 4 + i * 3,23);
                Face(shade, 1,13, 21,9, 21,21, 1,21);
                Face(face, 1,13, 21,9, 21,15, 1,17);
                Face(light, 1,13, 21,9, 21,10, 1,14);
                Box(2, 19, 19, 1, dark);
                // the grip: a wooden loop
                Face(0x5f3f22, 19,8, 27,6, 31,10, 31,21, 27,25, 20,23);
                Face(0x94683a, 19,8, 27,6, 30,10, 30,20, 26,23, 20,21);
                Face(0xc4935a, 19,8, 27,6, 28,7, 21,9, 21,20, 19,20);
                for (int y = 12; y < 20; y++) for (int x = 24; x < 28; x++) Dot(x, y, 0);
                Dot(24, 12, 0x94683a); Dot(27, 19, 0x94683a);
                Box(21, 12, 1, 1, Glint); Box(21, 18, 1, 1, Glint);
            }

            void TapIcon(int dark, int mid, int light, bool machine)
            {
                Box(2, 9, 4, 15, dark); Box(2, 9, 3, 14, mid); Box(2, 9, 1, 14, light);   // the plate against the bark
                Box(6, 13, 16, 7, dark); Box(6, 13, 16, 5, mid); Box(6, 13, 16, 2, light);
                Face(dark, 20,13, 25,13, 28,16, 28,24, 21,24, 21,20); Face(mid, 20,13, 25,13, 27,16, 27,24, 21,24, 21,18); Face(light, 20,13, 25,13, 26,15, 20,15);
                Box(20, 23, 9, 2, dark); Box(20, 23, 8, 1, light);
                if (machine)
                {
                    Box(9, 4, 11, 9, 0x793020); Box(9, 4, 10, 8, 0xd66a38); Box(9, 4, 10, 2, 0xffb981);
                    Box(11, 7, 6, 4, 0x1e252d); Box(12, 8, 2, 2, 0x7cf29a); Box(15, 8, 1, 2, 0x439258);
                }
                else { Box(13, 8, 3, 5, 0x434956); Box(13, 8, 1, 5, 0x909eac); Box(8, 5, 13, 4, 0x727d8c); Box(8, 5, 12, 2, 0xdfe7ea); }
                Face(0xc9a870, 24,25, 26,28, 25,31, 23,31, 22,28); Box(23, 27, 1, 2, 0xfff3d0);   // a drop of latex
            }

            void BookIcon()
            {
                Box(6, 3, 21, 27, 0x4a1f10);
                Box(9, 26, 17, 3, 0xc9b98c); Box(9, 26, 17, 1, 0xf4ead0); Box(9, 28, 17, 1, 0xe2d5ae);
                Box(6, 3, 20, 23, 0x8a4022); Box(6, 3, 20, 1, 0xc0693c); Box(6, 4, 4, 25, 0x64290f); Box(6, 4, 1, 24, 0xa85630);
                foreach (int y in new[] { 7, 14, 21 }) Box(6, y, 4, 2, 0xd9a637);
                Box(23, 4, 3, 3, 0xd9a637); Box(23, 23, 3, 3, 0xd9a637); Box(23, 4, 3, 1, 0xffe08a);
                for (int y = 8; y < 22; y++)
                for (int x = 10; x < 25; x++)
                {
                    float u = x - 17f, v = y - 14.5f, r = Mathf.Sqrt(u * u + v * v);
                    if (r > (Mathf.Cos(Mathf.Atan2(v, u) * 8f) > .2f ? 6.2f : 4.6f) || r < 2.2f) continue;
                    Dot(x, y, u + v < 0f ? 0xffd76a : 0xc98a16);
                }
            }

            void LampHelmet()
            {
                Half(16f, 21f, 12f, 14f, true, 0x9a6410, 0xc98a16, 0xf0b52c, 0xffdf6b);
                Face(0x9a6410, 1,21, 31,21, 29,25, 3,25); Box(2, 21, 28, 2, 0xffcf4a); Box(3, 21, 14, 1, 0xfff0a0);
                Box(14, 7, 4, 7, 0xc98a16); Box(14, 7, 1, 7, 0xffdf6b);
                Box(10, 11, 12, 10, 0x2b303a); Box(11, 12, 10, 8, 0x727d8c);
                Box(12, 13, 8, 6, 0xffcf4a); Box(13, 13, 6, 5, 0xfff0a0); Box(14, 14, 3, 3, 0xffffff);
            }

            // ---- stones -------------------------------------------------------------------------

            void FlintIcon()
            {
                Face(0x3a3436, 27,2, 28,8, 22,20, 13,28, 6,29, 4,25, 9,16, 18,7);
                Face(0x5c5553, 27,2, 25,10, 17,20, 9,27, 5,27, 4,25, 9,16, 18,7);
                Face(0x8b827d, 27,2, 20,10, 12,20, 7,25, 4,25, 9,16, 18,7);
                Face(0xb8b0a8, 27,2, 18,9, 10,18, 6,23, 9,16, 18,7);
                Face(0x474041, 21,11, 24,10, 19,18, 16,19);
                Face(0xe8e2d2, 4,25, 7,23, 10,26, 8,29, 5,28); Box(6, 26, 2, 1, 0xc4bba6);   // chalk on the blunt end
            }

            void PebbleIcon()
            {
                Face(0x4a2a1e, 4,20, 8,13, 16,10, 24,12, 28,19, 26,25, 18,28, 8,26);
                Face(0x75442f, 4,20, 8,13, 16,10, 24,12, 26,18, 22,24, 12,25, 6,23);
                Face(0x9c6245, 5,19, 8,13, 16,10, 22,12, 18,17, 11,19, 8,22);
                Face(0xc98f6c, 8,14, 16,10, 19,11, 13,14, 9,17);
                Face(0xd8661e, 18,18, 22,16, 24,19, 20,21); Box(19, 18, 3, 1, 0xffa95c);
                Face(0xd8661e, 10,21, 13,20, 14,23, 11,24); Box(11, 21, 2, 1, 0xffa95c); Box(16, 13, 2, 2, 0xd8661e);
            }

            void SpikeIcon()
            {
                Face(0x33363e, 1,2, 11,2, 7,16, 6,17); Face(0x6b707a, 1,2, 6,2, 7,15, 6,16);
                Face(0x33363e, 5,2, 28,2, 24,11, 19,24, 17,31, 15,24, 10,12);
                Face(0x5b606a, 5,2, 23,2, 20,14, 17,30, 15,24, 10,12);
                Face(0x868b95, 5,2, 17,2, 16,14, 16,27, 15,24, 10,12);
                Face(0xb9bec6, 5,2, 9,2, 12,11, 15,23, 14,21, 10,12);
                Face(0x33363e, 24,2, 31,2, 28,13, 27,13); Face(0x868b95, 25,2, 28,2, 27,11);
                Box(1, 1, 30, 2, 0x868b95); Box(1, 1, 30, 1, 0xb9bec6); Box(13, 9, 5, 1, 0x5b606a); Box(16, 17, 3, 1, 0x33363e);
            }

            // ---- food ---------------------------------------------------------------------------

            void BerryIcon(float x, float y)
            {
                Ball(x, y, 7f, 7f, Edge, Edge, Edge, Edge);
                Ball(x, y, 6f, 6f, 0x7a0f26, 0xa81634, 0xd8233f, 0xffb0b4);
            }

            void BerriesIcon()
            {
                Stroke(16f, 12f, 18f, 3f, .8f, 0x5e7a2a);
                Face(0x2f5a22, 18,5, 22,1, 29,2, 27,7, 21,9); Face(0x5a9a34, 18,5, 22,1, 29,2, 22,6); Face(0x2f5a22, 16,6, 11,2, 5,4, 8,9, 14,9); Face(0x79b848, 15,6, 11,2, 5,4, 10,6);
                BerryIcon(16f, 13.5f); BerryIcon(9.5f, 22.5f); BerryIcon(22.5f, 22.5f);
            }

            void Drumstick(int dark, int mid, int face, int light)
            {
                Stroke(19f, 19f, 26f, 26f, 1.9f, 0xc9bb98); Stroke(19f, 18f, 26f, 25f, 1.1f, 0xf6eeda);
                Ball(25f, 28f, 2.5f, 2.5f, 0xc9bb98, 0xf6eeda, 0xf6eeda, 0xffffff); Ball(28f, 25f, 2.5f, 2.5f, 0xc9bb98, 0xf6eeda, 0xf6eeda, 0xffffff);
                Face(dark, 9,20, 20,8, 23,20, 21,23); Face(mid, 10,18, 19,10, 21,18, 19,20);
                Ball(12.5f, 12.5f, 10f, 9.6f, dark, mid, face, light);
                Face(mid, 14,19, 20,15, 21,19, 19,21);
                Stroke(8f, 6.5f, 5.5f, 10f, .8f, light);
            }

            void Steak(int dark, int mid, int face, int fat, bool cooked)
            {
                Face(dark, 3,17, 6,8, 14,4, 23,5, 29,11, 29,20, 23,26, 16,24, 11,28, 5,26);
                Face(fat, 3,15, 6,7, 14,3, 23,4, 29,10, 29,17, 23,23, 16,21, 11,25, 5,23);
                Face(mid, 5,15, 8,9, 14,5, 22,6, 27,11, 27,16, 22,21, 16,19, 11,23, 7,21);
                Face(face, 5,15, 8,9, 14,5, 22,6, 24,8, 14,10, 10,17, 9,21, 7,20);
                if (cooked) { Stroke(11f, 18f, 18f, 7f, .8f, dark); Stroke(16f, 18f, 22f, 8.5f, .8f, dark); Stroke(21f, 19f, 25.5f, 12f, .8f, dark); }
                else { Stroke(12f, 13f, 17f, 11f, .6f, fat); Stroke(17f, 11f, 21f, 13f, .6f, fat); Stroke(18f, 17f, 23f, 16f, .6f, fat); }
                Ball(10f, 18f, 2.8f, 2.6f, 0xc9bb98, 0xf6eeda, 0xf6eeda, 0xffffff); Dot(9, 18, 0xb08a68); Dot(10, 18, 0xb08a68);   // the bone
            }

            void FishIcon(int dark, int mid, int face, int belly, int fin)
            {
                Face(dark, 21,15, 30,7, 28,16, 30,25, 21,18); Face(fin, 23,15, 29,9, 27,16, 23,16);
                Face(dark, 9,11, 15,5, 20,11); Face(fin, 11,11, 15,7, 17,11);
                Face(dark, 12,20, 17,25, 18,20);
                for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    float u = (x + .5f - 13f) / 11.5f, v = (y + .5f - 16f) / 6.6f;
                    if (u * u + v * v > 1f) continue;
                    Dot(x, y, v > .72f ? mid : v > .28f ? belly : v > .02f ? face : v > -.55f ? mid : dark);
                }
                for (int i = 0; i < 4; i++) { Box(12 + i * 3, 13, 1, 2, dark); Box(13 + i * 3, 15, 1, 1, face); }   // scales
                Stroke(9.5f, 12f, 9.5f, 20f, .6f, dark);
                Box(5, 13, 3, 3, 0xf8f8f0); Box(5, 14, 2, 2, 0x141a22);
                Box(2, 18, 3, 1, dark);
            }

            void DoughIcon()
            {
                Ball(16f, 18f, 13f, 9.5f, 0xb89a68, 0xdcc394, 0xf2e0b8, 0xfffaea);
                Stroke(10f, 21f, 16f, 23f, .6f, 0xc9ab78); Stroke(16f, 23f, 22f, 20f, .6f, 0xb89a68);
                Stroke(17f, 12f, 22f, 14f, .6f, 0xdcc394);
                Dot(4, 27, 0xf2e0b8); Dot(7, 29, 0xfffaea); Dot(26, 28, 0xf2e0b8); Dot(28, 26, 0xfffaea);
            }

            void BreadIcon()
            {
                Face(0x7a4316, 2,17, 6,10, 14,7, 24,8, 30,14, 30,22, 26,26, 5,26, 2,23);
                Face(0xb8702a, 2,17, 6,10, 14,7, 24,8, 30,14, 29,20, 25,23, 5,23, 2,21);
                Face(0xdc9a48, 3,16, 6,10, 14,7, 24,8, 28,12, 27,16, 22,18, 5,19);
                Face(0xf4c67c, 6,11, 14,7, 21,8, 12,10, 6,14);
                for (int i = 0; i < 3; i++) { Stroke(9f + i * 7f, 11f, 7f + i * 7f, 18f, 1.4f, 0x8a4f1c); Stroke(9.6f + i * 7f, 11.5f, 7.8f + i * 7f, 18f, .8f, 0xfbe6b4); }
            }

            void BurgerIcon()
            {
                Half(16f, 27f, 12.5f, 3.6f, false, 0x8a4a18, 0xb8702a, 0xdc9a48, 0xdc9a48); Box(4, 24, 24, 3, 0xdc9a48); Box(20, 24, 8, 3, 0xb8702a);
                Box(3, 19, 26, 5, 0x40200f); Box(3, 19, 25, 3, 0x6b381a); Box(4, 19, 12, 1, 0x945a30);
                Box(3, 17, 26, 2, 0xf6b92c); Face(0xf6b92c, 7,18, 14,18, 10,23); Face(0xf6b92c, 19,18, 26,18, 23,22); Box(3, 17, 13, 1, 0xffe27a);
                Box(2, 15, 28, 2, 0x4f9a30); for (int x = 3; x < 29; x += 4) { Box(x, 15, 2, 1, 0x9bd860); Box(x + 1, 17, 2, 1, 0x3a7a2a); }
                Half(16f, 15f, 13.5f, 11.5f, true, 0x9c5a1e, 0xc47c2e, 0xe6a650, 0xf9d08a);
                Box(11, 7, 2, 1, 0xfff3d0); Box(17, 6, 2, 1, 0xfff3d0); Box(14, 10, 2, 1, 0xfff3d0); Box(20, 10, 2, 1, 0xfff3d0); Box(8, 11, 2, 1, 0xfff3d0);
            }

            void SandwichIcon()
            {
                // a sandwich cut in half, the cut side towards you
                Face(0x9c5a1e, 2,24, 30,24, 30,28, 2,28); Box(3, 24, 26, 3, 0xf4deb0); Box(3, 26, 26, 1, 0xdcbd84);
                Box(3, 21, 26, 3, 0x5a2c14); Box(3, 21, 26, 1, 0x945a30); for (int x = 6; x < 28; x += 5) Box(x, 22, 2, 1, 0x7c4420);
                Box(2, 18, 28, 3, 0x4f9a30); for (int x = 2; x < 29; x += 4) { Box(x, 18, 2, 1, 0x9bd860); Box(x + 1, 20, 2, 2, 0x3a7a2a); }
                Box(4, 17, 24, 1, 0xd8432e);
                Box(3, 13, 26, 4, 0xf4deb0); Box(3, 16, 26, 1, 0xdcbd84);
                Face(0x9c5a1e, 2,13, 9,5, 23,5, 30,13); Face(0xdc9a48, 3,13, 9,5, 23,5, 29,13); Face(0xf4c67c, 6,10, 10,5, 19,5, 10,8);
                Box(2, 13, 28, 1, 0xb8702a); Box(15, 8, 3, 1, 0xc47c2e); Box(20, 10, 3, 1, 0xc47c2e); Box(10, 10, 2, 1, 0xc47c2e);
            }

            void BowlIcon(int dark, int face, int light, int one, int two)
            {
                Half(16f, 15f, 14f, 13.5f, false, 0x4a2310, 0x6e381a, 0x94542a, 0xb8703c); Box(11, 27, 10, 3, 0x4a2310); Box(11, 27, 8, 1, 0x94542a);
                Ball(16f, 14.5f, 14f, 6f, 0x6e381a, 0x94542a, 0xc4854c, 0xc4854c);
                Ball(16f, 14.5f, 12f, 4.6f, dark, face, face, face);
                float[] at = { 8f,14f, 13f,12f, 18.5f,13.5f, 23.5f,14.5f, 13.5f,16.5f, 20f,17f };
                for (int i = 0; i < at.Length; i += 2)
                {
                    int c = i % 4 == 0 ? one : two;
                    Ball(at[i], at[i + 1] - .6f, 2.4f, 1.9f, dark, c, c, c);
                    Dot((int)at[i] - 1, (int)at[i + 1] - 2, light);
                }
                Box(10, 16, 2, 1, light); Box(16, 11, 2, 1, light); Box(17, 15, 2, 1, light); Box(6, 21, 1, 3, 0xd89a60);
            }

            void PlateIcon()
            {
                Ball(16f, 18.5f, 15f, 9.5f, 0x8f98a4, 0x8f98a4, 0x8f98a4, 0x8f98a4); Ball(16f, 17f, 15f, 9.5f, 0xd3dae0, 0xeef2f4, 0xffffff, 0xffffff);
                Ball(16f, 17f, 11f, 6.4f, 0xeef2f4, 0xdfe5ea, 0xd3dae0, 0xd3dae0);
                Ball(9f, 14f, 4f, 3f, 0x2f6d2a, 0x4f9a30, 0x79c048, 0xb4f090); Ball(12f, 11.5f, 3.6f, 2.8f, 0x2f6d2a, 0x4f9a30, 0x79c048, 0xb4f090); Ball(8.5f, 18f, 3.2f, 2.6f, 0x2f6d2a, 0x4f9a30, 0x79c048, 0xb4f090);
                Face(0xa8451a, 11,19, 16,13, 24,12, 28,16, 23,22, 14,23); Face(0xe8803c, 11,18, 16,13, 24,12, 27,16, 22,20, 14,21);
                Stroke(15f, 19f, 18f, 13.5f, .6f, 0xffd0a0); Stroke(18.5f, 19.5f, 21.5f, 13.5f, .6f, 0xffd0a0); Stroke(22f, 19f, 25f, 14f, .6f, 0xffd0a0);
            }

            // ---- parts, pipes and cables --------------------------------------------------------

            void WaferIcon()
            {
                for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    float u = x - 15.5f, v = y - 15.5f, r = Mathf.Sqrt(u * u + v * v);
                    if (r > 14f || y > 27) continue;
                    if (r > 12.6f || y > 26) { Dot(x, y, u + v < 0f ? 0xaab8ea : 0x4a5590); continue; }
                    bool line = x % 4 == 1 || y % 4 == 1;
                    int band = (x + y) / 5;
                    int chip = band == 3 ? 0xa8e4f4 : band == 4 ? 0x9aa6f0 : band == 5 ? 0xb48be6 : band < 3 ? 0x5a6bb8 : 0x3a4686;   // light plays over it
                    Dot(x, y, line ? 0x262d58 : chip);
                }
            }

            void Ring(float cx, float cy, float rx, float ry, float half, int dark, int mid, int light)
            {
                for (int y = 0; y < Cell; y++)
                for (int x = 0; x < Cell; x++)
                {
                    float u = x + .5f - cx, v = y + .5f - cy, k = Mathf.Sqrt(u * u / (rx * rx) + v * v / (ry * ry));
                    float d = (k - 1f) * Mathf.Sqrt(u * u + v * v) / Mathf.Max(k, .01f);   // about how far outside the ring
                    if (Mathf.Abs(d) > half) continue;
                    float lit = d / half * (u * .6f + v * .8f < 0f ? -1f : 1f);
                    Dot(x, y, lit < -.25f ? light : lit < .4f ? mid : dark);
                }
            }

            void WireLoop(int dark, int mid, int light)
            {
                Ring(16f, 17f, 11.5f, 9.5f, 1.3f, dark, mid, light);
                Ring(16f, 14.5f, 10.5f, 8.5f, 1.3f, dark, mid, light);
                Stroke(24f, 21f, 29f, 27f, 1.1f, mid); Stroke(23.6f, 20.4f, 28.6f, 26.4f, .5f, light);
            }

            void WireTie(int dark, int light) { Box(14, 4, 4, 7, dark); Box(14, 4, 2, 7, light); }

            void CableIcon(int dark, int mid, int light, int endDark, int end)
            {
                Ring(16f, 18.5f, 12.5f, 9.5f, 1.7f, dark, mid, light);
                Ring(16f, 15.5f, 12.5f, 9.5f, 1.7f, dark, mid, light);
                Ring(16f, 12.5f, 12.5f, 9.5f, 1.7f, dark, mid, light);
                Stroke(24f, 23f, 28f, 28f, 1.6f, dark); Stroke(23.5f, 22.5f, 27.5f, 27.5f, 1f, mid);
                Stroke(27.5f, 27.5f, 29.5f, 30f, 1.3f, endDark); Stroke(27.3f, 27.3f, 29f, 29.4f, .7f, end);
                Box(2, 11, 6, 3, 0x2b303a); Box(2, 11, 5, 1, 0x727d8c); Box(24, 11, 6, 3, 0x2b303a); Box(24, 11, 5, 1, 0x727d8c);
            }

            void FiberIcon()
            {
                for (int y = 0; y < 6; y++)
                for (int x = 0; x < 6; x++)
                {
                    bool over = (x + y) % 2 == 0;
                    int px = 4 + x * 4, py = 4 + y * 4;
                    Box(px, py, 4, 4, over ? 0x5b6472 : 0x2f343e);
                    if (over) { Box(px, py, 4, 1, 0x8b97a8); Box(px, py + 3, 4, 1, 0x434a57); }
                    else { Box(px, py, 1, 4, 0x434a57); Box(px + 3, py, 1, 4, 0x1f232b); }
                }
                for (int i = 0; i < 6; i++) { Box(5 + i * 4, 28, 2, 2, 0x2f343e); Box(28, 5 + i * 4, 2, 2, 0x5b6472); }   // loose threads
            }

            void PipeIcon(int dark, int mid, int light, int glass, int shine)
            {
                Box(6, 9, 20, 14, dark); Box(6, 9, 20, 3, mid); Box(6, 9, 20, 1, light); Box(6, 20, 20, 2, mid);
                Box(6, 12, 20, 8, glass); Box(6, 12, 20, 1, shine);
                for (int i = 0; i < 2; i++)
                {
                    int x = 1 + i * 25;
                    Box(x, 6, 5, 20, dark); Box(x, 6, 4, 19, mid); Box(x, 6, 4, 2, light); Box(x, 8, 1, 17, light);
                    Dot(x + 2, 10, dark); Dot(x + 2, 22, dark);
                }
            }

            void PipeItem(int dark, int face, int light) { Box(13, 13, 7, 7, dark); Box(13, 13, 6, 6, face); Box(13, 13, 6, 1, light); Box(13, 13, 1, 6, light); Box(8, 14, 2, 1, light); Box(8, 17, 3, 1, light); }

            void Portal(int dark, int mid, int light)
            {
                Ball(16f, 16f, 5.6f, 7f, dark, dark, dark, dark); Ball(16f, 16f, 4.2f, 5.6f, mid, mid, mid, mid);
                Ball(16f, 16f, 2.6f, 3.8f, dark, dark, dark, dark); Ball(16f, 16f, 1.4f, 2.2f, light, light, light, light);
            }

            void TankIcon()
            {
                Box(7, 6, 18, 20, 0x2c4a56); Box(8, 6, 15, 20, 0x5c8c98); Box(9, 6, 3, 20, 0xa8d8de);
                Box(7, 15, 18, 11, 0x17161d); Box(8, 15, 15, 11, 0x2a2834); Box(9, 16, 3, 9, 0x5a566c); Box(7, 15, 18, 1, 0x6e6a84);   // oil
                Box(13, 19, 2, 2, 0x45425a); Box(18, 21, 2, 2, 0x45425a);
                for (int i = 0; i < 2; i++)
                {
                    int y = 2 + i * 23;
                    Box(5, y, 22, 5, 0x434956); Box(5, y, 21, 4, 0x7d8996); Box(5, y, 21, 1, 0xdfe7ea);
                    Dot(8, y + 2, 0x2b303a); Dot(15, y + 2, 0x2b303a); Dot(23, y + 2, 0x2b303a);
                }
                Box(5, 7, 2, 18, 0x5b6571); Box(25, 7, 2, 18, 0x434956);
            }

            // ---- lamps and iron work ------------------------------------------------------------

            void TorchIcon()
            {
                Box(13, 15, 6, 16, 0x5f3f22); Box(13, 15, 4, 16, 0x94683a); Box(13, 15, 1, 16, 0xc4935a); Box(15, 21, 1, 3, 0x5f3f22); Box(14, 26, 1, 3, 0x7c5530);
                Box(12, 13, 8, 4, 0x2b2420); Box(12, 13, 6, 1, 0x5a4a3c); Box(12, 16, 8, 1, 0xb59a63);
                Face(0xd8481a, 16,1, 20,6, 22,10, 20,14, 12,14, 10,10, 12,6);
                Face(0xff9a2c, 16,3, 19,8, 20,11, 19,14, 13,14, 12,10, 14,6);
                Face(0xffd84a, 16,6, 18,10, 18,13, 17,14, 14,14, 13,11);
                Box(15, 11, 2, 3, 0xfffbe0);
            }

            void LanternIcon()
            {
                Box(13, 1, 6, 1, 0x909eac); Box(12, 2, 1, 4, 0x909eac); Box(19, 2, 1, 4, 0x525a66);
                Face(0x333843, 11,5, 21,5, 25,9, 7,9); Face(0x6b7480, 11,5, 18,5, 14,8, 8,8);
                Box(6, 9, 20, 2, 0x333843); Box(6, 9, 18, 1, 0xa9b4bf);
                Box(8, 11, 16, 14, 0xe08a1e); Box(9, 11, 14, 14, 0xffc548); Box(11, 13, 10, 11, 0xffe58a);
                Face(0xffa53c, 16,13, 19,18, 19,22, 13,22, 13,18); Face(0xfffbe8, 16,16, 18,20, 17,22, 15,22, 14,20);
                Box(7, 11, 2, 14, 0x525a66); Box(23, 11, 2, 14, 0x333843); Box(7, 11, 1, 14, 0x909eac);
                Box(6, 25, 20, 2, 0x525a66); Box(6, 25, 18, 1, 0xa9b4bf); Box(8, 27, 16, 3, 0x333843); Box(8, 27, 14, 1, 0x6b7480);
            }

            void AnvilIcon()
            {
                Face(0x2b303a, 1,8, 8,6, 31,6, 31,13, 24,16, 21,18, 11,18, 9,14, 4,12);
                Face(0x5b6571, 1,8, 8,6, 31,6, 30,11, 23,14, 11,14, 5,11);
                Box(8, 6, 22, 3, 0x909eac); Box(8, 6, 22, 1, 0xf1f6f6); Face(0xc3ced4, 1,8, 8,6, 8,8, 3,9);
                Box(26, 8, 2, 2, 0x2b303a);
                Face(0x2b303a, 11,17, 21,17, 20,21, 23,24, 9,24, 12,21); Face(0x5b6571, 12,17, 18,17, 17,21, 18,24, 10,24, 13,21); Box(13, 18, 2, 3, 0x909eac);
                Box(6, 24, 20, 5, 0x2b303a); Box(6, 24, 19, 4, 0x5b6571); Box(6, 24, 19, 1, 0xb4bfc8);
                Box(14, 25, 4, 2, 0xe08a3c);
            }

            void RelicIcon()
            {
                // two iron blades behind a gold disc with a ruby in it
                for (int i = 0; i < 2; i++)
                {
                    float a = i == 0 ? 4f : 28f, b = 32f - a;
                    Stroke(a, 4f, b, 28f, 1.9f, 0x3c5174); Stroke(a, 4f, b, 28f, 1f, 0x99b0d1); Stroke(a, 4f, 16f, 16f, .6f, 0xe8f2ff);
                }
                Ball(16f, 16f, 10.8f, 10.8f, Edge, Edge, Edge, Edge);
                Ball(16f, 16f, 9.8f, 9.8f, 0x9a5a14, 0xcf8a1e, 0xf6bc3c, 0xffe89a);
                Ball(16f, 16f, 7.2f, 7.2f, 0xcf8a1e, 0xa8641a, 0x874719, 0x874719);
                Face(0x68102a, 16,9, 22,14, 21,19, 16,23, 11,19, 10,14); Face(0xd8233f, 16,10, 21,14, 20,18, 16,22, 12,18, 11,14);
                Face(0xff6a78, 16,10, 16,15, 12,17, 11,14); Face(0x9c1532, 16,16, 20,17, 16,22); Box(13, 12, 2, 2, 0xfff0ee);
                Box(15, 5, 2, 2, 0xfff0a0); Box(15, 25, 2, 2, 0x874719); Box(5, 15, 2, 2, 0xfff0a0); Box(25, 15, 2, 2, 0x874719);
            }

            // ---- wooden pieces ------------------------------------------------------------------

            /// <summary>A standing board with a lit left edge, a shaded right one and a little grain.</summary>
            void Board(int x, int y, int w, int h)
            {
                Box(x, y, w, h, 0xa8794a); Box(x, y, 1, h, 0xd0a068); Box(x + w - 1, y, 1, h, 0x6e4a28); Box(x, y, w - 1, 1, 0xe2b87e);
                if (w > 3) for (int k = y + 3; k < y + h - 3; k += 7) Box(x + 1 + (k + x) % (w - 2), k, 1, 3, 0x8a6038);
            }

            /// <summary>A lying board.</summary>
            void Rail(int x, int y, int w, int h) { Box(x, y, w, h, 0x8a6038); Box(x, y, w, 1, 0xc4935a); Box(x, y + h - 1, w, 1, 0x5a3b20); }

            void DoorIcon()
            {
                Box(6, 1, 20, 30, 0x5a3b20);
                for (int i = 0; i < 3; i++) Board(7 + i * 6, 2, 6, 28);
                Rail(7, 5, 18, 4); Rail(7, 22, 18, 4);
                Box(7, 6, 5, 2, 0x434956); Box(7, 6, 5, 1, 0x909eac); Box(7, 23, 5, 2, 0x434956); Box(7, 23, 5, 1, 0x909eac);   // hinges
                Box(20, 13, 3, 6, 0x333843); Box(20, 14, 2, 3, 0xe0a53c); Box(20, 14, 1, 1, 0xfff0a0);
            }

            void FenceIcon(bool gate)
            {
                if (gate)
                {
                    Rail(5, 8, 22, 4); Rail(5, 21, 22, 4); Stroke(7f, 21f, 25f, 12f, 1.6f, 0x5a3b20); Stroke(7f, 20.5f, 25f, 11.5f, .9f, 0xb8864e);
                    Board(2, 3, 5, 27); Board(25, 3, 5, 27); Box(21, 15, 6, 3, 0x434956); Box(21, 15, 6, 1, 0x909eac);
                    return;
                }
                Rail(1, 9, 30, 4); Rail(1, 20, 30, 4);
                for (int i = 0; i < 3; i++) { Board(4 + i * 9, 4, 6, 26); Face(0xd0a068, 4 + i * 9,4, 7 + i * 9,1, 10 + i * 9,4); }
            }

            void RoofIcon()
            {
                // a slope of shingles rising to the right, the board side towards you
                Face(0x6e4a28, 2,25, 24,5, 24,30, 2,30); Face(0x8a6038, 2,26, 22,8, 22,29, 2,29);
                for (int k = 12; k < 30; k += 5) Box(2, k, 20, 1, 0x6e4a28);
                for (int y = 0; y < Cell; y++) for (int x = 0; x < 24; x++) if (y + .5f < 27f - x * .9f) Dot(x, y, 0);
                for (int i = 0; i < 6; i++)
                {
                    int x = 1 + i * 4, y = 24 - i * 4;
                    Face(0x5a3b20, x,y + 1, x + 6,y - 5, x + 12,y - 3, x + 7,y + 4, x,y + 4);
                    Face(0xb8864e, x,y, x + 5,y - 5, x + 11,y - 3, x + 6,y + 2);
                    Face(0xe2b87e, x,y, x + 5,y - 5, x + 6,y - 5, x + 1,y + 1);
                }
            }

            // ---- small plants -------------------------------------------------------------------

            void GrassIcon(int dark, int mid, int light)
            {
                Face(dark, 12,30, 3,16, 1,10, 8,16, 15,30); Face(mid, 13,30, 5,16, 2,11, 9,18, 15,30);
                Face(dark, 17,30, 24,14, 31,8, 28,17, 21,30); Face(mid, 17,30, 25,14, 30,9, 26,17, 20,30);
                Face(dark, 11,30, 8,14, 10,4, 14,15, 16,30); Face(light, 12,30, 9,14, 10,6, 12,15, 14,30);
                Face(dark, 14,30, 16,12, 21,2, 21,14, 19,30); Face(mid, 15,30, 17,12, 20,4, 20,14, 18,30); Face(light, 15,30, 17,12, 20,4, 18,14, 16,30);
            }

            void FlowerIcon(float x, float y, float r, int dark, int face, int light)
            {
                Stroke(x, y, 16f + (x - 16f) * .4f, 30f, 1f, 0x2f6a2a); Stroke(x - .5f, y, 15.5f + (x - 16f) * .4f, 30f, .5f, 0x6fb04a);
                if (r > 5f) { Face(0x2f6a2a, 16,27, 8,21, 5,16, 13,19); Face(0x6fb04a, 14,24, 8,20, 6,17, 12,19); Face(0x2f6a2a, 16,28, 23,23, 27,17, 19,20); Face(0x4f8a30, 18,25, 23,22, 25,19, 19,21); }
                for (int i = 0; i < 5; i++)
                {
                    float a = i * 1.2566f, px = x + Mathf.Sin(a) * r * .95f, py = y - Mathf.Cos(a) * r * .95f;
                    Ball(px, py, r * .72f, r * .72f, dark, face, face, light);
                }
                Ball(x, y, r * .5f, r * .5f, 0xb87a10, 0xf6c234, 0xffe27a, 0xfff6d0);
            }

            /// <summary>The lump of earth a sapling comes with.</summary>
            void RootBall()
            {
                Face(0x3f2712, 9,24, 23,24, 25,27, 22,30, 10,30, 7,27); Face(0x6e4a28, 9,24, 23,24, 23,26, 19,28, 9,28, 7,27); Box(10, 24, 9, 1, 0x9a6c3c); Box(12, 27, 2, 1, 0x9a6c3c); Box(18, 26, 2, 1, 0x3f2712);
            }

            void SaplingIcon(int dark, int mid, int face, int light)
            {
                RootBall();
                Stroke(16f, 25f, 16f, 12f, 1.3f, 0x5f3f22); Stroke(15.5f, 25f, 15.5f, 12f, .6f, 0xa97a45);
                Stroke(16f, 20f, 22f, 16f, .8f, 0x5f3f22); Stroke(16f, 18f, 10f, 14f, .8f, 0x94683a);
                Ball(23f, 13.5f, 5.2f, 4.6f, dark, mid, face, light); Ball(8.5f, 12f, 5.4f, 4.8f, dark, mid, face, light); Ball(16f, 7.5f, 7f, 6f, dark, mid, face, light);
                Dot(20, 10, light); Dot(12, 9, dark); Dot(18, 6, dark); Dot(7, 14, dark); Dot(25, 12, light); Dot(22, 15, dark); Dot(14, 4, light);
            }

            void PineIcon()
            {
                RootBall();
                Box(15, 20, 3, 5, 0x5f3f22); Box(15, 20, 1, 5, 0xa97a45);
                for (int i = 2; i >= 0; i--)
                {
                    int top = 1 + i * 6, w = 6 + i * 2;
                    Face(0x16382c, 16,top, 17 + w,top + 9, 15 - w,top + 9); Face(0x2a5e44, 16,top, 14 + w,top + 8, 15 - w,top + 8);
                    Face(0x3f8060, 16,top, 17,top + 7, 15 - w,top + 8); Face(0x79b890, 16,top, 14,top + 5, 17 - w,top + 7);
                }
            }

            void ReedsIcon()
            {
                for (int i = 0; i < 4; i++)
                {
                    float x = 6f + i * 6.4f, top = 5f + (i * 5) % 7;
                    Stroke(x, 30f, x + 1.5f, top, 1.2f, 0x3f6a2c); Stroke(x - .5f, 30f, x + 1f, top, .6f, 0x8ab850);
                    Stroke(x + 1.2f, top + 2f, x + 1.4f, top + 8f, 1.7f, 0x5a3418); Stroke(x + .8f, top + 2f, x + 1f, top + 7.5f, .8f, 0xa86a34);
                }
                Face(0x3f6a2c, 9,30, 4,20, 2,13, 8,20, 12,30); Face(0x79a848, 10,30, 5,20, 3,15, 8,21, 12,30);
                Face(0x3f6a2c, 20,30, 26,20, 30,14, 28,22, 23,30); Face(0x79a848, 20,30, 26,21, 29,16, 27,22, 22,30);
            }
        }
    }
}
