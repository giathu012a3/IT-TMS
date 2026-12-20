namespace ItTms.Controllers;

[AuthorizeRoles(RoleNames.Leader, RoleNames.Admin)]
public class LeaderController : BaseController
{
    private readonly ItTmsDbContext _dbContext;
    private readonly ISlaCalculator _slaCalculator;
    private readonly IDateTimeProvider _dateTime;

    public LeaderController(
        ItTmsDbContext dbContext,
        ISlaCalculator slaCalculator,
        IDateTimeProvider dateTime)
    {
        _dbContext = dbContext;
        _slaCalculator = slaCalculator;
        _dateTime = dateTime;
    }

    [HttpGet]
    [Route("/Leader")]
    public IActionResult RootRedirect() => RedirectToAction(nameof(Dashboard));

    [HttpGet]
    [Route("/Leader/Dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        var now = _dateTime.UtcNow;

        var ticketStats = await _dbContext.Tickets
            .AsNoTracking()
            .Select(t => new
            {
                t.StatusId,
                t.IsEscalated,
                t.Category,
                t.AssignedToId,
                t.DueAt,
                t.ResolvedAt,
                t.FirstResponseDueAt,
                t.FirstRespondedAt
            })
            .ToListAsync();

        var total = ticketStats.Count;
        var newCount = ticketStats.Count(t => t.StatusId == TicketStatus.New);
        var escalatedCount = ticketStats.Count(t => t.StatusId == TicketStatus.New && t.IsEscalated);
        var inProgressCount = ticketStats.Count(t => t.StatusId is TicketStatus.Assigned or TicketStatus.InProgress or TicketStatus.Waiting);
        var resolvedCount = ticketStats.Count(t => t.StatusId is TicketStatus.Resolved or TicketStatus.Closed);

        var breachedSlaCount = ticketStats.Count(t =>
            (t.ResolvedAt.HasValue && t.ResolvedAt.Value > t.DueAt) ||
            (t.StatusId is not (TicketStatus.Waiting or TicketStatus.Resolved or TicketStatus.Closed or TicketStatus.Rejected) && now > t.DueAt));

        var slaComplianceRate = total > 0 ? Math.Round((double)(total - breachedSlaCount) / total * 100, 1) : 100.0;

        var frtBreached = ticketStats.Count(t => t.FirstRespondedAt.HasValue
            ? t.FirstRespondedAt.Value > t.FirstResponseDueAt
            : (t.StatusId != TicketStatus.Closed && t.StatusId != TicketStatus.Rejected && now > t.FirstResponseDueAt));
        var frtComplianceRate = total > 0 ? Math.Round((double)(total - frtBreached) / total * 100, 1) : 100.0;

        var staffUsers = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Staff && u.Status == UserStatus.Active)
            .Select(u => new { u.Id, u.FullName, u.Email })
            .ToListAsync();

        var staffWorkloads = staffUsers.Select(s => new StaffWorkloadItemViewModel
        {
            StaffId = s.Id,
            StaffName = s.FullName,
            Email = s.Email,
            ActiveTicketsCount = ticketStats.Count(t => t.AssignedToId == s.Id &&
                t.StatusId is TicketStatus.Assigned or TicketStatus.InProgress or TicketStatus.Waiting),
            ResolvedTicketsCount = ticketStats.Count(t => t.AssignedToId == s.Id &&
                t.StatusId is TicketStatus.Resolved or TicketStatus.Closed)
        }).OrderBy(s => s.ActiveTicketsCount).ToList();

        var categoryDistribution = Enum.GetValues<TicketCategory>()
            .ToDictionary(cat => cat, cat => ticketStats.Count(t => t.Category == cat));

        var urgentTickets = await _dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.StatusId == TicketStatus.New || t.StatusId == TicketStatus.Assigned || t.StatusId == TicketStatus.InProgress || t.StatusId == TicketStatus.Waiting)
            .OrderByDescending(t => t.IsEscalated && t.StatusId == TicketStatus.New)
            .ThenBy(t => t.DueAt)
            .Take(10)
            .SelectListItem()
            .ToListAsync();

