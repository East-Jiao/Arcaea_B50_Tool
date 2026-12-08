---
name: arcaea-b50-conventions
description: Arcaea_B50_Tool 这个 WPF 项目的全项目约定——曲绘存取、songs.json 读写、B50 算法、主题切换、MVVM 导航、共享卡片模板。改动这个仓库里的任何 Model/ViewModel/View/主题代码前先读它，尤其是涉及曲绘文件、成绩记录增删改、B50 公式、颜色/主题的时候。
---

# Arcaea_B50_Tool 项目约定

WPF (.NET 10, `net10.0-windows`) + MVVM (CommunityToolkit.Mvvm 8.4.2) 的 Arcaea B50 管理工具。

**本文件记录的是「为什么这样写」的约定，不是文件清单。** 具体实现以源码为准；如果要找某个功能的代码位置，README 顶部有目录结构表。

## 硬性约定（违反会出 bug）

### 1. 曲名就是文件名

`曲名` 直接用来拼 `Image/Base/{曲名}{扩展名}`。任何新入口（导入/批量/改名）录入曲名时**必须**先过 `AddInfoModel.IsSafeName`，拦掉非法字符。记录的唯一身份是「曲名 + 难度」的组合，不是单靠曲名。

### 2. 曲绘一律走 CoverImageStore

不要在任何地方自己 `new BitmapImage` 或 `File.ReadAllBytes` 读曲绘。唯一入口是 `Model/CoverImageStore.cs`：

| 场景 | 调用 |
| --- | --- |
| 卡片小图（异步，不卡 UI） | `LoadAsync(曲名)` → 默认 `ThumbnailWidth = 192` |
| 表单里已有的曲绘预览 | `LoadPreviewAsync(曲名)` → 从原图按 `PreviewWidth = 600` 解，别拿缩略图放大 |
| 已有字节（上传预览） | `DecodePreview(bytes)` → `PreviewWidth = 600` |
| 必须同步拿到（海报导出） | `LoadNow(曲名)` |
| 换图/删图后清缓存 | `Invalidate(曲名)` |

`LoadAsync`/`LoadNow` 默认 `fallbackToDefault: true`：没有曲绘就回退 `Image/default.png`，再没有返回 `null`（卡片留白，不崩）。**内部已做异步、并发限流（`SemaphoreSlim`）、磁盘缩略图缓存（`Image/Thumbs/`，192 宽，删掉会自动重建）和内存缓存，不要在外面再包一层。**

两条被实测逼出来的实现约束，改这个文件时别退回去：

- 等信号量必须用 `WaitAsync`，不能用同步 `Wait`：卡片墙一次发起上百个加载，同步等待会把线程池线程全堵在信号量上，同一批 40 张图实测 **9 秒 vs 0.3 秒**（98 张的冷启动从 55 秒降到 1.8 秒）。
- `ThumbnailWidth` 改了就删 `Image/Thumbs/` 重建。`Image/Base/` 里永远是用户上传的原文件，"压缩"只发生在加载路径上。

### 3. 曲绘格式看魔数，不看扩展名

`AddInfoModel.DetectExtension(byte[])` 是唯一判定处，认 JPEG/PNG/GIF/BMP/WEBP 魔数。**历史上就栽在这里**：老代码只认 JPEG 魔数，用户存成 `.jpg` 其实是 PNG 的图被静默丢弃，表现得像"有时候保存不了图片"。

规则：识别出的真实格式直接作为落盘扩展名；识别不出来就**明确返回失败并报"格式不支持"**，绝不假装成功。新增格式时 `CoverImageStore.Extensions` 和 `AddInfoModel.DetectExtension` **两处必须同时改**。

### 4. 同名曲绘是共享的

不同难度可以共用一张曲绘（同曲名）。所以：

- 删除记录：只有**没有别的记录还在用这个曲名**时才删 `Image/Base/{曲名}.*`。
- 改名：旧曲名还被别的难度用着就**复制**一份给新名字，否则才移动（`TransferImages(old, new, copy: stillUsed)`）。
- 换图：写新的、删旧的，并 `CoverImageStore.Invalidate`。

