using ClosedXML.Excel;
using ZkAttendance.Core.Domain;

namespace ZkAttendance.Core.Io;

/// <summary>Round-trips the full Employee list to/from a plain .xlsx
/// workbook, so Danish can bulk-edit salaries/allowances in Excel (which
/// he already does for payroll - see PayrollCalculator's own docs) rather
/// than one row at a time in the app, and keep an offline backup of the
/// employee list.</summary>
public static class EmployeeExcelIO
{
    private static readonly string[] Headers =
    [
        "Id", "Name", "DeviceEnrollId", "AttendanceCode", "BaseMonthlySalary",
        "Shift", "CustomShiftMinutes", "Category", "LunchAllowancePerDay",
        "TransportAllowancePerDay", "BreakfastAllowancePerDay", "DinnerAllowancePerDay", "IsActive",
    ];

    public static void Export(string filePath, IEnumerable<Employee> employees)
    {
        using var workbook = new XLWorkbook();
        var sheet = workbook.Worksheets.Add("Employees");

        for (var col = 0; col < Headers.Length; col++)
        {
            sheet.Cell(1, col + 1).Value = Headers[col];
        }

        var row = 2;
        foreach (var e in employees)
        {
            sheet.Cell(row, 1).Value = e.Id;
            sheet.Cell(row, 2).Value = e.Name;
            sheet.Cell(row, 3).Value = e.DeviceEnrollId ?? string.Empty;
            sheet.Cell(row, 4).Value = e.AttendanceCode ?? string.Empty;
            sheet.Cell(row, 5).Value = e.BaseMonthlySalary;
            sheet.Cell(row, 6).Value = e.Shift.ToString();
            sheet.Cell(row, 7).Value = e.CustomShiftMinutes?.ToString() ?? string.Empty;
            sheet.Cell(row, 8).Value = e.Category.ToString();
            sheet.Cell(row, 9).Value = e.LunchAllowancePerDay;
            sheet.Cell(row, 10).Value = e.TransportAllowancePerDay;
            sheet.Cell(row, 11).Value = e.BreakfastAllowancePerDay;
            sheet.Cell(row, 12).Value = e.DinnerAllowancePerDay;
            sheet.Cell(row, 13).Value = e.IsActive;
            row++;
        }

        sheet.Columns().AdjustToContents();
        workbook.SaveAs(filePath);
    }

    /// <summary>Reads employees back out of a workbook built by
    /// <see cref="Export"/> (or hand-edited, as long as the header row's
    /// column order is kept). A non-zero "Id" means "update this existing
    /// employee"; blank/zero means "this is a new employee" - the caller
    /// (EmployeesViewModel) decides Insert vs Update from that.</summary>
    public static IReadOnlyList<Employee> Import(string filePath)
    {
        using var workbook = new XLWorkbook(filePath);
        var sheet = workbook.Worksheets.First();

        var employees = new List<Employee>();
        var row = 2;
        while (!sheet.Cell(row, 2).IsEmpty()) // Name column - a blank row ends the data
        {
            var id = sheet.Cell(row, 1).TryGetValue(out int parsedId) ? parsedId : 0;
            var shift = Enum.TryParse<StandardShift>(sheet.Cell(row, 6).GetString(), out var parsedShift)
                ? parsedShift : StandardShift.ElevenHours;
            var category = Enum.TryParse<EmployeeCategory>(sheet.Cell(row, 8).GetString(), out var parsedCategory)
                ? parsedCategory : EmployeeCategory.Regular;
            var customShiftMinutes = int.TryParse(sheet.Cell(row, 7).GetString(), out var csm) ? csm : (int?)null;
            var isActive = sheet.Cell(row, 13).IsEmpty() || (sheet.Cell(row, 13).TryGetValue(out bool parsedActive) && parsedActive);

            employees.Add(new Employee
            {
                Id = id,
                Name = sheet.Cell(row, 2).GetString(),
                DeviceEnrollId = NullIfBlank(sheet.Cell(row, 3).GetString()),
                AttendanceCode = NullIfBlank(sheet.Cell(row, 4).GetString()),
                BaseMonthlySalary = sheet.Cell(row, 5).TryGetValue(out decimal salary) ? salary : 0m,
                Shift = shift,
                CustomShiftMinutes = shift == StandardShift.Custom ? customShiftMinutes : null,
                Category = category,
                LunchAllowancePerDay = sheet.Cell(row, 9).TryGetValue(out decimal lunch) ? lunch : 0m,
                TransportAllowancePerDay = sheet.Cell(row, 10).TryGetValue(out decimal transport) ? transport : 0m,
                BreakfastAllowancePerDay = sheet.Cell(row, 11).TryGetValue(out decimal breakfast) ? breakfast : 0m,
                DinnerAllowancePerDay = sheet.Cell(row, 12).TryGetValue(out decimal dinner) ? dinner : 0m,
                IsActive = isActive,
            });

            row++;
        }

        return employees;
    }

    private static string? NullIfBlank(string s) => string.IsNullOrWhiteSpace(s) ? null : s;
}
