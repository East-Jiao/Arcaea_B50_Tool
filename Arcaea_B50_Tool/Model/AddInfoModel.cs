using System;
using System.Collections.Generic;
using System.Text;
using System.Windows.Media.Imaging;
using System.IO;
using Newtonsoft.Json;

namespace Arcaea_B50_Tool.Model
{
    public class AddInfoModel
    {
        private string? _exePath;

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
                else if (head[0] == 0x89 && head[1] == 0x50 && head[2] == 0x4E && head[3] == 0x47 && head[4] == 0x0D && head[5] == 0x0A && head[6] == 0x1A && head[7] == 0x0A)
                {
                    return ".png";
                }
            }
            return null;
        }

        private List<SongData> LoadAllSongs()
        {
            if (_exePath != null)
            {
                string jsonPath = Path.Combine(_exePath, "songs.json");
                if (!File.Exists(jsonPath))
                {
                    return new List<SongData>();
                }
                string json = File.ReadAllText(jsonPath);
                return JsonConvert.DeserializeObject<List<SongData>>(json) ?? new List<SongData>();
            }
            return [];
        }

        private bool Save(List<SongData> songs)
        {
            if (!(_exePath == null))
            {
                string jsonPath = Path.Combine(_exePath, "songs.json");
                var settings = new JsonSerializerSettings
                {
                    Formatting = Formatting.Indented,
                    NullValueHandling = NullValueHandling.Ignore,
                };

                string json = JsonConvert.SerializeObject(songs, settings);
                File.WriteAllText(jsonPath, json);
                return true;
            }
            return false;
        }

        /// <summary>
        /// 将曲绘存进/Image/Base/，将表单数据写入/songs.json
        /// </summary>
        /// <param name="songData">表单对象</param>
        public bool AddInfo(SongData songData)
        {
            byte[] img = songData.ImageData ?? Array.Empty<byte>();
            if(img != null && img.Length > 0)
            {
                _exePath = AppDomain.CurrentDomain.BaseDirectory;
                string imgPath = Path.Combine(_exePath, "Image", "Base");
                if(!Directory.Exists(imgPath))
                {
                    Directory.CreateDirectory(imgPath);
                }
                string? suffix = GetExtention(img);
                if (suffix != null)
                {
                    File.WriteAllBytes(Path.Combine(imgPath,songData.SongName + suffix), img);
                }
            }

            List<SongData> songs = LoadAllSongs();
            if(songs.Exists(s => s.SongName == songData.SongName && s.Difficulty == songData.Difficulty))
            {
                return false;
            }
            songs.Add(songData);
            return Save(songs);
        }
    }
}
