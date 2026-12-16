using System.IO;
using Arcaea_B50_Tool.Model;
using Arcaea_B50_Tool.ViewModel;
using Xunit;

namespace Arcaea_B50_Tool.Tests;

/// <summary>
/// 主窗口导航状态机。这一组测试是"死循环/卡死"的回归防线：
/// 导航靠 5 个互斥的 bool（IsInfo/IsAddInfo/IsGenb50/IsChartb50/IsSettings）+ CurrentView，
/// 编辑跳转用 _skipNextAddInfoReset 跳过"切到添加页就新建空表单"的默认逻辑。
/// 任何一环状态没接上，界面就会停在错误的页面上（比如保存后还显示编辑器、
/// 或者点了导航没反应）。
///
/// 注意：无头测试里没有导航栏 RadioButton，"互斥"（勾上一个自动取消另一个）
/// 是 UI 层做的——测试里要手动模拟这一步，和真实运行时的属性变化顺序一致。
/// </summary>
public class MainViewModelNavigationTests
{
    public MainViewModelNavigationTests()
    {
        // 导航测试不关心成绩内容，但 GetInfoViewModel 构造时会去读 songs.json——
        // 清掉它，保证加载的是确定的空列表，不受其它测试残留影响。
        // settings.json 同理：SettingsViewModel 构造时若读到 IsDarkTheme=true 会触发
        // ApplyTheme，而无头测试里没有 Application.Current，会直接 NRE。
        // medals.json 同理：MedalsViewModel 构造时会去读牌子库。
        TestData.DeleteIfExists(TestData.SongsJson, Path.Combine(TestData.DataDir, "settings.json"), TestData.MedalsJson);

        // SeedMedal 会生成牌子图片，清掉上一轮残留（测试串行跑，这里删 medal_* 不会踩到别的测试）
        if (Directory.Exists(TestData.MedalsImageDir))
        {
            foreach (string file in Directory.GetFiles(TestData.MedalsImageDir, "medal_*"))
            {
                try { File.Delete(file); } catch (IOException) { }
            }
        }
    }

    [Fact]
    public void InitialState_ShowsGetInfoPage()
    {
        MainViewModel vm = new();

        Assert.True(vm.IsInfo);
        Assert.IsType<GetInfoViewModel>(vm.CurrentView);
    }

    [Fact]
    public void OpenEditorFor_ShowsEditor_InsteadOfBlankAddForm()
    {
        MainViewModel vm = new();

        vm.OpenEditorFor(new SongData { SongName = TestData.UniqueName("NavEdit"), Difficulty = "Future" });

        Assert.True(vm.IsAddInfo);
        // 关键：_skipNextAddInfoReset 生效，CurrentView 是带数据的编辑器，不是新建的空表单
        AddInfoViewModel editor = Assert.IsType<AddInfoViewModel>(vm.CurrentView);
        Assert.Equal("编辑曲目", editor.HeaderText);
    }

    [Fact]
    public void EditFinished_ReturnsToFreshGetInfoPage()
    {
        MainViewModel vm = new();
        object initialView = vm.CurrentView;

        vm.OpenEditorFor(new SongData { SongName = TestData.UniqueName("NavBack"), Difficulty = "Past" });
        // 模拟导航栏互斥：勾上"添加曲目"时"查看信息"被取消
        vm.IsInfo = false;

        // 模拟保存成功：EditFinished → IsInfo = true；导航栏互斥 → IsAddInfo = false
        vm.IsInfo = true;
        vm.IsAddInfo = false;

        // 必须回到查看信息页，而且是**新实例**——旧实例显示的是编辑前的列表
        GetInfoViewModel back = Assert.IsType<GetInfoViewModel>(vm.CurrentView);
        Assert.NotSame(initialView, back);
        Assert.False(vm.IsAddInfo);
    }

    [Fact]
    public void Navigate_GenB50_ThenEdit_ThenSave_ReturnsToGetInfo()
    {
        MainViewModel vm = new();

        // 去生成B50页
        vm.IsGenb50 = true;
        vm.IsInfo = false;
        Assert.IsType<GenB50ViewModel>(vm.CurrentView);

        // 从 B50 卡片点编辑
        vm.OpenEditorFor(new SongData { SongName = TestData.UniqueName("NavGen"), Difficulty = "Beyond" });
        vm.IsGenb50 = false; // 导航栏互斥
        Assert.IsType<AddInfoViewModel>(vm.CurrentView);

        // 保存后回查看信息页（产品约定：编辑完成一律回查看信息页）
        vm.IsInfo = true;
        vm.IsAddInfo = false;
        Assert.IsType<GetInfoViewModel>(vm.CurrentView);
    }

