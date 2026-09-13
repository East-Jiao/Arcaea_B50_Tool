using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class SettingsViewModel : ObservableObject
    {
        private readonly SettingsService _settingsService = new();

        [ObservableProperty] public partial bool IsDarkTheme { get; set; }
        [ObservableProperty] public partial bool AutoStart { get; set; }

        public SettingsViewModel()
        {
            AppSettings settings = _settingsService.Load();
            IsDarkTheme = settings.IsDarkTheme;
            AutoStart = settings.AutoStart;
        }

        partial void OnIsDarkThemeChanged(bool value)
        {
            SettingsService.ApplyTheme(value);
            Save();
        }

        partial void OnAutoStartChanged(bool value)
        {
            _settingsService.SetAutoStart(value);
            Save();
        }

        private void Save()
            => _settingsService.Save(new AppSettings { IsDarkTheme = IsDarkTheme, AutoStart = AutoStart });
    }
}
