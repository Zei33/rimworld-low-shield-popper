using HarmonyLib;
using Verse;

namespace LowShieldPopper
{
    /// <summary>
    /// Example Harmony patch container. Currently unused but reserved for future hooks
    /// (e.g., CE callbacks registration). Keeping a class under a dedicated namespace
    /// ensures PatchAll() finds it.
    /// </summary>
    [StaticConstructorOnStartup]
    public static class HarmonyBootstrap
    {
        static HarmonyBootstrap()
        {
            // Nothing yet; PatchAll is called from ModEntry.
        }
    }
}


