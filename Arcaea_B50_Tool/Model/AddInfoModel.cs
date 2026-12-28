using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>
    /// 负责 songs.json 的增、改、删与曲绘文件落盘。一条记录用「曲名+难度」识别。
    /// 失败原因写进 LastError，界面直接拿去显示——不要再用"可能是曲名重复"这种含糊提示。
    /// </summary>
    public class AddInfoModel
    {
        private readonly string _exePath;
        private readonly string _imageDirectory;
        private readonly string _jsonPath;

        public AddInfoModel()
        {
            _exePath = AppDomain.CurrentDomain.BaseDirectory;
            _imageDirectory = Path.Combine(_exePath, "Image", "Base");
            _jsonPath = Path.Combine(_exePath, "Data", "songs.json");
        }

        /// <summary>上一次操作失败的原因（成功时为 null）。</summary>
        public string? LastError { get; private set; }

        /// <summary>
        /// 认图片的真实格式，只看魔数不看扩展名——用户把 PNG 存成 .jpg 是常有的事。
        /// 历史上这里只认 JPEG 魔数，于是这种图既没报错也没存下来，卡片一直显示默认图，
        /// 表现得就像"有时候保存不了图片"。认不出来就返回 null，由调用方明确报失败，绝不假装成功。
        ///
        /// 返回值必须和 CoverImageStore.Extensions 对得上：存得下的格式才读得到。
        /// </summary>
        public static string? DetectExtension(byte[]? bytes)
        {
            if (bytes == null) return null;

            ReadOnlySpan<byte> head = bytes;
            if (head.Length >= 3 && head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF)
            {
                return ".jpg"; // JPEG：FF D8 FF
            }
            if (head.Length >= 8 && head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47
                && head[4] == 0x0D && head[5] == 0x0A && head[6] == 0x1A && head[7] == 0x0A)
            {
                return ".png"; // PNG：89 50 4E 47 0D 0A 1A 0A
            }
            if (head.Length >= 6 && head[0] == 0x47 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x38
                && (head[4] == 0x37 || head[4] == 0x39) && head[5] == 0x61)
            {
                return ".gif"; // GIF："GIF87a" / "GIF89a"
            }
            if (head.Length >= 2 && head[0] == 0x42 && head[1] == 0x4D)
            {
                return ".bmp"; // BMP："BM"
            }
            if (head.Length >= 12 && head[0] == 0x52 && head[1] == 0x49 && head[2] == 0x46 && head[3] == 0x46
                && head[8] == 0x57 && head[9] == 0x45 && head[10] == 0x42 && head[11] == 0x50)
            {
                return ".webp"; // WEBP：RIFF....WEBP
            }
            return null;
        }

        /// <summary>支持格式的提示文案，报错和文件对话框共用一份，别写两遍。</summary>
        public const string SupportedFormats = "jpg / jpeg / png / gif / bmp / webp";

        /// <summary>曲名会直接用作曲绘文件名，检查是否含有 Windows 文件名的非法字符。</summary>
        public static bool IsSafeName(string? songName)
            => !string.IsNullOrWhiteSpace(songName)
               && songName.IndexOfAny(Path.GetInvalidFileNameChars()) < 0;

        /// <summary>找这首曲子已存在的曲绘文件（扩展名任意）。</summary>
        private string? FindImage(string? songName)
        {
            if (string.IsNullOrWhiteSpace(songName)) return null;

            foreach (string extension in CoverImageStore.Extensions)
            {
                string candidate;
                try
                {
                    candidate = Path.Combine(_imageDirectory, songName + extension);
                }
                catch (ArgumentException)
                {
                    return null;
                }
                if (File.Exists(candidate)) return candidate;
            }
            return null;
        }

        /// <summary>删掉这个曲名除 keepExtension 之外的曲绘文件——换了格式时用，避免旧文件被当成曲绘读出来。</summary>
        private void DeleteImageVariants(string? songName, string? keepExtension)
        {
            if (string.IsNullOrWhiteSpace(songName)) return;

            foreach (string extension in CoverImageStore.Extensions)
            {
                if (string.Equals(extension, keepExtension, StringComparison.OrdinalIgnoreCase)) continue;

                string candidate;
                try
                {
                    candidate = Path.Combine(_imageDirectory, songName + extension);
                }
                catch (ArgumentException)
                {
                    return;
                }

                try
                {
                    if (File.Exists(candidate)) File.Delete(candidate);
                }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException)
                {
                    // 删不掉不该让整个操作失败，下次保存还会再试
                }
            }
        }

        private List<SongData> LoadAllSongs()
        {
            if (!File.Exists(_jsonPath))
            {
                return new List<SongData>();
            }

            string json = File.ReadAllText(_jsonPath);
            return JsonConvert.DeserializeObject<List<SongData>>(json) ?? [];
        }

        /// <summary>
        /// 写回成绩库。原子写、目录创建都在 SongDataService 里，别在这里另开一份 File.WriteAllText。
        /// </summary>
        private bool Save(List<SongData> songs)
        {
            string? error = SongDataService.SaveAll(songs);
            if (error != null)
            {
                LastError = error;
                return false;
            }
            return true;
        }

        /// <summary>写入新曲绘（扩展名按魔数决定）；没有新图不算失败，格式不认识才算。</summary>
        private bool SaveImage(SongData songData)
        {
            byte[] img = songData.ImageData ?? [];
            if (img.Length == 0)
            {
                return true;
            }

            string? extension = DetectExtension(img);
            if (extension == null)
            {
                LastError = $"这张图的格式认不出来（支持 {SupportedFormats}），换一张再试";
                return false;
            }

            try
            {
                Directory.CreateDirectory(_imageDirectory);
                DeleteImageVariants(songData.SongName, keepExtension: extension);
                File.WriteAllBytes(Path.Combine(_imageDirectory, songData.SongName + extension), img);
                CoverImageStore.Invalidate(songData.SongName);
                return true;
            }
            catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
            {
                LastError = $"写入曲绘文件失败：{e.Message}";
                return false;
            }
        }

        /// <summary>把曲绘从旧曲名交给新曲名：旧名字还有别的难度在用就复制一份，否则直接改名过去。</summary>
        private void TransferImages(string? oldName, string? newName, bool copy)
        {
            string? oldPath = FindImage(oldName);
            if (oldPath == null) return;

            try
            {
                string newPath = Path.Combine(_imageDirectory, newName + Path.GetExtension(oldPath));
                if (copy)
                {
                    File.Copy(oldPath, newPath, overwrite: true);
                }
                else
                {
                    File.Move(oldPath, newPath, overwrite: true);
                }
                CoverImageStore.Invalidate(oldName);
                CoverImageStore.Invalidate(newName);
            }
            catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
            {
                // 曲绘没跟着改名不算致命：记录已经更新，图会在卡片上按默认图显示
                LastError = $"曲绘文件改名失败：{e.Message}";
            }
        }

        /// <summary>删除曲名的曲绘文件（所有扩展名）。</summary>
        private void DeleteImage(string? songName)
        {
            DeleteImageVariants(songName, keepExtension: null);
            CoverImageStore.Invalidate(songName);
        }

        /// <summary>
        /// 将曲绘存进/Image/Base/，将表单数据写入/songs.json
        /// </summary>
        /// <param name="songData">表单对象</param>
        public bool AddInfo(SongData songData)
        {
            LastError = null;

            // 先看记录合不合法，再动磁盘上的文件——重复了就不该把曲绘写进去
            List<SongData> songs;
            try
            {
                songs = LoadAllSongs();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                LastError = $"读取 songs.json 失败，为避免覆盖原有成绩已中止本次保存：{e.Message}";
                return false;
            }

            if (songs.Exists(s => s.SongName == songData.SongName && s.Difficulty == songData.Difficulty))
            {
                LastError = $"「{songData.SongName}」的{DifficultyName(songData.Difficulty)}成绩已经录过了";
                return false;
            }

            if (!SaveImage(songData))
            {
                return false;
            }

            songs.Add(songData);
            return Save(songs);
        }

        /// <summary>
        /// 用 updated 替换 original（按曲名+难度定位）；曲名变更时同步处理曲绘文件，录入时间保持不变。
        /// </summary>
        public bool UpdateInfo(SongData original, SongData updated)
        {
            LastError = null;

            List<SongData> songs;
            try
            {
                songs = LoadAllSongs();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                LastError = $"读取 songs.json 失败，为避免覆盖原有成绩已中止本次保存：{e.Message}";
                return false;
            }

            int index = songs.FindIndex(s => s.SongName == original.SongName && s.Difficulty == original.Difficulty);
            if (index < 0)
            {
                LastError = "这条记录已经不在 songs.json 里了，可能刚被删除";
                return false;
            }

            // 新的曲名+难度不能和别的记录撞车（自己除外）
            if (songs.Exists(s => !ReferenceEquals(s, songs[index]) && s.SongName == updated.SongName && s.Difficulty == updated.Difficulty))
            {
                LastError = $"「{updated.SongName}」的{DifficultyName(updated.Difficulty)}成绩已经录过了";
                return false;
            }

            bool renamed = !string.Equals(original.SongName, updated.SongName, StringComparison.Ordinal);
            updated.Version = songs[index].Version;
            if (renamed || original.Difficulty != updated.Difficulty)
            {
                try { updated.Version ??= VersionLibrary.LegacyVersionFor(songs[index]); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
                {
                    LastError = $"无法读取旧版归属，已停止修改：{e.Message}";
                    return false;
                }
            }
            byte[] img = updated.ImageData ?? [];

            if (img.Length > 0)
            {
                // 换了新图：写到新曲名下面
                if (!SaveImage(updated))
                {
                    return false;
                }
            }

            if (renamed)
            {
                // 同名曲绘是共享的：旧曲名还有别的难度在用，就复制一份给新名字，别把人家图搬走
                bool stillUsed = songs.Exists(s => !ReferenceEquals(s, songs[index]) && s.SongName == original.SongName);
                if (img.Length > 0)
                {
                    if (!stillUsed) DeleteImage(original.SongName);
                }
                else
                {
                    TransferImages(original.SongName, updated.SongName, copy: stillUsed);
                }
            }

            updated.Created = original.Created;
            songs[index] = updated;
            return Save(songs);
        }

        /// <summary>
        /// 删除一条记录；若没有同名歌曲还在使用它的曲绘，曲绘文件一并删除。
        /// </summary>
        public bool DeleteInfo(SongData song)
        {
            LastError = null;

            List<SongData> songs;
            try
            {
                songs = LoadAllSongs();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                LastError = $"读取 songs.json 失败，已中止本次删除：{e.Message}";
                return false;
            }

            int removed = songs.RemoveAll(s => s.SongName == song.SongName && s.Difficulty == song.Difficulty);
            if (removed == 0)
            {
                LastError = "这条记录已经不在 songs.json 里了";
                return false;
            }

            if (!songs.Exists(s => s.SongName == song.SongName))
            {
                DeleteImage(song.SongName);
            }
            return Save(songs);
        }

        private static string DifficultyName(string? difficulty)
            => string.IsNullOrWhiteSpace(difficulty) ? "" : $"{difficulty} ";
    }
}
