using ItTms.Models.Enums;
using ItTms.Services;
using Xunit;

namespace ItTms.Tests;

public class SlaCalculatorTests
{
    private readonly BusinessHoursSlaCalculator _sla = BusinessHoursSlaCalculator.Instance;

    [Theory]
    [InlineData(TicketType.Incident, TicketImpact.CompanyWide, TicketUrgency.High, TicketPriority.Critical)]
    [InlineData(TicketType.Incident, TicketImpact.CompanyWide, TicketUrgency.Medium, TicketPriority.Critical)]
    [InlineData(TicketType.Incident, TicketImpact.Department, TicketUrgency.High, TicketPriority.High)]
    [InlineData(TicketType.Incident, TicketImpact.Department, TicketUrgency.Medium, TicketPriority.High)]
    [InlineData(TicketType.Incident, TicketImpact.Individual, TicketUrgency.Medium, TicketPriority.Medium)]
    [InlineData(TicketType.Incident, TicketImpact.Individual, TicketUrgency.Low, TicketPriority.Low)]
    [InlineData(TicketType.ServiceRequest, TicketImpact.CompanyWide, TicketUrgency.High, TicketPriority.High)]
    [InlineData(TicketType.ServiceRequest, TicketImpact.Individual, TicketUrgency.High, TicketPriority.Medium)]
    [InlineData(TicketType.ServiceRequest, TicketImpact.Individual, TicketUrgency.Low, TicketPriority.Low)]
    public void CalculatePriority_MatchesItilMatrix(
        TicketType type,
        TicketImpact impact,
        TicketUrgency urgency,
        TicketPriority expected)
    {
        var actual = _sla.CalculatePriority(type, impact, urgency);
        Assert.Equal(expected, actual);
    }

    [Fact]
    public void AddBusinessTime_SameBusinessDay_SkipsLunchBreak()
    {
        // Monday 2026-12-14 09:00 UTC+7 => 02:00 UTC
        var utcStart = new DateTime(2026, 12, 14, 2, 0, 0, DateTimeKind.Utc);
        var result = _sla.AddBusinessTime(utcStart, TimeSpan.FromHours(4));

        // 09:00-12:00 (3h) + lunch 12:00-13:30 + 13:30-14:30 (1h) => Mon 14:30 UTC+7 (07:30 UTC)
        Assert.Equal(new DateTime(2026, 12, 14, 7, 30, 0, DateTimeKind.Utc), result);
    }

    [Fact]
    public void AddBusinessTime_DuringLunchBreak_ResumesAtAfternoonWindow()
    {
        // Monday 2026-12-14 12:30 UTC+7 => 05:30 UTC
        var utcStart = new DateTime(2026, 12, 14, 5, 30, 0, DateTimeKind.Utc);
        var result = _sla.AddBusinessTime(utcStart, TimeSpan.FromHours(1));

        // Starts at 13:30 UTC+7 + 1h => Mon 14:30 UTC+7 (07:30 UTC)
        Assert.Equal(new DateTime(2026, 12, 14, 7, 30, 0, DateTimeKind.Utc), result);
    }

    [Fact]
    public void GetSlaTargets_DifferentiatesServiceRequestFromIncident()
    {
        var incidentHigh = _sla.GetSlaTargets(TicketType.Incident, TicketPriority.High);
        var requestHigh = _sla.GetSlaTargets(TicketType.ServiceRequest, TicketPriority.High);
        var requestMedium = _sla.GetSlaTargets(TicketType.ServiceRequest, TicketPriority.Medium);

        Assert.Equal((TimeSpan.FromMinutes(30), TimeSpan.FromHours(4)), incidentHigh);
        Assert.Equal((TimeSpan.FromHours(1), TimeSpan.FromHours(8)), requestHigh);
        Assert.Equal((TimeSpan.FromHours(4), TimeSpan.FromHours(16)), requestMedium);
    }

    [Fact]
    public void ToVietnamTime_ConvertsUtcToUtcPlus7()
    {
        var utc = new DateTime(2026, 12, 14, 2, 0, 0, DateTimeKind.Utc);
        Assert.Equal(new DateTime(2026, 12, 14, 9, 0, 0), BusinessHoursSlaCalculator.ToVietnamTime(utc));
    }

