using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;
using LiveChartsCore;
using LiveChartsCore.SkiaSharpView;
using LiveChartsCore.SkiaSharpView.Painting;
using SkiaSharp;

namespace Arcaea_B50_Tool.ViewModel
{
    public partial class ChartB50ViewModel : ObservableObject
    {
        private static readonly SKColor LineColor = new(0xF2, 0x91, 0xB5);      // 主题粉
        private static readonly SKColor TextColor = new(0x8A, 0x9B, 0xAE);      // 坐标文字
        private static readonly SKColor SeparatorColor = new(0x9A, 0xA8, 0xB8); // 网格线

        [ObservableProperty] public partial ISeries[] Series { get; set; } = [];
        [ObservableProperty] public partial Axis[] XAxes { get; set; } = [];
        [ObservableProperty] public partial Axis[] YAxes { get; set; } = [];
        [ObservableProperty] public partial bool HasData { get; set; }

        public ChartB50ViewModel()
        {
            List<Arcaea_B50_Tool.Model.B50Snapshot> snapshots = new Arcaea_B50_Tool.Model.B50Service().LoadAll();
            if (snapshots.Count == 0) return;

            HasData = true;
            var linePaint = new SolidColorPaint(LineColor, 3);
            var axisPaint = new SolidColorPaint(TextColor);

            Series =
            [
                new LineSeries<double>
                {
                    Name = "B50",
                    Values = snapshots.Select(s => s.TotalPtt).ToArray(),
                    Stroke = linePaint,
                    Fill = null,
                    GeometrySize = 10,
                    GeometryFill = linePaint,
                    GeometryStroke = new SolidColorPaint(SKColors.White, 2),
                },
            ];

            XAxes =
            [
                new Axis
                {
                    Labels = snapshots.Select(s => s.Date.ToString("MM-dd")).ToArray(),
                    LabelsRotation = 30,
                    LabelsPaint = axisPaint,
                    MinStep = 1,
                    UnitWidth = 1,
                },
            ];

            YAxes =
            [
                new Axis
                {
                    Name = "B50",
                    LabelsPaint = axisPaint,
                    SeparatorsPaint = new SolidColorPaint(SeparatorColor, 1),
                },
            ];
        }
    }
}
