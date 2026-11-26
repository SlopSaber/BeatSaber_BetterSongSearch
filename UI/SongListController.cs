using BeatSaberMarkupLanguage.Attributes;
using BeatSaberMarkupLanguage.Components;
using BeatSaberMarkupLanguage.Parser;
using BeatSaberMarkupLanguage.ViewControllers;
using BetterSongSearch.UI.CustomLists;
using BetterSongSearch.Util;
using HMUI;
using IPA.Utilities;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using TMPro;
using UnityEngine;
using UnityEngine.UI;
using static BetterSongSearch.Util.SongSearchSong;

namespace BetterSongSearch.UI {
	[HotReload(RelativePathToLayout = @"Views\SongList.bsml")]
	[ViewDefinition("BetterSongSearch.UI.Views.SongList.bsml")]
	class SongListController : Legato.UI.BsmlTableDataSource {
		static internal IList<SongSearchSong> filteredSongsList = null;
		static internal IList<SongSearchSong> searchedSongsList = null;

		[UIObject("searchInProgress")] readonly GameObject searchInProgress = null;
		[UIValue("native-scrollbar")] static string NativeScrollbar => BSMLStuff.NativeScrollbar ? "true" : "false";

		[UIParams] readonly BSMLParserParams parserParams = null;

		public void ShowCloseConfirmation() => parserParams.EmitEvent("downloadCancelConfirm");
		[UIAction("ForcedUIClose")] void ForcedUIClose() => BSSFlowCoordinator.ConfirmCancelCallback(true);
		[UIAction("ForcedUICloseCancel")] void ForcedUICloseCancel() => BSSFlowCoordinator.ConfirmCancelCallback(false);


		RatelimitCoroutine limitedUpdateSearchedSongsList;
		int searchRevision;
		System.Threading.CancellationTokenSource searchSource;
		public void UpdateSearchedSongsList() {
			if(BSSFlowCoordinator.isClosing)
				return;
			searchRevision++;
			searchSource?.Cancel();
			if(searchInProgress != null)
				searchInProgress.SetActive(true);
			StartCoroutine(limitedUpdateSearchedSongsList.CallNextFrame());
		}
		public void CancelSearch() {
			searchRevision++;
			searchSource?.Cancel();
			if(searchInProgress != null)
				searchInProgress.SetActive(false);
		}

		public async void _UpdateSearchedSongsList() {
			if(BSSFlowCoordinator.isClosing)
				return;
			var revision = searchRevision;
			var input = filteredSongsList;
			var query = SearchText;
			var sortMode = sortModes[selectedSortMode];
			if(input == null || songListData == null) {
				if(revision == searchRevision && searchInProgress != null)
					searchInProgress.SetActive(false);
				return;
			}

			var source = searchSource = new System.Threading.CancellationTokenSource();
			var token = source.Token;
			await BSSFlowCoordinator.dataProcessingSlot.WaitAsync();
			try {
				token.ThrowIfCancellationRequested();
				if(revision != searchRevision || input != filteredSongsList ||
					BSSFlowCoordinator.searchedSongsListPreallocatedArray == null)
					return;

				var sorted = await Task.Run(() => query.Length > 0
					? WeightedSongSearch.Search(input, query, sortMode, token).ToArray()
					: input.OrderByDescending(song => {
					token.ThrowIfCancellationRequested();
					return sortMode(song);
				}).ToArray(), token);
				token.ThrowIfCancellationRequested();
				if(revision != searchRevision || input != filteredSongsList ||
					BSSFlowCoordinator.searchedSongsListPreallocatedArray == null)
					return;

				var wasEmpty = searchedSongsList == null;
				Array.Copy(sorted, BSSFlowCoordinator.searchedSongsListPreallocatedArray, sorted.Length);
				searchedSongsList = new ArraySegment<SongSearchSong>(BSSFlowCoordinator.searchedSongsListPreallocatedArray, 0, sorted.Length);

				songList.ReloadData();
#if !LEGATO_BEFORE_MULTIPLAYER
				if(songSearchPlaceholder != null)
					songSearchPlaceholder.text = BSSFlowCoordinator.songsList.Length == input.Count
						? "Search by Song, Key, Mapper.."
						: $"Search {searchedSongsList.Count} songs";
#endif

				if(selectedSongView.selectedSong == null) {
					selectedSongView.SetSelectedSong(searchedSongsList.FirstOrDefault(), true);
				} else {
					if(wasEmpty)
						BSMLStuff.ScrollToRow(songList, BSSFlowCoordinator.lastVisibleTableRowIdx);
					songList.ClearSelection();
				}
			} catch(OperationCanceledException) when(token.IsCancellationRequested) {
			} catch(Exception ex) {
				Plugin.Log.Warn($"Searching songs failed: {ex}");
			} finally {
				BSSFlowCoordinator.dataProcessingSlot.Release();
				if(searchSource == source)
					searchSource = null;
				source.Dispose();
				if(revision == searchRevision && searchInProgress != null)
					searchInProgress.SetActive(false);
			}
		}
		[UIAction("UpdateDataAndFilters")] void UpdateDataAndFilters(object _) => StartCoroutine(FilterView.limitedUpdateData.CallNextFrame());

