using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.RegularExpressions;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>
    /// 选歌页：以"查看信息"页面的形式把 songs.json 里每首歌每个难度的谱面信息排成卡片墙，
    /// 点卡片即勾选/取消勾选（直接操作添加牌子表单的列表），点"完成"回到表单。
    /// 勾选状态实时反映在卡片的对勾高亮上，顶部显示已选数量。
    /// </summary>
    public partial class MedalSongPickerViewModel : ObservableObject
    {
        private readonly AddMedalViewModel _form;
        private readonly SongDataService _songDataService = new();

        [ObservableProperty] public partial ObservableCollection<MedalSongPickerCardViewModel> Cards { get; set; } = new();
        [ObservableProperty] public partial string SearchText { get; set; } = string.Empty;
        [ObservableProperty] public partial string SelectionCountText { get; set; } = "已选 0 首";

        /// <summary>点"完成"：请求主窗口把添加牌子表单换回当前页。</summary>
        public event Action? PickFinished;

        // 全部卡片的母本，Cards 是它按搜索条件过滤后的子集（和查看信息页同一套路）
        private List<MedalSongPickerCardViewModel> _allCards = [];

        public MedalSongPickerViewModel(AddMedalViewModel form)
        {
            _form = form;
            LoadSongs();
            UpdateSelectionCount();
        }

        [RelayCommand]
        private void LoadSongs()
        {
            List<SongData> songs = _songDataService.LoadAllSongs();

            // 按单曲 ptt 从高到低排列，和查看信息页一致
            songs.Sort((a, b) => B50Service.SinglePtt(b).CompareTo(B50Service.SinglePtt(a)));

            _allCards = songs
                .Select(song => new MedalSongPickerCardViewModel(song) { IsSelected = _form.IsSelected(song) })
                .ToList();
            ApplyFilter();
        }

        partial void OnSearchTextChanged(string value)
        {
            ApplyFilter();
        }

        private void ApplyFilter()
        {
            string pattern = SearchText?.Trim() ?? string.Empty;
            IEnumerable<MedalSongPickerCardViewModel> matched = _allCards;

            if (pattern.Length > 0)
            {
                try
                {
                    Regex regex = new(pattern, RegexOptions.IgnoreCase);
                    matched = matched.Where(c => regex.IsMatch(c.SongName));
                }
                catch (ArgumentException)
                {
                    // 正则还没写完（不合法）时，退回普通的"包含"匹配，避免输入过程一直报错
                    matched = matched.Where(c => c.SongName.Contains(pattern, StringComparison.OrdinalIgnoreCase));
                }
            }

            Cards.Clear();
            foreach (MedalSongPickerCardViewModel card in matched)
            {
                Cards.Add(card);
            }
        }

        /// <summary>点卡片：切换这首歌的勾选状态（勾选 = 加进表单列表，取消 = 移出）。</summary>
        [RelayCommand]
        private void ToggleSong(MedalSongPickerCardViewModel card)
        {
            _form.ToggleSong(card.SongData);
            card.IsSelected = _form.IsSelected(card.SongData);
            UpdateSelectionCount();
        }

        private void UpdateSelectionCount() => SelectionCountText = $"已选 {_form.Rows.Count} 首";

        [RelayCommand]
        private void Done()
        {
            PickFinished?.Invoke();
        }
    }
}