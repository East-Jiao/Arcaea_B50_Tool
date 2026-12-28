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

        [ObservableProperty] public partial bool IsInfo { get; set; } = true;
        [ObservableProperty] public partial bool IsAddInfo { get; set; } = false;
        [ObservableProperty] public partial bool IsGenb50 { get; set; } = false;
        [ObservableProperty] public partial bool IsChartb50 { get; set; } = false;
        [ObservableProperty] public partial bool IsVersions { get; set; } = false;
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

        partial void OnIsVersionsChanged(bool value)
        {
            if (!value) return;
            VersionsViewModel page = new();
            page.EditRequested += OpenEditorFor;
            CurrentView = page;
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
    }
}