		[UIAction("SelectRandom")]
		void SelectRandom() {
			if(searchedSongsList?.Count != 0)
				selectedSongView.SetSelectedSong(searchedSongsList[UnityEngine.Random.Range(0, searchedSongsList.Count - 1)], true);
		}



		internal SelectedSongView selectedSongView;

		void Awake() {
			selectedSongView = gameObject.AddComponent<SelectedSongView>();
			limitedUpdateSearchedSongsList = new RatelimitCoroutine(_UpdateSearchedSongsList, 0.1f);
		}

		[UIAction("SelectSong")] void _SelectSong(TableView _, int row) => selectedSongView.SetSelectedSong(searchedSongsList[row]);

		[UIComponent("songList")] public CustomListTableData songListData = null;
		public TableView songList => songListData?.TableView;
		[UIComponent("searchBoxContainer")] private VerticalLayoutGroup _searchBoxContainer = null;
#if LEGATO_BEFORE_MULTIPLAYER
		string legacyQuery = string.Empty;

		[UIValue("search-query")]
		internal string SearchText {
			get => legacyQuery;
			set {
				value = value ?? string.Empty;
				if(legacyQuery == value)
					return;

				legacyQuery = value;
				UpdateSearchedSongsList();
			}
		}
#else
		[UIComponent("scrollBarContainer")] private VerticalLayoutGroup _scrollBarContainer = null;
		InputFieldView songSearchInput = null;
		TextMeshProUGUI songSearchPlaceholder = null;

		internal string SearchText => songSearchInput?.text ?? string.Empty;

		[UIComponent("sortDropdown")] private DropdownWithTableView _sortDropdown = null;
#endif

		[UIAction("#post-parse")]
		void Parsed() {
#if LEGATO_BEFORE_MULTIPLAYER
			var markup = BeatSaberMarkupLanguage.Utilities.GetResourceContent(typeof(SongListController).Assembly, "BetterSongSearch.UI.Views.LegacySearchInput.bsml");
			BeatSaberMarkupLanguage.BSMLParser.Instance.Parse(markup, _searchBoxContainer.gameObject, this);
			songList.dataSource = this;
#else
			// Yoink the basegame song filter box for this
			var searchBox = Resources.FindObjectsOfTypeAll<InputFieldView>().FirstOrDefault(x => x.gameObject.name == "SearchInputField")?.gameObject;

			if(searchBox != null) {
				var newSearchBox = Instantiate(searchBox, _searchBoxContainer.transform, false);
				songSearchInput = newSearchBox.GetComponent<InputFieldView>();
				songSearchInput.text = string.Empty;
				songSearchPlaceholder = newSearchBox.transform.Find("PlaceholderText")?.GetComponent<TextMeshProUGUI>();

				songSearchInput._keyboardPositionOffset = new Vector3(-15, -36);

				songSearchInput.onValueChanged.AddListener(_ => UpdateSearchedSongsList());
			}

			songList.SetDataSource(this, false);

			BSMLStuff.GetScrollbarForTable(songListData.gameObject, _scrollBarContainer.transform);

			// Funny bsml bug where scrolling would not work otherwise
			IVRPlatformHelper meWhen = null;
			foreach(var x in Resources.FindObjectsOfTypeAll<ScrollView>()) {
				meWhen = x._platformHelper;
				if(meWhen != null)
					break;
			}

			//foreach(var g in new MonoBehaviour[] { filterView, songListView, downloadHistoryView })
			foreach(var x in GetComponentsInChildren<ScrollView>())
				ReflectionUtil.SetField(x, nameof(x._platformHelper), meWhen);

			// Make the sort list BIGGER
			var c = Mathf.Min(9, _sortDropdown.tableViewDataSource.NumberOfCells());
			_sortDropdown._numberOfVisibleCells = c;
			_sortDropdown.ReloadData();

			var m = _sortDropdown._modalView;
			((RectTransform)m.transform).pivot = new Vector2(0.5f, 0.83f + (c * 0.011f));
#endif

			if(searchedSongsList == null)
				_UpdateSearchedSongsList();
		}

