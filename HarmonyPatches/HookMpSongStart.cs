using BetterSongSearch.UI;
using HarmonyLib;

namespace BetterSongSearch.HarmonyPatches {
#if !LEGATO_BEFORE_MULTIPLAYER
	[HarmonyPatch(typeof(MultiplayerLevelScenesTransitionSetupData), nameof(MultiplayerLevelScenesTransitionSetupData.Init))]
	static class HookMpSongStart {
		static void Prefix() => BSSFlowCoordinator.Close(true, false);
	}
#endif
}