    [Fact]
    public void Navigate_AllPages_EachShowsItsOwnView()
    {
        MainViewModel vm = new();

        vm.IsAddInfo = true; vm.IsInfo = false;
        Assert.IsType<AddInfoViewModel>(vm.CurrentView); // 手动进添加页 = 空表单

        vm.IsChartb50 = true; vm.IsAddInfo = false;
        Assert.IsType<ChartB50ViewModel>(vm.CurrentView);

        vm.IsMedals = true; vm.IsChartb50 = false;
        Assert.IsType<MedalsViewModel>(vm.CurrentView);

        vm.IsSettings = true; vm.IsMedals = false;
        Assert.IsType<SettingsViewModel>(vm.CurrentView);

        vm.IsInfo = true; vm.IsSettings = false;
        Assert.IsType<GetInfoViewModel>(vm.CurrentView);
    }

    // ===== 牌子板块：列表 → 详情 → 编辑 → 选歌，都在板块内换 CurrentView =====

    /// <summary>造一个带图片的牌子存进库，返回存好的记录（Id / ImageFile 都已就位）。</summary>
    private static Medal SeedMedal(uint targetScore = 9_800_000)
    {
        MedalService service = new();
        Medal medal = new()
        {
            ImageData = TestData.MakePng(),
            Songs = { new MedalSong { SongName = TestData.UniqueName("MedalSong"), Difficulty = "Future", TargetScore = targetScore } },
        };
        Assert.True(service.AddMedal(medal));
        return service.LoadAll()[0];
    }

    [Fact]
    public void Navigate_Medals_ShowsMedalsPage()
    {
        MainViewModel vm = new();

        vm.IsMedals = true;
        vm.IsInfo = false;
        Assert.IsType<MedalsViewModel>(vm.CurrentView);
    }

    [Fact]
    public void MedalList_OpenCard_ShowsDetail_ThenEdit_ShowsEditor()
    {
        Medal medal = SeedMedal();
        MainViewModel vm = new();
        vm.IsMedals = true;
        vm.IsInfo = false;

        // 点牌子卡片 → 详情页
        MedalsViewModel list = Assert.IsType<MedalsViewModel>(vm.CurrentView);
        list.OpenMedalCommand.Execute(new MedalCardViewModel(medal));
        MedalDetailViewModel detail = Assert.IsType<MedalDetailViewModel>(vm.CurrentView);
        Assert.Equal(medal.Id, detail.Medal.Id);

        // 详情页点"修改牌子" → 编辑表单（标题变"修改牌子"）
        detail.EditMedalCommand.Execute(null);
        AddMedalViewModel editor = Assert.IsType<AddMedalViewModel>(vm.CurrentView);
        Assert.Equal("修改牌子", editor.HeaderText);
        // 需求曲目已填进列表，目标分数也带过来了
        MedalSongRowViewModel row = Assert.Single(editor.Rows);
        Assert.Equal(medal.Songs[0].SongName, row.SongName);
        Assert.Equal("9800000", row.TargetScoreText);
    }

    [Fact]
    public void MedalEditor_PickSongs_ShowsPicker_ThenDone_ReturnsToSameEditor()
    {
        MainViewModel vm = new();
        vm.IsMedals = true;
        vm.IsInfo = false;

        // 列表页点"添加牌子" → 新增表单
        MedalsViewModel list = Assert.IsType<MedalsViewModel>(vm.CurrentView);
        list.AddMedalCommand.Execute(null);
        AddMedalViewModel editor = Assert.IsType<AddMedalViewModel>(vm.CurrentView);
        Assert.Equal("添加牌子", editor.HeaderText);

        // 表单点"添加歌曲" → 选歌页
        editor.PickSongsCommand.Execute(null);
        MedalSongPickerViewModel picker = Assert.IsType<MedalSongPickerViewModel>(vm.CurrentView);

        // 选歌页点"完成" → 回到同一个编辑表单实例（暂存没丢）
        picker.DoneCommand.Execute(null);
        Assert.Same(editor, vm.CurrentView);
    }