任何"顺手删掉旧图"的改动都要先问一句：还有谁在用？

### 5. songs.json 只能原子写

所有写入走 `SongDataService.SaveAll(List<SongData>)`（写 `.tmp` → `File.Move(overwrite: true)`），返回值是失败原因（null 表示成功），调用方把它放进 `AddInfoModel.LastError` 给界面显示。不要新增 `File.WriteAllText(_jsonFilePath, ...)`——中途崩溃会把整个成绩库写成半截。读取走 `SongDataService` 的加载方法，它已在 IO/JSON 出错时返回空列表而不是抛异常；**但写路径（`AddInfoModel`）遇到损坏的 songs.json 必须拒绝写入**，否则会把用户剩下能救的数据一起覆盖掉。

失败要说得具体：曲名重复、图片格式不支持、写盘失败各有各的提示，别用"可能是曲名重复"含糊过去。

### 6. 颜色必须 DynamicResource

`Theme/Light.xaml` 和 `Theme/Dark.xaml` 是两个**结构相同**的资源字典，同一批 key。界面里引用颜色**一律 `{DynamicResource Key}`**；写成 `{StaticResource}` 会在加载时定死，切主题时不变。

主题切换的机制是整体替换 `Application.Current.Resources.MergedDictionaries[0]`（`SettingsService.ApplyTheme`），所以 Light/Dark 的 key 集合必须保持一致，少一个 key 就会在某个主题下找不到资源。

难度色不属于主题，在 `Model/DifficultyPalette.cs`，返回**缓存的静态 Frozen 画刷**，不要在属性 getter 里 `new SolidColorBrush`。

### 7. 共享卡片模板的契约

`App.xaml` 的 `x:Key="SongCardTemplate"` 被「查看信息」和「生成B50」两个页面共用。任何一边的卡片 ViewModel 都必须暴露同名成员，否则另一个页面静默空白/报错：

属性 `SongName` `Difficulty` `Level` `ScoreText` `PttText` `DifficultyBrush` `Image` `ShowDelete`；命令 `EditSongCommand` `DeleteSongCommand`；事件 `EditRequested`。

`ShowDelete` 是给海报导出用的：`B50PosterExporter` 用同一张模板离屏排海报，把删除按钮藏掉。

### 8. 导航靠 DataTemplate，事件靠 C# event

- 换页面 = 给 `MainViewModel.CurrentView` 赋一个 ViewModel；`App.xaml` 必须有对应 `DataTemplate`。**症状提示**：界面上出现 `Arcaea_B50_Tool.ViewModel.XxxViewModel` 字样，就是模板没注册。
- 子页 → 主窗口的通信不用导航框架，用 `public event Action<T>?`，由 `MainViewModel` 订阅。VM 不应该持有 UI 对象或弹窗；需要弹窗/导出的逻辑放 View 的 code-behind，订阅要写在 `DataContextChanged` 里（`DataContext` 是入可视树后才注入的，构造函数里拿不到）。

### 9. 布局约定（卡片墙）

卡片墙 = `ScrollViewer` + `ItemsControl`（`ItemsPanel` 用 `UniformGrid Columns="5"`）。要点：

- `ItemsControl` 外层 `VerticalAlignment="Top"` 必须写，否则内容被撑到视口高度。
- 卡片不写死 `Width`（撑满 1/5 格），固定 `Height`（等高）。
- `Button` 要设 `HorizontalContentAlignment="Stretch"`，否则短内容会把卡片挤窄。
- 文字区必须是有宽度约束的容器（`Grid` 的 `*` 列 + `TextTrimming`），**不能**裸用横向 `StackPanel`（长曲名会把卡片撑宽）。

### 10. 注释写「为什么」

本仓库的注释风格是解释**动机和踩过的坑**（"为什么不能用 SteamPanel"/"为什么要 OnLoad"），而不是复述代码在干什么。改动时保持这个风格。

## B50 算法

