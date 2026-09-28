using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace Arcaea_B50_Tool.Model
{
    public class SongDataService
    {
        private readonly string _jsonFilePath;
        private readonly string _imgDirectory;

        public SongDataService()
        {
            string execPath = AppDomain.CurrentDomain.BaseDirectory;
            string dataDirectory = Path.Combine(execPath, "Data");
            _imgDirectory = Path.Combine(execPath, "Image");
            _jsonFilePath = Path.Combine(dataDirectory, "songs.json");

            Directory.CreateDirectory(_imgDirectory);
            Directory.CreateDirectory(dataDirectory);
        }

        public List<SongData> LoadAllSongs()
        {
            if(!File.Exists(_jsonFilePath))
            {
                return new List<SongData>();
            }

            try
            {
                string json = File.ReadAllText(_jsonFilePath);
                return JsonConvert.DeserializeObject<List<SongData>>(json) ?? [];
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                // 成绩库坏了就当作没有：界面显示空列表，总好过点一下崩一下。
                // 注意这里是只读路径——AddInfoModel 那边的写路径遇到损坏文件会直接拒绝写入，
                // 免得把用户剩下能救的数据一起覆盖掉。
                return [];
            }
        }
        /// <summary>
        /// 原子写回成绩库：先写 .tmp 再整体替换。直接覆盖写的话，写一半崩了会把整个成绩库
        /// 留成半截 JSON——那比"这次没存上"严重得多。增删改都走这里，别再自己 File.WriteAllText。
        /// </summary>
        /// <returns>失败原因；成功返回 null。</returns>
        public static string? SaveAll(List<SongData> songs)
        {
            string execPath = AppDomain.CurrentDomain.BaseDirectory;
            string jsonPath = Path.Combine(execPath, "Data", "songs.json");

            var settings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                NullValueHandling = NullValueHandling.Ignore,
            };

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(jsonPath)!);

                string tempPath = jsonPath + ".tmp";
                File.WriteAllText(tempPath, JsonConvert.SerializeObject(songs, settings));
                File.Move(tempPath, jsonPath, overwrite: true);
                return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return $"写入 songs.json 失败：{e.Message}";
            }
        }
    }
}
