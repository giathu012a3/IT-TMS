namespace ItTms.Controllers;

[AuthorizeRoles(RoleNames.Staff, RoleNames.Leader, RoleNames.Admin)]
public class StaffController : BaseController
{
    private readonly ItTmsDbContext _dbContext;
    private readonly IDateTimeProvider _dateTime;
    private readonly ILogger<StaffController> _logger;

    public StaffController(
        ItTmsDbContext dbContext,
        IDateTimeProvider dateTime,
        ILogger<StaffController> logger)
    {
        _dbContext = dbContext;
        _dateTime = dateTime;
        _logger = logger;
    }

    private int GetStateActorStaffId(Ticket ticket) =>
        (User.IsInRole(RoleNames.Leader) || User.IsInRole(RoleNames.Admin)) && ticket.AssignedToId.HasValue
            ? ticket.AssignedToId.Value
            : CurrentUserId!.Value;

    [HttpGet]
    [Route("/Staff/Dashboard")]
    [Route("/Staff")]
    public async Task<IActionResult> Dashboard()
    {
        if (!CurrentUserId.HasValue)
            return RedirectToAction("Login", "Auth");

        var staffId = CurrentUserId.Value;

        var myAssigned = _dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.AssignedToId == staffId);

        var statusCounts = await myAssigned
            .GroupBy(t => t.StatusId)
            .Select(g => new { StatusId = g.Key, Count = g.Count() })
            .ToListAsync();

        var assignedCount = statusCounts.Where(x => x.StatusId == TicketStatus.Assigned).Sum(x => x.Count);
        var inProgressCount = statusCounts.Where(x => x.StatusId == TicketStatus.InProgress).Sum(x => x.Count);
        var waitingCount = statusCounts.Where(x => x.StatusId == TicketStatus.Waiting).Sum(x => x.Count);

        var today = BusinessHoursSlaCalculator.ToVietnamTime(_dateTime.UtcNow).Date.AddHours(-7);
        var resolvedTodayCount = await myAssigned.CountAsync(t =>
            (t.StatusId == TicketStatus.Resolved || t.StatusId == TicketStatus.Closed) &&
            t.ResolvedAt >= today);

        var urgentTickets = await myAssigned
            .Where(t => t.StatusId == TicketStatus.Assigned || t.StatusId == TicketStatus.InProgress)
            .OrderBy(t => t.DueAt)
            .Take(5)
            .SelectListItem()
            .ToListAsync();

        var activeTickets = await myAssigned
            .Where(t => t.StatusId == TicketStatus.Assigned || t.StatusId == TicketStatus.InProgress || t.StatusId == TicketStatus.Waiting)
            .OrderByDescending(t => t.UpdatedAt)
            .Take(10)
            .SelectListItem()
            .ToListAsync();

