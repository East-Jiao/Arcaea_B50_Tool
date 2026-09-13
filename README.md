# Arcaea_B50_Tool

一个用于管理 Arcaea 自定义歌曲成绩、计算并追踪 B50（Best 50）的 WPF 桌面工具。

## 功能

| 页面 | 功能 |
| --- | --- |
| 查看信息 | 把 `songs.json` 里所有成绩渲染成一行 5 个、等宽等高的卡片墙；点卡片进入编辑，卡片右上角 ✕ 删除 |
| 添加曲目 | 录入曲名/曲师/谱师/难度/定数/分数/曲绘，写入 `songs.json` |
| 生成B50 | 实时按成绩算出当前 B50 并展示，一键保存当日快照到 `B50/` 文件夹 |
| B50趋势 | 读取所有快照，用折线图展示总 ptt 随日期的变化 |
| 设置 | 深浅色主题切换、开机自启 |

主题主色调为**淡蓝 · 白 · 粉**，支持深浅色一键切换。

## 构建运行

```bash
cd Arcaea_B50_Tool
dotnet build
dotnet run
# 或直接运行 bin/Debug/net10.0-windows/Arcaea_B50_Tool.exe
```

依赖：.NET 10 SDK（WPF）、CommunityToolkit.Mvvm、Newtonsoft.Json、LiveChartsCore.SkiaSharpView.WPF。

## 目录结构

```
Arcaea_B50_Tool/
├─ Model/                     # 数据与服务层
│  ├─ SongData.cs             #   一首歌的成绩记录
│  ├─ SongDataService.cs      #   读写 songs.json
│  ├─ B50Snapshot.cs          #   B50 快照的数据结构
│  ├─ B50Service.cs           #   B50 计算 + 快照保存/读取（算法常量在这里）
│  ├─ DifficultyPalette.cs    #   难度 → 颜色映射
│  ├─ CoverImageStore.cs      #   曲绘加载（缺失回退默认图）
│  └─ SettingsService.cs      #   设置读写 + 主题切换 + 开机自启
├─ ViewModel/
│  ├─ MainViewModel.cs        #   侧边栏导航：哪个 RadioButton 亮 → CurrentView 换成对应 VM
│  ├─ GetInfoViewModel.cs     #   查看信息页
│  ├─ SongCardViewModel.cs    #   查看信息页的单张卡片
│  ├─ AddInfoViewModel.cs     #   添加曲目页
│  ├─ GenB50ViewModel.cs      #   生成B50页
│  ├─ B50EntryViewModel.cs    #   生成B50页的单张卡片
│  ├─ ChartB50ViewModel.cs    #   B50趋势页
│  └─ SettingsViewModel.cs    #   设置页
├─ View/                      # 对应的 UserControl 界面
├─ Theme/
│  ├─ Light.xaml              # 浅色主题的全部颜色（淡蓝白粉）
│  └─ Dark.xaml               # 深色主题的全部颜色
└─ App.xaml                   # 全局资源：主题字典 + VM→View 的 DataTemplate 映射
```

运行时会在 exe 同目录生成/使用：

```
Data/songs.json        # 所有成绩
Data/settings.json     # 设置（主题、自启）
Image/Base/曲名.jpg    # 曲绘（缺失时用 Image/default.png）
B50/yyyy-MM-ddB50.json # 每天生成的 B50 快照
```

---

# 它是怎么实现的（学习向）

## 1. 页面切换：MVVM + DataTemplate 导航

主窗口只有两个东西：左侧一列 `RadioButton`，右侧一个

```xml
<ContentControl Content="{Binding CurrentView}"/>
```

`MainViewModel.CurrentView` 是 `object`，点侧边栏时被赋值成对应页面的 **ViewModel**（如 `new GenB50ViewModel()`）。

WPF 渲染 `ContentControl` 内容时的规则是：拿内容的**实际类型**去找匹配的 `DataTemplate`。所以 `App.xaml` 里给每个 ViewModel 都登记了一条映射：

```xml
<DataTemplate DataType="{x:Type vm:GenB50ViewModel}">
    <view:GenB50View/>
</DataTemplate>
```

这样"换 ViewModel"就等于"换页面"，View 和 ViewModel 完全解耦。

> 踩过的坑：如果某个 ViewModel 忘了写 DataTemplate，WPF 找不到模板、内容又不是控件，就会退化成调用 `ToString()`——于是页面上显示一串 `Arcaea_B50_Tool.ViewModel.XxxViewModel`。看到类型名出现在界面上，第一反应就该是"模板没注册"。

## 2. 一行 5 个、等宽等高的卡片墙

结构是三层：

