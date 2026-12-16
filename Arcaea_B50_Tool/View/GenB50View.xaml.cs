using System;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using Arcaea_B50_Tool.Model;
using Arcaea_B50_Tool.ViewModel;

namespace Arcaea_B50_Tool.View
{
    /// <summary>
    /// GenB50View.xaml 的交互逻辑
    /// </summary>
    public partial class GenB50View : UserControl
    {
        public GenB50View()
        {
            InitializeComponent();
            // DataContext 是进入可视树后才由 ContentControl 注入的，构造函数里还拿不到，
            // 所以监听 DataContextChanged，每次注入/更换 VM 时接上保存完成事件
            DataContextChanged += OnDataContextChanged;
        }

        private void OnDataContextChanged(object sender, DependencyPropertyChangedEventArgs e)
        {
            if (e.OldValue is GenB50ViewModel oldViewModel)
            {
                oldViewModel.SnapshotSaved -= OnSnapshotSaved;
            }
            if (e.NewValue is GenB50ViewModel newViewModel)
            {
                newViewModel.SnapshotSaved += OnSnapshotSaved;
            }
        }

        /// <summary>保存成功后：把快照排版成海报 PNG，再弹窗问要不要打开文件夹。</summary>
        /// <remarks>
        /// 导出的是 B50PosterExporter 现排的整张海报（顶部统计 + 卡片墙 + 落款 + 渐变底），
        /// 不是把屏幕上的卡片墙截图——屏幕上那份会跟着主题变深色，还少统计和落款。
        /// 事件发出前 VM 已经把曲绘加载完，所以这里同步取图不会慢。
        /// </remarks>
        private void OnSnapshotSaved(B50Snapshot snapshot, string jsonPath)
        {
            string? pngPath = null;
            try
            {
                // 海报仍按快照日期命名（yyyy-MM-ddB50.png）：JSON 已合并成 snapshots.json，
                // 不能再从 JSON 路径推 PNG 名，否则所有日期的海报会互相覆盖成 snapshots.png
                pngPath = System.IO.Path.Combine(B50Service.B50Directory, $"{snapshot.Date:yyyy-MM-dd}B50.png");
                B50PosterExporter.Save(snapshot, pngPath);
            }
            catch (Exception e)
            {
                MessageBox.Show($"B50 图片生成失败（JSON 已保存）：{e.Message}", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
            }

            string savedInfo = pngPath == null
                ? $"B50 已生成并保存：\n{jsonPath}"
                : $"B50 已生成并保存：\n{jsonPath}\n{pngPath}";

            MessageBoxResult choice = MessageBox.Show($"{savedInfo}\n\n现在打开 B50 文件夹看看吗？", "生成完成",
                MessageBoxButton.YesNo, MessageBoxImage.Information);
            if (choice == MessageBoxResult.Yes)
            {
                B50Service.OpenFolder();
            }
        }

        private void OpenFolder_Click(object sender, RoutedEventArgs e)
        {
            B50Service.OpenFolder();
        }
    }
}
