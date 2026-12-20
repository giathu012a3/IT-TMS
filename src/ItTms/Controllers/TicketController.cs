namespace ItTms.Controllers;

[Authorize]
public class TicketController : BaseController
{
    private readonly ItTmsDbContext _dbContext;
    private readonly IWebHostEnvironment _env;
    private readonly ISlaCalculator _slaCalculator;
    private readonly IDateTimeProvider _dateTime;
    private readonly ILogger<TicketController> _logger;

    public TicketController(
        ItTmsDbContext dbContext,
        IWebHostEnvironment env,
        ISlaCalculator slaCalculator,
        IDateTimeProvider dateTime,
        ILogger<TicketController> logger)
    {
        _dbContext = dbContext;
        _env = env;
        _slaCalculator = slaCalculator;
        _dateTime = dateTime;
        _logger = logger;
    }

    [HttpGet]
    [Route("/Ticket/Dashboard")]
    public async Task<IActionResult> Dashboard()
    {
        if (!CurrentUserId.HasValue)
            return RedirectToAction("Login", "Auth");

        var userId = CurrentUserId.Value;

        var myTicketsQuery = _dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.CreatorId == userId);

        var statusCounts = await myTicketsQuery
            .GroupBy(t => t.StatusId)
            .Select(g => new { StatusId = g.Key, Count = g.Count() })
            .ToListAsync();

        var total = statusCounts.Sum(x => x.Count);
        var processing = statusCounts
            .Where(x => x.StatusId is TicketStatus.New or TicketStatus.Assigned or TicketStatus.InProgress or TicketStatus.Waiting)
            .Sum(x => x.Count);
        var resolved = statusCounts
            .Where(x => x.StatusId == TicketStatus.Resolved)
            .Sum(x => x.Count);

        var recentTickets = await myTicketsQuery
            .OrderByDescending(t => t.CreatedAt)
            .Take(5)
            .SelectListItem()
            .ToListAsync();

