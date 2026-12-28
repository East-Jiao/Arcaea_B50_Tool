using System;
using System.Collections.Generic;
using System.Text;
using Newtonsoft.Json;

namespace Arcaea_B50_Tool.Model
{
    public class SongData
    {
        public string? SongName { get; set; }
        public string? Artist { get; set; }
        public string? ChartDesigner { get; set; }
        public string? Difficulty { get; set; }
        public float? Level { get; set; }
        public string? Version { get; set; }
        public uint? Score { get; set; }
        public DateTime? Created { get; set; } = DateTime.Now;

        [JsonIgnore]
        public byte[]? ImageData { get; set; }
    }
}
