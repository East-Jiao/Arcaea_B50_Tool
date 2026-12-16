using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>
    /// 牌子图片（Image/Medals/）的加载入口。牌子数量少、不需要缩略图体系，
    /// 所以比 CoverImageStore 简单得多：按「文件名 + 修改时间 + 目标宽度」缓存解码结果，
    /// 解码丢线程池、限流，完事 Freeze 以便跨线程使用。
    /// 换图/删图后由 MedalService 调 Invalidate 清缓存。
    /// </summary>
    public static class MedalImageStore
    {
        /// <summary>牌子卡片一行两个、详情页大图也就几百像素宽，512 足够且留了余量。</summary>
        public const int DisplayWidth = 512;

        /// <summary>同时解码的上限：再多不会更快，只会互相抢 IO。</summary>
        private const int MaxParallelDecodes = 4;

        private static readonly ConcurrentDictionary<string, BitmapImage?> Cache = new();

        private static readonly SemaphoreSlim DecodeSlots = new(MaxParallelDecodes, MaxParallelDecodes);

        private static string MedalsDirectory =>
            Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Image", "Medals");

        /// <summary>后台解码牌子图片，不卡 UI。文件不存在或损坏返回 null。</summary>
        public static Task<BitmapImage?> LoadAsync(string? imageFile)
            => LoadFromPathAsync(imageFile);

        /// <summary>换图、删图后调用：清掉这个文件的解码缓存，否则界面还在显示旧图。</summary>
        public static void Invalidate(string? imageFile)
        {
            if (string.IsNullOrWhiteSpace(imageFile)) return;

            string prefix;
            try
            {
                prefix = Path.Combine(MedalsDirectory, imageFile);
            }
            catch (ArgumentException)
            {
                return; // 文件名里有非法字符，本来就不可能有对应文件
            }

            foreach (string key in Cache.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    Cache.TryRemove(key, out _);
                }
            }
        }

        private static async Task<BitmapImage?> LoadFromPathAsync(string? imageFile)
        {
            if (string.IsNullOrWhiteSpace(imageFile)) return null;

            string path;
            try
            {
                path = Path.Combine(MedalsDirectory, imageFile);
            }
            catch (ArgumentException)
            {
                return null;
            }

            if (!File.Exists(path)) return null;

            string key = CacheKey(path);
            if (Cache.TryGetValue(key, out BitmapImage? cached))
            {
                return cached;
            }

            await DecodeSlots.WaitAsync().ConfigureAwait(false);
            try
            {
                // 排队等锁的时候，别的卡片可能已经把同一张图解好了
                if (Cache.TryGetValue(key, out cached))
                {
                    return cached;
                }

                BitmapImage? bitmap = Decode(path);
                Cache[key] = bitmap;
                return bitmap;
            }
            finally
            {
                DecodeSlots.Release();
            }
        }

        private static string CacheKey(string path)
            => $"{path}|{File.GetLastWriteTimeUtc(path).Ticks}|{DisplayWidth}";

        private static BitmapImage? Decode(string path)
        {
            try
            {
                using FileStream stream = File.OpenRead(path);

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = stream;
                bitmap.CacheOption = BitmapCacheOption.OnLoad; // 立刻读完，之后文件被删被改都不影响
                bitmap.DecodePixelWidth = DisplayWidth;
                bitmap.EndInit();
                bitmap.Freeze(); // 冻结后才能跨线程：线程池解码、UI 线程显示
                return bitmap;
            }
            catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException or ArgumentException)
            {
                return null; // 图损坏/格式不认识就当没有，不往上抛
            }
        }
    }
}