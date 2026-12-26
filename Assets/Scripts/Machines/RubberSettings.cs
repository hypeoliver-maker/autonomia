namespace Autonomia
{
    /// <summary>
    /// Automatic rubber numbers (Oliver, 21 Dec 2026), in one place: the automatic tree tap and the rubber extractor.
    /// Change them here; the machines, panels and tests read them from here.
    /// </summary>
    public static class RubberSettings
    {
        // ---- automatic tree tap (no power) ------------------------------------------------------------
        /// <summary>Litres of liquid rubber one tap draws from its tree in a game day. A tree tap emptied by hand gives 3 rubber a day; this makes 9.</summary>
        public static float TapLitresPerDay = 900f;
        /// <summary>Litres the tap holds itself while no tank has room. Full: it waits.</summary>
        public static float TapLitres = 100f;
        /// <summary>It pours into the pipes this many litres at a time (so tanks are not redrawn for every drop).</summary>
        public static float TapPourLitres = 1f;

        public static float TapLps => TapLitresPerDay / DayNightCycle.DaySeconds;

        // ---- rubber extractor -------------------------------------------------------------------------
        /// <summary>Watts it draws while it works.</summary>
        public static float ExtractorW = 2000f;
        /// <summary>Litres of liquid rubber one batch uses, the rubber it makes, and its seconds of full power.</summary>
        public static float ExtractorLitresPerBatch = 100f;
        public static int ExtractorRubberPerBatch = 1;
        public static float ExtractorSeconds = 20f;
        /// <summary>Litres it holds, and how fast it draws them from the tanks it is joined to.</summary>
        public static float ExtractorLitres = 500f;
        public static float ExtractorIntakeLps = 250f;
    }
}
