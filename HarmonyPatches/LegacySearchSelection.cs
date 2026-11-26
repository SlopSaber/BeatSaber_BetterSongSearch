#if LEGATO_BEFORE_MULTIPLAYER
using BeatSaberMarkupLanguage;
using HarmonyLib;
using Legato.Beatmaps;

namespace BetterSongSearch.HarmonyPatches {
	static class LegacySearchSelection {
		private static LevelFilteringNavigationController filtering;
		private static StandardLevelDetailView detail;
		private static IDifficultyBeatmap pendingDifficulty;

		internal static void Prepare(BeatmapLevel level, BeatmapKey key) {
			var solo = BeatSaberUI.MainFlowCoordinator._soloFreePlayFlowCoordinator;
			var model = SongCore.Loader.BeatmapLevelsModelSO;
			var pack = model.GetLevelPackForLevelId(level.levelID) ?? SongCore.Loader.CustomLevelsPack;
			var preview = NativeLevelAccess.Preview(model, level.levelID) ?? level;
			filtering = solo._levelFilteringNavigationController;
			detail = solo.levelSelectionNavigationController._levelDetailViewController._standardLevelDetailView;
			pendingDifficulty = key;
			solo.Setup(pack, preview);
		}

		internal static void Clear() {
			filtering = null;
			detail = null;
			pendingDifficulty = null;
		}

		[HarmonyPatch(typeof(LevelFilteringNavigationController), "InitializeIfNeeded")]
		private static class RestoreLoadedPacks {
			private static void Postfix(LevelFilteringNavigationController __instance) {
				if(__instance != filtering || pendingDifficulty == null)
					return;

				var customTab = __instance._customLevelsTabBarData;
				var packs = __instance._beatmapLevelsModel.customLevelPackCollection?.beatmapLevelPacks;
				if(customTab != null && packs != null)
					customTab.annotatedBeatmapLevelCollections = packs;
			}
		}

		[HarmonyPatch(typeof(StandardLevelDetailView), nameof(StandardLevelDetailView.SetContent))]
		private static class RestoreDifficulty {
			private static void Prefix(StandardLevelDetailView __instance, IBeatmapLevel level,
				ref BeatmapDifficulty defaultDifficulty, ref BeatmapCharacteristicSO defaultBeatmapCharacteristic) {
				var requested = pendingDifficulty;
				if(__instance != detail || requested == null || level?.levelID != requested.level.levelID)
					return;

				defaultDifficulty = requested.difficulty;
				defaultBeatmapCharacteristic = requested.parentDifficultyBeatmapSet.beatmapCharacteristic;
				Clear();
			}
		}
	}
}
#endif
