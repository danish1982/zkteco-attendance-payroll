using System.Diagnostics;
using Avalonia.Controls;
using Avalonia.Interactivity;
using ZkAttendance.App.ViewModels;

namespace ZkAttendance.App.Views;

public partial class AttendanceDetailWindow : Window
{
    public AttendanceDetailWindow()
    {
        InitializeComponent();
    }

    private void OnPrintClick(object? sender, RoutedEventArgs e)
    {
        if (DataContext is not AttendanceDetailViewModel viewModel)
        {
            return;
        }

        var filePath = viewModel.GeneratePdf();
        if (filePath is not null)
        {
            Process.Start(new ProcessStartInfo(filePath) { UseShellExecute = true });
        }
    }
}