全在 `Model/B50Service.cs`，常量集中在类顶部，改规则只动那里。公式、快照 JSON 结构、海报导出细节见 README 第 3、4 节。改公式只需动 `ComputeCurrent()`。

## 构建与验证

```bash
cd Arcaea_B50_Tool
dotnet build            # 改完至少编过
dotnet test Arcaea_B50_Tool.Tests   # 有测试工程，改动 Model/ViewModel 逻辑后先跑它
dotnet run              # 或直接跑 bin/Debug/net10.0-windows/Arcaea_B50_Tool.exe
```

### 测试工程（Arcaea_B50_Tool.Tests）

xUnit 测试，覆盖：难度配色（DifficultyPalette）、B50 算法边界（SinglePtt/ComputeCurrent）、
songs.json 原子写与损坏保护（SongDataService/AddInfoModel）、曲绘加载/缩略图/Invalidate（CoverImageStore）、
主窗口导航状态机（MainViewModel，死循环回归防线）。

- 被测代码按 `AppDomain.BaseDirectory` 找数据目录，测试里那就是**测试输出目录**；`default.png` 已由 csproj 拷进去。
- 文件型测试共用输出目录下的 `Data/ Image/ B50/`，程序集级禁用了并行（见测试工程 AssemblyInfo.cs），且每个测试**必须自己清理**创建的文件（GUID 唯一命名 + finally 删除）。
- `UseWPF=true` 的测试工程隐式 using 里**没有 System.IO**，用到 File/Path/Directory 的文件要自己 `using System.IO;`。
- 无头测试里没有 `Application.Current`：涉及 `SettingsService.ApplyTheme` 的路径（SettingsViewModel 构造时读到 IsDarkTheme=true 会触发）不能直接测。

### 测试覆盖不到的改动，用离屏验证，不要靠点界面

新增临时 WPF 控制台工程直接 `<Compile Include>` 真实源码来跑断言：

- 建一个临时 `.csproj`：`<UseWPF>true</UseWPF>` + `<EnableDefaultCompileItems>false</EnableDefaultCompileItems>`，把 `Model/*.cs` 用 `<Compile Include>` 链进来。
- **路径坑**：`AppContext.BaseDirectory` 是**该工程的输出目录**，不是项目目录，所以要把样例 `Data/`、`Image/Base/`、`Image/default.png` 拷进输出目录。
- **测试数据坑**：临时文件名带固定前缀，跑前清掉（否则上一轮的残留文件会污染断言）；只有"冷启动"轮清 `Image/Thumbs/`，"热启动"轮必须保留。
- 验证完把临时工程删掉，不要留在仓库里；能沉淀成断言的顺手补进测试工程。

## 常见坑速查

| 现象 | 原因 |
| --- | --- |
| 界面显示类型全名 | `App.xaml` 少了对应 `DataTemplate` |
| 切主题无效 | 用了 `{StaticResource}` 而不是 `{DynamicResource}` |
| 上传图片"成功"但没图 | 格式识别返回 null 却被当成成功 |
| 换了图还显示旧图 | 忘了 `CoverImageStore.Invalidate`，或残留了旧扩展名的文件 |
| 改了缩略图尺寸没生效 | 要删 `Image/Thumbs/` 重建 |
| 某首歌的图被别的难度弄丢了 | 删/改名时没判断同名共享 |
| 别处存的曲绘卡片上找不到 | 只认了 `.jpg`，要遍历 `CoverImageStore.Extensions` |
| 趋势图变成实心面积图 | `Fill` 不是 `null`，或 `GeometryFill` 和 `Stroke` 共用了同一个画笔实例 |
| 折线在两点之间鼓包、比最高成绩还高 | `LineSmoothness` 没设 0：默认平滑曲线会过冲（实测高出约 0.0037 ptt），成绩趋势图只能用直线段 |
| 启动慢、图片要等一会儿才出来 | 缩略图缓存没生效（`Image/Thumbs/` 被删会重建），或 `LoadAsync` 里用了同步 `Wait` 堵住线程池 |
| 点保存没反应/报错含糊 | 看 `AddInfoModel.LastError`，别只看返回的 bool |