        return View(new UserDashboardViewModel
        {
            TotalTickets = total,
            ProcessingTickets = processing,
            ResolvedTickets = resolved,
            WaitingFeedbackTickets = resolved,
            RecentTickets = recentTickets
        });
    }

    [HttpGet]
    [Route("/Ticket")]
    [Route("/Ticket/Index")]
    public async Task<IActionResult> Index(string tab = "all", int page = 1)
    {
        if (!CurrentUserId.HasValue)
            return RedirectToAction("Login", "Auth");

        const int pageSize = 20;
        page = Math.Max(1, page);

        var userId = CurrentUserId.Value;
        var query = _dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.CreatorId == userId);

        query = tab.ToLowerInvariant() switch
        {
            "active" => query.Where(t => t.StatusId == TicketStatus.New ||
                                         t.StatusId == TicketStatus.Assigned ||
                                         t.StatusId == TicketStatus.InProgress ||
                                         t.StatusId == TicketStatus.Waiting),
            "resolved" => query.Where(t => t.StatusId == TicketStatus.Resolved),
            "closed" => query.Where(t => t.StatusId == TicketStatus.Closed),
            "rejected" => query.Where(t => t.StatusId == TicketStatus.Rejected),
            _ => query
        };

        var totalCount = await query.CountAsync();
        var totalPages = Math.Max(1, (int)Math.Ceiling(totalCount / (double)pageSize));
        page = Math.Min(page, totalPages);

        var tickets = await query
            .OrderByDescending(t => t.CreatedAt)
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
    [Route("/Ticket/Create")]
    public async Task<IActionResult> Create()
    {
        if (!CurrentUserId.HasValue)
            return RedirectToAction("Login", "Auth");

        var user = await _dbContext.Users.AsNoTracking()
            .Where(u => u.Id == CurrentUserId.Value)
            .Select(u => new { u.Department })
            .FirstOrDefaultAsync();

        await PopulateAvailableAssetsAsync(CurrentUserId.Value);
        return View(new CreateTicketViewModel
        {
            Location = user?.Department
        });
    }

    [HttpPost]
    [Route("/Ticket/Create")]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(CreateTicketViewModel model)
    {
        if (!CurrentUserId.HasValue)
            return RedirectToAction("Login", "Auth");

        var userId = CurrentUserId.Value;

        if (!ModelState.IsValid)
        {
            await PopulateAvailableAssetsAsync(userId);
            return View(model);
        }

        string? validatedMime = null;
        if (model.Attachment != null && model.Attachment.Length > 0)
        {
            var fileValidation = await FileUploadValidator.ValidateAndGetSafeMimeAsync(model.Attachment);
            if (fileValidation.IsFailure)
            {
                ModelState.AddModelError(nameof(model.Attachment), fileValidation.Error.Description);
                await PopulateAvailableAssetsAsync(userId);
                return View(model);
            }
            validatedMime = fileValidation.Value;
        }

        int? validAssetId = null;
        if (model.AssetId.HasValue)
        {
            var asset = await _dbContext.Assets.AsNoTracking()
                .FirstOrDefaultAsync(a => a.Id == model.AssetId.Value && a.Status != AssetStatus.Retired);
            if (asset == null || (!asset.IsShared && asset.AssignedUserId != userId && !User.IsInRole(RoleNames.Admin) && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Staff)))
            {
                ModelState.AddModelError(nameof(model.AssetId), "Thiết bị được chọn không hợp lệ hoặc không thuộc quyền sử dụng của bạn.");
                await PopulateAvailableAssetsAsync(userId);
                return View(model);
            }
            validAssetId = asset.Id;
        }

        var ticketResult = Ticket.Create(
            model.Title,
            model.Description,
            model.Type,
            model.Impact,
            model.Urgency,
            model.Category,
            userId,
            validAssetId,
            model.Location,
            _dateTime.UtcNow,
            _slaCalculator);

        if (ticketResult.IsFailure)
        {
            ModelState.AddModelError(string.Empty, ticketResult.Error.Description);
            await PopulateAvailableAssetsAsync(userId);
            return View(model);
        }

        var ticket = ticketResult.Value;

        await _dbContext.Tickets.AddAsync(ticket);
        await _dbContext.SaveChangesAsync();

        if (model.Attachment != null && model.Attachment.Length > 0 && validatedMime != null)
        {
            var uploadsFolder = TicketQueryExtensions.GetUploadRoot(_env);
            Directory.CreateDirectory(uploadsFolder);

            var ext = Path.GetExtension(model.Attachment.FileName).ToLowerInvariant();
            var physicalFileName = $"{Guid.NewGuid()}{ext}";
            var physicalPath = Path.Combine(uploadsFolder, physicalFileName);

            await using (var stream = new FileStream(physicalPath, FileMode.Create))
            {
                await model.Attachment.CopyToAsync(stream);
            }

            var attachResult = Attachment.Create(
                ticketId: ticket.Id,
                fileName: physicalFileName,
                originalFileName: Path.GetFileName(model.Attachment.FileName),
                contentType: validatedMime,
                fileSize: model.Attachment.Length
            );

            if (attachResult.IsSuccess)
            {
                await _dbContext.Attachments.AddAsync(attachResult.Value);
                await _dbContext.SaveChangesAsync();
            }
        }

        TempData["SuccessMessage"] = $"Đã gửi yêu cầu #{ticket.Id}.";
        return RedirectToAction(nameof(Details), new { id = ticket.Id });
    }

    [HttpGet]
    [Route("/Ticket/PreviewSla")]
    public IActionResult PreviewSla(TicketType type, TicketImpact impact, TicketUrgency urgency)
    {
        if (!Enum.IsDefined(type)) type = TicketType.Incident;
        if (!Enum.IsDefined(impact)) impact = TicketImpact.Individual;
        if (!Enum.IsDefined(urgency)) urgency = TicketUrgency.Medium;

        var priority = _slaCalculator.CalculatePriority(type, impact, urgency);
        var (frt, res) = _slaCalculator.GetSlaTargets(type, priority);
        var now = _dateTime.UtcNow;
        var frtDue = BusinessHoursSlaCalculator.ToVietnamTime(_slaCalculator.AddBusinessTime(now, frt));
        var resDue = BusinessHoursSlaCalculator.ToVietnamTime(_slaCalculator.AddBusinessTime(now, res));

        var frtLabel = frt.TotalMinutes < 60
            ? $"{(int)frt.TotalMinutes} phút"
            : $"{(int)frt.TotalHours} giờ";

        return Ok(new
        {
            priority = priority.ToString(),
            priorityLabel = priority.ToViLabel(),
            firstResponseLabel = frtLabel,
            resolutionLabel = $"{(int)res.TotalHours} giờ làm việc",
            firstResponseDueAt = frtDue.ToString("dd/MM/yyyy HH:mm"),
            dueAt = resDue.ToString("dd/MM/yyyy HH:mm")
        });
    }

    [HttpGet]
    [Route("/Ticket/Details/{id}")]
    public async Task<IActionResult> Details(int id)
    {
        var ticket = await _dbContext.Tickets.LoadDetailsTicketAsync(id);
        if (ticket == null)
            return NotFound();

        if (ticket.CreatorId != CurrentUserId!.Value &&
            ticket.AssignedToId != CurrentUserId.Value &&
            !User.IsInRole(RoleNames.Leader) &&
            !User.IsInRole(RoleNames.Admin))
        {
            _logger.LogWarning("Truy cập trái phép Ticket #{TicketId} bởi User #{UserId}", id, CurrentUserId);
            return Forbid();
        }

        return View(ticket.ToDetailsViewModel(includeInternalComments: false));
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> AddComment(int id, string content)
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

        if (ticket == null)
            return NotFound();

        if (ticket.CreatorId != CurrentUserId!.Value && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Admin))
            return Forbid();

        if (!ticket.CanComment())
        {
            var errorMsg = "Yêu cầu này đã được giải quyết hoặc đóng, không thể gửi thêm bình luận.";
            if (IsAjaxRequest) return BadRequest(new { message = errorMsg });
            TempData["ErrorMessage"] = errorMsg;
            return RedirectToAction(nameof(Details), new { id });
        }

        if (ticket.StatusId == TicketStatus.Waiting && ticket.CreatorId == CurrentUserId.Value)
        {
            var actorId = ticket.AssignedToId ?? CurrentUserId.Value;
            ticket.ResumeSla(_dateTime.UtcNow, _slaCalculator);
            ticket.TransitionTo(new InProgressState(ticket), CurrentUserId.Value, _dateTime.UtcNow);
            if (!ticket.FirstRespondedAt.HasValue && actorId != CurrentUserId.Value)
            {
                ticket.RecordFirstResponse(_dateTime.UtcNow);
            }
        }
        else if (User.IsInRole(RoleNames.Leader) || User.IsInRole(RoleNames.Admin))
        {
            ticket.RecordFirstResponse(_dateTime.UtcNow);
        }

        var saveResult = await TicketQueryExtensions.SaveCommentAsync(
            _dbContext, ticket, CurrentUserId.Value, CurrentUserRole, User.Identity?.Name, content, isInternal: false);

        if (saveResult.IsFailure)
        {
            if (IsAjaxRequest) return BadRequest(new { message = saveResult.Error.Description });
            TempData["ErrorMessage"] = saveResult.Error.Description;
            return RedirectToAction(nameof(Details), new { id });
        }

        if (IsAjaxRequest)
        {
            return Ok(new { success = true, message = "Đã gửi phản hồi.", comment = saveResult.Value });
        }

        TempData["SuccessMessage"] = "Đã gửi phản hồi.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> CloseAndRate(CloseAndRateViewModel model)
    {
        if (!ModelState.IsValid)
        {
            TempData["ErrorMessage"] = "Vui lòng chọn số sao đánh giá hợp lệ (1-5 sao).";
            return RedirectToAction(nameof(Details), new { id = model.TicketId });
        }

        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .FirstOrDefaultAsync(t => t.Id == model.TicketId);

        if (ticket == null) return NotFound();

        if (ticket.CreatorId != CurrentUserId!.Value && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Admin))
            return Forbid();

        var feedbackResult = Feedback.Create(model.TicketId, model.Rating, model.Comment);
        if (feedbackResult.IsFailure)
        {
            TempData["ErrorMessage"] = feedbackResult.Error.Description;
            return RedirectToAction(nameof(Details), new { id = model.TicketId });
        }

        var currentUser = await _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == CurrentUserId.Value);
        var closeResult = ticket.Close(feedbackResult.Value, currentUser);
        if (closeResult.IsFailure)
        {
            TempData["ErrorMessage"] = closeResult.Error.Description;
            return RedirectToAction(nameof(Details), new { id = model.TicketId });
        }

        await _dbContext.Feedbacks.AddAsync(feedbackResult.Value);
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã đóng yêu cầu và ghi nhận đánh giá.";
        return RedirectToAction(nameof(Details), new { id = model.TicketId });
    }

    [HttpPost]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Reopen(int id, string reason)
    {
        var ticket = await _dbContext.Tickets
            .Include(t => t.Status)
            .Include(t => t.AssignedTo)
            .FirstOrDefaultAsync(t => t.Id == id);

        if (ticket == null) return NotFound();

        if (ticket.CreatorId != CurrentUserId!.Value && !User.IsInRole(RoleNames.Leader) && !User.IsInRole(RoleNames.Admin))
            return Forbid();

        var currentUser = await _dbContext.Users.AsNoTracking().FirstOrDefaultAsync(u => u.Id == CurrentUserId.Value);
        var reopenResult = ticket.Reopen(reason, currentUser);
        if (reopenResult.IsFailure)
        {
            TempData["ErrorMessage"] = reopenResult.Error.Description;
            return RedirectToAction(nameof(Details), new { id });
        }

        var commentResult = Comment.Create(ticket.Id, CurrentUserId.Value, $"Yêu cầu mở lại: {reason.Trim()}", isInternal: false);
        if (commentResult.IsSuccess)
        {
            await _dbContext.Comments.AddAsync(commentResult.Value);
        }

        var log = SystemLog.Create(
            action: "Ticket Reopened",
            details: $"Yêu cầu #{ticket.Id} đã được mở lại. Lý do: {reason.Trim()}",
            userId: CurrentUserId.Value,
            ipAddress: HttpContext.Connection.RemoteIpAddress?.ToString()
        );
        if (log.IsSuccess) await _dbContext.SystemLogs.AddAsync(log.Value);

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã mở lại yêu cầu để bộ phận IT kiểm tra tiếp.";
        return RedirectToAction(nameof(Details), new { id });
    }

    [HttpGet]
    public async Task<IActionResult> DownloadAttachment(int id)
    {
        var attachment = await _dbContext.Attachments
            .AsNoTracking()
            .Include(a => a.Ticket)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (attachment == null) return NotFound();

        if (attachment.Ticket.CreatorId != CurrentUserId!.Value &&
            attachment.Ticket.AssignedToId != CurrentUserId.Value &&
            !User.IsInRole(RoleNames.Leader) &&
            !User.IsInRole(RoleNames.Admin))
        {
            return Forbid();
        }

        var uploadRoot = TicketQueryExtensions.GetUploadRoot(_env);
        var safeFileName = Path.GetFileName(attachment.FileName);
        var fullPath = Path.GetFullPath(Path.Combine(uploadRoot, safeFileName));

        if (!fullPath.StartsWith(uploadRoot + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(fullPath, uploadRoot, StringComparison.OrdinalIgnoreCase))
        {
            return Forbid();
        }

        if (!System.IO.File.Exists(fullPath))
            return NotFound("Tệp không tồn tại trên máy chủ.");

        var safeMime = FileUploadValidator.TryGetSafeMimeForStoredExtension(safeFileName, out var mapped)
            ? mapped
            : "application/octet-stream";

        Response.Headers["X-Content-Type-Options"] = "nosniff";
        return PhysicalFile(fullPath, safeMime, Path.GetFileName(attachment.OriginalFileName));
    }

    private async Task PopulateAvailableAssetsAsync(int userId)
    {
        var assets = await _dbContext.Assets
            .AsNoTracking()
            .Where(a => a.Status != AssetStatus.Retired && (a.AssignedUserId == userId || a.IsShared))
            .OrderBy(a => a.IsShared)
            .ThenBy(a => a.AssetTag)
            .Select(a => new
            {
                a.Id,
                Label = a.IsShared
                    ? $"[Dùng chung] {a.AssetTag} - {a.Name} ({a.Location})"
                    : $"[Được giao] {a.AssetTag} - {a.Name} ({a.Hostname})"
            })
            .ToListAsync();

        ViewBag.AvailableAssets = assets;
    }
}
