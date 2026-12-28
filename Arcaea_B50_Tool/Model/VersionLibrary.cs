using System.IO;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;

namespace Arcaea_B50_Tool.Model;

public record SongVersion(string Id, string Name, string? ImageFile = null);

/// <summary>目录只保存卡片信息。谱面归属的唯一写入位置是 songs.json 的 Version。</summary>
public sealed class VersionLibrary
{
    private static readonly string Data = Path.Combine(AppContext.BaseDirectory, "Data");
    private static readonly string Catalog = Path.Combine(Data, "versions.json");
    private static readonly string Scores = Path.Combine(Data, "songs.json");
    private static readonly string Legacy = Path.Combine(Data, "medals.json");
    private readonly string? _catalogText;
    private readonly string? _scoreText;
    private readonly JArray _rows;
    public IReadOnlyList<SongVersion> Versions { get; }
    public IReadOnlyList<SongData> Songs { get; }

    private static string? Read(string path)
    {
        try { return File.ReadAllText(path); }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    public VersionLibrary()
    {
        _catalogText = Read(Catalog);
        _scoreText = Read(Scores);
        // 只改原始 JSON 的 Version，保留额外字段和时间字符串。
        _rows = JsonConvert.DeserializeObject<JArray>(_scoreText ?? "[]",
            new JsonSerializerSettings { DateParseHandling = DateParseHandling.None })
            ?? throw new JsonException("songs.json 内容为空");
        Songs = _rows.ToObject<List<SongData>>()!;
        if (Songs.Any(s => s == null)) throw new JsonException("成绩中有空记录");

        Versions = _catalogText == null
            ? ReadLegacy()
            : JsonConvert.DeserializeObject<List<SongVersion>>(_catalogText)
                ?? throw new JsonException("版本目录为空");
        if (Versions.Any(v => v == null || string.IsNullOrWhiteSpace(v.Id) || string.IsNullOrWhiteSpace(v.Name))
            || Versions.DistinctBy(v => v.Id).Count() != Versions.Count)
            throw new JsonException("版本目录中存在无效或重复的版本");
    }

    private record LegacyCard(string Id, string? ImageFile, List<SongData> Songs);

    private static List<LegacyCard> LoadLegacyCards()
    {
        var cards = JsonConvert.DeserializeObject<List<LegacyCard>>(Read(Legacy) ?? "[]")
            ?? throw new JsonException("旧版卡片数据为空");
        foreach (var card in cards)
            if (card?.Songs == null || card.Songs.Any(s => s == null))
                throw new JsonException("旧版卡片数据无效");
        return cards;
    }

    // 旧数据按曲名和难度关联，首次保存版本前改名也要保住归属。
    internal static string? LegacyVersionFor(SongData song)
    {
        if (File.Exists(Catalog)) return null;
        return LoadLegacyCards().FirstOrDefault(c => c.Songs.Any(s =>
            s.SongName == song.SongName && s.Difficulty == song.Difficulty))?.Id;
    }

    // 首次打开只在内存映射，旧文件始终只读。重复归属按旧列表顺序取第一项。
    private List<SongVersion> ReadLegacy()
    {
        List<SongVersion> versions = [];
        foreach (var card in LoadLegacyCards())
        {
            versions.Add(new(card.Id, $"版本 {versions.Count + 1}", card.ImageFile));
            var keys = card.Songs.Select(s => (s.SongName, s.Difficulty)).ToHashSet();
            foreach (var song in Songs)
                if (keys.Contains((song.SongName, song.Difficulty))) song.Version ??= card.Id;
        }
        return versions;
    }

    public static string? CoverPath(string? file)
    {
        if (string.IsNullOrWhiteSpace(file) || file.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
            return null;
        return Path.Combine(AppContext.BaseDirectory, "Image",
            file.StartsWith("medal_", StringComparison.OrdinalIgnoreCase) ? "Medals" : "Versions", file);
    }

    public void Save(SongVersion version, HashSet<SongData> selected, byte[]? image = null, bool delete = false)
    {
        if (Read(Catalog) != _catalogText || Read(Scores) != _scoreText)
            throw new IOException("成绩或版本已变更，请重新进入版本页再编辑。");

        var versions = Versions.ToList();
        int index = versions.FindIndex(v => v.Id == version.Id);
        if (delete)
        {
            if (index < 0) throw new ArgumentException("该版本不存在。");
            versions.RemoveAt(index);
        }
        else
        {
            version = version with { Name = version.Name.Trim() };
            if (version.Name.Length == 0) throw new ArgumentException("请输入版本名称。");
            if (versions.Any(v => v.Id != version.Id && v.Name.Equals(version.Name, StringComparison.OrdinalIgnoreCase)))
                throw new ArgumentException("这个版本名称已经用过了。");
            if (image != null)
            {
                string extension = AddInfoModel.DetectExtension(image) ?? throw new ArgumentException("请选择有效的封面图片。");
                version = version with { ImageFile = $"{Guid.NewGuid():N}{extension}" };
            }
            if (index < 0) versions.Add(version);
            else versions[index] = version;
        }

        var rows = (JArray)_rows.DeepClone();
        for (int i = 0; i < Songs.Count; i++)
        {
            var song = Songs[i];
            string? id = !delete && selected.Contains(song) ? version.Id
                : song.Version == version.Id ? null : song.Version;
            var row = (JObject)rows[i];
            if (id == null) row.Remove(nameof(SongData.Version));
            else row[nameof(SongData.Version)] = id;
        }

        Directory.CreateDirectory(Data);
        string? newCover = image == null || delete ? null : CoverPath(version.ImageFile);
        bool catalogUpdated = false;
        try
        {
            if (newCover != null)
            {
                Directory.CreateDirectory(Path.GetDirectoryName(newCover)!);
                File.WriteAllBytes(newCover, image!);
            }
            if (_catalogText == null || !versions.SequenceEqual(Versions))
            {
                Replace(Catalog, JsonConvert.SerializeObject(versions, Formatting.Indented));
                catalogUpdated = true;
            }
            if (!JToken.DeepEquals(rows, _rows)) Replace(Scores, rows.ToString(Formatting.Indented));
        }
        catch
        {
            if (catalogUpdated)
            {
                if (_catalogText == null) File.Delete(Catalog);
                else Replace(Catalog, _catalogText);
            }
            if (newCover != null) File.Delete(newCover);
            throw;
        }
    }

    private static void Replace(string path, string text)
    {
        string temp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
        try
        {
            File.WriteAllText(temp, text);
            File.Move(temp, path, overwrite: true);
        }
        finally { File.Delete(temp); }
    }
}