		protected override float CellHeight(int idx) => PluginConfig.Instance.smallerFontSize ? 11.66f : 14f;
		public override int NumberOfCells() => searchedSongsList?.Count ?? 0;
		public override TableCell CellForIdx(TableView tableView, int idx) => SongListTableData.GetCell(tableView).PopulateWithSongData(searchedSongsList[idx]);

		BSMLParserParams multiDlParams = null;
		[UIAction("ShowMultiDlModal")]
		void ShowMultiDlModal() {
			BSMLStuff.InitSplitView(ref multiDlParams, gameObject, SplitViews.MultiDl.instance).EmitEvent("ShowModal");
		}

		BSMLParserParams createPlaylistParams = null;
		[UIAction("ShowPlaylistCreation")] void ShowPlaylistCreation() {
			BSMLStuff.InitSplitView(ref createPlaylistParams, gameObject, SplitViews.PlaylistCreation.instance);

			SplitViews.PlaylistCreation.instance.Open();
		}

		BSMLParserParams settingsParams = null;
		[UIAction("ShowSettings")]
		void ShowSettings() {
			BSMLStuff.InitSplitView(ref settingsParams, gameObject, SplitViews.Settings.instance).EmitEvent("ShowModal");
		}

		// While not the best for readability you have to agree this is a neat implementation!
		static readonly IReadOnlyDictionary<string, Func<SongSearchSong, float>> sortModes = new Dictionary<string, Func<SongSearchSong, float>>() {
			{ "Newest Upload", x => x.detailsSong.uploadTimeUnix },
			{ "Oldest Upload", x => uint.MaxValue - x.detailsSong.uploadTimeUnix },
			{ "Ranked/Qualified time", x => (x.isRanked() ? x.detailsSong.rankedChangeUnix : 0f) },
			{ "Most Stars", x => x.diffs.Max(x => x.passesFilter && x.songSearchSong.isRanked() ? x.GetStars() : 0f) },
			{ "Least Stars", x => 420f - x.diffs.Min(x => x.passesFilter && x.songSearchSong.isRanked() ? x.GetStars() : 420f) },
			{ "Best rated", x => x.detailsSong.rating },
			{ "Worst rated", x => 420f - (x.detailsSong.rating != 0 ? x.detailsSong.rating : 420f) },
			//{ "Worst local score", x => {
			//	var returnVal = -420f;

			//	if(x.CheckHasScore()) {
			//		foreach(var diff in x.diffs) {
			//			var y = -sortModesDiffSort["Worst local score"](diff);

			//			if(y > returnVal)
			//				returnVal = y;
			//		}
			//	}

			//	return returnVal;
			//} }
		};

		internal static readonly IReadOnlyDictionary<string, Func<SongSearchDiff, float>> sortModesDiffSort = new Dictionary<string, Func<SongSearchDiff, float>>() {
			{ "Most Stars", x => -x.GetStars() },
			{ "Least Stars", x => x.songSearchSong.isRanked() ? x.GetStars() : -420f },
			//{ "Worst local score", x => {
			//	if(x.passesFilter && x.CheckHasScore())
			//		return x.localScore;

			//	return 420;
			//} }
		};

		static readonly IReadOnlyList<object> sortModeSelections = sortModes.Select(x => x.Key).ToList<object>();

		internal static string selectedSortMode { get; private set; } = sortModes.First().Key;
	}
}
