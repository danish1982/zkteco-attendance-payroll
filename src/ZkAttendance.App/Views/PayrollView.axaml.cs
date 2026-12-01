using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ZkAttendance.App.ViewModels;

namespace ZkAttendance.App.Views;

public partial class PayrollView : UserControl
{
    public PayrollView()
    {
        InitializeComponent();
    }

    private void OnPrintPaySlipClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not PayrollViewModel viewModel)
        {
            return;
        }

        var filePath = viewModel.GeneratePaySlip();
        if (filePath is not null)
        {
            Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
        }
    }

    private void OnViewAttendanceDetailClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not PayrollViewModel viewModel)
        {
            return;
        }

        var detailViewModel = viewModel.BuildAttendanceDetail();
        if (detailViewModel is null)
        {
            return;
        }

        var window = new AttendanceDetailWindow { DataContext = detailViewModel };
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is Window owner)
        {
            window.Show(owner);
        }
        else
        {
            window.Show();
        }
    }
}