        return View(new StaffDashboardViewModel
        {
            AssignedCount = assignedCount,
            InProgressCount = inProgressCount,
            WaitingCount = waitingCount,
            ResolvedTodayCount = resolvedTodayCount,
            UrgentSlaTickets = urgentTickets,
            ActiveTickets = activeTickets
        });
    }

    [HttpGet]
    [Route("/Staff/Assigned")]
    public async Task<IActionResult> Assigned(string tab = "active", int page = 1)
    {
        if (!CurrentUserId.HasValue)
            return RedirectToAction("Login", "Auth");

        const int pageSize = 20;
        page = Math.Max(1, page);

        var staffId = CurrentUserId.Value;
        var query = _dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.AssignedToId == staffId);

        query = tab.ToLowerInvariant() switch
        {
            "resolved" => query.Where(t => t.StatusId == TicketStatus.Resolved),
            "closed" => query.Where(t => t.StatusId == TicketStatus.Closed),
            "all" => query,
            _ => query.Where(t => t.StatusId == TicketStatus.Assigned ||
                                   t.StatusId == TicketStatus.InProgress ||
                                   t.StatusId == TicketStatus.Waiting)
        };

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Min(page, totalPages);

        var tickets = await query
            .OrderBy(t => t.DueAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .SelectListItem()
            .ToListAsync();

        ViewBag.ActiveTab = tab;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        return View(tickets);
    }

    [HttpGet]
    [Route("/Staff/Details/{id}")]
    public async Task<IActionResult> Details(int id)
    {
        var ticket = await _dbContext.Tickets.LoadDetailsTicketAsync(id);
        if (ticket == null)
            return NotFound();

        if (ticket.AssignedToId != CurrentUserId!.Value && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Admin))
        {
            _logger.LogWarning("Truy cập trái phép Ticket #{TicketId} bởi Staff #{UserId}", id, CurrentUserId);
            return Forbid();
        }

        return View(ticket.ToDetailsViewModel(includeInternalComments: true));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> StartProgress(int id)
    {
        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();

        if (ticket.AssignedToId != CurrentUserId!.Value && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Admin))
            return Forbid();

        var result = ticket.StartProgress(GetStateActorStaffId(ticket));
        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error.Description;
            return RedirectToAction(nameof(Details), new { id });
        }

        var log = SystemLog.Create(
            action: "Ticket InProgress",
            details: $"Nhân sự #{CurrentUserId.Value} bắt đầu xử lý yêu cầu #{ticket.Id}",
            userId: CurrentUserId.Value,
            ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString()
        );
        if (log.IsSuccess) await _dbContext.SystemLogs.AddAsync(log.Value);

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã tiếp nhận xử lý yêu cầu.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> HoldForInfo(int id, string reason)
    {
        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();

        if (ticket.AssignedToId != CurrentUserId!.Value && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Admin))
            return Forbid();

        var result = ticket.HoldForInfo(reason, GetStateActorStaffId(ticket));
        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error.Description;
            return RedirectToAction(nameof(Details), new { id });
        }

        var log = SystemLog.Create(
            action: "Ticket Waiting",
            details: $"Yêu cầu #{ticket.Id} tạm dừng SLA chờ phản hồi: {reason}",
            userId: CurrentUserId.Value,
            ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString()
        );
        if (log.IsSuccess) await _dbContext.SystemLogs.AddAsync(log.Value);

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã tạm dừng đồng hồ SLA, chờ người gửi phản hồi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Escalate(int id, string reason)
    {
        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();

        if (ticket.AssignedToId != CurrentUserId!.Value && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Admin))
            return Forbid();

        var result = ticket.Escalate(reason, GetStateActorStaffId(ticket));
        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error.Description;
            return RedirectToAction(nameof(Details), new { id });
        }

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã chuyển cấp yêu cầu #{ticket.Id} về hàng đợi trưởng nhóm IT.";
        return RedirectToAction(nameof(Assigned));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Resolve(int id, ResolutionCode resolutionCode, string resolutionNote)
    {
        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();

        if (ticket.AssignedToId != CurrentUserId!.Value && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Admin))
            return Forbid();

        var result = ticket.Resolve(GetStateActorStaffId(ticket), resolutionCode, resolutionNote);
        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error.Description;
            return RedirectToAction(nameof(Details), new { id });
        }

        var log = SystemLog.Create(
            action: "Ticket Resolved",
            details: $"Nhân sự #{CurrentUserId.Value} hoàn tất yêu cầu #{ticket.Id} ({resolutionCode}): {resolutionNote}",
            userId: CurrentUserId.Value,
            ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString()
        );
        if (log.IsSuccess) await _dbContext.SystemLogs.AddAsync(log.Value);

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã hoàn tất xử lý và lưu hướng khắc phục.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int id, string content, bool isInternal = false)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            if (IsAjaxRequest) return BadRequest(new { message = "Nội dung bình luận không được để trống." });
            TempData["ErrorMessage"] = "Nội dung bình luận không được để trống.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();

        if (ticket.AssignedToId != CurrentUserId!.Value && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Admin))
            return Forbid();

        if (!ticket.CanComment())
        {
            var msg = "Yêu cầu đã hoàn tất hoặc bị từ chối, không thể thêm bình luận.";
            if (IsAjaxRequest) return BadRequest(new { message = msg });
            TempData["ErrorMessage"] = msg;
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!isInternal)
        {
            ticket.RecordFirstResponse(_dateTime.UtcNow);
        }

        var saveResult = await TicketQueryExtensions.SaveCommentAsync(
            _dbContext, ticket, CurrentUserId.Value, CurrentUserRole, User.Identity?.Name, content, isInternal);

        if (saveResult.IsFailure)
        {
            if (IsAjaxRequest) return BadRequest(new { message = saveResult.Error.Description });
            TempData["ErrorMessage"] = saveResult.Error.Description;
            return RedirectToAction(nameof(Details), new { id });
        }

        if (IsAjaxRequest)
        {
            return Ok(new { success = true, message = isInternal ? "Đã lưu ghi chú nội bộ." : "Đã gửi phản hồi.", comment = saveResult.Value });
        }

        TempData["SuccessMessage"] = isInternal ? "Đã lưu ghi chú nội bộ." : "Đã gửi phản hồi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    [Route("/Staff/History")]
    public async Task<IActionResult> History(int page = 1)
    {
        if (!CurrentUserId.HasValue)
            return RedirectToAction("Login", "Auth");

        const int pageSize = 20;
        page = Math.Max(1, page);

        var staffId = CurrentUserId.Value;
        var query = _dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.AssignedToId == staffId &&
                       (t.StatusId == TicketStatus.Resolved || t.StatusId == TicketStatus.Closed));

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Min(page, totalPages);

        var tickets = await query
            .OrderByDescending(t => t.ResolvedAt ?? t.UpdatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .SelectListItem()
            .ToListAsync();

        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;
        return View(tickets);
    }
}
