using System;
using System.Collections.Generic;
using System.IO;
using Newtonsoft.Json;

namespace Arcaea_B50_Tool.Model
{
    /// <summary>
    /// 负责 medals.json 的增、改、删与牌子图片落盘（Image/Medals/）。
    /// 牌子没有名字，靠 Id 定位；图片文件名由这里生成（medal_时间戳_随机串.扩展名），
    /// 扩展名按图片魔数决定，和曲绘同一套格式识别（AddInfoModel.DetectExtension）。
    /// 失败原因写进 LastError，界面直接拿去显示。
    /// </summary>
    public class MedalService
    {
        private readonly string _medalsJsonPath;
        private readonly string _medalsImageDirectory;

        public MedalService()
        {
            string exePath = AppDomain.CurrentDomain.BaseDirectory;
            _medalsImageDirectory = Path.Combine(exePath, "Image", "Medals");
            _medalsJsonPath = Path.Combine(exePath, "Data", "medals.json");
        }

        /// <summary>上一次操作失败的原因（成功时为 null）。</summary>
        public string? LastError { get; private set; }

        /// <summary>牌子图片目录（Image/Medals/）。</summary>
        public string MedalsImageDirectory => _medalsImageDirectory;

        /// <summary>读取全部牌子（界面用）。牌子库坏了就当作没有，界面显示空列表，总比点一下崩一下好。</summary>
        public List<Medal> LoadAll()
        {
            try
            {
                return LoadAllStrict();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                return [];
            }
        }

        /// <summary>
        /// 严格读取：文件损坏时抛异常。增删改的前置检查走这里——
        /// 读到损坏文件就中止本次写入，免得把用户剩下能救的数据一起覆盖掉（和 AddInfoModel 同一套路）。
        /// </summary>
        private List<Medal> LoadAllStrict()
        {
            if (!File.Exists(_medalsJsonPath))
            {
                return [];
            }

            string json = File.ReadAllText(_medalsJsonPath);
            return JsonConvert.DeserializeObject<List<Medal>>(json) ?? [];
        }

