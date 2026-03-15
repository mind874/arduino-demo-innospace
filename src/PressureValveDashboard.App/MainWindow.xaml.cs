using System.Windows;
using System.Windows.Data;
using System.Windows.Media;
using LiveChartsCore.SkiaSharpView.WPF;

namespace PressureValveDashboard.App;

public partial class MainWindow : Window
{
    public MainWindow()
    {
        InitializeComponent();
        InitializeChart();
    }

    private void InitializeChart()
    {
        var chart = new CartesianChart
        {
            Background = Brushes.Transparent,
            BorderThickness = new Thickness(0)
        };

        chart.SetBinding(CartesianChart.SeriesProperty, new Binding("PressureSeries"));
        chart.SetBinding(CartesianChart.XAxesProperty, new Binding("XAxes"));
        chart.SetBinding(CartesianChart.YAxesProperty, new Binding("YAxes"));

        ChartHost.Content = chart;
    }
}
