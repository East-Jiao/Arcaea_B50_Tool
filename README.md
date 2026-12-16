# Arcaea_B50_Tool

一个用于管理 Arcaea 自定义歌曲成绩、计算并追踪 B50（Best 50）的 WPF 桌面工具。

## 功能

| 页面 | 功能 |
| --- | --- |
| 查看信息 | 把 `songs.json` 里所有成绩渲染成一行 5 个、等宽等高的卡片墙；点卡片进入编辑，卡片右上角 ✕ 删除 |
| 添加曲目 | 录入曲名/曲师/谱师/难度/定数/分数/曲绘，写入 `songs.json` |
| 生成B50 | 实时按成绩算出当前 B50 并展示，一键把当日快照存进 `B50/snapshots.json`（所有快照合存在这一个文件里） |
| B50趋势 | 读取所有快照，用折线图展示总 ptt 随日期的变化 |
| 牌子 | 自定义成就：一行两个的图片卡片；每个牌子 = 一张图片 + 一组需求歌曲（各带目标分数），详情页按"当前分数 / 目标分数"追踪完成进度 |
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

### 测试

```bash
dotnet test Arcaea_B50_Tool.Tests
```

覆盖难度配色、B50 算法边界、songs.json 原子写与损坏保护、合并快照文件与旧文件迁移、
牌子库增删改与图片落盘、曲绘加载/缩略图/缓存失效、主窗口导航状态机（死循环回归防线）。
文件型测试都写在测试输出目录下并自行清理，不会碰真实数据。

### 构建安装包（Release）

```powershell
powershell -ExecutionPolicy Bypass -File installer\build-installer.ps1
# 产物：installer\output\Arcaea_B50_Tool_Setup_1.0.0.exe
```

脚本做两件事：`dotnet publish`（自包含 win-x64，目标机器无需装 .NET 运行时）→ Inno Setup 6 打包。
安装包按用户安装到 `%LocalAppData%\Programs\Arcaea_B50_Tool`（不需要管理员权限；本工具把数据写在
exe 旁边，装进 Program Files 反而会让非管理员用户存不了数据）。只带程序本体，不带任何用户数据。

## 目录结构

```
Arcaea_B50_Tool/
├─ Model/                     # 数据与服务层
│  ├─ SongData.cs             #   一首歌的成绩记录
│  ├─ SongDataService.cs      #   songs.json 的读取 + 原子写回
│  ├─ AddInfoModel.cs         #   记录增删改 + 曲绘落盘（格式识别、共享曲绘规则）
│  ├─ B50Snapshot.cs          #   B50 快照的数据结构
│  ├─ B50Service.cs           #   B50 计算 + 合并快照文件的保存/读取/旧文件迁移（算法常量在这里）
│  ├─ B50PosterExporter.cs    #   把快照排成海报长图（导出 PNG）
│  ├─ Medal.cs                #   牌子的数据结构（图片 + 需求歌曲与目标分数）
│  ├─ MedalService.cs         #   牌子增删改 + 牌子图片落盘（Image/Medals/）
│  ├─ MedalImageStore.cs      #   牌子图片加载（异步解码 + 缓存）
│  ├─ DifficultyPalette.cs    #   难度 → 颜色映射
│  ├─ CoverImageStore.cs      #   曲绘加载（缩略图缓存，缺失回退默认图）
│  └─ SettingsService.cs      #   设置读写 + 主题切换 + 开机自启
├─ ViewModel/
│  ├─ MainViewModel.cs        #   侧边栏导航：哪个 RadioButton 亮 → CurrentView 换成对应 VM
│  ├─ GetInfoViewModel.cs     #   查看信息页
│  ├─ SongCardViewModel.cs    #   查看信息页的单张卡片
│  ├─ AddInfoViewModel.cs     #   添加曲目页
│  ├─ GenB50ViewModel.cs      #   生成B50页
│  ├─ B50EntryViewModel.cs    #   生成B50页的单张卡片
│  ├─ ChartB50ViewModel.cs    #   B50趋势页
│  ├─ MedalsViewModel.cs      #   牌子列表页
│  ├─ MedalCardViewModel.cs   #   牌子列表页的单张卡片（整张卡就是一张图）
│  ├─ AddMedalViewModel.cs    #   添加/修改牌子表单
│  ├─ MedalSongRowViewModel.cs #  牌子表单里的一行需求歌曲（勾选 + 目标分数）
│  ├─ MedalSongPickerViewModel.cs # 选歌页
│  ├─ MedalSongPickerCardViewModel.cs # 选歌页的单张歌曲卡片（带勾选态）
│  ├─ MedalDetailViewModel.cs #   牌子详情页
│  ├─ MedalSongStatusViewModel.cs # 详情页里的一行完成状态（当前/目标分数）
│  └─ SettingsViewModel.cs    #   设置页
├─ View/                      # 对应的 UserControl 界面
├─ Theme/
│  ├─ Light.xaml              # 浅色主题的全部颜色（淡蓝白粉）
│  └─ Dark.xaml               # 深色主题的全部颜色
└─ App.xaml                   # 全局资源：主题字典 + VM→View 的 DataTemplate 映射

Arcaea_B50_Tool.Tests/        # xUnit 测试（配色/算法/数据读写/导航状态机）
installer/                    # Inno Setup 安装包脚本 + 一键构建
```

