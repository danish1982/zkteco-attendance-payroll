namespace ZkAttendance.Core.Calculation;

/// <summary>Output of AllowanceCalculator - the cash-allowance/bonus layer,
/// kept separate from PayrollResult's base-formula fields so each piece can
/// be tested independently.</summary>
public sealed record AllowanceBreakdown(
    int DaysPresent,
    decimal LunchAllowanceTotal,
    decimal TransportAllowanceTotal,
    decimal BreakfastAllowanceTotal,
    decimal DinnerAllowanceTotal,
    int PunctualityBonusDays,
    decimal PunctualityBonusTotal);