```xml
<ScrollViewer VerticalScrollBarVisibility="Auto" HorizontalScrollBarVisibility="Disabled">
    <ItemsControl ItemsSource="{Binding Entries}" VerticalAlignment="Top">
        <ItemsControl.ItemsPanel>
            <ItemsPanelTemplate>
                <UniformGrid Columns="5"/>
            </ItemsPanelTemplate>
        </ItemsControl.ItemsPanel>
        <ItemsControl.ItemTemplate>
            <DataTemplate> ...卡片... </DataTemplate>
        </ItemsControl.ItemTemplate>
    </ItemsControl>
</ScrollViewer>
```

几个关键点：

- **`UniformGrid Columns="5"`**：强制每行 5 个等宽格子，第 6 个自动换行，行数不限。
- **`ItemsControl` 不自带滚动**（不像 ListBox），所以外面套 `ScrollViewer`，内容多长就滚多远，实现"无限往下排"。
- **`VerticalAlignment="Top"` 是必须的**。ScrollViewer 排布内容时会把内容撑到整个视口高度，UniformGrid 跟着被撑高，每个格子就变成了"半屏高"的大格子；而固定尺寸的元素在这种格子会**居中**，卡片就悬浮在页面中间。加了 Top 对齐后，内容按自身高度从顶部排。
- **等宽**：卡片不写死 Width，自动撑满 1/5 格子；**等高**：卡片固定 `Height="80"`。
- **左侧难度色条**：一个 6px 宽的 `Border`，`CornerRadius="5,0,0,5"` 只圆左侧两角（外层卡片圆角 6、边框 1，内层 6-1=5）。注意 WPF 的 `ClipToBounds` 不会按圆角裁剪，所以不能靠"裁掉直角"来实现。
- **方形封面**：固定宽 + `Stretch="UniformToFill"`，不管原图什么比例都裁成正方形铺满。
- **`Margin` 加在卡片上**而不是 UniformGrid 上，作为卡片之间的间距。

## 3. B50 算法

全部集中在 `Model/B50Service.cs`，三个常量集中放在类的开头，想改规则只动那里：

```
单曲 ptt = 分数 / 10,000,000 × 难度定数 + 0.2
总  ptt = (B1~B10 的平均 ptt + B11~B50 的平均 ptt) / 2 + 0.2
```

- 计算流程：读全部成绩 → 每首算单曲 ptt → 按 ptt 从高到低排序 → 取前 50 → 分"B1~B10"和"B11~B50"两组求平均 → 代入公式。
- 成绩不足 10 首时：只有第一组，总 ptt = 第一组平均 + 0.2。
- "B50" 的经典定义就是"前 10 首的平均"和"第 11~50 首的平均"再取平均，代码里加了描述中的 `+0.2` 总加成；若想去掉，把 `B50Service.TotalBonus` 改成 `0` 即可。
- 定数直接使用录入的 `Level` 字段（如 12.0），不做真实性校验。

## 4. 快照（生成B50）

点"生成并保存 B50"时：

1. `ComputeCurrent()` 算出当前 B50；
2. `Save()` 序列化成 JSON，写入 `B50/yyyy-MM-ddB50.json`（例如 `2026-09-13B50.json`）。**同一天重复生成会覆盖旧文件**，即一天一份快照。

JSON 结构（`Model/B50Snapshot.cs`）：

```json
{
  "Date": "2026-09-13T00:00:00",
  "TotalPtt": 13.42,
  "AvgBest10": 13.60213,
  "AvgBest50": 13.1,
  "Entries": [
    {
      "Rank": 1,
      "SongName": "aaa",
      "Difficulty": "Future",
      "Level": 12.0,
      "Score": 9984058,
      "Ptt": 12.02
    }
  ]
}
```

## 5. B50 趋势图（LiveCharts2）

