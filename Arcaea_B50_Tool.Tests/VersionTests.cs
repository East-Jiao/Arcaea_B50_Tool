using System.IO;
using Arcaea_B50_Tool.Model;
using Arcaea_B50_Tool.ViewModel;
using Newtonsoft.Json.Linq;
using Xunit;

namespace Arcaea_B50_Tool.Tests;

public sealed class VersionTests : IDisposable
{
    public VersionTests()
    {
        Dispose();
        Assert.Null(SongDataService.SaveAll([
            new() { SongName = "A", Difficulty = "Future", Level = 10, Score = 9_600_000 },
            new() { SongName = "A", Difficulty = "Beyond", Level = 11, Score = 9_900_000 },
            new() { SongName = "B", Difficulty = "Past", Level = 9, Score = 9_800_000 }
        ]));
    }

    public void Dispose() => TestData.DeleteIfExists(TestData.SongsJson, TestData.VersionsJson, TestData.MedalsJson);

    [Fact]
    public void Create_Filter_SelectAll_Clear_Cancel_And_Reopen()
    {
        var page = new VersionsViewModel();
        page.AddCommand.Execute(null);
        page.Name = "  6.0  ";
        Assert.Equal(3, page.Cards.Count);
        page.SelectAllCommand.Execute(null);
        Assert.Equal(3, page.SelectedCount);
        page.SearchText = "^A";
        Assert.Equal(2, page.Cards.Count);
        page.ClearSelectionCommand.Execute(null);
        Assert.Equal(1, page.SelectedCount);
        page.SelectAllCommand.Execute(null);
        page.ClickSongCommand.Execute(page.Cards.Single(c => c.Difficulty == "Future"));
        page.SaveCommand.Execute(null);
        Assert.Empty(page.Error);
        Assert.True(page.IsDetail);
        Assert.Equal("6.0", page.Name);
        Assert.Equal(["Beyond", "Past"], page.Cards.Select(c => c.Difficulty));
        Assert.Equal("09'900'000", page.Cards[0].ScoreText);
        page.EditCommand.Execute(null);
        page.ClearSelectionCommand.Execute(null);
        page.BackCommand.Execute(null);
        Assert.True(page.IsDetail);
        Assert.Equal(2, page.Cards.Count);
        page.BackCommand.Execute(null);
        Assert.True(page.IsList);
        var version = Assert.Single(page.Versions);
        Assert.Equal(2, version.Count);
        page.OpenCommand.Execute(version);
        page.EditCommand.Execute(null);
        page.ClearSelectionCommand.Execute(null);
        page.SaveCommand.Execute(null);
        Assert.Empty(page.Cards);
        Assert.Single(new VersionLibrary().Versions);
        Assert.All(new SongDataService().LoadAllSongs(), s => Assert.Null(s.Version));
    }

    [Fact]
    public void EditingScoreAndRenamingSong_PreservesVersionAndCreationTime()
    {
        var library = new VersionLibrary();
        library.Save(new("v1", "First"), [library.Songs[0]]);
        var old = new SongDataService().LoadAllSongs()[0];
        Assert.True(new AddInfoModel().UpdateInfo(old, new SongData
            { SongName = "Renamed", Difficulty = "Present", Score = 9_950_000 }));
        var song = new VersionLibrary().Songs[0];
        Assert.Equal("v1", song.Version);
        Assert.Equal(old.Created, song.Created);
        Assert.Equal(9_950_000u, song.Score);
    }

    [Fact]
    public void ReassignAndDelete_KeepOtherVersionsAndScores()
    {
        var library = new VersionLibrary();
        library.Save(new("v1", "First"), [library.Songs[0], library.Songs[1]]);
        library = new VersionLibrary();
        library.Save(new("v2", "Second"), [library.Songs[1], library.Songs[2]]);
        library = new VersionLibrary();
        Assert.Equal(["v1", "v2", "v2"], library.Songs.Select(s => s.Version));
        library.Save(library.Versions[1], [], delete: true);
        library = new VersionLibrary();
        Assert.Equal(["v1", null, null], library.Songs.Select(s => s.Version));
        Assert.Equal([9_600_000u, 9_900_000u, 9_800_000u], library.Songs.Select(s => s.Score));
    }

