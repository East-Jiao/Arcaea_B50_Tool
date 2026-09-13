using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Media.Imaging;
using System.IO;
using Newtonsoft.Json;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>
    /// 负责 songs.json 的增、改、删与曲绘文件落盘。一条记录用「曲名+难度」识别。
    /// </summary>
    public class AddInfoModel
    {
        private readonly string _exePath;
        private readonly string _imageDirectory;

        public AddInfoModel()
        {
            _exePath = AppDomain.CurrentDomain.BaseDirectory;
            _imageDirectory = Path.Combine(_exePath, "Image", "Base");
        }

        private static string? GetExtention(byte[] bytes)
        {
            if(bytes == null || bytes.Length < 8)
            {
                return null;
            }
            else
            {
                Span<byte> head = bytes.AsSpan(0, 8);
                if (head[0] == 0xFF && head[1] == 0xD8 && head[2] == 0xFF)
                {
                    return ".jpg";
                }
            }
            return null;
        }

        private string ImagePath(string? songName)
            => Path.Combine(_imageDirectory, $"{songName}.jpg");

        private List<SongData> LoadAllSongs()
        {
            string jsonPath = Path.Combine(_exePath, "Data", "songs.json");
            if (!File.Exists(jsonPath))
            {
                return new List<SongData>();
            }
            string json = File.ReadAllText(jsonPath);
            return JsonConvert.DeserializeObject<List<SongData>>(json) ?? [];
        }

        private bool Save(List<SongData> songs)
        {
            string jsonPath = Path.Combine(_exePath, "Data", "songs.json");
            var settings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                NullValueHandling = NullValueHandling.Ignore,
            };

            string json = JsonConvert.SerializeObject(songs, settings);
            File.WriteAllText(jsonPath, json);
            return true;
        }

        private void SaveImage(SongData songData)
        {
            byte[] img = songData.ImageData ?? Array.Empty<byte>();
            if (img.Length == 0)
            {
                return;
            }

            if (!Directory.Exists(_imageDirectory))
            {
                Directory.CreateDirectory(_imageDirectory);
            }

            string? suffix = GetExtention(img);
            if (suffix != null)
            {
                File.WriteAllBytes(Path.Combine(_imageDirectory, songData.SongName + suffix), img);
            }
        }

        private void DeleteImage(string? songName)
        {
            string imagePath = ImagePath(songName);
            if (File.Exists(imagePath))
            {
                File.Delete(imagePath);
            }
        }

        /// <summary>
        /// 将曲绘存进/Image/Base/，将表单数据写入/songs.json
        /// </summary>
        /// <param name="songData">表单对象</param>
        public bool AddInfo(SongData songData)
        {
            SaveImage(songData);

            List<SongData> songs = LoadAllSongs();
            if(songs.Exists(s => s.SongName == songData.SongName && s.Difficulty == songData.Difficulty))
            {
                return false;
            }
            songs.Add(songData);
            return Save(songs);
        }

        /// <summary>
        /// 用 updated 替换 original（按曲名+难度定位）；曲名变更时同步移动曲绘文件，录入时间保持不变。
        /// </summary>
        public bool UpdateInfo(SongData original, SongData updated)
        {
            List<SongData> songs = LoadAllSongs();
            int index = songs.FindIndex(s => s.SongName == original.SongName && s.Difficulty == original.Difficulty);
            if (index < 0)
            {
                return false;
            }

            // 新的曲名+难度不能和别的记录撞车（自己除外）
            if (songs.Exists(s => !ReferenceEquals(s, songs[index]) && s.SongName == updated.SongName && s.Difficulty == updated.Difficulty))
            {
                return false;
            }

            bool renamed = !string.Equals(original.SongName, updated.SongName, StringComparison.Ordinal);
            byte[] img = updated.ImageData ?? Array.Empty<byte>();

            if (img.Length > 0)
            {
                // 换了新图：写入新文件；如果改了名，旧图一并清掉
                SaveImage(updated);
                if (renamed)
                {
                    DeleteImage(original.SongName);
                }
            }
            else if (renamed)
            {
                // 只改名没换图：把旧图跟着改名
                string oldPath = ImagePath(original.SongName);
                if (File.Exists(oldPath))
                {
                    File.Move(oldPath, ImagePath(updated.SongName), true);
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
            List<SongData> songs = LoadAllSongs();
            int removed = songs.RemoveAll(s => s.SongName == song.SongName && s.Difficulty == song.Difficulty);
            if (removed == 0)
            {
                return false;
            }

            if (!songs.Exists(s => s.SongName == song.SongName))
            {
                DeleteImage(song.SongName);
            }
            return Save(songs);
        }
    }
}
