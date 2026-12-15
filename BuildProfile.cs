namespace YTMusicPopup
{
    /// <summary>
    /// Runtime differences between the x64 (robust) and x86 (low-RAM lite) builds.
    /// </summary>
    internal static class BuildProfile
    {
        public static bool Is64Bit => Environment.Is64BitProcess;

        public static string Name => Is64Bit ? "x64" : "x86";

        public static string Description => Is64Bit
            ? "x64 - leve e robusta"
            : "x86 - lite / otimizada para pouca RAM";

        // 32 MB on x64, 8 MB on x86
        public static int DiskCacheBytes => Is64Bit ? 33554432 : 8388608;

        public static string DisabledFeatures => Is64Bit
            ? "msWebOOUI,msPdfOOUI,Translate,OptimizationHints,MediaRouter"
            : "msWebOOUI,msPdfOOUI,Translate,OptimizationHints,MediaRouter," +
              "InterestFeedContentSuggestions,AutofillServerCommunication,CalculateNativeWinOcclusion";
    }
}
