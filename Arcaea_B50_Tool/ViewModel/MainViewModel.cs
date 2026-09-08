using System;
using System.Collections.Generic;
using System.Text;
using CommunityToolkit.Mvvm;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class MainViewModel : ObservableObject
    {
        [ObservableProperty] public partial bool IsInfo { get; set; } = false;
        [ObservableProperty] public partial bool IsAddInfo { get; set; } = true;
        [ObservableProperty] public partial bool IsGenb50 { get; set; } = false;
        [ObservableProperty] public partial bool IsChartb50 { get; set; } = false;

        [ObservableProperty] public partial object CurrentView { get; set; } = new AddInfoViewModel();

        partial void OnIsAddInfoChanged(bool value)
        {
            if (value)
            {
                CurrentView = new AddInfoViewModel();
            }
        }
    }
}
