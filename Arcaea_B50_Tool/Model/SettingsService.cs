using System;
using System.IO;
using System.Windows;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace Arcaea_B50_Tool.Model
{
    public class AppSettings
    {
        public bool IsDarkTheme { get; set; }
        public bool AutoStart { get; set; }
    }

    /// <summary>
    /// 设置的读写、深浅色切换与开机自启。
    /// </summary>
    public class SettingsService
    {
        private const string RunKeyPath = @"Software\Microsoft\Windows\CurrentVersion\Run";
        private const string AppRunName = "Arcaea_B50_Tool";

        private static readonly string SettingsFilePath =
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Data", "settings.json");

        public AppSettings Load()
        {
            if (!File.Exists(SettingsFilePath)) return new AppSettings();
            return JsonConvert.DeserializeObject<AppSettings>(File.ReadAllText(SettingsFilePath)) ?? new AppSettings();
        }

        public void Save(AppSettings settings)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(SettingsFilePath)!);
            File.WriteAllText(SettingsFilePath, JsonConvert.SerializeObject(settings, Formatting.Indented));
        }

        /// <summary>替换 App 资源里合并的第一个字典，实现深浅色整体切换。</summary>
        public static void ApplyTheme(bool isDark)
        {
            ResourceDictionary theme = new()
            {
                Source = new Uri($"pack://application:,,,/Theme/{(isDark ? "Dark" : "Light")}.xaml")
            };
            var merged = Application.Current.Resources.MergedDictionaries;
            if (merged.Count > 0) merged[0] = theme;
            else merged.Add(theme);
        }

        /// <summary>开机自启 = 在当前用户的注册表 Run 键里写/删一条记录。</summary>
        public void SetAutoStart(bool enabled)
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
            if (key == null) return;
            if (enabled)
                key.SetValue(AppRunName, $"\"{Environment.ProcessPath}\"");
            else
                key.DeleteValue(AppRunName, false);
        }
    }
}
