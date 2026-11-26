using BeatSaberMarkupLanguage.Attributes;
using BetterSongSearch.Util;
using System;
using System.Linq;
using TMPro;
using UnityEngine;

namespace BetterSongSearch.UI.SplitViews {
	class UploadDetails {
		public static readonly UploadDetails instance = new UploadDetails();
		UploadDetails() { }

		[UIComponent("selectedCharacteristics")] readonly TextMeshProUGUI selectedCharacteristics = null;
		[UIComponent("selectedSongKey")] readonly TextMeshProUGUI selectedSongKey = null;
		[UIComponent("selectedSongDescription")] readonly TextMeshProUGUI selectedSongDescription = null;
		[UIComponent("selectedRating")] readonly TextMeshProUGUI selectedRating = null;
		//[UIComponent("selectedDownloadCount")] TextMeshProUGUI selectedDownloadCount = null;
		[UIObject("songDetailsLoading")] readonly GameObject songDetailsLoading = null;

		public async void Populate(SongSearchSong selectedSong) {
			selectedCharacteristics.text = String.Join(", ", selectedSong.detailsSong.difficulties.GroupBy(x => x.characteristic).Select(x => $"{x.Count()}x {x.Key}"));
			selectedSongKey.text = selectedSong.detailsSong.key;
			//selectedDownloadCount.text = selectedSong.detailsSong.downloadCount.ToString("N0");
			selectedRating.text = selectedSong.detailsSong.rating.ToString("0.0%");
			selectedSongDescription.text = "Loading...";

			songDetailsLoading.SetActive(true);

			string desc;
			try {
				desc = await BSSFlowCoordinator.assetLoader.GetSongDescription(selectedSong.detailsSong.key, BSSFlowCoordinator.closeCancelSource.Token);
			} catch {
				desc = "Failed to load description";
			}

			songDetailsLoading.SetActive(false);
			selectedSongDescription.text = desc;
			selectedSongDescription.gameObject.SetActive(false);
			selectedSongDescription.gameObject.SetActive(true);
		}
	}
}
