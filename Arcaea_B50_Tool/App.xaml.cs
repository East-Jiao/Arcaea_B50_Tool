using System.Configuration;
using System.Data;
using System.Windows;
using Arcaea_B50_Tool.Model;

namespace Arcaea_B50_Tool
{
    /// <summary>
    /// Interaction logic for App.xaml
    /// </summary>
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            // 主窗口显示前先读取设置并套用主题，避免启动时闪一下错误的配色
            AppSettings settings = new SettingsService().Load();
            SettingsService.ApplyTheme(settings.IsDarkTheme);
            base.OnStartup(e);
        }
    }
}
