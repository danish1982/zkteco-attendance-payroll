# ZKTeco Attendance & Payroll

A standalone, offline Windows desktop app for Students Book: reads attendance
punches from a ZKTeco TX628 fingerprint device over the shop's local network,
also accepts manual clock-in/out via a scanned barcode/QR employee card (a
cheap USB scanner, no special driver - it just types like a fast keyboard),
and calculates salary per employee from whichever punches came in, on
whatever pay structure that employee actually has.

**Independent of pos.idristech.com / the main UltimatePOS app** - its own
repo, its own local database, no dependency on that system at all. Runs
entirely offline except for the one-time device sync, which only ever talks
to the ZKTeco device on the same local network, never the internet.

## Why this shape

- **Mixed pay structures, confirmed with the business owner**: some
  employees are on a fixed monthly salary (with deductions for absence/
  lateness), others are paid by actual hours/days worked. Shift timing and
  whether overtime is paid also vary per employee. The data model and
  calculator are built around this from the start - not a single formula
  bolted on for one pay type.
- **Pakistan-specific scheduling realities**: Friday often has different
  shop hours (Jummah prayer break) and public holidays include lunar-dated
  ones (Eid-ul-Fitr, Eid-ul-Adha, Ashura, Eid Milad-un-Nabi) that don't fall
  on the same date every year, alongside fixed ones (23 March, 1 May, 14
  August, 25 December, ...). Rather than hardcoding a list that goes stale,
  the app has a holiday calendar the owner maintains directly, and an
  optional per-employee Friday shift override. The overtime rate itself is
  a configurable multiplier per employee, not a hardcoded "legal" number -
  confirm the right rate for your situation rather than trusting a default.
- **Two independent attendance sources feeding one timeline**: the ZKTeco
  device (fingerprint) and a scanned barcode/QR card are both just ways of
  recording "this employee punched in/out at this time" - every punch is
  tagged with where it came from (`AttendanceSource`), but payroll
  calculation treats them identically once they're in the local database.
  Useful as a fallback when the device is down, for staff who don't want to
  use fingerprint, or for a quick manual correction.

## Stack

Same proven stack as this account's other offline pilot app
(native-pos-pilot, in the `ultimate-pos-custom` repo): **.NET 8 + Avalonia
UI + SQLite**. Avalonia runs headless for automated UI tests even without a
visible screen, which is how this gets built/tested from a Linux sandbox
with no Windows machine attached - cross-compiled to a real win-x64 `.exe`
via `dotnet publish -r win-x64 --self-contained`.

## Projects

- `src/ZkAttendance.Core` - business logic (ZKTeco protocol client, SQLite
  data access, payroll calculation). Zero UI dependency.
