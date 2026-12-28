using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class GetInfoViewModel : ObservableObject
    {
        [ObservableProperty] public partial ObservableCollection<SongCardViewModel> SongCards { get; set; } = new();
        [ObservableProperty] public partial string SearchText { get; set; } = string.Empty;

        private readonly SongDataService _songdata = new();
        private readonly AddInfoModel _addInfoModel = new();

        // 全部卡片的母本，SongCards 是它按搜索条件过滤后的子集
        private List<SongCardViewModel> _allCards = [];

        /// <summary>卡片被点击：请求主窗口带着这首歌打开编辑页。</summary>
        public event Action<SongData>? EditRequested;

        public GetInfoViewModel()
        {
            LoadSongs();
        }

        [RelayCommand]
        private void LoadSongs()
        {
            List<SongData> songs = _songdata.LoadAllSongs();

            // 按单曲 ptt 从高到低排列
            songs.Sort((a, b) => B50Service.SinglePtt(b).CompareTo(B50Service.SinglePtt(a)));

            _allCards = songs.Select(song => new SongCardViewModel(song)).ToList();
            ApplyFilter();
        }

        partial void OnSearchTextChanged(string value)
        {
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            SongCards.Clear();
            foreach (var card in FilterByName(_allCards, SearchText)) SongCards.Add(card);
        }

        internal static IEnumerable<T> FilterByName<T>(IEnumerable<T> cards, string search) where T : SongCardViewModel
        {
            string pattern = search?.Trim() ?? string.Empty;
            if (pattern.Length == 0) return cards;
            try
            {
                Regex regex = new(pattern, RegexOptions.IgnoreCase, TimeSpan.FromMilliseconds(100));
                return cards.Where(c => regex.IsMatch(c.SongName)).ToList();
            }
            catch (Exception e) when (e is ArgumentException or RegexMatchTimeoutException)
            {
                return cards.Where(c => c.SongName.Contains(pattern, StringComparison.OrdinalIgnoreCase));
            }
        }

        [RelayCommand]
        private void EditSong(SongCardViewModel card)
        {
            if (card.SongData != null)
            {
                EditRequested?.Invoke(card.SongData);
            }
        }

        [RelayCommand]
        private void DeleteSong(SongCardViewModel card)
        {
            if (card.SongData == null) return;

            MessageBoxResult choice = MessageBox.Show($"确定删除「{card.SongName}」吗？", "删除确认", MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (choice != MessageBoxResult.Yes) return;

            _addInfoModel.DeleteInfo(card.SongData);
            LoadSongs();
        }
    }
}
