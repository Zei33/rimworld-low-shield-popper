using HarmonyLib;
using Verse;

namespace LowShieldPopper
{
    /// <summary>
    /// Main mod entry point for the Low Shield Popper mod.
    /// Handles mod initialization and Harmony patching for Low Shield Popper.
    /// </summary>
    public class LowShieldPopperMod : Mod
    {   
        /// <summary>
        /// The Harmony instance used for applying patches to the base game.
        /// </summary>
        private readonly Harmony harmony;

        /// <summary>
        /// Initializes a new instance of the <see cref="LowShieldPopperMod"/> class.
        /// Sets up Harmony patches and logs successful initialization.
        /// </summary>
        /// <param name="pack">The mod content pack containing mod information and assets.</param>
        public LowShieldPopperMod(ModContentPack pack) : base(pack)
        {
            harmony = new Harmony("com.zei33.lowshieldpopper");
            harmony.PatchAll();

            Log.Message("[Low Shield Popper] Loaded version 1.0 successfully.");
        }
    }
}