using Microsoft.EntityFrameworkCore;

namespace ItTms.Services;

/// <summary>
/// Dịch vụ chạy nền tự động đóng các ticket ở trạng thái Resolved quá số ngày quy định.
/// </summary>
public sealed class TicketAutoCloseService : BackgroundService
{
    private readonly IServiceScopeFactory _scopeFactory;
    private readonly IDateTimeProvider _dateTimeProvider;
    private readonly IConfiguration _configuration;
    private readonly ILogger<TicketAutoCloseService> _logger;

    public TicketAutoCloseService(
        IServiceScopeFactory scopeFactory,
        IDateTimeProvider dateTimeProvider,
        IConfiguration configuration,
        ILogger<TicketAutoCloseService> logger)
    {
        _scopeFactory = scopeFactory;
        _dateTimeProvider = dateTimeProvider;
        _configuration = configuration;
        _logger = logger;
    }

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var intervalMinutes = _configuration.GetValue("ItsmSettings:AutoCloseCheckIntervalMinutes", 15);
        var autoCloseDays = _configuration.GetValue("ItsmSettings:AutoCloseDays", 3);

        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                using var scope = _scopeFactory.CreateScope();
                var db = scope.ServiceProvider.GetRequiredService<ItTmsDbContext>();
                var closedCount = await ProcessAutoCloseAsync(db, _dateTimeProvider.UtcNow, autoCloseDays, stoppingToken);

                if (closedCount > 0)
                {
                    _logger.LogInformation("AutoClose: Đã tự động đóng {Count} ticket quá {Days} ngày chưa nghiệm thu.", closedCount, autoCloseDays);
                }
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "AutoClose: Lỗi khi quét tự động đóng ticket.");
            }

            await Task.Delay(TimeSpan.FromMinutes(Math.Max(1, intervalMinutes)), stoppingToken);
        }
    }

    public static async Task<int> ProcessAutoCloseAsync(
        ItTmsDbContext db,
        DateTime now,
        int autoCloseDays,
        CancellationToken cancellationToken = default)
    {
        var utcNow = DateTime.SpecifyKind(now, DateTimeKind.Utc);
        var requiredBusinessDuration = TimeSpan.FromHours(Math.Max(1, autoCloseDays) * 8);
        var minCalendarLookback = utcNow.AddDays(-Math.Max(1, autoCloseDays));

        var candidates = await db.Tickets
            .Where(t => t.StatusId == TicketStatus.Resolved &&
                        t.ResolvedAt.HasValue &&
                        t.ResolvedAt.Value <= minCalendarLookback)
            .ToListAsync(cancellationToken);

        var sla = BusinessHoursSlaCalculator.Instance;
        var count = 0;
        foreach (var ticket in candidates)
        {
            if (sla.GetBusinessElapsed(ticket.ResolvedAt!.Value, utcNow) < requiredBusinessDuration)
                continue;

            var res = ticket.AutoClose(utcNow);
            if (res.IsSuccess)
            {
                count++;
            }
        }

        if (count > 0)
        {
            await db.SaveChangesAsync(cancellationToken);
        }

        return count;
    }
}