运行时会在 exe 同目录生成/使用：

```
Data/songs.json         # 所有成绩
Data/settings.json      # 设置（主题、自启）
Data/medals.json        # 所有牌子（图片文件名 + 需求歌曲与目标分数）
Image/Base/曲名.jpg     # 曲绘，按上传时那份原样存（扩展名按图片真实格式，可能是 png/webp…）
Image/Thumbs/曲名.jpg   # 加载用的缩略图缓存（192 宽，删掉会自动重建）
Image/Medals/medal_*.png # 牌子图片，文件名由服务生成（medal_时间戳_随机串.扩展名）
Image/default.png       # 没传曲绘时的兜底图，构建时自动复制过来
B50/snapshots.json      # 所有 B50 快照，合存在这一个文件里（顶层数组，每条自带 Date）
B50/yyyy-MM-ddB50.png   # 同一天快照排成海报长图（2 倍分辨率）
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

全部集中在 `Model/B50Service.cs`，常量集中在类的开头，想改规则只动那里：

```
单曲 ptt（通关奖励一律 +0.2）：
  分数 ≥ 10,000,000：             定数 + 2 + 0.2
  9,800,000 ≤ 分数 < 10,000,000：定数 + 1 + (分数 − 9,800,000) / 200,000 + 0.2
  分数 < 9,800,000：              max(0, 定数 + (分数 − 9,500,000) / 300,000 + 0.2)

