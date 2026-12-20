namespace ItTms.Controllers;

[Authorize]
public class NotificationController : BaseController
{
    private readonly ItTmsDbContext _dbContext;

    public NotificationController(ItTmsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet("/Notification/Recent")]
    public async Task<IActionResult> Recent()
    {
        if (!CurrentUserId.HasValue)
            return Unauthorized();

        var userId = CurrentUserId.Value;
        var baseQuery = _dbContext.Notifications
            .AsNoTracking()
            .Where(n => n.UserId == userId);

        var unreadCount = await baseQuery.CountAsync(n => !n.IsRead);
        var rows = await baseQuery
            .OrderByDescending(n => n.CreatedAt)
            .Take(12)
            .Select(n => new
            {
                n.Id,
                n.Message,
                n.Link,
                n.IsRead,
                n.CreatedAt
            })
            .ToListAsync();

        var items = rows.Select(n => new
        {
            id = n.Id,
            message = n.Message,
            link = n.Link,
            isRead = n.IsRead,
            formattedTime = BusinessHoursSlaCalculator.ToVietnamTime(n.CreatedAt).ToString("dd/MM HH:mm")
        });

        return Ok(new { unreadCount, items });
    }

    [HttpPost("/Notification/MarkAllRead")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> MarkAllRead()
    {
        if (!CurrentUserId.HasValue)
            return Unauthorized();

        var userId = CurrentUserId.Value;
        await _dbContext.Notifications
            .Where(n => n.UserId == userId && !n.IsRead)
            .ExecuteUpdateAsync(s => s.SetProperty(n => n.IsRead, true));

        return Ok(new { unreadCount = 0 });
    }
}