    [Fact]
    public void Legacy_IsReadOnlyUntilSave_AndNeverResurrectsRemovedSelections()
    {
        const string old = """
            [{"Id":"old","ImageFile":"medal_a.png","Songs":[{"SongName":"A","Difficulty":"Beyond","TargetScore":10000000}]}]
            """;
        File.WriteAllText(TestData.MedalsJson, old);
        var before = File.ReadAllText(TestData.SongsJson);
        var page = new VersionsViewModel();
        page.OpenCommand.Execute(Assert.Single(page.Versions));
        Assert.Equal("Beyond", Assert.Single(page.Cards).Difficulty);
        Assert.Equal(before, File.ReadAllText(TestData.SongsJson));
        Assert.False(File.Exists(TestData.VersionsJson));
        page.EditCommand.Execute(null);
        page.Name = "Custom";
        page.SaveCommand.Execute(null);
        Assert.Equal("old", new SongDataService().LoadAllSongs()[1].Version);
        page.EditCommand.Execute(null);
        page.ClearSelectionCommand.Execute(null);
        page.SaveCommand.Execute(null);
        Assert.Empty(page.Cards);
        Assert.Equal(old, File.ReadAllText(TestData.MedalsJson));
        Assert.Equal("Custom", Assert.Single(new VersionLibrary().Versions).Name);
    }

    [Fact]
    public void RenameBeforeFirstVersionSave_KeepsLegacyMembership()
    {
        File.WriteAllText(TestData.MedalsJson,
            """[{"Id":"old","Songs":[{"SongName":"A","Difficulty":"Beyond"}]}]""");
        var song = new SongDataService().LoadAllSongs()[1];
        Assert.True(new AddInfoModel().UpdateInfo(song, new SongData { SongName = "New", Difficulty = "Beyond" }));
        Assert.Equal("old", new VersionLibrary().Songs[1].Version);
    }

    [Fact]
    public void VersionWrite_OnlyChangesMembership()
    {
        const string json = """[{"SongName":"S","Difficulty":"Past","Extra":12,"Created":"2025-01-01T01:01:01Z"}]""";
        File.WriteAllText(TestData.SongsJson, json);
        var library = new VersionLibrary();
        library.Save(new("v", "1"), [library.Songs[0]]);
        var result = JArray.Parse(File.ReadAllText(TestData.SongsJson));
        Assert.Equal("v", result[0]["Version"]);
        ((JObject)result[0]).Remove("Version");
        Assert.True(JToken.DeepEquals(JArray.Parse(json), result));
    }

    [Fact]
    public void StaleEditor_RefusesToOverwriteScores()
    {
        var page = new VersionsViewModel();
        page.AddCommand.Execute(null);
        page.Name = "First";
        page.SelectAllCommand.Execute(null);
        File.WriteAllText(TestData.SongsJson, "[]");
        page.SaveCommand.Execute(null);
        Assert.NotEmpty(page.Error);
        Assert.True(page.IsEditing);
        Assert.Equal("[]", File.ReadAllText(TestData.SongsJson));
        Assert.False(File.Exists(TestData.VersionsJson));
    }

    [Theory]
    [InlineData("songs.json")]
    [InlineData("versions.json")]
    [InlineData("medals.json")]
    public void CorruptFile_BlocksWrites(string file)
    {
        string path = Path.Combine(TestData.DataDir, file);
        File.WriteAllText(path, "{broken");
        var page = new VersionsViewModel();
        Assert.NotEmpty(page.Error);
        page.AddCommand.Execute(null);
        Assert.False(page.IsEditing);
        Assert.Equal("{broken", File.ReadAllText(path));
    }

    [Fact]
    public void RejectEmptyOrDuplicateNames()
    {
        var library = new VersionLibrary();
        Assert.Throws<ArgumentException>(() => library.Save(new("a", " "), []));
        library.Save(new("a", "one"), []);
        library = new VersionLibrary();
        Assert.Throws<ArgumentException>(() => library.Save(new("b", " ONE "), []));
        Assert.Single(new VersionLibrary().Versions);
    }
}
