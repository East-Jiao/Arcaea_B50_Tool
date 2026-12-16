using System.IO;
using System.Windows.Media.Imaging;

namespace Arcaea_B50_Tool.Tests;

/// <summary>
/// 测试用的路径与工具。
///
/// 被测代码（SongDataService / AddInfoModel / CoverImageStore / B50Service）全部按
/// AppDomain.CurrentDomain.BaseDirectory 找数据目录——在测试里那就是测试工程的输出目录。
/// 所以所有文件型测试都往输出目录下的 Data/ Image/ B50/ 写，并且**必须自己清理**：
/// 测试程序集禁用了并行（见 AssemblyInfo.cs），但同一批测试反复跑时残留文件会互相污染。
/// </summary>
internal static class TestData
{
    public static string BaseDir => AppDomain.CurrentDomain.BaseDirectory;
    public static string DataDir => Path.Combine(BaseDir, "Data");
    public static string SongsJson => Path.Combine(DataDir, "songs.json");
    public static string MedalsJson => Path.Combine(DataDir, "medals.json");
    public static string ImageBaseDir => Path.Combine(BaseDir, "Image", "Base");
    public static string MedalsImageDir => Path.Combine(BaseDir, "Image", "Medals");
    public static string ThumbsDir => Path.Combine(BaseDir, "Image", "Thumbs");
    public static string DefaultImage => Path.Combine(BaseDir, "Image", "default.png");
    public static string B50Dir => Path.Combine(BaseDir, "B50");
    public static string SnapshotsJson => Path.Combine(B50Dir, "snapshots.json");

    /// <summary>带 GUID 后缀的唯一曲名：测试之间、测试轮次之间不撞车。</summary>
    public static string UniqueName(string prefix) => $"{prefix}_{Guid.NewGuid():N}";

    public static void DeleteIfExists(params string[] paths)
    {
        foreach (string path in paths)
        {
            try
            {
                if (File.Exists(path)) File.Delete(path);
            }
            catch (IOException)
            {
                // 清理失败不影响断言，下个测试用唯一名字绕开
            }
        }
    }

    /// <summary>现场生成一张纯色 PNG 的字节，给曲绘相关测试当素材。</summary>
    public static byte[] MakePng(int width = 8, int height = 8)
    {
        var bitmap = new WriteableBitmap(width, height, 96, 96, System.Windows.Media.PixelFormats.Bgra32, null);

        // 整幅不透明红色（Bgra32 字节序：B,G,R,A）
        int stride = width * 4;
        byte[] pixels = new byte[stride * height];
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i + 2] = 255; // R
            pixels[i + 3] = 255; // A
        }
        bitmap.WritePixels(new System.Windows.Int32Rect(0, 0, width, height), pixels, stride, 0);

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(bitmap));
        using var stream = new MemoryStream();
        encoder.Save(stream);
        return stream.ToArray();
    }
}