- `src/ZkAttendance.App` - the Avalonia desktop app, three tabs: Employees
  (add/edit, including the per-employee allowances and shift/category, plus
  Export to Excel / Import from Excel for bulk editing - import matches
  existing employees by Id to update them, otherwise inserts a new one),
  Device Sync (connects to the real device, pulls attendance logs and
  matches punches to employees by Device Enroll Id, and can also import
  the device's own enrolled user list straight into new Employee rows -
  name + Device Enroll Id only, salary/allowances still set by hand
  afterward), and Payroll (pick an employee and a period, manage that
  employee's holiday dates and cash advances, run the `PayrollResult`
  breakdown, print a pay slip, and view/print a day-by-day attendance
  detail). The daily allowances and punctuality bonus are shown for
  reference only - confirmed with Danish that he pays those separately in
  cash, so they're never added into "the salary"; the one salary figure
  ("Salary to be paid this period") is `FinalPay` alone, both on screen
  and on the printed pay slip (PDF, generated via QuestPDF and opened in
  the OS default viewer so Windows' own Print button handles printing).
  Real data lives in `attendance.db` next to the executable.
- **Offline-first device sync**: every attendance record pulled from the
  device is cached locally (`RawAttendanceRecords`), matched to an
  employee or not - so a record for a device user id with no matching
  Employee yet isn't lost. Setting that employee's Device Enroll Id on the
  Employees tab later re-matches the cache automatically on save, with no
  need to reconnect to the device (it's never cleared by this app, but
  working offline shouldn't depend on it being reachable a second time).
- **Salary advances** (Payroll tab, per employee): confirmed against
  Danish's own spreadsheet - an advance dated inside the calculated period
  is deducted from that period's pay (`NetSalaryAfterAdvance`); an advance
  dated before the period is kept as a reference-only outstanding balance
  and is deliberately never force-deducted, matching his sheet's own
  behavior.
- **Attendance detail view** (Payroll tab, "View Attendance Details..."):
  a day-by-day breakdown - holiday/present/absent, first/last punch,
  worked minutes, punctuality, allowances earned - for showing an employee
  exactly how their salary was worked out, also printable as a PDF. Built
  on `AttendanceDetailBuilder`, which reuses the exact same per-day rules
  (`PayrollCalculator.MinutesWorkedOnDay`, `AllowanceCalculator.IsPunctual`)
  the summary figures are computed from, so the two can never disagree.
- `tests/ZkAttendance.Core.Tests` - xUnit tests for Core, including the
  ZKTeco protocol client tested against a mock TCP server (the real device
  isn't reachable from this sandbox).
- `tests/ZkAttendance.App.Tests` - Avalonia-headless UI tests.

## The ZKTeco device (confirmed from Danish's own device-manager screenshots)

- Model: **TX628**, firmware `Ver 6.60 Jun 5 2015`
- Connects over **Ethernet/TCP**, IP `192.168.1.201`, port `4370`
  (these are defaults in the app - change them in Settings if the device's
  IP ever changes)
- Device Number `101`, Communication key `0` (no encrypted handshake
  needed in that case - the auth handshake for a nonzero key IS
  implemented and tested against a mock device, so this is covered either
  way; confirm the real key hasn't changed if a real connection is ever
  rejected)
- Already holds **75,545** log entries across **16** enrolled users at
  last check - real volume to design the sync for, not a toy dataset

The TCP protocol itself (CMD_CONNECT, CMD_ATTLOG, CMD_USER, ...) is
reverse-engineered - the same protocol family used by `pyzk` and similar
open-source clients - not from an official ZKTeco SDK. **This is the single
highest-uncertainty part of the whole app** until tested against the real
device; expect this to need adjusting once that happens, same as the
FBR Fiscal Component integration did in the sister project.

The checksum, packet framing, comm-key auth, and timestamp encoding in
`ZkAttendance.Core/Device` were cross-checked byte-for-byte against pyzk's
own reference implementation (not just internally self-consistent - see
that folder's tests), so those are trustworthy. **Confirmed working
against Danish's real TX628** as of the live-testing round that found and
fixed: the `read_sizes()` priming call being required before any
attendance-log read, the buffered-read command code being `1503`
(`_CMD_PREPARE_BUFFER`) rather than `1500` (`CMD_PREPARE_DATA` - a
different, undocumented command pyzk's own const.py distinguishes), the
multi-part continuation reply format (a size-prefix signal packet, then
the real data as a second normal wrapped packet, then an ACK_OK trailer -
not raw unwrapped bytes), and which of the three known fixed-size
attendance-record layouts (8/16/40 bytes) this device actually uses.
That last one is no longer a fixed guess: `GetAttendanceLogsAsync` now
auto-detects it from `GET_FREE_SIZES`' own reported record count (the
same thing pyzk itself relies on), confirmed exactly against this device
(`(3,021,804 - 4) / 75,545 = 40.0`, not the 16-byte default it started
with). `ZkTecoClient.RecordFormat` still exists as a manual override for
the rare case GET_FREE_SIZES doesn't return a usable count.

## Building

```
cd zkteco-attendance-payroll
dotnet build
dotnet test tests/ZkAttendance.Core.Tests
dotnet test tests/ZkAttendance.App.Tests
dotnet publish src/ZkAttendance.App/ZkAttendance.App.csproj \
    -c Release -r win-x64 --self-contained true \
    -p:PublishSingleFile=true -o ./publish
```
