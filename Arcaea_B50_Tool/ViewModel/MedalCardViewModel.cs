using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;

namespace Arcaea_B50_Tool.ViewModel
{
    /// <summary>牌子列表页的一张卡片：整张卡就是一张牌子图片。</summary>
    public partial class MedalCardViewModel : ObservableObject
    {
        public Medal Medal { get; }

        // 先显示空白占位，图片在后台解码完成后通知界面刷新（和曲绘卡片同一套路）
        [ObservableProperty] public partial BitmapImage? Image { get; set; }

        public MedalCardViewModel(Medal medal)
        {
            Medal = medal;
            _ = LoadImageAsync();
        }

        private async Task LoadImageAsync()
        {
            Image = await MedalImageStore.LoadAsync(Medal.ImageFile);
        }
    }
}