using System.IO;
using System.Windows;
using System.Windows.Media.Imaging;
using Arcaea_B50_Tool.Model;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using Microsoft.Win32;
using Newtonsoft.Json;

namespace Arcaea_B50_Tool.ViewModel;

public partial class VersionCardViewModel : ObservableObject
{
    public SongVersion Version { get; }
    public int Count { get; }
    [ObservableProperty] public partial BitmapImage? Image { get; set; }

    public VersionCardViewModel(SongVersion version, int count)
    {
        Version = version;
        Count = count;
        if (VersionLibrary.CoverPath(version.ImageFile) is string path)
            _ = LoadCoverAsync(path);
    }

    private async Task LoadCoverAsync(string path)
    {
        try { Image = await Task.Run(() => CoverImageStore.DecodePreview(File.ReadAllBytes(path))); }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }
    }
}

public partial class VersionSongViewModel(SongData song, string? versionName) : SongCardViewModel(song)
{
    public string Description => $"{SongName} · {Difficulty} · {versionName ?? "未分配"}";
    [ObservableProperty] public partial bool IsSelected { get; set; }
}

public partial class VersionsViewModel : ObservableObject
{
    private VersionLibrary? _library;
    private List<VersionSongViewModel> _all = [];
    private byte[]? _cover;
    public event Action<SongData>? EditRequested;

    [ObservableProperty] public partial List<VersionCardViewModel> Versions { get; set; } = [];
    [ObservableProperty] public partial List<VersionSongViewModel> Cards { get; set; } = [];
    [ObservableProperty] public partial string Error { get; set; } = "";
    [ObservableProperty] public partial string SearchText { get; set; } = "";
    [ObservableProperty] public partial string Name { get; set; } = "";
    [ObservableProperty] public partial string CoverLabel { get; set; } = "选择封面";
    [ObservableProperty] public partial int SelectedCount { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsList), nameof(IsDetail), nameof(CanDelete))]
    public partial SongVersion? Current { get; set; }
    [ObservableProperty, NotifyPropertyChangedFor(nameof(IsDetail), nameof(CanDelete))]
    public partial bool IsEditing { get; set; }

    public bool IsList => Current == null;
    public bool IsDetail => Current != null && !IsEditing;
    public bool CanDelete => IsEditing && Versions.Any(v => v.Version.Id == Current?.Id);

    public VersionsViewModel() => Reload();

    private void Reload(string? openId = null)
    {
        Error = "";
        Current = null;
        IsEditing = false;
        _all = [];
        Cards = [];
        Versions = [];
        _library = null;
        try
        {
            _library = new VersionLibrary();
            var counts = _library.Songs.Where(s => s.Version != null).CountBy(s => s.Version!).ToDictionary();
            Versions = _library.Versions.Select(v => new VersionCardViewModel(v, counts.GetValueOrDefault(v.Id))).ToList();
            if (Versions.Find(v => v.Version.Id == openId) is { } card) Open(card);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            Error = $"无法读取版本或成绩，已停止编辑。{e.Message}";
        }
    }

    [RelayCommand]
    private void Add()
    {
        if (_library != null) Show(new SongVersion(Guid.NewGuid().ToString("N"), ""), true);
    }

    [RelayCommand]
    private void Open(VersionCardViewModel card) => Show(card.Version, false);

    [RelayCommand]
    private void Edit() => Show(Current!, true);

    [RelayCommand]
    private void Back() => Reload(CanDelete ? Current?.Id : null);

    private void Show(SongVersion version, bool edit)
    {
        Error = "";
        Current = version;
        IsEditing = edit;
        Name = version.Name;
        _cover = null;
        CoverLabel = version.ImageFile == null ? "选择封面" : "更换封面";
        var names = Versions.ToDictionary(v => v.Version.Id, v => v.Version.Name);
        _all = _library!.Songs.Where(s => edit || s.Version == version.Id)
            .OrderByDescending(s => B50Service.SinglePtt(s))
            .Select(s => new VersionSongViewModel(s, names.GetValueOrDefault(s.Version ?? ""))
            {
                IsSelected = s.Version == version.Id
            }).ToList();
        SearchText = "";
        Filter();
        CountSelection();
    }

    partial void OnSearchTextChanged(string value) => Filter();

    private void Filter() => Cards = GetInfoViewModel.FilterByName(_all, SearchText).ToList();

    private void CountSelection() => SelectedCount = _all.Count(c => c.IsSelected);

    [RelayCommand]
    private void ClickSong(VersionSongViewModel card)
    {
        if (IsEditing)
        {
            card.IsSelected = !card.IsSelected;
            CountSelection();
        }
        else EditRequested?.Invoke(card.SongData!);
    }

    [RelayCommand]
    private void SelectAll() => SelectVisible(true);

    [RelayCommand]
    private void ClearSelection() => SelectVisible(false);

    private void SelectVisible(bool selected)
    {
        if (!IsEditing) return;
        foreach (var card in Cards) card.IsSelected = selected;
        CountSelection();
    }

    [RelayCommand]
    private void ChooseCover()
    {
        OpenFileDialog dialog = new() { Title = "选择版本封面", Filter = "图片|*.jpg;*.jpeg;*.png;*.gif;*.bmp;*.webp" };
        if (dialog.ShowDialog() != true) return;
        try
        {
            var bytes = File.ReadAllBytes(dialog.FileName);
            if (AddInfoModel.DetectExtension(bytes) == null || CoverImageStore.DecodePreview(bytes) == null)
                throw new ArgumentException("无法读取此图片，请重新选择。");
            _cover = bytes;
            CoverLabel = "已选封面 · 重选";
            Error = "";
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or ArgumentException)
        {
            Error = e.Message;
        }
    }

    [RelayCommand]
    private void Save()
    {
        if (Current == null || !IsEditing) return;
        var selected = _all.Where(c => c.IsSelected).Select(c => c.SongData!).ToHashSet();
        int moves = selected.Count(s => s.Version != null && s.Version != Current.Id);
        if (moves > 0 && !Confirm($"有 {moves} 个谱面属于其他版本，确定将它们移至当前版本吗？")) return;
        Commit(selected, false);
    }

    [RelayCommand]
    private void Delete()
    {
        if (CanDelete && Confirm($"确定删除「{Current!.Name}」吗？所有谱面和成绩都会保留。"))
            Commit([], true);
    }

    private static bool Confirm(string text) => MessageBox.Show(text, "版本", MessageBoxButton.YesNo,
        MessageBoxImage.Question, MessageBoxResult.No) == MessageBoxResult.Yes;

    private void Commit(HashSet<SongData> selected, bool delete)
    {
        try
        {
            var version = Current! with { Name = Name };
            _library!.Save(version, selected, _cover, delete);
            Reload(delete ? null : version.Id);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException or ArgumentException)
        {
            Error = $"保存失败，{e.Message}";
        }
    }
}
