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
        TestData.DeleteIfExists(TestData.SongsJson, Path.Combine(TestData.DataDir, "settings.json"));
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

        vm.IsSettings = true; vm.IsChartb50 = false;
        Assert.IsType<SettingsViewModel>(vm.CurrentView);

        vm.IsInfo = true; vm.IsSettings = false;
        Assert.IsType<GetInfoViewModel>(vm.CurrentView);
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