    [Fact]
    public void AddBusinessTime_CrossesEndOfDay_CarriesOverToNextMorning()
    {
        // Monday 2026-12-14 16:30 UTC+7 => 09:30 UTC (1 hour left before 17:30)
        var utcStart = new DateTime(2026, 12, 14, 9, 30, 0, DateTimeKind.Utc);
        var result = _sla.AddBusinessTime(utcStart, TimeSpan.FromHours(4));

        // 1h Mon (16:30-17:30) + 3h Tue (08:00-11:00 UTC+7) => Tue 04:00 UTC
        Assert.Equal(new DateTime(2026, 12, 15, 4, 0, 0, DateTimeKind.Utc), result);
    }

    [Fact]
    public void AddBusinessTime_FridayEvening_SkipsWeekendToMonday()
    {
        // Friday 2026-12-18 17:00 UTC+7 => 10:00 UTC (30m left before 17:30)
        var utcStart = new DateTime(2026, 12, 18, 10, 0, 0, DateTimeKind.Utc);
        var result = _sla.AddBusinessTime(utcStart, TimeSpan.FromHours(1));

        // 30m Fri + 30m Mon 08:00-08:30 UTC+7 => Mon 2026-12-21 01:30 UTC
        Assert.Equal(new DateTime(2026, 12, 21, 1, 30, 0, DateTimeKind.Utc), result);
    }

    [Fact]
    public void AddBusinessTime_CreatedOnSaturday_StartsCountingMonday0800()
    {
        // Saturday 2026-12-19 10:00 UTC+7 => 03:00 UTC
        var utcStart = new DateTime(2026, 12, 19, 3, 0, 0, DateTimeKind.Utc);
        var result = _sla.AddBusinessTime(utcStart, TimeSpan.FromMinutes(15));

        // Monday 2026-12-21 08:15 UTC+7 => 01:15 UTC
        Assert.Equal(new DateTime(2026, 12, 21, 1, 15, 0, DateTimeKind.Utc), result);
    }

    [Fact]
    public void GetBusinessElapsed_AcrossWeekend_CountsOnlyBusinessMinutes()
    {
        // Friday 2026-12-18 16:00 UTC+7 (09:00 UTC) -> Monday 2026-12-21 09:30 UTC+7 (02:30 UTC)
        var start = new DateTime(2026, 12, 18, 9, 0, 0, DateTimeKind.Utc);
        var end = new DateTime(2026, 12, 21, 2, 30, 0, DateTimeKind.Utc);

        var elapsed = _sla.GetBusinessElapsed(start, end);

        // Fri 16:00-17:30 (1.5h) + Mon 08:00-09:30 (1.5h) = 3h
        Assert.Equal(TimeSpan.FromHours(3), elapsed);
    }

    [Fact]
    public void EnumDisplayExtensions_ToViLabel_HasCleanVietnameseWithoutParentheses()
    {
        Enum[] samples =
        [
            .. Enum.GetValues<TicketType>().Cast<Enum>(),
            .. Enum.GetValues<TicketImpact>().Cast<Enum>(),
            .. Enum.GetValues<TicketUrgency>().Cast<Enum>(),
            .. Enum.GetValues<TicketCategory>().Cast<Enum>(),
            .. Enum.GetValues<TicketPriority>().Cast<Enum>(),
            .. Enum.GetValues<ResolutionCode>().Cast<Enum>(),
            .. Enum.GetValues<AssetType>().Cast<Enum>(),
            .. Enum.GetValues<AssetStatus>().Cast<Enum>(),
            .. Enum.GetValues<KbVisibility>().Cast<Enum>(),
            .. Enum.GetValues<UserRole>().Cast<Enum>(),
            .. Enum.GetValues<UserStatus>().Cast<Enum>()
        ];

        foreach (var value in samples)
        {
            var label = value.ToViLabel();
            Assert.False(string.IsNullOrWhiteSpace(label));
            Assert.DoesNotContain("(", label);
            Assert.DoesNotContain(")", label);
        }
    }
}
