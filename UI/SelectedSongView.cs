using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Parser;
using BetterSongSearch.HarmonyPatches;
using BetterSongSearch.Util;
using HarmonyLib;
using HMUI;
using System.Linq;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
#if !LEGATO_BEFORE_MULTIPLAYER
using static SelectLevelCategoryViewController;
#endif

namespace BetterSongSearch.UI {
	class SelectedSongView : MonoBehaviour {
		internal SongSearchSong selectedSong = null;

		[UIObject("coverLoading")] GameObject coverLoading = null;
		[UIComponent("coverImage")] internal readonly Image coverImage = null;
		[UIComponent("selectedSongAuthor")] TextMeshProUGUI selectedSongAuthor = null;
		[UIComponent("selectedSongName")] TextMeshProUGUI selectedSongName = null;
		[UIComponent("selectedSongDiffInfo")] TextMeshProUGUI selectedSongDiffInfo = null;

		[UIComponent("downloadButton")] NoTransitionsButton downloadButton = null;
		[UIComponent("playButton")] NoTransitionsButton playButton = null;

		[UIComponent("detailActions")] Transform detailActionsHideUntilSongsAvailable = null;

		static Material lol = null;
		[UIAction("#post-parse")]
		void Parsed() {
			coverImage.material = XD.FunnyMono(lol) ?? (lol = Resources.FindObjectsOfTypeAll<Material>().FirstOrDefault(m => m.name == "UINoGlowRoundEdge"));
		}

		void ShowCoverLoader(bool show) {
			if(show)
				coverImage.sprite = SongCore.Loader.defaultCoverImage;
			coverLoading.SetActive(show);
		}

		void OnEnable() {
			if(playButton != null)
				playButton.interactable = true;

			if(selectedSong != null)
				SetIsDownloaded(selectedSong.CheckIsDownloaded(), selectedSong.CheckIsDownloadable());

#if !LEGATO_BEFORE_MULTIPLAYER
			if(soloFreePlayFlowCoordinator == null)
                soloFreePlayFlowCoordinator = Legato.Unity.ObjectDiscovery.FindFirstActive<SoloFreePlayFlowCoordinator>();

			if(multiplayerLevelSelectionFlowCoordinator == null)
                multiplayerLevelSelectionFlowCoordinator = Legato.Unity.ObjectDiscovery.FindFirstActive<MultiplayerLevelSelectionFlowCoordinator>();
#endif
		}

		static internal SongPreviewPlayer songPreviewPlayer { get; private set; } = null;

		static LevelCollectionViewController _levelCollectionViewController;
		static LevelCollectionViewController levelCollectionViewController => XD.FunnyMono(_levelCollectionViewController) ?? (_levelCollectionViewController = Resources.FindObjectsOfTypeAll<LevelCollectionViewController>().FirstOrDefault());