总  ptt = (Best50 总和 + Best10 总和) / 60
```

- 计算流程：读全部成绩 → 每首算单曲 ptt → 按 ptt 从高到低排序 → 取前 50 → 代入总公式。Best10 里的每首歌被数了两次，相当于"前 10 首有两倍权重"。
- 分数超过一千万（比如带物量奖励的 10,010,000）按一千万封顶参与计算，就是一个 `Math.Min`。
- 通关奖励：真实游戏里取决于通关状态（没通关没有奖励），本工具没有这个字段，一律按 +0.2 计算，相当于默认全部通关。以后想区分，给 `SongData` 加个通关字段、在 `SinglePtt` 里分个支就行。
- 成绩不足 10 首时公式照常套用（Best10 就是现有的全部成绩）；因为除数固定是 60，曲目很少时总 ptt 会明显偏低，凑满 50 首才正常。
- 定数使用录入的 `Level` 字段，不做真实性校验。

## 4. 快照（生成B50）

点"生成并保存 B50"时：

1. `ComputeCurrent()` 算出当前 B50；
2. `Save()` 把快照写进 **`B50/snapshots.json`——所有快照合存在这一个文件里**（顶层是快照数组，每条自带 `Date`，趋势图就是靠解析日期排出时间轴的）。同一天重复生成会**替换当天那条**，其余快照原样保留，即一天仍只有一份快照。整个文件先写 `.tmp` 再原子替换，写一半崩了不会留下半截 JSON；
3. 保存完成事件 `SnapshotSaved` 带上快照抛给视图，视图用 `B50PosterExporter.Save` 排一张**海报长图**导出成 `B50/yyyy-MM-ddB50.png`：顶部统计 + 卡片墙 + 落款，铺一层淡蓝白粉渐变底，按 2 倍分辨率渲染（`RenderTargetBitmap`：建位图、`Render(visual)`、PNG 编码器落盘）。海报是 **离屏排版**的——根节点自带不透明背景和渐变，不依赖当前窗口，也不受深浅色主题影响。注意 PNG 仍按快照日期命名（不能从 JSON 路径推——JSON 已经合并成 snapshots.json 了，否则所有日期的海报会互相覆盖）；
4. 弹窗列出 JSON 和 PNG 路径，选"是"用 `Process.Start`（`UseShellExecute = true`）在资源管理器里打开 B50 文件夹。顶部还有常驻的"打开B50文件夹"按钮，走同一个 `B50Service.OpenFolder()`。

> **旧文件自动迁移**：早期版本一天一个 `yyyy-MM-ddB50.json`。`B50Service` 在首次读/写时会检查：`snapshots.json` 还不存在、但目录里有旧的按天 JSON，就把它们逐个反序列化、按日期排序合并进 `snapshots.json`，迁移成功的旧文件删除；损坏的旧文件不迁移也不删除，留在原地由用户处理。迁移是幂等的，只在合并文件缺失时执行。
>
> 合并文件损坏时：读取路径（`LoadAll`）当作没有快照、不抛异常；保存路径会先把损坏文件改名留底（`snapshots.corrupt-时间戳.bak`）再写新文件——原子写已经挡住了"写一半"的损坏，留底防的是外部因素，万一还能手工救回。
>
> 导出前 VM 会先 `await` 卡片墙所有曲绘的加载任务（`B50EntryViewModel.ImageTask`），把缓存捂热再同步排版；否则海报会带着一片空白卡片出门——图片是异步解码的，排版是同步的，不等就来不及。
>
> 视图逻辑为什么写在 code-behind：导出图片需要引用视觉元素 / 需要弹窗，MVVM 里 ViewModel 不该碰 UI 对象，所以 VM 只抛"保存完成"事件，视图订阅后干活。这也是"事件跨层传话"的第二次应用。

JSON 结构（`Model/B50Snapshot.cs`，`B50/snapshots.json` 顶层是它的数组）：

```json
[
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
]
```

## 5. B50 趋势图（LiveCharts2）

用了 [LiveCharts2](https://github.com/beto-rodriguez/LiveCharts2)（NuGet 包 `LiveChartsCore.SkiaSharpView.WPF`）。它的思路和 WPF 原生 MVVM 一致：图表控件暴露 `Series`、`XAxes`、`YAxes` 三个可绑定属性，ViewModel 里直接给数据：

```csharp
Series = [ new LineSeries<double> { Values = ..., Stroke = 粉色画刷, Fill = null, GeometrySize = 10 } ];
XAxes  = [ new Axis { Labels = 日期字符串数组, LabelsRotation = 30 } ];
YAxes  = [ new Axis { Name = "B50" } ];
```

`ChartB50ViewModel` 构造时读 `B50Service.LoadAll()`（按日期升序），X 轴是日期（显示 `MM-dd`），Y 轴是每天快照的 `TotalPtt`。没有快照时用 `DataTrigger` 显示一句提示而不是空图。

> **三个让"折线图"变回"折线图"的坑**（踩过，都写进注释了）：
> 1. `Fill = null` 必须显式写：`LineSeries` 默认会在折线下方铺一层半透明色块，看起来就是个面积图；
> 2. 折线上的圆点（`GeometryFill`）**不能和 `Stroke` 共用一个 `SolidColorPaint` 实例**——LiveCharts 画几何点时会改写这个画笔的内部状态，共用会让折线下面被填成一大片实心色。各建一份就没事；
> 3. `LineSmoothness = 0`：默认的平滑曲线是带切线的三次贝塞尔，在斜率变化处会**过冲**——实测 13.122 → 13.129 那段，曲线最高点比 13.129 还高约 0.0037 ptt，图上凭空冒出一个你没打出来过的成绩。成绩趋势图必须用直线段（曲率调小只是概率上少过冲，不能保证）。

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
- 难度色（PST 浅蓝 / PRS 浅绿 / FTR 紫 / BYD 红，以及自定义难度的 Eternal 淡白紫、Inscribed 深蓝）不属于主题，单独放在 `Model/DifficultyPalette.cs`，两处卡片共用。画刷是静态缓存 + Frozen 的：卡片 VM 的属性 getter 每次都调 `For()`，现场 new 画刷会让卡片墙刷新时造一堆垃圾对象。

## 7. 设置与开机自启

- 设置就两项（`IsDarkTheme`、`AutoStart`），保存为 `Data/settings.json`。`SettingsViewModel` 里用 CommunityToolkit 的 `partial void OnXxxChanged(bool)` 钩子：属性一变，立刻生效 + 落盘。
- 开机自启没有用任务计划程序，而是写当前用户的注册表 Run 键（`HKCU\Software\Microsoft\Windows\CurrentVersion\Run`），值是 `"exe完整路径"`：

  ```csharp
  using RegistryKey key = Registry.CurrentUser.OpenSubKey(RunKeyPath, true);
  key.SetValue("Arcaea_B50_Tool", $"\"{Environment.ProcessPath}\"");
  // 取消自启 = key.DeleteValue("Arcaea_B50_Tool", false);
  ```

  取消勾选即删除该键，不会留下残留。因为写在 HKCU，只对当前用户生效，也不需要管理员权限。注意：**Debug 目录变了（路径变了）旧的注册表值就失效了**，需要重新勾一次。

## 8. 曲绘加载与性能

`Model/CoverImageStore.cs` 是唯一的曲绘入口：按「曲名 + 支持的扩展名」（`Extensions`）找图，找不到回退 `Image/default.png`，再没有就返回 null（卡片显示空白而不是崩溃）。曲绘一多最容易出的两个问题是**启动慢**和**图片要等一会儿才出来**，这里的对策是：

- **缩略图缓存（存原图、加载时压缩）**：原图动辄 2048×2048、几 MB，实测解码一张要 30ms 上下（给 `DecodePixelWidth` 也救不了多少，JPEG 得先整张读进来），一百张就是好几秒。所以首次加载会把原图降采样成 192 宽的缩略图写进 `Image/Thumbs/`，之后只读这个几十 KB 的小图（1～3ms）。`Image/Base/` 里永远是用户上传的原文件，一个字节都不改。
- **异步 + 不占用线程等锁**：`LoadAsync` 全程 `async`，等信号量用 `WaitAsync` 而不是 `Wait`。这条是被实测逼出来的：卡片墙一次发起上百个加载，用同步 `Wait` 会把线程池线程全堵在信号量上（线程池补线程很慢），同一批 40 张图要 **9 秒**，换成异步等待只要 **0.3 秒**。
- **去重 + 限流**：内存按「路径 + 修改时间 + 目标宽度」缓存解码结果（`ConcurrentDictionary`），同一张图——比如几十首没传曲绘的歌共用兜底图——只解一次；`SemaphoreSlim` 把同时解码数限在 4，免得几百张卡片一起抢磁盘。重新上传曲绘后调 `Invalidate(曲名)` 清掉缓存和缩略图，否则界面还会显示旧图。
- **降采样尺寸**：卡片上曲绘只显示 78 逻辑像素宽，`ThumbnailWidth = 192` 有 2 倍余量，海报导出按 2 倍渲染也够；表单预览另走 `LoadPreviewAsync`（`PreviewWidth = 600`），拿 192 的缩略图撑到 300 会糊。

解码完调用 `Freeze()` 冻结位图：冻结后的对象不可修改但**可以跨线程访问**（线程池解码、UI 线程使用正是靠它）。注意卡片 ViewModel 因此放弃了主构造函数、改用显式构造函数，以便在构造时发起异步加载。

海报导出要同步拿图，走 `LoadNow`：内部直接等异步版的结果（`GetAwaiter().GetResult()`），续体都带 `ConfigureAwait(false)` 所以跑在线程池上，不会和 UI 线程互等。

> 实测（98 张真实曲绘）：冷启动生成全部缩略图 **1.8 秒**；之后每次启动只读缩略图，一张 1～3ms。缩略图尺寸改了要删掉 `Image/Thumbs/` 让它重建。

滚动条也做了主题化：`App.xaml` 里有一个无 key 的隐式 `ScrollBar` 样式（横向纵向都适配），细圆角、颜色取自主题的 `ScrollBarThumb`/`ScrollBarThumbHover`，悬停变粉、拖动变主题粉。

分数显示 `09'984'058` 的格式是先把分数补成 8 位（`D8`），再按 2-3-3 插入撇号，逻辑在两个卡片 ViewModel 的 `ScoreText`。

## 9. 编辑与删除是怎么串起来的

「查看信息」页每张卡本身就是个 `Button`，绑 `EditSongCommand`；右上角还有个小 `✕` 按钮绑 `DeleteSongCommand`。**按钮套按钮是安全的**：鼠标点击时命中测试只会给内层的 ✕，不会同时触发外层卡片的"跳编辑"。

编辑跳转没有用导航框架，靠的是 C# 事件，分三步：

1. `GetInfoViewModel` 只声明 `public event Action<SongData>? EditRequested;` 并在命令里 `Invoke`，它**不知道**主窗口存在；
2. `MainViewModel` 在创建查看信息页 VM 时订阅：`viewModel.EditRequested += OpenEditorFor;`，VM 被丢弃时订阅随 GC 一起消失；
3. `OpenEditorFor(song)` 里 `new AddInfoViewModel(song)` 进入编辑模式（构造函数把原记录填进表单、标题变"编辑曲目"、按钮变"保存修改"）。

有个小机关：`OnIsAddInfoChanged` 的默认逻辑是"切到添加曲目页就建一个空表单"，而编辑跳转也要把 `IsAddInfo` 置 true，会撞车。所以用 `_skipNextAddInfoReset` 标志跳过一次默认行为，再手动把编辑版 VM 放进 `CurrentView`。修改保存成功后 `AddInfoViewModel` 触发 `EditFinished` 事件，主窗口把它接回查看信息页，整个循环闭合。

删除走 `AddInfoModel.DeleteInfo`：从 `songs.json` 里按「曲名+难度」移除记录；**只有当没有别的同名歌曲还在用这张曲绘时**才删掉曲绘文件（按 `Extensions` 遍历，扩展名可能是 jpg 也可能是 png/webp）。编辑保存走 `UpdateInfo`：新曲名+难度不能和其它记录撞车；只改名不换图会把曲绘跟着改名（旧曲名还有别的难度在用就**复制**一份，别把人家图搬走），换了图则写新删旧（顺手清掉别的扩展名的旧文件，否则加载时可能挑到旧的）；录入时间 `Created` 保持不变。两种写入都走 `SongDataService.SaveAll` 原子替换，失败时把原因放进 `LastError` 让界面照实显示——不要用"可能是曲名重复"这种含糊提示盖住真正的错因。

「生成B50」页的卡片和「查看信息」页共用同一张卡片：模板被提取成 `App.xaml` 里带 `x:Key="SongCardTemplate"` 的资源，两个页面的 `ItemsControl.ItemTemplate` 都引用它。共用的前提是两边的卡片 ViewModel 暴露**同名属性**（`SongName`/`Difficulty`/`Level`/`ScoreText`/`PttText`/`DifficultyBrush`/`Image`/`ShowDelete`），页面 ViewModel 也都提供 `EditSongCommand`/`DeleteSongCommand` 和 `EditRequested` 事件——B50 页的快照里只存了「曲名+难度」，点击时用它去 `songs.json` 找回原记录再交给主窗口编辑。`ShowDelete` 是给海报导出用的：同一张模板排海报时把删除按钮藏掉。

两处布局细节保证卡片**严格等宽等高、不被内容撑变形**：一是 `Button` 默认 `HorizontalContentAlignment="Center"`，会把内容按"期望宽度"居中——短曲名的卡内容窄就显得窄，必须改成 `"Stretch"` 让 Border 永远撑满格子；二是文字区必须用**带宽度约束的容器**（`Grid` 的 `*` 列 + `TextTrimming`），不能裸用横向 `StackPanel`——`StackPanel` 会按子元素的完整文本宽度测量，长曲名会把卡片撑得比格子更宽。查看信息页顶部的搜索框绑定 `SearchText`（`UpdateSourceTrigger=PropertyChanged` 边打字边过滤），正则写错时退回普通“包含”匹配。

## 10. 牌子（自定义成就）

牌子 = **一张图片 + 一组需求歌曲**（每首带一个目标分数）。牌子没有名字，图片就是它的身份。

**数据**（`Model/Medal.cs`、`Model/MedalService.cs`）：记录存在 `Data/medals.json`，每条牌子有稳定 `Id`（Guid，增删改都按它定位，不靠图片文件名或曲目列表去猜）、`ImageFile`（图片在 `Image/Medals/` 下的文件名）、`Created` 和 `Songs`（`MedalSong`：曲名 + 难度 + `TargetScore`）。图片文件名由服务生成（`medal_时间戳_随机串.扩展名`），扩展名按魔数识别——和曲绘共用 `AddInfoModel.DetectExtension` 那一套。写入走原子替换；读到损坏的 medals.json 时**写路径直接中止**（和 AddInfoModel 同一原则：不把用户剩下能救的数据一起覆盖掉），读路径当作空列表。牌子图片的加载单独走 `MedalImageStore`：牌子数量少，不需要曲绘那套缩略图体系，只要异步解码 + 按「路径 + 修改时间」缓存 + 限流，换图/删图后 `Invalidate` 清缓存。

**页面流**（都在"牌子"板块内换 `CurrentView`，侧边栏"牌子"保持点亮）：

```
牌子列表（一行两个、整张卡只有图片）
  ├─ 点卡片 ──────────→ 详情页：牌子图片 + 未完成/已完成列表（当前分数 / 目标分数）
  │                        ├─ 修改牌子 ──→ 编辑表单 ──保存──→ 回到这个牌子的详情页
  │                        └─ 删除牌子 ──（确认）──→ 回列表页
  └─ 添加牌子 ────────→ 添加表单：第一栏上传图片，下方需求歌曲列表
                           └─ 添加歌曲 ──→ 选歌页 ──完成──→ 回到同一个表单实例