用了 [LiveCharts2](https://github.com/beto-rodriguez/LiveCharts2)（NuGet 包 `LiveChartsCore.SkiaSharpView.WPF`）。它的思路和 WPF 原生 MVVM 一致：图表控件暴露 `Series`、`XAxes`、`YAxes` 三个可绑定属性，ViewModel 里直接给数据：

```csharp
Series = [ new LineSeries<double> { Values = ..., Stroke = 粉色画刷, GeometrySize = 10 } ];
XAxes  = [ new Axis { Labels = 日期字符串数组, LabelsRotation = 30 } ];
YAxes  = [ new Axis { Name = "B50" } ];
```

`ChartB50ViewModel` 构造时读 `B50Service.LoadAll()`（按日期升序），X 轴是日期（显示 `MM-dd`），Y 轴是每天快照的 `TotalPtt`。没有快照时用 `DataTrigger` 显示一句提示而不是空图。

## 6. 主题系统（淡蓝白粉 / 深色切换）

- `Theme/Light.xaml` 和 `Theme/Dark.xaml` 是两个**结构相同**的资源字典，用同一批 key 定义全部颜色：`PageBackground`、`NavBackground`、`CardBackground`、`TextPrimary`、`AccentPink`……
- `App.xaml` 把 Light 作为第一个合并字典；所有界面里引用颜色**必须用 `{DynamicResource CardBackground}` 而不是 `{StaticResource ...}`**——StaticResource 在 XAML 加载时一次性解析，之后永远不会变；DynamicResource 保留一个"引用"，资源变化时自动跟着变。
- 切换的实现（`SettingsService.ApplyTheme`）：**整体替换**第一个合并字典：

  ```csharp
  Application.Current.Resources.MergedDictionaries[0] =
      new ResourceDictionary { Source = new Uri("pack://application:,,,/Theme/Dark.xaml") };
  ```

  全应用引用这些 key 的控件瞬间换装，不需要重启。
- 启动时套用上次的选择：`App.xaml.cs` 的 `OnStartup` 在主窗口创建**之前**读 `Data/settings.json` 并 ApplyTheme，避免闪一下错误配色。
- 难度色（PST绿/PRS蓝/FTR紫/BYD红，以及自定义难度的 Eternal 金、Inscribed 青）不属于主题，单独放在 `Model/DifficultyPalette.cs`，两处卡片共用。

## 7. 设置与开机自启

- 设置就两项（`IsDarkTheme`、`AutoStart`），保存为 `Data/settings.json`。`SettingsViewModel` 里用 CommunityToolkit 的 `partial void OnXxxChanged(bool)` 钩子：属性一变，立刻生效 + 落盘。
- 开机自启没有用任务计划程序，而是写当前用户的注册表 Run 键（`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`），值是 `"exe完整路径"`：

  ```csharp
  using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
  key.SetValue("Arcaea_B50_Tool", $"\"{Environment.ProcessPath}\"");
  // 取消自启 = key.DeleteValue("Arcaea_B50_Tool", false);
  ```

  取消勾选即删除该键，不会留下残留。因为写在 HKCU，只对当前用户生效，也不需要管理员权限。注意：**Debug 目录变了（路径变了）旧的注册表值就失效了**，需要重新勾一次。

## 8. 曲绘加载

`Model/CoverImageStore.cs` 是唯一的曲绘入口：先找 `Image/Base/曲名.jpg`，找不到回退 `Image/default.png`，再没有就返回 null（卡片显示空白而不是崩溃）。读取后 `Freeze()` 冻结位图——冻结后的对象不可修改但**可以跨线程访问**，也让 WPF 不必为每张图维护变更通知。

分数显示 `09'984'058` 的格式是先把分数补成 8 位（`D8`），再按 2-3-3 插入撇号，逻辑在两个卡片 ViewModel 的 `ScoreText`。

## 9. 编辑与删除是怎么串起来的

「查看信息」页每张卡本身就是个 `Button`，绑 `EditSongCommand`；右上角还有个小 `✕` 按钮绑 `DeleteSongCommand`。**按钮套按钮是安全的**：鼠标点击时命中测试只会给内层的 ✕，不会同时触发外层卡片的"跳编辑"。

编辑跳转没有用导航框架，靠的是 C# 事件，分三步：

1. `GetInfoViewModel` 只声明 `public event Action<SongData>? EditRequested;` 并在命令里 `Invoke`，它**不知道**主窗口存在；
2. `MainViewModel` 在创建查看信息页 VM 时订阅：`viewModel.EditRequested += OpenEditorFor;`，VM 被丢弃时订阅随 GC 一起消失；
3. `OpenEditorFor(song)` 里 `new AddInfoViewModel(song)` 进入编辑模式（构造函数把原记录填进表单、标题变"编辑曲目"、按钮变"保存修改"）。

有个小机关：`OnIsAddInfoChanged` 的默认逻辑是"切到添加曲目页就建一个空表单"，而编辑跳转也要把 `IsAddInfo` 置 true，会撞车。所以用 `_skipNextAddInfoReset` 标志跳过一次默认行为，再手动把编辑版 VM 放进 `CurrentView`。修改保存成功后 `AddInfoViewModel` 触发 `EditFinished` 事件，主窗口把它接回查看信息页，整个循环闭合。

删除走 `AddInfoModel.DeleteInfo`：从 `songs.json` 里按「曲名+难度」移除记录；**只有当没有别的同名歌曲还在用这张曲绘时**才删除 `Image/Base/曲名.jpg` 文件。编辑保存走 `UpdateInfo`：新曲名+难度不能和其它记录撞车；只改名不换图会把曲绘文件跟着重命名，换了图则写新删旧；录入时间 `Created` 保持不变。

## 常见修改点

| 想改什么 | 去哪改 |
| --- | --- |
| 主题颜色 | `Theme/Light.xaml` / `Theme/Dark.xaml` |
| 难度颜色 | `Model/DifficultyPalette.cs` |
| B50 公式 | `Model/B50Service.cs` 顶部三个常量与 `ComputeCurrent()` |
| 快照文件名规则 | `B50Service.Save()` |
| 卡片尺寸/每行列数 | 对应 View 的 `Height="80"`、`UniformGrid Columns="5"` |
| 图表样式 | `ViewModel/ChartB50ViewModel.cs` 的颜色与 Axis 设置 |
