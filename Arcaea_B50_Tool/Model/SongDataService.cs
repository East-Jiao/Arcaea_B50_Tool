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

            string json = File.ReadAllText(_jsonFilePath);
            return JsonConvert.DeserializeObject<List<SongData>>(json) ?? [];
        }
    }
}