```

几个关键设计：

- **选歌页直接操作表单的列表**：`MedalSongPickerViewModel` 构造时拿着 `AddMedalViewModel` 的引用，点卡片就调表单的 `ToggleSong`（勾选 = 加一行、取消 = 移除一行），卡片的对勾高亮实时跟着变。表单实例由 `MainViewModel` 的 `_medalEditor` 字段暂存——选歌页只是换掉 `CurrentView`，表单没被丢弃，点"完成"原样换回来，已勾的歌和目标分数都还在。离开牌子板块（点别的导航）时 `_medalEditor` 置空作废。
- **选歌页 = 查看信息的卡片墙 + 勾选态**：把 `songs.json` 里每首歌每个难度的谱面信息（曲绘/曲名/难度/定数/分数/ptt）排成一行 5 个的卡片，已勾选的卡片粉边 + 右上角对勾；顶部搜索框和查看信息页同一套正则过滤。而表单里的列表只展示**曲名 + 难度 + 目标分数输入框**——选歌用卡片，录入目标分数用紧凑列表，各干各的。
- **目标分数在保存时统一校验**：每行必须填 1 ~ 10,010,000 的分数（和曲目分数同一套上限，允许输入 `09'800'000` 这种带撇号的显示格式）。新增牌子必须传图片；修改牌子不换图则沿用原图片文件（`UpdateMedal` 里 `ImageData` 为空就不动图），换了图先写新图、成功后再删旧图，不留孤儿文件。
- **完成状态现查，不落库**：详情页的"当前分数"每次打开都从 `songs.json` 按「曲名+难度」现查——成绩是活的，牌子记录里只存目标。当前分数 ≥ 目标分数即"已完成"，歌还没录入算未完成；列表按未完成在前、已完成后分组，顶部显示"已完成 X / N"。
- **取消勾选即移除**：表单列表每行的勾选框取消勾选时，行 VM 通过 `RequestRemove` 事件通知表单把自己从集合里移除（行 VM 不直接持有集合，移除逻辑留在表单那边）。

## 常见修改点

| 想改什么 | 去哪改 |
| --- | --- |
| 主题颜色 | `Theme/Light.xaml` / `Theme/Dark.xaml` |
| 难度颜色 | `Model/DifficultyPalette.cs` |
| B50 公式 | `Model/B50Service.cs` 顶部三个常量与 `ComputeCurrent()` |
| 快照存储规则 | `B50Service.Save()`（合并文件、同日替换、旧文件迁移都在这） |
| 卡片尺寸/每行列数 | 对应 View 的 `Height="80"`、`UniformGrid Columns="5"` |
| 牌子卡片尺寸/每行列数 | `MedalsView.xaml` 的 `Height="240"`、`UniformGrid Columns="2"` |
| 牌子目标分数上限 | `MedalSongRowViewModel.TryGetTargetScore()` |
| 图表样式 | `ViewModel/ChartB50ViewModel.cs` 的颜色与 Axis 设置（`Fill = null` 别去掉） |
| 缩略图尺寸 | `CoverImageStore.ThumbnailWidth`，改完删掉 `Image/Thumbs/` |
| 支持的曲绘格式 | `CoverImageStore.Extensions` 和 `AddInfoModel.DetectExtension` **两处一起改** |
| 海报排版 | `Model/B50PosterExporter.cs` |
