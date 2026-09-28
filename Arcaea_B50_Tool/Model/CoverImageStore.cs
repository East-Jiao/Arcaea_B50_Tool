using System;
using System.Collections.Concurrent;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>
    /// 曲绘的唯一入口。三件事在这里一次做完，别在别处再包一层 new BitmapImage：
    ///
    /// 1. 扩展名：曲绘存的是用户上传的原始文件，扩展名由魔数决定（见 AddInfoModel.DetectExtension），
    ///    可能是 jpg/png/gif/bmp/webp，所以找图必须遍历 Extensions——写死 ".jpg" 就会出现
    ///    "图明明存进去了，卡片却一直显示默认图"。
    /// 2. 缩略图：原图动辄 2048×2048、几 MB，实测解码一张要 60ms 左右（给 DecodePixelWidth 也救不了，
    ///    JPEG 得先整张读进来），一百张就是好几秒——这才是启动慢、图片要等一会儿才出来的原因。
    ///    首次加载把原图降采样成 192 宽的缩略图放进 Image/Thumbs/，之后每张只要 1ms。
    ///    Image/Base/ 里永远是用户上传的那一份，一个字都不改。
    /// 3. 异步 + 去重 + 限流：解码丢线程池；同一张图（比如几十首歌共用默认图）只解一次；
    ///    同时解码数封顶，免得几百张卡片一起抢磁盘反而更慢。
    /// </summary>
    public static class CoverImageStore
    {
        /// <summary>
        /// 支持的曲绘扩展名。存图（AddInfoModel.DetectExtension）和读图（这里）必须认同一批格式，
        /// 两处要一起改：这里少一个，用户传的图就会"存进去了但显示不出来"。
        /// </summary>
        public static readonly string[] Extensions = [".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp"];

        /// <summary>
        /// 卡片上曲绘只显示 78 逻辑像素宽，192 有 2 倍余量；海报导出按 2 倍渲染也够用。
        /// 改这个值要顺手删掉 Image/Thumbs/ 让它重建，否则会继续用老尺寸的缩略图。
        /// </summary>
        public const int ThumbnailWidth = 192;

        /// <summary>表单里的预览按这个宽度从原图解码——拿 192 的缩略图撑到 300 会糊。</summary>
        public const int PreviewWidth = 600;

        /// <summary>同时解码的上限：再多不会更快，只会互相抢 IO。</summary>
        private const int MaxParallelDecodes = 4;

        /// <summary>
        /// 按「路径 + 修改时间 + 目标宽度」缓存解码结果：同一张图在多个页面反复出现只解一次，
        /// 重新上传曲绘后修改时间变化，缓存键自动变化。null 也会被缓存（这张图就是没有），
        /// 所以换图/删图后要显式调 Invalidate。
        /// </summary>
        private static readonly ConcurrentDictionary<string, BitmapImage?> Cache = new();

        private static readonly SemaphoreSlim DecodeSlots = new(MaxParallelDecodes, MaxParallelDecodes);

        private static string ImageRoot => Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "Image");
        private static string BaseDirectory => Path.Combine(ImageRoot, "Base");
        private static string ThumbDirectory => Path.Combine(ImageRoot, "Thumbs");
        private static string DefaultImagePath => Path.Combine(ImageRoot, "default.png");

        /// <summary>卡片曲绘：后台解码、只解缩略图尺寸，不卡 UI。没有曲绘就回退默认图，再没有返回 null。</summary>
        public static Task<BitmapImage?> LoadAsync(string? songName, bool fallbackToDefault = true)
            => LoadAsyncCore(songName, ThumbnailWidth, fallbackToDefault);

        /// <summary>
        /// 同步取图：海报导出要先拿到图才能排版，等不了 async。
        /// 直接等异步版的结果即可——里面的 await 都带 ConfigureAwait(false)，
        /// 续体跑在线程池上，不会和 UI 线程互等（缓存命中时几乎不花时间）。
        /// </summary>
        public static BitmapImage? LoadNow(string? songName, bool fallbackToDefault = true)
            => LoadAsyncCore(songName, ThumbnailWidth, fallbackToDefault).GetAwaiter().GetResult();

        /// <summary>表单里的曲绘预览：从原图按 PreviewWidth 解码而不是用缩略图。</summary>
        public static Task<BitmapImage?> LoadPreviewAsync(string? songName, bool fallbackToDefault = false)
            => LoadAsyncCore(songName, PreviewWidth, fallbackToDefault);

        /// <summary>预览用户刚选中、还没落盘的图（直接拿字节解码，不经过磁盘）。</summary>
        public static BitmapImage? DecodePreview(byte[]? bytes, int width = PreviewWidth)
        {
            if (bytes == null || bytes.Length == 0) return null;
            return Decode(() => new MemoryStream(bytes, writable: false), width);
        }

        /// <summary>换图、改名、删图后调用：清掉这个曲名的解码缓存和缩略图，否则界面还在显示旧图。</summary>
        public static void Invalidate(string? songName)
        {
            if (string.IsNullOrWhiteSpace(songName)) return;

            string prefix;
            try
            {
                prefix = Path.Combine(BaseDirectory, songName) + ".";
            }
            catch (ArgumentException)
            {
                return; // 曲名里有非法字符，本来就不可能有对应文件
            }

            foreach (string key in Cache.Keys)
            {
                if (key.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                {
                    Cache.TryRemove(key, out _);
                }
            }

            foreach (string extension in new[] { ".jpg", ".png" })
            {
                TryDelete(Path.Combine(ThumbDirectory, songName + extension));
            }
        }

        private static async Task<BitmapImage?> LoadAsyncCore(string? songName, int width, bool fallbackToDefault)
        {
            string? path = FindCover(songName);
            BitmapImage? image = path == null
                ? null
                : await LoadFromPathAsync(path, width).ConfigureAwait(false);

            if (image == null && fallbackToDefault)
            {
                image = File.Exists(DefaultImagePath)
                    ? await LoadFromPathAsync(DefaultImagePath, width).ConfigureAwait(false)
                    : null;
            }
            return image;
        }

        /// <summary>
        /// 找曲绘：曲名 + Extensions 里任意一个扩展名。正常情况下同名只会有一份
        /// （换图时会把别的扩展名清掉），真出现多份就取最新写的那份，别让旧文件蒙对。
        /// </summary>
        private static string? FindCover(string? songName)
        {
            if (string.IsNullOrWhiteSpace(songName)) return null;

            string? newest = null;
            DateTime newestTime = DateTime.MinValue;

            foreach (string extension in Extensions)
            {
                string candidate;
                try
                {
                    candidate = Path.Combine(BaseDirectory, songName + extension);
                }
                catch (ArgumentException)
                {
                    return null; // 曲名里有不能做文件名的字符，当作没有曲绘
                }

                if (!File.Exists(candidate)) continue;

                DateTime written = File.GetLastWriteTimeUtc(candidate);
                if (written > newestTime)
                {
                    newestTime = written;
                    newest = candidate;
                }
            }

            return newest;
        }

        /// <summary>
        /// 异步版加载。关键在 <c>WaitAsync</c>：卡片墙一次会发起上百个加载，
        /// 用同步的 Wait 会把线程池线程全堵在信号量上，而线程池补线程很慢——
        /// 实测同一批 40 张图，同步等要 9 秒，异步等只要 0.3 秒。
        /// </summary>
        private static async Task<BitmapImage?> LoadFromPathAsync(string sourcePath, int width)
        {
            string key = CacheKey(sourcePath, width);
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

                BitmapImage? bitmap = LoadFromThumbnail(sourcePath, width);
                Cache[key] = bitmap;
                return bitmap;
            }
            finally
            {
                DecodeSlots.Release();
            }
        }

        /// <summary>先试缩略图，没有再解码原图，并顺手补一份缩略图给下次启动用。</summary>
        private static BitmapImage? LoadFromThumbnail(string sourcePath, int width)
        {
            // 预览要 600 宽，192 的缩略图不够用，直接读原图
            bool thumbnailUsable = width <= ThumbnailWidth;
            string thumbPath = ThumbnailPath(sourcePath);

            if (thumbnailUsable && IsThumbnailFresh(thumbPath, sourcePath))
            {
                BitmapImage? thumbnail = Decode(() => File.OpenRead(thumbPath), width: 0);
                if (thumbnail != null) return thumbnail;
            }

            BitmapImage? source = Decode(() => File.OpenRead(sourcePath), width);
            if (source != null && thumbnailUsable)
            {
                WriteThumbnail(source, thumbPath);
            }
            return source;
        }

        private static string CacheKey(string path, int width)
            => $"{path}|{File.GetLastWriteTimeUtc(path).Ticks}|{width}";

        /// <summary>缩略图要么比原图新，要么就重建——原图换了图，缩略图立刻作废。</summary>
        private static bool IsThumbnailFresh(string thumbPath, string sourcePath)
        {
            try
            {
                return File.Exists(thumbPath)
                       && File.GetLastWriteTimeUtc(thumbPath) >= File.GetLastWriteTimeUtc(sourcePath);
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return false;
            }
        }

        /// <summary>
        /// 缩略图路径：Image/Thumbs/曲名.jpg。原图带透明通道（png/gif/webp）的存 .png——
        /// 压成 JPEG 会把透明区域变黑，而卡片底色是主题色，一看就穿帮。
        /// 命名沿用老版本的样子，已有的缩略图能直接复用，不用重建。
        /// </summary>
        private static string ThumbnailPath(string sourcePath)
        {
            // 兜底图单独一个名字，免得和真的叫 "default" 的曲子撞车
            if (string.Equals(sourcePath, DefaultImagePath, StringComparison.OrdinalIgnoreCase))
            {
                return Path.Combine(ThumbDirectory, "_default.png");
            }

            string name = Path.GetFileNameWithoutExtension(sourcePath);
            string extension = Path.GetExtension(sourcePath).ToLowerInvariant();
            bool opaque = extension is ".jpg" or ".jpeg" or ".bmp";
            return Path.Combine(ThumbDirectory, name + (opaque ? ".jpg" : ".png"));
        }

        private static void WriteThumbnail(BitmapSource source, string thumbPath)
        {
            try
            {
                Directory.CreateDirectory(ThumbDirectory);

                BitmapEncoder encoder = Path.GetExtension(thumbPath) == ".jpg"
                    ? new JpegBitmapEncoder { QualityLevel = 85 }
                    : new PngBitmapEncoder();
                encoder.Frames.Add(BitmapFrame.Create(source));

                using (FileStream stream = File.Create(thumbPath))
                {
                    encoder.Save(stream);
                }

                // 换了扩展名的旧缩略图留着没用，还可能被下次误读
                TryDelete(Path.Combine(ThumbDirectory,
                    Path.GetFileNameWithoutExtension(thumbPath) + (Path.GetExtension(thumbPath) == ".jpg" ? ".png" : ".jpg")));
            }
            catch (Exception e) when (e is IOException or NotSupportedException or UnauthorizedAccessException)
            {
                // 缩略图只是加速手段，写不进去就算了（下次加载会再试），不影响显示
            }
        }

        private static BitmapImage? Decode(Func<Stream> openStream, int width)
        {
            try
            {
                using Stream stream = openStream();

                var bitmap = new BitmapImage();
                bitmap.BeginInit();
                bitmap.StreamSource = stream;
                bitmap.CacheOption = BitmapCacheOption.OnLoad; // 立刻读完，之后文件被删被改都不影响
                if (width > 0)
                {
                    bitmap.DecodePixelWidth = width;
                }
                bitmap.EndInit();
                bitmap.Freeze(); // 冻结后才能跨线程：线程池解码、UI 线程显示
                return bitmap;
            }
            catch (Exception e) when (e is IOException or NotSupportedException or FileFormatException or UnauthorizedAccessException or ArgumentException)
            {
                return null; // 图损坏/格式不认识就当没有，交给默认图兜底，不往上抛
            }
        }

        private static void TryDelete(string path)
        {
            try
            {
                if (File.Exists(path))
                {
                    File.Delete(path);
                }
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                // 删不掉不影响使用
            }
        }
    }
}
