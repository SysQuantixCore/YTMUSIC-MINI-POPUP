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
            ? "x64 - light and robust"
            : "x86 - lite / optimized for low RAM";

        // 32 MB on x64, 8 MB on x86
        public static int DiskCacheBytes => Is64Bit ? 33554432 : 8388608;

        public static string DisabledFeatures => Is64Bit
            ? "msWebOOUI,msPdfOOUI,Translate,OptimizationHints,MediaRouter"
            : "msWebOOUI,msPdfOOUI,Translate,OptimizationHints,MediaRouter," +
              "InterestFeedContentSuggestions,AutofillServerCommunication,CalculateNativeWinOcclusion";

        /// <summary>
        /// Chromium switches that enable the GPU-backed AudioService path.
        /// These are read once when the WebView2 browser process starts, so
        /// they are emitted at startup whenever NITRO is persisted as active.
        /// </summary>
        public const string NitroAudioArgs =
            " --enable-features=AudioServiceOutOfProcess" +
            " --enable-gpu-rasterization" +
            " --enable-zero-copy" +
            " --ignore-gpu-blocklist";

        /// <summary>
        /// NITRO also disables the CPU-only renderer cap on x86 so the audio
        /// thread is not starved by the low-RAM profile.
        /// </summary>
        public static string NitroRendererLimit => Is64Bit ? "" : " --renderer-process-limit=3";
    }
}
