using System;
using UnityEngine;

namespace Autonomia
{
    // New entries go at the end of a list: the number of an entry is what is saved and sent.
    public enum HairStyle : byte { Bald, Buzzcut, Short, SideParting, Messy, Curly, Mohawk, Bob, Long, Ponytail, Braids, Bun }
    public enum Expression : byte { Calm, Smile, Grin, Determined, Grumpy, Surprised, Sleepy, Smirk }
    public enum FacialHair : byte { None, Stubble, Moustache, Goatee, Sideburns, ShortBeard, FullBeard, LongBeard }

    /// <summary>
    /// How a player looks: what they picked on the character screen (Menu/CharacterScreen.cs). It is one whole number when it
    /// is saved or sent (Pack), so a world saved before there was a choice has 0 there: then the look comes from the
    /// player's id, always the same one. PlayerFigure turns it into a model.
    /// </summary>
    [Serializable]
    public struct Appearance : IEquatable<Appearance>
    {
        public bool Female;
        public byte Skin, Eyes, HairColour;
        public HairStyle Hair;
        public Expression Face;
        public FacialHair Beard;

        public static readonly Color[] SkinTones =
        {
            Rgb(0xf6dcc6), Rgb(0xefc9a6), Rgb(0xe2b088), Rgb(0xd0986c), Rgb(0xb67c50), Rgb(0x966039), Rgb(0x70452a), Rgb(0x4d2f20),
        };
        public static readonly string[] SkinNames = { "Pale", "Fair", "Warm", "Tan", "Olive brown", "Brown", "Dark brown", "Deep" };

        public static readonly Color[] EyeColours =
        {
            Rgb(0x5b3517), Rgb(0x8a5a24), Rgb(0xb98a2b), Rgb(0x4f8a3c), Rgb(0x2f8f86), Rgb(0x3a78c2), Rgb(0x8496a6), Rgb(0x7a56b8),
        };
        public static readonly string[] EyeNames = { "Dark brown", "Brown", "Amber", "Green", "Teal", "Blue", "Grey", "Violet" };

        public static readonly Color[] HairColours =
        {
            Rgb(0x1c1917), Rgb(0x3b2618), Rgb(0x5f3c22), Rgb(0x8a5e34), Rgb(0xb98e4e), Rgb(0xe3c273), Rgb(0xc4581e), Rgb(0x7e2c18), Rgb(0x8d8f92), Rgb(0xe6e4de),
        };
        public static readonly string[] HairColourNames = { "Black", "Dark brown", "Brown", "Light brown", "Dark blond", "Blond", "Ginger", "Auburn", "Grey", "White" };

        public static readonly string[] HairNames = { "Bald", "Buzz cut", "Short", "Side parting", "Messy", "Curly", "Mohawk", "Bob", "Long", "Ponytail", "Braids", "Bun" };
        public static readonly string[] FaceNames = { "Calm", "Smile", "Grin", "Determined", "Grumpy", "Surprised", "Sleepy", "Smirk" };
        public static readonly string[] BeardNames = { "None", "Stubble", "Moustache", "Goatee", "Sideburns", "Short beard", "Full beard", "Long beard" };

        static Color Rgb(int v) => new Color((v >> 16 & 255) / 255f, (v >> 8 & 255) / 255f, (v & 255) / 255f);

        public Color SkinColour => SkinTones[Skin % SkinTones.Length];
        public Color EyeColour => EyeColours[Eyes % EyeColours.Length];
        public Color HairTint => HairColours[HairColour % HairColours.Length];

        /// <summary>What the character screen starts with.</summary>
        public static Appearance Default => new Appearance { Skin = 1, Eyes = 5, HairColour = 2, Hair = HairStyle.Short, Face = Expression.Calm };

        // Four bits each, and the top one says "picked": 0 means nobody chose anything.
        const int Picked = 1 << 28;

        public int Pack() => Picked | (Female ? 1 : 0) | Skin << 4 | Eyes << 8 | HairColour << 12 | (int)Hair << 16 | (int)Face << 20 | (int)Beard << 24;

        /// <summary>Back from Pack. Anything out of range (a newer game's look) becomes something this game has.</summary>
        public static bool TryUnpack(int packed, out Appearance look)
        {
            look = Default;
            if ((packed & Picked) == 0) return false;
            look = new Appearance
            {
                Female = (packed & 1) != 0,
                Skin = (byte)((packed >> 4 & 15) % SkinTones.Length),
                Eyes = (byte)((packed >> 8 & 15) % EyeColours.Length),
                HairColour = (byte)((packed >> 12 & 15) % HairColours.Length),
                Hair = (HairStyle)((packed >> 16 & 15) % HairNames.Length),
                Face = (Expression)((packed >> 20 & 15) % FaceNames.Length),
                Beard = (FacialHair)((packed >> 24 & 15) % BeardNames.Length),
            };
            return true;
        }

        /// <summary>The look saved for a player, or the one that goes with their id if they never picked any.</summary>
        public static Appearance Of(int packed, string id) => TryUnpack(packed, out var look) ? look : FromId(id);

        /// <summary>A look for someone who never picked one: the same id always gives the same.</summary>
        public static Appearance FromId(string id)
        {
            int h = 17;
            unchecked { foreach (char c in id ?? "") h = h * 31 + c; }
            return Roll(new System.Random(h));
        }

        public static Appearance Random() => Roll(new System.Random());

        static Appearance Roll(System.Random r)
        {
            var a = new Appearance { Female = r.Next(2) == 0, Skin = (byte)r.Next(SkinTones.Length), Eyes = (byte)r.Next(EyeColours.Length - 1), HairColour = (byte)r.Next(HairColours.Length) };
            a.Hair = (HairStyle)(a.Female ? r.Next(2, HairNames.Length) : r.Next(HairNames.Length));
            a.Face = (Expression)r.Next(FaceNames.Length);
            a.Beard = a.Female || r.Next(3) == 0 ? FacialHair.None : (FacialHair)r.Next(1, BeardNames.Length);
            return a;
        }

        public bool Equals(Appearance o) => Pack() == o.Pack();
        public override bool Equals(object o) => o is Appearance a && Equals(a);
        public override int GetHashCode() => Pack();
    }
}
