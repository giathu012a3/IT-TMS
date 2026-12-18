namespace ItTms.Services;

/// <summary>
/// Tính độ ưu tiên theo ma trận ITIL và thời hạn SLA theo giờ hành chính Việt Nam
/// (T2-T6, sáng 08:00-12:00 và chiều 13:30-17:30 UTC+7 = 8 giờ làm việc/ngày).
/// </summary>
public sealed class BusinessHoursSlaCalculator : ISlaCalculator
{
    public static readonly BusinessHoursSlaCalculator Instance = new();

    private static readonly TimeSpan UtcOffset = TimeSpan.FromHours(7);
    private static readonly TimeSpan WorkStart = TimeSpan.FromHours(8);
    private static readonly TimeSpan LunchStart = TimeSpan.FromHours(12);
    private static readonly TimeSpan LunchEnd = new(13, 30, 0);
    private static readonly TimeSpan WorkEnd = new(17, 30, 0);

    public static DateTime ToVietnamTime(DateTime utcTime)
    {
        var utc = DateTime.SpecifyKind(utcTime, DateTimeKind.Utc);
        return utc + UtcOffset;
    }

    public TicketPriority CalculatePriority(TicketType type, TicketImpact impact, TicketUrgency urgency)
    {
        if (type == TicketType.ServiceRequest)
        {
            return (impact, urgency) switch
            {
                (TicketImpact.CompanyWide, TicketUrgency.High) => TicketPriority.High,
                (TicketImpact.CompanyWide, _) => TicketPriority.Medium,
                (TicketImpact.Department, TicketUrgency.Low) => TicketPriority.Low,
                (TicketImpact.Department, _) => TicketPriority.Medium,
                (TicketImpact.Individual, TicketUrgency.High) => TicketPriority.Medium,
                _ => TicketPriority.Low
            };
        }

        return (impact, urgency) switch
        {
            (TicketImpact.CompanyWide, TicketUrgency.High) => TicketPriority.Critical,
            (TicketImpact.CompanyWide, TicketUrgency.Medium) => TicketPriority.Critical,
            (TicketImpact.CompanyWide, TicketUrgency.Low) => TicketPriority.High,
            (TicketImpact.Department, TicketUrgency.High) => TicketPriority.High,
            (TicketImpact.Department, TicketUrgency.Medium) => TicketPriority.High,
            (TicketImpact.Department, TicketUrgency.Low) => TicketPriority.Medium,
            (TicketImpact.Individual, TicketUrgency.High) => TicketPriority.High,
            (TicketImpact.Individual, TicketUrgency.Medium) => TicketPriority.Medium,
            _ => TicketPriority.Low
        };
    }

    public (TimeSpan FirstResponse, TimeSpan Resolution) GetSlaTargets(TicketPriority priority) =>
        GetSlaTargets(TicketType.Incident, priority);

    public (TimeSpan FirstResponse, TimeSpan Resolution) GetSlaTargets(TicketType type, TicketPriority priority)
    {
        if (type == TicketType.ServiceRequest)
        {
            return priority switch
            {
                TicketPriority.Critical => (TimeSpan.FromMinutes(30), TimeSpan.FromHours(4)),
                TicketPriority.High => (TimeSpan.FromHours(1), TimeSpan.FromHours(8)),
                TicketPriority.Medium => (TimeSpan.FromHours(4), TimeSpan.FromHours(16)),
                TicketPriority.Low => (TimeSpan.FromHours(4), TimeSpan.FromHours(24)),
                _ => (TimeSpan.FromHours(4), TimeSpan.FromHours(16))
            };
        }

        return priority switch
        {
            TicketPriority.Critical => (TimeSpan.FromMinutes(15), TimeSpan.FromHours(1)),
            TicketPriority.High => (TimeSpan.FromMinutes(30), TimeSpan.FromHours(4)),
            TicketPriority.Medium => (TimeSpan.FromHours(2), TimeSpan.FromHours(8)),
            TicketPriority.Low => (TimeSpan.FromHours(4), TimeSpan.FromHours(24)),
            _ => (TimeSpan.FromHours(2), TimeSpan.FromHours(8))
        };
    }

    public DateTime AddBusinessTime(DateTime utcStart, TimeSpan duration)
    {
        var utc = DateTime.SpecifyKind(utcStart, DateTimeKind.Utc);
        if (duration <= TimeSpan.Zero)
            return utc;

        var local = NormalizeToBusinessWindow(utc + UtcOffset);
        var remaining = duration;

        while (remaining > TimeSpan.Zero)
        {
            var inMorning = local.TimeOfDay < LunchStart;
            var segmentEnd = inMorning ? local.Date + LunchStart : local.Date + WorkEnd;
            var available = segmentEnd - local;

            if (remaining <= available)
            {
                return DateTime.SpecifyKind((local + remaining) - UtcOffset, DateTimeKind.Utc);
            }

            remaining -= available;
            local = inMorning
                ? local.Date + LunchEnd
                : NextBusinessDayStart(local.Date);
        }

        return DateTime.SpecifyKind(local - UtcOffset, DateTimeKind.Utc);
    }

    public TimeSpan GetBusinessElapsed(DateTime utcStart, DateTime utcEnd)
    {
        var startUtc = DateTime.SpecifyKind(utcStart, DateTimeKind.Utc);
        var endUtc = DateTime.SpecifyKind(utcEnd, DateTimeKind.Utc);

        if (endUtc <= startUtc)
            return TimeSpan.Zero;

        var localStart = startUtc + UtcOffset;
        var localEnd = endUtc + UtcOffset;
        var total = TimeSpan.Zero;

        for (var day = localStart.Date; day <= localEnd.Date; day = day.AddDays(1))
        {
            if (!IsBusinessDay(day.DayOfWeek))
                continue;

            total += GetWindowOverlap(localStart, localEnd, day + WorkStart, day + LunchStart);
            total += GetWindowOverlap(localStart, localEnd, day + LunchEnd, day + WorkEnd);
        }

        return total;
    }

    private static TimeSpan GetWindowOverlap(DateTime start, DateTime end, DateTime windowStart, DateTime windowEnd)
    {
        var overlapStart = start > windowStart ? start : windowStart;
        var overlapEnd = end < windowEnd ? end : windowEnd;
        return overlapEnd > overlapStart ? overlapEnd - overlapStart : TimeSpan.Zero;
    }

    private static bool IsBusinessDay(DayOfWeek day) =>
        day is >= DayOfWeek.Monday and <= DayOfWeek.Friday;

    private static DateTime NormalizeToBusinessWindow(DateTime local)
    {
        if (!IsBusinessDay(local.DayOfWeek))
            return NextBusinessDayStart(local.Date);

        if (local.TimeOfDay < WorkStart)
            return local.Date + WorkStart;

        if (local.TimeOfDay >= LunchStart && local.TimeOfDay < LunchEnd)
            return local.Date + LunchEnd;

        if (local.TimeOfDay >= WorkEnd)
            return NextBusinessDayStart(local.Date);

        return local;
    }

    private static DateTime NextBusinessDayStart(DateTime localDate)
    {
        var next = localDate.AddDays(1);
        while (!IsBusinessDay(next.DayOfWeek))
        {
            next = next.AddDays(1);
        }
        return next + WorkStart;
    }
}
