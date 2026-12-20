namespace ItTms.Controllers;

[AuthorizeRoles(RoleNames.Admin, RoleNames.Leader, RoleNames.Staff)]
public class AssetController : BaseController
{
    private readonly ItTmsDbContext _dbContext;

    public AssetController(ItTmsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    [HttpGet]
    public async Task<IActionResult> Index(string? keyword, AssetType? type, AssetStatus? status)
    {
        var query = _dbContext.Assets.AsNoTracking().AsQueryable();

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim().ToLowerInvariant();
            query = query.Where(a => a.AssetTag.ToLower().Contains(k) ||
                                     a.Name.ToLower().Contains(k) ||
                                     a.Hostname.ToLower().Contains(k) ||
                                     a.Location.ToLower().Contains(k) ||
                                     (a.IpAddress != null && a.IpAddress.Contains(k)));
        }

        if (type.HasValue) query = query.Where(a => a.Type == type.Value);
        if (status.HasValue) query = query.Where(a => a.Status == status.Value);

        var assets = await query
            .OrderBy(a => a.AssetTag)
            .Select(a => new AssetListItemViewModel
            {
                Id = a.Id,
                AssetTag = a.AssetTag,
                Name = a.Name,
                Hostname = a.Hostname,
                Type = a.Type,
                IpAddress = a.IpAddress,
                Location = a.Location,
                Status = a.Status,
                AssignedUserName = a.AssignedUser != null ? a.AssignedUser.FullName : null,
                IsShared = a.IsShared,
                LinkedTicketsCount = a.Tickets.Count
            })
            .ToListAsync();

        ViewBag.CurrentKeyword = keyword;
        ViewBag.CurrentType = type;
        ViewBag.CurrentStatus = status;
        return View(assets);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var asset = await _dbContext.Assets
            .AsNoTracking()
            .Include(a => a.AssignedUser)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (asset == null) return NotFound();

        var tickets = await _dbContext.Tickets
            .AsNoTracking()
            .Where(t => t.AssetId == id)
            .OrderByDescending(t => t.CreatedAt)
            .SelectListItem()
            .ToListAsync();

        var vm = new AssetDetailsViewModel
        {
            Asset = new AssetListItemViewModel
            {
                Id = asset.Id,
                AssetTag = asset.AssetTag,
                Name = asset.Name,
                Hostname = asset.Hostname,
                Type = asset.Type,
                IpAddress = asset.IpAddress,
                Location = asset.Location,
                Status = asset.Status,
                AssignedUserName = asset.AssignedUser?.FullName,
                IsShared = asset.IsShared,
                LinkedTicketsCount = tickets.Count
            },
            Notes = asset.Notes,
            UpdatedAt = asset.UpdatedAt,
            LinkedTickets = tickets
        };

        return View(vm);
    }

    [HttpGet]
    [AuthorizeRoles(RoleNames.Admin, RoleNames.Leader)]
    public async Task<IActionResult> Create()
    {
        await PopulateUsersAsync();
        return View(new AssetFormViewModel());
    }

    [HttpPost]
    [AuthorizeRoles(RoleNames.Admin, RoleNames.Leader)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(AssetFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateUsersAsync();
            return View(model);
        }

        var normalizedTag = model.AssetTag.Trim().ToUpperInvariant();
        if (await _dbContext.Assets.AnyAsync(a => a.AssetTag == normalizedTag))
        {
            ModelState.AddModelError(nameof(model.AssetTag), "Mã tài sản này đã tồn tại.");
            await PopulateUsersAsync();
            return View(model);
        }

        var res = Asset.Create(
            model.AssetTag,
            model.Name,
            model.Hostname,
            model.Type,
            model.Location,
            model.Status,
            model.IpAddress,
            model.AssignedUserId,
            model.IsShared,
            model.Notes);

        if (res.IsFailure)
        {
            ModelState.AddModelError(string.Empty, res.Error.Description);
            await PopulateUsersAsync();
            return View(model);
        }

        await _dbContext.Assets.AddAsync(res.Value);
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã thêm thiết bị {res.Value.AssetTag}.";
        return RedirectToAction(nameof(Index));
    }

    [HttpGet]
    [AuthorizeRoles(RoleNames.Admin, RoleNames.Leader)]
    public async Task<IActionResult> Edit(int id)
    {
        var asset = await _dbContext.Assets.FindAsync(id);
        if (asset == null) return NotFound();

        await PopulateUsersAsync();
        return View(new AssetFormViewModel
        {
            Id = asset.Id,
            AssetTag = asset.AssetTag,
            Name = asset.Name,
            Hostname = asset.Hostname,
            Type = asset.Type,
            IpAddress = asset.IpAddress,
            Location = asset.Location,
            Status = asset.Status,
            AssignedUserId = asset.AssignedUserId,
            IsShared = asset.IsShared,
            Notes = asset.Notes
        });
    }

    [HttpPost]
    [AuthorizeRoles(RoleNames.Admin, RoleNames.Leader)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(AssetFormViewModel model)
    {
        if (!ModelState.IsValid)
        {
            await PopulateUsersAsync();
            return View(model);
        }

        var asset = await _dbContext.Assets.FindAsync(model.Id);
        if (asset == null) return NotFound();

        var res = asset.Update(
            model.Name,
            model.Hostname,
            model.Type,
            model.Location,
            model.Status,
            model.IpAddress,
            model.AssignedUserId,
            model.IsShared,
            model.Notes);

        if (res.IsFailure)
        {
            ModelState.AddModelError(string.Empty, res.Error.Description);
            await PopulateUsersAsync();
            return View(model);
        }

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = $"Đã cập nhật thiết bị {asset.AssetTag}.";
        return RedirectToAction(nameof(Details), new { id = asset.Id });
    }

    private async Task PopulateUsersAsync()
    {
        ViewBag.Users = await _dbContext.Users
            .AsNoTracking()
            .Where(u => u.Status == UserStatus.Active)
            .OrderBy(u => u.FullName)
            .Select(u => new { u.Id, Display = $"{u.FullName} ({u.Department ?? u.Role.ToString()})" })
            .ToListAsync();
    }
}
