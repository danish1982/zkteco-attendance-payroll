using System;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Platform.Storage;
using ZkAttendance.App.ViewModels;

namespace ZkAttendance.App.Views;

public partial class EmployeesView : UserControl
{
    public EmployeesView()
    {
        InitializeComponent();
    }

    private static readonly FilePickerFileType ExcelFileType = new("Excel Workbook") { Patterns = ["*.xlsx"] };

    private async void OnExportClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null || DataContext is not EmployeesViewModel viewModel)
        {
            return;
        }

        var file = await topLevel.StorageProvider.SaveFilePickerAsync(new FilePickerSaveOptions
        {
            Title = "Export Employees to Excel",
            SuggestedFileName = "employees.xlsx",
            DefaultExtension = "xlsx",
            FileTypeChoices = [ExcelFileType],
        });

        if (file is not null)
        {
            viewModel.ExportToExcel(file.Path.LocalPath);
        }
    }

    private async void OnImportClick(object? sender, RoutedEventArgs e)
    {
        var topLevel = TopLevel.GetTopLevel(this);
        if (topLevel is null || DataContext is not EmployeesViewModel viewModel)
        {
            return;
        }

        var files = await topLevel.StorageProvider.OpenFilePickerAsync(new FilePickerOpenOptions
        {
            Title = "Import Employees from Excel",
            AllowMultiple = false,
            FileTypeFilter = [ExcelFileType],
        });

        if (files.Count > 0)
        {
            viewModel.ImportFromExcel(files[0].Path.LocalPath);
        }
    }
}
