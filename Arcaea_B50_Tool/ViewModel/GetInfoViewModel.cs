using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Text;
using System.Windows;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class GetInfoViewModel : ObservableObject
    {
        [ObservableProperty] public partial ObservableCollection<SongCardViewModel> SongCards { get; set; } = new();

        private readonly SongDataService _songdata = new();
        private readonly AddInfoModel _addInfoModel = new();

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
            SongCards.Clear();
            foreach(var song in songs)
            {
                SongCards.Add(new SongCardViewModel(song));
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
