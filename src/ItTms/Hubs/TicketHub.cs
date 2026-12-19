using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.SignalR;
using Microsoft.EntityFrameworkCore;

namespace ItTms.Hubs;

/// <summary>
/// Hub SignalR cho trao đổi trực tiếp trên yêu cầu hỗ trợ và thông báo đẩy.
/// </summary>
[Authorize]
public class TicketHub : Hub
{
    private readonly IItTmsDbContext _dbContext;
    private readonly ILogger<TicketHub> _logger;

    public TicketHub(IItTmsDbContext dbContext, ILogger<TicketHub> logger)
    {
        _dbContext = dbContext;
        _logger = logger;
    }

    public override async Task OnConnectedAsync()
    {
        var user = Context.User;
        if (user?.Identity == null || !user.Identity.IsAuthenticated)
        {
            Context.Abort();
            return;
        }

        var userIdStr = user.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        var stampClaim = user.FindFirst("SecurityStamp")?.Value;

        if (!int.TryParse(userIdStr, out int userId) || string.IsNullOrWhiteSpace(stampClaim))
        {
            Context.Abort();
            return;
        }

        var dbUser = await _dbContext.Users
            .AsNoTracking()
            .Select(u => new { u.Id, u.Status, u.Role, u.SecurityStamp })
            .FirstOrDefaultAsync(u => u.Id == userId);

        if (dbUser == null || dbUser.Status != UserStatus.Active || dbUser.SecurityStamp != stampClaim)
        {
            Context.Abort();
            return;
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"user_{userId}");
        await Groups.AddToGroupAsync(Context.ConnectionId, $"role_{dbUser.Role}");
        await base.OnConnectedAsync();
    }

    public override async Task OnDisconnectedAsync(Exception? exception)
    {
        _logger.LogDebug("Client {ConnectionId} ngắt kết nối SignalR: {Error}",
            Context.ConnectionId, exception?.Message ?? "Bình thường");
        await base.OnDisconnectedAsync(exception);
    }

    public async Task JoinTicketGroup(int ticketId)
    {
        var userIdStr = Context.User?.FindFirst(ClaimTypes.NameIdentifier)?.Value;
        if (!int.TryParse(userIdStr, out int currentUserId))
            throw new HubException("Định danh người dùng không hợp lệ.");

        var dbUser = await _dbContext.Users
            .AsNoTracking()
            .Select(u => new { u.Id, u.Status, u.Role })
            .FirstOrDefaultAsync(u => u.Id == currentUserId);

        if (dbUser == null || dbUser.Status != UserStatus.Active)
            throw new HubException("Tài khoản đã bị khóa.");

        var ticket = await _dbContext.Tickets
            .AsNoTracking()
            .Select(t => new { t.Id, t.CreatorId, t.AssignedToId })
            .FirstOrDefaultAsync(t => t.Id == ticketId);

        if (ticket == null)
            throw new HubException($"Không tìm thấy yêu cầu hỗ trợ #{ticketId}.");

        var hasAccess = dbUser.Role is UserRole.Admin or UserRole.Leader
            || (dbUser.Role == UserRole.Staff && ticket.AssignedToId == currentUserId)
            || (dbUser.Role == UserRole.User && ticket.CreatorId == currentUserId);

        if (!hasAccess)
        {
            _logger.LogWarning("Truy cập SignalR bị từ chối: User #{UserId} ({Role}) -> Ticket #{TicketId}",
                currentUserId, dbUser.Role, ticketId);
            throw new HubException("Bạn không có quyền xem nội dung trao đổi của yêu cầu này.");
        }

        await Groups.AddToGroupAsync(Context.ConnectionId, $"ticket_{ticketId}");

        if (dbUser.Role is UserRole.Staff or UserRole.Leader or UserRole.Admin)
        {
            await Groups.AddToGroupAsync(Context.ConnectionId, $"ticket_{ticketId}_internal");
        }
    }

    public async Task LeaveTicketGroup(int ticketId)
    {
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"ticket_{ticketId}");
        await Groups.RemoveFromGroupAsync(Context.ConnectionId, $"ticket_{ticketId}_internal");
    }
}
