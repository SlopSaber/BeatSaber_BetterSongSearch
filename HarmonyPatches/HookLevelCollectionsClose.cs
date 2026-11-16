using HarmonyLib;

namespace BetterSongSearch.HarmonyPatches {
	[HarmonyPatch]
	static class HookLevelCollectionsClose {
        [HarmonyPrepare] static bool Prepare() => Legato.UI.NativeLevelSelection.CloseCollectionMethod != null;
        [HarmonyTargetMethod] static System.Reflection.MethodBase TargetMethod() => Legato.UI.NativeLevelSelection.CloseCollectionMethod;
		static bool Prefix(AnnotatedBeatmapLevelCollectionsGridView __instance) => __instance._gridView.columnCount != 0;
	}
}
