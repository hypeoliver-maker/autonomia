using UnityEngine;

namespace Autonomia
{
    /// <summary>
    /// The colours of your own hands in first person (ToolView, HandView and DrillView draw them): the skin you picked,
    /// or the gloves of your class, and its sleeve. The views build their hands again when Version changes.
    /// </summary>
    public static class HandColours
    {
        public static Color Hand { get; private set; } = new Color(0.86f, 0.66f, 0.50f);
        public static Color Knuckles { get; private set; } = new Color(0.74f, 0.54f, 0.40f);
        public static Color Sleeve { get; private set; } = new Color(0.25f, 0.42f, 0.62f);
        /// <summary>What ends the sleeve at the wrist: a strap, a glove's cuff or the last turn of a bandage.</summary>
        public static Color Cuff { get; private set; } = new Color(0.20f, 0.34f, 0.50f);
        /// <summary>The arm is wrapped in bandages (Brawler).</summary>
        public static bool Wrapped { get; private set; }
        public static int Version { get; private set; }

        public static void Set(Appearance look, PlayerClass cls)
        {
            Color skin = look.SkinColour, hand = skin, sleeve, cuff;
            switch (cls)
            {
                case PlayerClass.Engineer: hand = FigurePaint.Rgb(0xb07a43); sleeve = FigurePaint.Rgb(0x48627e); cuff = FigurePaint.Rgb(0xc08a50); break;   // gloves, blue shirt
                case PlayerClass.Miner: sleeve = FigurePaint.Rgb(0x8e3b2c); cuff = FigurePaint.Rgb(0x5c4330); break;                                        // red flannel, a leather cuff
                case PlayerClass.Brawler: sleeve = FigurePaint.Rgb(0xcdb88c); cuff = FigurePaint.Rgb(0xa8946a); break;                                      // bandages
                default: sleeve = skin * 0.96f; cuff = FigurePaint.Rgb(0x5a3a22); break;                                                                      // rolled up: a bare forearm with a leather strap
            }
            sleeve.a = 1f;
            if (hand == Hand && sleeve == Sleeve) return;
            Hand = hand;
            Knuckles = FigurePaint.Lit(hand, 0.86f);
            Sleeve = sleeve;
            Cuff = cuff;
            Wrapped = cls == PlayerClass.Brawler;
            Version++;
        }
    }
}