        return View(new LeaderDashboardViewModel
        {
            NewCount = newCount,
            EscalatedCount = escalatedCount,
            InProgressCount = inProgressCount,
            ResolvedCount = resolvedCount,
            BreachedSlaCount = breachedSlaCount,
            SlaComplianceRate = slaComplianceRate,
            FirstResponseComplianceRate = frtComplianceRate,
            StaffWorkloads = staffWorkloads,
            CategoryDistribution = categoryDistribution,
            UrgentTickets = urgentTickets
        });
    }

    [HttpGet]
    [Route("/Leader/NewQueue")]
    public async Task<IActionResult> NewQueue()
    {
        var newTickets = await _dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.StatusId == TicketStatus.New)
            .OrderByDescending(t => t.IsEscalated)
            .ThenByDescending(t => t.Priority)
            .ThenBy(t => t.CreatedAt)
            .SelectListItem()
            .ToListAsync();

        var staffList = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Role == UserRole.Staff && u.Status == UserStatus.Active)
            .OrderBy(u => u.FullName)
            .Select(u => new
            {
                u.Id,
                u.FullName,
                ActiveCount = _dbContext.Tickets.Count(t => t.AssignedToId == u.Id &&
                    (t.StatusId == TicketStatus.Assigned || t.StatusId == TicketStatus.InProgress || t.StatusId == TicketStatus.Waiting))
            })
            .ToListAsync();

        ViewBag.StaffList = staffList;
        return View(newTickets);
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Assign(AssignTicketViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Dữ liệu phân công không hợp lệ.";
            return RedirectToAction(nameof(NewQueue));
        }

        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == model.TicketId);

        if (ticket == null) return NotFound();

        var staff = await _dbContext.Users.FindAsync(model.StaffId);
        if (staff == null || staff.Status != UserStatus.Active || staff.Role != UserRole.Staff)
        {
            TempData["ErrorMessage"] = "Kỹ thuật viên không tồn tại hoặc không sẵn sàng.";
            return RedirectToAction(nameof(NewQueue));
        }

        var result = ticket.Assign(model.StaffId, CurrentUserId!.Value);
        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error.Description;
            return RedirectToAction(nameof(NewQueue));
        }

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã giao yêu cầu #{ticket.Id} cho {staff.FullName}.";
        return RedirectToAction(nameof(NewQueue));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> UpdateTriage(TriageTicketViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Thông tin phân loại không hợp lệ.";
            return RedirectToAction(nameof(Details), new { id = model.TicketId });
        }

        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == model.TicketId);

        if (ticket == null) return NotFound();

        var result = ticket.UpdateTriage(model.Type, model.Category, model.Priority, CurrentUserId!.Value, _dateTime.UtcNow, _slaCalculator);
        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error.Description;
            return RedirectToAction(nameof(Details), new { id = model.TicketId });
        }

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã cập nhật phân loại và tính lại SLA cho yêu cầu #{ticket.Id}.";
        return RedirectToAction(nameof(Details), new { id = model.TicketId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reject(RejectTicketViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Vui lòng nhập lý do từ chối (tối thiểu 5 ký tự).";
            return RedirectToAction(nameof(NewQueue));
        }

        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == model.TicketId);

        if (ticket == null) return NotFound();

        var result = ticket.Reject(model.Reason, CurrentUserId!.Value);
        if (result.IsFailure)
        {
            if (IsAjaxRequest) return BadRequest(new { message = result.Error.Description });
            TempData["ErrorMessage"] = result.Error.Description;
            return RedirectToAction(nameof(Details), new { id = model.TicketId });
        }

        var log = SystemLog.Create(
            action: "Ticket Rejected",
            details: $"Từ chối yêu cầu #{ticket.Id}. Lý do: {model.Reason}",
            userId: CurrentUserId.Value,
            ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString()
        );
        if (log.IsSuccess) await _dbContext.SystemLogs.AddAsync(log.Value);

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã từ chối yêu cầu #{ticket.Id}.";
        return RedirectToAction(nameof(NewQueue));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reassign(ReassignTicketViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Dữ liệu điều chuyển không hợp lệ.";
            return RedirectToAction(nameof(Index));
        }

        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == model.TicketId);

        if (ticket == null) return NotFound();

        var newStaff = await _dbContext.Users.FindAsync(model.NewStaffId);
        if (newStaff == null || newStaff.Status != UserStatus.Active || newStaff.Role != UserRole.Staff)
        {
            TempData["ErrorMessage"] = "Kỹ thuật viên mới không hợp lệ hoặc đang bị khóa.";
            return RedirectToAction(nameof(Details), new { id = model.TicketId });
        }

        var result = ticket.Reassign(model.NewStaffId, CurrentUserId!.Value);
        if (result.IsFailure)
        {
            TempData["ErrorMessage"] = result.Error.Description;
            return RedirectToAction(nameof(Details), new { id = model.TicketId });
        }

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã điều chuyển yêu cầu #{ticket.Id} sang {newStaff.FullName}.";
        return RedirectToAction(nameof(Details), new { id = model.TicketId });
    }

    [HttpGet]
    [Route("/Leader/Index")]
    [Route("/Leader/AllTickets")]
    public async Task<IActionResult> Index(string? keyword, int? statusId, TicketCategory? category, int? staffId, int page = 1)
    {
        const int pageSize = 20;
        page = Math.Max(1, page);

        var query = _dbContext.Tickets
            .AsNoTracking()
            .AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim().ToLowerInvariant();
            query = query.Where(t => t.Title.ToLower().Contains(k) ||
                                     t.Creator.FullName.ToLower().Contains(k) ||
                                     (t.AssignedTo != null && t.AssignedTo.FullName.ToLower().Contains(k)) ||
                                     (t.Asset != null && t.Asset.AssetTag.ToLower().Contains(k)));
        }

        if (statusId.HasValue) query = query.Where(t => t.StatusId == statusId.Value);
        if (category.HasValue) query = query.Where(t => t.Category == category.Value);
        if (staffId.HasValue) query = query.Where(t => t.AssignedToId == staffId.Value);

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Min(page, totalPages);

        var tickets = await query
            .OrderByDescending(t => t.CreatedAt)
            .Skip((page - 1) * pageSize)
            .Take(pageSize)
            .SelectListItem()
            .ToListAsync();

        ViewBag.StaffList = await _dbContext.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Staff && u.Status == UserStatus.Active)
            .ToListAsync();
        ViewBag.Statuses = await _dbContext.TicketStatuses.AsNoTracking().ToListAsync();
        ViewBag.CurrentKeyword = keyword;
        ViewBag.CurrentStatus = statusId;
        ViewBag.CurrentCategory = category;
        ViewBag.CurrentStaff = staffId;
        ViewBag.CurrentPage = page;
        ViewBag.TotalPages = totalPages;

        return View(tickets);
    }

    [HttpGet]
    [Route("/Leader/Details/{id}")]
    public async Task<IActionResult> Details(int id)
    {
        var ticket = await _dbContext.Tickets.LoadDetailsTicketAsync(id);
        if (ticket == null) return NotFound();

        ViewBag.StaffList = await _dbContext.Users.AsNoTracking()
            .Where(u => u.Role == UserRole.Staff && u.Status == UserStatus.Active)
            .ToListAsync();

        return View(ticket.ToDetailsViewModel(includeInternalComments: true));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int id, string content, bool isInternal = false)
    {
        if (string.IsNullOrWhiteSpace(content))
        {
            if (IsAjaxRequest) return BadRequest(new { message = "Nội dung phản hồi không được để trống." });
            TempData["ErrorMessage"] = "Nội dung phản hồi không được để trống.";
            return RedirectToAction(nameof(Details), new { id });
        }

        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();

        if (!ticket.CanComment())
        {
            var errorMsg = "Yêu cầu này đã được giải quyết hoặc đóng, không thể gửi thêm bình luận.";
            if (IsAjaxRequest) return BadRequest(new { message = errorMsg });
            TempData["ErrorMessage"] = errorMsg;
            return RedirectToAction(nameof(Details), new { id });
        }

        if (!isInternal)
        {
            ticket.RecordFirstResponse(_dateTime.UtcNow);
        }

        var saveResult = await TicketQueryExtensions.SaveCommentAsync(
            _dbContext, ticket, CurrentUserId!.Value, CurrentUserRole, User.Identity?.Name, content, isInternal);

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
}