    [Fact]
    public void MedalEditor_SubmitAfterEdit_ReturnsToDetailPage()
    {
        Medal medal = SeedMedal();
        MainViewModel vm = new();
        vm.IsMedals = true;
        vm.IsInfo = false;

        // 列表 → 详情 → 修改
        MedalsViewModel list = Assert.IsType<MedalsViewModel>(vm.CurrentView);
        list.OpenMedalCommand.Execute(new MedalCardViewModel(medal));
        MedalDetailViewModel detail = Assert.IsType<MedalDetailViewModel>(vm.CurrentView);
        detail.EditMedalCommand.Execute(null);
        AddMedalViewModel editor = Assert.IsType<AddMedalViewModel>(vm.CurrentView);

        // 直接提交（曲目和目标分数都是合法的）→ 保存成功 → 回到这个牌子的详情页
        editor.SubmitFormCommand.Execute(null);
        MedalDetailViewModel back = Assert.IsType<MedalDetailViewModel>(vm.CurrentView);
        Assert.Equal(medal.Id, back.Medal.Id);

        // 修改确实落库了
        Medal saved = Assert.Single(new MedalService().LoadAll());
        Assert.Equal(medal.Id, saved.Id);
    }

    [Fact]
    public void MedalPicker_ToggleSong_UpdatesFormRows()
    {
        // 选歌页直接操作表单的列表：勾上 = 加一行，取消 = 移除
        MainViewModel vm = new();
        vm.IsMedals = true;
        vm.IsInfo = false;

        MedalsViewModel list = Assert.IsType<MedalsViewModel>(vm.CurrentView);
        list.AddMedalCommand.Execute(null);
        AddMedalViewModel editor = Assert.IsType<AddMedalViewModel>(vm.CurrentView);

        editor.PickSongsCommand.Execute(null);
        MedalSongPickerViewModel picker = Assert.IsType<MedalSongPickerViewModel>(vm.CurrentView);

        // 库里没有歌 → 卡片墙是空的，先塞一首再进选歌页验证
        SongData song = new() { SongName = TestData.UniqueName("PickerSong"), Difficulty = "Future", Level = 12.0f, Score = 9_700_000 };
        SongDataService.SaveAll([song]);
        try
        {
            // 重新打开选歌页让它读到这首歌
            picker.DoneCommand.Execute(null);
            editor.PickSongsCommand.Execute(null);
            picker = Assert.IsType<MedalSongPickerViewModel>(vm.CurrentView);

            MedalSongPickerCardViewModel card = Assert.Single(picker.Cards);
            Assert.False(card.IsSelected);

            // 点卡片勾选 → 表单多一行
            picker.ToggleSongCommand.Execute(card);
            Assert.True(card.IsSelected);
            Assert.Single(editor.Rows);
            Assert.Equal("已选 1 首", editor.SongCountText);

            // 再点一次取消 → 行被移除
            picker.ToggleSongCommand.Execute(card);
            Assert.False(card.IsSelected);
            Assert.Empty(editor.Rows);
        }
        finally
        {
            TestData.DeleteIfExists(TestData.SongsJson);
        }
    }

    [Fact]
    public void OpenEditorFor_TwiceInARow_DoesNotStuckOnSkipFlag()
    {
        // _skipNextAddInfoReset 只允许"跳过一次"。如果某次置 true 后没被消费掉，
        // 下一次手动进添加页就会错误地保留旧页面——这里验证标志不会积压。
        MainViewModel vm = new();

        vm.OpenEditorFor(new SongData { SongName = TestData.UniqueName("NavTwice1"), Difficulty = "Future" });
        vm.IsInfo = false;
        vm.IsInfo = true;   // 保存回首页
        vm.IsAddInfo = false;

        vm.OpenEditorFor(new SongData { SongName = TestData.UniqueName("NavTwice2"), Difficulty = "Past" });
        vm.IsInfo = false;
        vm.IsInfo = true;
        vm.IsAddInfo = false;

        // 手动点"添加曲目"：必须得到全新的空表单（skip 标志没有积压成 true）
        vm.IsAddInfo = true;
        vm.IsInfo = false;
        AddInfoViewModel form = Assert.IsType<AddInfoViewModel>(vm.CurrentView);
        Assert.Equal("添加曲绘", form.HeaderText);
    }
}