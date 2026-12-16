using System;
using System.Collections.Generic;
using Newtonsoft.Json;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>牌子里的一首需求曲目：某首歌的某个难度，要打到目标分数才算完成。</summary>
    public class MedalSong
    {
        public string? SongName { get; set; }
        public string? Difficulty { get; set; }
        /// <summary>所需达成的分数（当前分数 ≥ 它即视为完成）。</summary>
        public uint TargetScore { get; set; }
    }

    /// <summary>
    /// 一个牌子：一张图片 + 一组需求曲目。牌子没有名字，图片就是它的身份，
    /// 图片文件（Image/Medals/ 下）由 MedalService 生成唯一文件名后记在 ImageFile 里。
    /// </summary>
    public class Medal
    {
        /// <summary>稳定标识：增删改都按它定位，避免靠图片文件名或曲目列表去猜。</summary>
        public string Id { get; set; } = Guid.NewGuid().ToString("N");

        /// <summary>牌子图片在 Image/Medals/ 下的文件名（含扩展名）。</summary>
        public string? ImageFile { get; set; }

        public DateTime Created { get; set; } = DateTime.Now;

        public List<MedalSong> Songs { get; set; } = [];

        /// <summary>表单里刚选中、还没落盘的图片原始字节；落盘后由服务写入 ImageFile。</summary>
        [JsonIgnore]
        public byte[]? ImageData { get; set; }
    }
}