		static internal CancellationTokenSource songAssetLoadCanceller { get; private set; } = null;
		internal async void SetSelectedSong(SongSearchSong song, bool selectInTableIfPossible = false) {
			if(song == null || songToPlayAfterLoading != null)
				return;

			var prevKey = selectedSong?.detailsSong.mapId;

			selectedSong = song;

			//TODO: Mabye disable download button when song is already queued
			SetIsDownloaded(song.CheckIsDownloaded(), song.CheckIsDownloadable());

			selectedSongAuthor.text = song.detailsSong.songAuthorName;
			selectedSongName.text = song.detailsSong.songName;

			detailActionsHideUntilSongsAvailable.gameObject.SetActive(true);

			if(song.diffs.Length > 1) {
				selectedSongDiffInfo.text = string.Format(
					"{0:0.00} - {1:0.00} NPS | {2:0.00} - {3:0.00} NJS",
					(float)song.diffs.Min(x => x.detailsDiff.notes) / song.detailsSong.songDurationSeconds,
					(float)song.diffs.Max(x => x.detailsDiff.notes) / song.detailsSong.songDurationSeconds,
					song.diffs.Min(x => x.detailsDiff.njs),
					song.diffs.Max(x => x.detailsDiff.njs)
				);
			} else if(song.diffs.Length > 0) {
				selectedSongDiffInfo.text = string.Format(
					"{0:0.00} NPS | {1:0.00} NJS",
					(float)song.diffs[0].detailsDiff.notes / song.detailsSong.songDurationSeconds,
					song.diffs[0].detailsDiff.njs
				);
			}

			if(selectInTableIfPossible) {
				var idx = SongListController.searchedSongsList.IndexOf(song);
				var tb = BSSFlowCoordinator.songListView.songList;

				if(idx != -1) {
					BSMLStuff.ScrollToRow(tb, idx, center: true);
					tb.SelectCellWithIdx(idx);
				} else {
					tb.ClearSelection();
				}
			}

			if(prevKey == selectedSong.detailsSong.mapId)
				return;

			ShowCoverLoader(true);

			songAssetLoadCanceller?.Cancel();
			var source = songAssetLoadCanceller = new CancellationTokenSource();
			var token = source.Token;

			songPreviewPlayer = XD.FunnyMono(songPreviewPlayer) ?? Resources.FindObjectsOfTypeAll<SongPreviewPlayer>().FirstOrDefault();

			if(!song.CheckIsDownloadedAndLoaded()) {
				try {
					XD.FunnyMono(songPreviewPlayer)?.CrossfadeToDefault();
					var coverTask = BSSFlowCoordinator.assetLoader.LoadCoverAsync(song.detailsSong, token);
					var previewTask = PluginConfig.Instance.loadSongPreviews
						? BSSFlowCoordinator.assetLoader.LoadPreviewAsync(song.detailsSong, token)
						: Task.FromResult<AudioClip>(null);
					try {
						var cover = await coverTask;
						if(!token.IsCancellationRequested && songAssetLoadCanceller == source && this != null)
							coverImage.sprite = cover;
					} catch { }
					try {
						var preview = await previewTask;
						if(preview != null && !token.IsCancellationRequested && songAssetLoadCanceller == source && this != null)
#if LEGATO_BEFORE_MULTIPLAYER
							XD.FunnyMono(songPreviewPlayer)?.CrossfadeTo(preview, 0f, preview.length);
#else
							XD.FunnyMono(songPreviewPlayer)?.CrossfadeTo(preview, -5f, 0, preview.length, null);
#endif
					} catch { }
				} catch { }
			} else {
				var h = song.GetCustomLevelIdString();

				var level = Legato.Beatmaps.NativeLevelAccess.Preview(SongCore.Loader.BeatmapLevelsModelSO, h);
				try {
                if(level != null && levelCollectionViewController != null)
                        Legato.UI.NativeLevelSelection.PlayPreview(levelCollectionViewController, level, token);
					var cover = await Legato.Beatmaps.LevelCover.Load(level);
					if(!token.IsCancellationRequested && songAssetLoadCanceller == source && this != null)
						coverImage.sprite = cover;
				} catch { }
			}
			if(songAssetLoadCanceller == source) {
				songAssetLoadCanceller = null;
				if(this != null)
					ShowCoverLoader(false);
			}
			source.Dispose();
		}

		internal void SetIsDownloaded(bool isDownloaded, bool downloadable = true) {
			playButton.gameObject.SetActive(isDownloaded);
			playButton.interactable = Manager.playSongCallback != null;
			downloadButton.gameObject.SetActive(!isDownloaded);

			if(!isDownloaded)
				downloadButton.interactable = downloadable;
		}

		BSMLParserParams detailsParams = null;
		[UIAction("ShowSongDetails")]
		void ShowSongDetails() {
			BSMLStuff.InitSplitView(ref detailsParams, gameObject, SplitViews.UploadDetails.instance).EmitEvent("ShowModal");

			SplitViews.UploadDetails.instance.Populate(selectedSong);
		}

		void FilterByUploader() {
			FilterView.currentFilter.uploadersString = selectedSong.detailsSong.uploaderName.ToLowerInvariant();
			FilterView.currentFilter.NotifyPropertyChanged("uploadersString");
			BSSFlowCoordinator.FilterSongs();
		}

		SongSearchSong songToPlayAfterLoading = null;