        /// <summary>
        /// 原子写回牌子库：先写 .tmp 再整体替换。直接覆盖写的话，写一半崩了会把整个牌子库
        /// 留成半截 JSON——那比"这次没存上"严重得多。增删改都走这里，别再自己 File.WriteAllText。
        /// </summary>
        /// <returns>失败原因；成功返回 null。</returns>
        private static string? SaveAll(List<Medal> medals)
        {
            string exePath = AppDomain.CurrentDomain.BaseDirectory;
            string jsonPath = Path.Combine(exePath, "Data", "medals.json");

            var settings = new JsonSerializerSettings
            {
                Formatting = Formatting.Indented,
                NullValueHandling = NullValueHandling.Ignore,
            };

            try
            {
                Directory.CreateDirectory(Path.GetDirectoryName(jsonPath)!);

                string tempPath = jsonPath + ".tmp";
                File.WriteAllText(tempPath, JsonConvert.SerializeObject(medals, settings));
                File.Move(tempPath, jsonPath, overwrite: true);
                return null;
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
            {
                return $"写入 medals.json 失败：{e.Message}";
            }
        }

        /// <summary>
        /// 新增牌子：ImageData 必须是一张能认出格式的图片，落盘到 Image/Medals/ 后写入记录。
        /// </summary>
        public bool AddMedal(Medal medal)
        {
            LastError = null;

            // 新增必须有图：牌子卡片就放这张图，没图的牌子是残缺数据
            if ((medal.ImageData ?? []).Length == 0)
            {
                LastError = "请先选择牌子图片";
                return false;
            }

            List<Medal> medals;
            try
            {
                medals = LoadAllStrict();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                LastError = $"读取 medals.json 失败，为避免覆盖原有牌子已中止本次保存：{e.Message}";
                return false;
            }

            if (!SaveImage(medal))
            {
                return false;
            }

            medals.Add(medal);
            string? error = SaveAll(medals);
            if (error != null)
            {
                LastError = error;
                return false;
            }
            return true;
        }

        /// <summary>
        /// 用 updated 替换 original（按 Id 定位）。updated 带了新图就写新图、删旧图；
        /// 没带新图则保留原图片文件。创建时间保持不变。
        /// </summary>
        public bool UpdateMedal(Medal original, Medal updated)
        {
            LastError = null;

            List<Medal> medals;
            try
            {
                medals = LoadAllStrict();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                LastError = $"读取 medals.json 失败，为避免覆盖原有牌子已中止本次保存：{e.Message}";
                return false;
            }

            int index = medals.FindIndex(m => m.Id == original.Id);
            if (index < 0)
            {
                LastError = "这个牌子已经不在 medals.json 里了，可能刚被删除";
                return false;
            }

            byte[] img = updated.ImageData ?? [];
            if (img.Length > 0)
            {
                // 换了新图：先写新图，成功后再删旧图（写失败不能把旧图也搭进去）
                if (!SaveImage(updated))
                {
                    return false;
                }
                DeleteImageFile(medals[index].ImageFile);
            }

            updated.Id = original.Id;
            updated.Created = original.Created;
            medals[index] = updated;

            string? error = SaveAll(medals);
            if (error != null)
            {
                LastError = error;
                return false;
            }
            return true;
        }

        /// <summary>删除一个牌子：记录和图片文件一并删除。</summary>
        public bool DeleteMedal(Medal medal)
        {
            LastError = null;

            List<Medal> medals;
            try
            {
                medals = LoadAllStrict();
            }
            catch (Exception e) when (e is IOException or JsonException or UnauthorizedAccessException)
            {
                LastError = $"读取 medals.json 失败，已中止本次删除：{e.Message}";
                return false;
            }

            int removed = medals.RemoveAll(m => m.Id == medal.Id);
            if (removed == 0)
            {
                LastError = "这个牌子已经不在 medals.json 里了";
                return false;
            }

            DeleteImageFile(medal.ImageFile);

            string? error = SaveAll(medals);
            if (error != null)
            {
                LastError = error;
                return false;
            }
            return true;
        }

        /// <summary>
        /// 把牌子图片写进 Image/Medals/（文件名按魔数生成），并把最终文件名记到 medal.ImageFile。
        /// 没有新图不算失败（编辑时可能不换图），格式不认识才算。
        /// </summary>
        private bool SaveImage(Medal medal)
        {
            byte[] img = medal.ImageData ?? [];
            if (img.Length == 0)
            {
                // 编辑模式没换图：沿用原文件名即可（AddMedal 走不到这里——新增必须有图）
                return true;
            }

            string? extension = AddInfoModel.DetectExtension(img);
            if (extension == null)
            {
                LastError = $"这张图的格式认不出来（支持 {AddInfoModel.SupportedFormats}），换一张再试";
                return false;
            }

            try
            {
                Directory.CreateDirectory(_medalsImageDirectory);
                string fileName = GenerateImageFileName(extension);
                File.WriteAllBytes(Path.Combine(_medalsImageDirectory, fileName), img);
                medal.ImageFile = fileName;
                MedalImageStore.Invalidate(fileName);
                return true;
            }
            catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
            {
                LastError = $"写入牌子图片失败：{e.Message}";
                return false;
            }
        }

        /// <summary>生成唯一的图片文件名：时间戳保证可读、随机串保证不撞车。</summary>
        private static string GenerateImageFileName(string extension)
            => $"medal_{DateTime.Now:yyyyMMddHHmmss}_{Guid.NewGuid().ToString("N")[..8]}{extension}";

        /// <summary>删掉牌子图片文件；删不掉不影响主流程（记录已经更新）。</summary>
        private void DeleteImageFile(string? imageFile)
        {
            if (string.IsNullOrWhiteSpace(imageFile)) return;

            try
            {
                string path = Path.Combine(_medalsImageDirectory, imageFile);
                if (File.Exists(path)) File.Delete(path);
            }
            catch (Exception e) when (e is IOException or ArgumentException or UnauthorizedAccessException)
            {
                // 图片文件删不掉只是留了个孤儿文件，下次清理即可，不让整个操作失败
            }

            MedalImageStore.Invalidate(imageFile);
        }
    }
}