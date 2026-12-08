using System.IO;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using Xunit;

namespace Arcaea_B50_Tool.Tests;

/// <summary>
/// 曲绘加载：找文件（遍历所有扩展名）、缩略图缓存、默认图兜底、Invalidate 清缓存、
/// 损坏文件不炸。全部走真实文件 + 真实解码（WPF imaging 在非 UI 线程上解码是
/// 主程序每天都在干的事——卡片墙就是在线程池上解的）。
/// </summary>
public class CoverImageStoreTests
{
    [Fact]
    public async Task LoadAsync_ExistingImage_DownsamplesToThumbnailWidth()
    {
        string name = TestData.UniqueName("ImgOk");
        string basePath = Path.Combine(TestData.ImageBaseDir, name + ".png");

        try
        {
            Directory.CreateDirectory(TestData.ImageBaseDir);
            // 400 宽的原图：卡片加载按 ThumbnailWidth=192 降采样（原图动辄 2048，
            // 不降采样每张要解 60ms，一百张就是好几秒——这是启动慢的主因）
            File.WriteAllBytes(basePath, TestData.MakePng(400, 400));

            BitmapImage? image = await CoverImageStore.LoadAsync(name, fallbackToDefault: false);

            Assert.NotNull(image);
            Assert.Equal(CoverImageStore.ThumbnailWidth, image!.PixelWidth);
            // 缩略图缓存已生成，下次启动直接读它
            Assert.True(File.Exists(Path.Combine(TestData.ThumbsDir, name + ".png")));
        }
        finally
        {
            Cleanup(name);
        }
    }

    [Fact]
    public async Task LoadAsync_FindsImageByAnyKnownExtension()
    {
        // 存图按魔数定扩展名，读图必须遍历同一批扩展名——只认 .jpg 就会"图存进去了却显示不出来"
        string name = TestData.UniqueName("ImgJpg");
        string basePath = Path.Combine(TestData.ImageBaseDir, name + ".jpg");

        try
        {
            Directory.CreateDirectory(TestData.ImageBaseDir);
            File.WriteAllBytes(basePath, TestData.MakePng());

            Assert.NotNull(await CoverImageStore.LoadAsync(name, fallbackToDefault: false));
        }
        finally
        {
            Cleanup(name);
        }
    }

    [Fact]
    public async Task LoadAsync_MissingImage_FallsBackToDefault()
    {
        string name = TestData.UniqueName("ImgNone");

        // 测试输出目录里拷了一份 Image/default.png（见 csproj）
        Assert.True(File.Exists(TestData.DefaultImage), "default.png 没拷进测试输出目录");

        BitmapImage? image = await CoverImageStore.LoadAsync(name); // fallbackToDefault 默认 true
        Assert.NotNull(image);

        // 关掉兜底就是 null：卡片留白，不崩
        Assert.Null(await CoverImageStore.LoadAsync(name, fallbackToDefault: false));
    }

    [Fact]
    public async Task LoadAsync_CorruptImageFile_ReturnsNullWithoutThrowing()
    {
        string name = TestData.UniqueName("ImgBad");
        string basePath = Path.Combine(TestData.ImageBaseDir, name + ".png");

        try
        {
            Directory.CreateDirectory(TestData.ImageBaseDir);
            File.WriteAllBytes(basePath, [0x01, 0x02, 0x03, 0x04]); // 不是任何已知格式

            // 图损坏就当没有，交给默认图兜底，不往上抛
            Assert.Null(await CoverImageStore.LoadAsync(name, fallbackToDefault: false));
            Assert.NotNull(await CoverImageStore.LoadAsync(name)); // 兜底图还在
        }
        finally
        {
            Cleanup(name);
        }
    }

    [Fact]
    public async Task LoadNow_ReturnsSameResultAsLoadAsync()
    {
        // 海报导出走同步路径：结果必须和异步版一致
        string name = TestData.UniqueName("ImgSync");

        try
        {
            Directory.CreateDirectory(TestData.ImageBaseDir);
            File.WriteAllBytes(Path.Combine(TestData.ImageBaseDir, name + ".png"), TestData.MakePng());

            BitmapImage? sync = CoverImageStore.LoadNow(name, fallbackToDefault: false);
            BitmapImage? async_ = await CoverImageStore.LoadAsync(name, fallbackToDefault: false);

            Assert.NotNull(sync);
            Assert.Same(async_, sync); // 同一缓存键 → 同一个冻结实例
        }
        finally
        {
            Cleanup(name);
        }
    }

    [Fact]
    public async Task Invalidate_RemovesThumbnail_AndLoadingStillWorks()
    {
        // Invalidate 的语义：清掉这个曲名的解码缓存 + 删缩略图（换图/改名/删图后调用，
        // 否则界面还在显示旧图）。注意"文件删了缓存还顶着旧图"是不存在的——
        // FindCover 先查文件存在性，文件没了根本走不到缓存，直接按"没有曲绘"处理。
        string name = TestData.UniqueName("ImgInv");
        string basePath = Path.Combine(TestData.ImageBaseDir, name + ".png");
        string thumbPath = Path.Combine(TestData.ThumbsDir, name + ".png");

        try
        {
            Directory.CreateDirectory(TestData.ImageBaseDir);
            File.WriteAllBytes(basePath, TestData.MakePng());

            Assert.NotNull(await CoverImageStore.LoadAsync(name, fallbackToDefault: false));
            Assert.True(File.Exists(thumbPath), "首次加载应生成缩略图");

            CoverImageStore.Invalidate(name);
            Assert.False(File.Exists(thumbPath), "Invalidate 应删掉缩略图");

            // 清完之后加载照常：从原图重新解码、重建缩略图
            Assert.NotNull(await CoverImageStore.LoadAsync(name, fallbackToDefault: false));
            Assert.True(File.Exists(thumbPath), "重新加载应重建缩略图");
        }
        finally
        {
            Cleanup(name);
        }
    }

    [Fact]
    public void DecodePreview_ValidPng_ReturnsImage_GarbageReturnsNull()
    {
        Assert.NotNull(CoverImageStore.DecodePreview(TestData.MakePng(32, 32)));
        Assert.Null(CoverImageStore.DecodePreview(null));
        Assert.Null(CoverImageStore.DecodePreview([]));
        Assert.Null(CoverImageStore.DecodePreview([1, 2, 3, 4, 5]));
    }

    private static void Cleanup(string songName)
    {
        foreach (string extension in CoverImageStore.Extensions)
        {
            TestData.DeleteIfExists(Path.Combine(TestData.ImageBaseDir, songName + extension));
            TestData.DeleteIfExists(Path.Combine(TestData.ThumbsDir, songName + ".jpg"),
                                     Path.Combine(TestData.ThumbsDir, songName + ".png"));
        }
        CoverImageStore.Invalidate(songName);
    }
}