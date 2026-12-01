using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using ZkAttendance.Core.Device;
using ZkAttendance.Core.Domain;
using ZkAttendance.Core.Persistence;

namespace ZkAttendance.App.ViewModels;

/// <summary>Pulls attendance logs off the real ZKTeco device and stores
/// them as punches, matched to employees by DeviceEnrollId. See
/// ZkTecoClient's own docs for what's still unverified against real
/// hardware - this screen is where that gets found out.</summary>
public partial class DeviceSyncViewModel : ObservableObject
{
    private readonly AttendancePunchRepository _punchRepository;
    private readonly EmployeeRepository _employeeRepository;

    [ObservableProperty] private string _host = "192.168.1.201";

    // decimal, not int, purely so these bind directly to Avalonia's
    // NumericUpDown.Value (which is decimal?) without a converter.
    [ObservableProperty] private decimal _port = 4370;
    [ObservableProperty] private decimal _commKey;
    [ObservableProperty] private string _status = "Not connected.";
    [ObservableProperty] private bool _isSyncing;

    public DeviceSyncViewModel(AttendancePunchRepository punchRepository, EmployeeRepository employeeRepository)
    {
        _punchRepository = punchRepository;
        _employeeRepository = employeeRepository;
    }

    [RelayCommand]
    private async Task SyncAsync()
    {
        IsSyncing = true;
        Status = $"Connecting to {Host}:{Port}...";

        try
        {
            using var client = await ZkTecoClient.ConnectAsync(Host, (int)Port, (int)CommKey);

            Status = "Connected - downloading attendance logs...";
            var records = await client.GetAttendanceLogsAsync();
            await client.DisconnectAsync();

            var byDeviceEnrollId = _employeeRepository.GetAll()
                .Where(e => !string.IsNullOrEmpty(e.DeviceEnrollId))
                .ToDictionary(e => e.DeviceEnrollId!, e => e);

            var punches = new List<AttendancePunch>();
            var unmatchedDeviceIds = new HashSet<string>();

            foreach (var record in records)
            {
                if (byDeviceEnrollId.TryGetValue(record.DeviceUserId, out var employee))
                {
                    // Punch timestamps are treated as already being in the
                    // business's own local time (same convention as the
                    // rest of the app - see PayrollCalculator's docs).
                    punches.Add(new AttendancePunch(employee.Id, new DateTimeOffset(record.Timestamp, TimeSpan.Zero), AttendanceSource.ZkDevice));
                }
                else
                {
                    unmatchedDeviceIds.Add(record.DeviceUserId);
                }
            }

            _punchRepository.InsertMany(punches);

            // The device's own reported record count, if it sent one -
            // a big mismatch against how many we actually parsed is the
            // clearest sign RecordFormat is guessed wrong for this device.
            var deviceReportedCount = client.LastDeviceSizes is { } sizes ? $" Device reports {sizes.Records} total records on file." : string.Empty;

            Status = unmatchedDeviceIds.Count == 0
                ? $"Synced {punches.Count} punches from {records.Count} device log entries.{deviceReportedCount}"
                : $"Synced {punches.Count} punches from {records.Count} device log entries.{deviceReportedCount} " +
                  $"{unmatchedDeviceIds.Count} device id(s) have no matching employee: {string.Join(", ", unmatchedDeviceIds)}. " +
                  "Set that employee's Device Enroll Id on the Employees tab and sync again.";
        }
        catch (Exception ex)
        {
            Status = $"Sync failed: {ex.Message}";
        }
        finally
        {
            IsSyncing = false;
        }
    }
}
