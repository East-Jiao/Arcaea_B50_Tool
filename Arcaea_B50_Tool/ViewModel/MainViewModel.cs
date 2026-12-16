using System;
using System.Collections.Generic;
using System.Text;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class MainViewModel : ObservableObject
    {
        // 从查看信息页跳去编辑时，临时拦住“IsAddInfo 变 true 就新建空表单”的逻辑
        private bool _skipNextAddInfoReset;

        // 选歌页打开期间暂存的牌子编辑表单：选歌页直接操作它的列表，期间不能把它丢掉
        private AddMedalViewModel? _medalEditor;

        [ObservableProperty] public partial bool IsInfo { get; set; } = true;
        [ObservableProperty] public partial bool IsAddInfo { get; set; } = false;
        [ObservableProperty] public partial bool IsGenb50 { get; set; } = false;
        [ObservableProperty] public partial bool IsChartb50 { get; set; } = false;
        [ObservableProperty] public partial bool IsMedals { get; set; } = false;
        [ObservableProperty] public partial bool IsSettings { get; set; } = false;

        [ObservableProperty] public partial object CurrentView { get; set; } = new GetInfoViewModel();

        public MainViewModel()
        {
            // CurrentView 的初始值是字段初始化直接赋的，不走 OnIsInfoChanged，这里手动补上订阅
            if (CurrentView is GetInfoViewModel initial)
            {
                initial.EditRequested += OpenEditorFor;
            }
        }

        partial void OnIsAddInfoChanged(bool value)
        {
            if (value && !_skipNextAddInfoReset)
            {
                CurrentView = new AddInfoViewModel();
            }
            _skipNextAddInfoReset = false;
        }

        partial void OnIsInfoChanged(bool value)
        {
            if(value)
            {
                GetInfoViewModel viewModel = new();
                viewModel.EditRequested += OpenEditorFor;
                CurrentView = viewModel;
            }
        }

        partial void OnIsGenb50Changed(bool value)
        {
            if (value)
            {
                GenB50ViewModel viewModel = new();
                viewModel.EditRequested += OpenEditorFor;
                CurrentView = viewModel;
            }
        }

        partial void OnIsChartb50Changed(bool value)
        {
            if (value) CurrentView = new ChartB50ViewModel();
        }

        partial void OnIsMedalsChanged(bool value)
        {
            if (value)
            {
                CurrentView = CreateMedalsPage();
            }
            else
            {
                // 离开牌子板块：暂存的编辑表单（如果正在选歌）跟着板块一起作废
                _medalEditor = null;
            }
        }

        partial void OnIsSettingsChanged(bool value)
        {
            if (value) CurrentView = new SettingsViewModel();
        }

        /// <summary>带着要改的歌，以编辑模式打开添加曲目页；保存后回到查看信息页。</summary>
        public void OpenEditorFor(SongData song)
        {
            _skipNextAddInfoReset = true;
            IsAddInfo = true;

            AddInfoViewModel editor = new(song);
            editor.EditFinished += () => IsInfo = true;
            CurrentView = editor;
        }

        // ===== 牌子板块：列表页 → 详情/编辑表单 → 选歌页，都在这个板块内换 CurrentView =====

        private MedalsViewModel CreateMedalsPage()
        {
            MedalsViewModel viewModel = new();
            viewModel.AddRequested += () => OpenMedalEditor(null);
            viewModel.OpenMedalRequested += OpenMedalDetail;
            return viewModel;
        }

        private MedalDetailViewModel CreateMedalDetail(Medal medal)
        {
            MedalDetailViewModel detail = new(medal);
            detail.EditRequested += OpenMedalEditor;
            detail.Deleted += () => CurrentView = CreateMedalsPage();
            return detail;
        }

        /// <summary>打开牌子添加/编辑表单；medal 为 null 是新增，否则是修改。</summary>
        private void OpenMedalEditor(Medal? medal)
        {
            _medalEditor = medal == null ? new AddMedalViewModel() : new AddMedalViewModel(medal);
            _medalEditor.PickSongsRequested += OpenMedalSongPicker;
            _medalEditor.Saved += OnMedalSaved;
            CurrentView = _medalEditor;
        }

        /// <summary>打开选歌页：编辑表单暂存，点"完成"后原样换回来（列表已是勾选后的最新状态）。</summary>
        private void OpenMedalSongPicker()
        {
            if (_medalEditor == null) return;

            MedalSongPickerViewModel picker = new(_medalEditor);
            picker.PickFinished += () =>
            {
                if (_medalEditor != null) CurrentView = _medalEditor;
            };
            CurrentView = picker;
        }

        private void OpenMedalDetail(Medal medal)
        {
            CurrentView = CreateMedalDetail(medal);
        }

        /// <summary>牌子保存成功：编辑的回这个牌子的详情页，新增的回列表页。</summary>
        private void OnMedalSaved(Medal medal, bool wasEdit)
        {
            _medalEditor = null;
            CurrentView = wasEdit ? CreateMedalDetail(medal) : CreateMedalsPage();
        }
    }
}