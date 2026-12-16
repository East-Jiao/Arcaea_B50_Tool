using System;
using System.Collections.ObjectModel;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>
    /// 牌子列表页：一行两个、只有图片的卡片墙。
    /// 点卡片进详情、点"添加牌子"进编辑表单——这两个动作都通过事件交给主窗口调度，
    /// 本页 VM 不知道主窗口存在（和 GetInfoViewModel 的 EditRequested 同一套路）。
    /// </summary>
    public partial class MedalsViewModel : ObservableObject
    {
        [ObservableProperty] public partial ObservableCollection<MedalCardViewModel> Medals { get; set; } = new();

        /// <summary>点"添加牌子"：请求主窗口打开新增表单。</summary>
        public event Action? AddRequested;

        /// <summary>点某张牌子卡片：请求主窗口打开这个牌子的详情页。</summary>
        public event Action<Medal>? OpenMedalRequested;

        private readonly MedalService _medalService = new();

        public MedalsViewModel()
        {
            LoadMedals();
        }

        [RelayCommand]
        private void LoadMedals()
        {
            Medals.Clear();
            foreach (Medal medal in _medalService.LoadAll())
            {
                Medals.Add(new MedalCardViewModel(medal));
            }
        }

        [RelayCommand]
        private void AddMedal()
        {
            AddRequested?.Invoke();
        }

        [RelayCommand]
        private void OpenMedal(MedalCardViewModel card)
        {
            OpenMedalRequested?.Invoke(card.Medal);
        }
    }
}