		internal void PlayQueuedSongToPlay() {
			if(songToPlayAfterLoading == null)
				return;

			PlaySong(songToPlayAfterLoading);
			songToPlayAfterLoading = null;
		}

#if !LEGATO_BEFORE_MULTIPLAYER
		SoloFreePlayFlowCoordinator soloFreePlayFlowCoordinator;
		MultiplayerLevelSelectionFlowCoordinator multiplayerLevelSelectionFlowCoordinator;
#endif

		[UIAction("Play")] void _Play() => PlaySong();
		internal async void PlaySong(SongSearchSong songToPlay = null) {
            try { await PlaySongAsync(songToPlay); }
            catch (System.OperationCanceledException) { }
            catch (System.Exception error) {
                Plugin.Log.Error(error);
                if (this != null && playButton != null) playButton.interactable = true;
            }
        }

        private async Task PlaySongAsync(SongSearchSong songToPlay) {
			if(songToPlay == null)
				songToPlay = selectedSong;
			if(songToPlay == null || Manager.playSongCallback == null)
				return;

			if(BSSFlowCoordinator.ConfirmCancelOfPending(() => PlaySong(songToPlay)))
				return;

			if(BSSFlowCoordinator.downloadHistoryView.hasUnloadedDownloads) {
				songToPlayAfterLoading = songToPlay;
				SongCore.Loader.Instance.RefreshSongs(false);
				return;
			}

			playButton.interactable = false;

			var token = BSSFlowCoordinator.closeCancelSource.Token;
			BeatmapLevel level;
			try {
				level = await Legato.Beatmaps.NativeLevelAccess.Load(SongCore.Loader.BeatmapLevelsModelSO, songToPlay.GetCustomLevelIdString(), token);
			} catch (System.OperationCanceledException) { return; }
			catch (System.Exception error) {
				Plugin.Log.Error(error);
				if (playButton != null) playButton.interactable = true;
				return;
			}
			if (token.IsCancellationRequested || this == null) return;
            if (level == null) { playButton.interactable = true; return; }
			var keys = Legato.Beatmaps.NativeLevelAccess.LoadedKeys(level).ToArray();
			if (keys.Length == 0) { playButton.interactable = true; return; }
			BeatmapKey key = keys.FirstOrDefault(candidate => candidate.difficulty == BeatmapDifficulty.Easy &&
				Legato.Beatmaps.NativeLevelAccess.SerializedName(Legato.Beatmaps.NativeKeyValues.Characteristic(candidate)) == "Standard");
			var passing = songToPlay.GetFirstPassingDifficulty();
			if (passing != null) {
				var target = passing.detailsDiff;
				var characteristic = target.characteristic.ToString().Replace("ThreeSixty", "360").Replace("Ninety", "90");
				key = keys.FirstOrDefault(candidate => candidate.difficulty == (BeatmapDifficulty)target.difficulty &&
					Legato.Beatmaps.NativeLevelAccess.SerializedName(Legato.Beatmaps.NativeKeyValues.Characteristic(candidate)) == characteristic);
			}
			if (!Legato.Beatmaps.NativeKeyValues.IsValid(key)) key = keys[0];
#if LEGATO_BEFORE_MULTIPLAYER
			var play = Manager.playSongCallback;
			BSSFlowCoordinator.Close(true, onClosed: () => {
				LegacySearchSelection.Prepare(level, key);
				ReturnToBSS.returnTobss = PluginConfig.Instance.returnToBssFromSolo;
				play(level, key);
			});
#else
			BSSFlowCoordinator.Close(true);
			ReturnToBSS.returnTobss = PluginConfig.Instance.returnToBssFromSolo;
			var x = Legato.UI.NativeLevelSelection.State(LevelCategory.All, SongCore.Loader.CustomLevelsPack, key, level);

			multiplayerLevelSelectionFlowCoordinator.Setup(x);
			soloFreePlayFlowCoordinator.Setup(x);

			Manager.playSongCallback(level, key);
#endif
		}

		[UIAction("Download")]
		void DownloadButton() {
			if(BSSFlowCoordinator.downloadHistoryView.TryAddDownload(selectedSong))
				downloadButton.interactable = false;
		}
	}
}
