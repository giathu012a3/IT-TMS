namespace ItTms.Controllers;

[Authorize]
public class KnowledgeBaseController : BaseController
{
    private readonly ItTmsDbContext _dbContext;

    public KnowledgeBaseController(ItTmsDbContext dbContext)
    {
        _dbContext = dbContext;
    }

    private bool CanManageKb() =>
        User.IsInRole(RoleNames.Admin) ||
        User.IsInRole(RoleNames.Leader) ||
        User.IsInRole(RoleNames.Staff);

    [HttpGet]
    public async Task<IActionResult> Index(string? keyword, TicketCategory? category, KbVisibility? visibility)
    {
        var isItStaff = CanManageKb();
        var query = _dbContext.KnowledgeArticles.AsNoTracking().AsQueryable();

        if (!isItStaff)
        {
            query = query.Where(k => k.Visibility == KbVisibility.Public);
        }
        else if (visibility.HasValue)
        {
            query = query.Where(k => k.Visibility == visibility.Value);
        }

        if (category.HasValue)
        {
            query = query.Where(k => k.Category == category.Value);
        }

        if (!string.IsNullOrWhiteSpace(keyword))
        {
            var k = keyword.Trim().ToLowerInvariant();
            query = query.Where(a => a.Title.ToLower().Contains(k) ||
                                     a.Symptoms.ToLower().Contains(k) ||
                                     a.Content.ToLower().Contains(k));
        }

        var items = await query
            .OrderByDescending(a => a.UpdatedAt)
            .Select(a => new KnowledgeArticleItemViewModel
            {
                Id = a.Id,
                Title = a.Title,
                Symptoms = a.Symptoms,
                Content = a.Content,
                Category = a.Category,
                Visibility = a.Visibility,
                SourceTicketId = a.SourceTicketId,
                AuthorName = a.Author.FullName,
                ViewCount = a.ViewCount,
                UpdatedAt = a.UpdatedAt
            })
            .ToListAsync();

        ViewBag.CurrentKeyword = keyword;
        ViewBag.CurrentCategory = category;
        ViewBag.CurrentVisibility = visibility;
        ViewBag.CanManage = isItStaff;
        return View(items);
    }

    [HttpGet]
    public async Task<IActionResult> Details(int id)
    {
        var article = await _dbContext.KnowledgeArticles
            .Include(a => a.Author)
            .FirstOrDefaultAsync(a => a.Id == id);

        if (article == null) return NotFound();

        if (article.Visibility == KbVisibility.Internal && !CanManageKb())
            return Forbid();

        article.IncrementViews();
        await _dbContext.SaveChangesAsync();

        ViewBag.CanManage = CanManageKb();
        return View(new KnowledgeArticleItemViewModel
        {
            Id = article.Id,
            Title = article.Title,
            Symptoms = article.Symptoms,
            Content = article.Content,
            Category = article.Category,
            Visibility = article.Visibility,
            SourceTicketId = article.SourceTicketId,
            AuthorName = article.Author.FullName,
            ViewCount = article.ViewCount,
            UpdatedAt = article.UpdatedAt
        });
    }

    [HttpGet]
    public async Task<IActionResult> Suggest(string? q)
    {
        if (string.IsNullOrWhiteSpace(q) || q.Trim().Length < 2)
            return Ok(Array.Empty<object>());

        var terms = q.Trim().ToLowerInvariant()
            .Split(' ', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
            .Where(t => t.Length >= 2)
            .Distinct()
            .Take(5)
            .ToArray();

        if (terms.Length == 0)
            return Ok(Array.Empty<object>());

        var firstTerm = terms[0];
        var publicArticles = await _dbContext.KnowledgeArticles
            .AsNoTracking()
            .Where(a => a.Visibility == KbVisibility.Public &&
                        (a.Title.ToLower().Contains(firstTerm) || a.Symptoms.ToLower().Contains(firstTerm)))
            .Select(a => new
            {
                a.Id,
                a.Title,
                a.Symptoms,
                a.Category,
                Snippet = a.Content.Length > 110 ? a.Content.Substring(0, 110) + "..." : a.Content
            })
            .Take(20)
            .ToListAsync();

        var matches = publicArticles
            .Select(a =>
            {
                var hay = $"{a.Title} {a.Symptoms}".ToLowerInvariant();
                var score = terms.Count(t => hay.Contains(t));
                return new { Article = a, Score = score };
            })
            .Where(x => x.Score > 0)
            .OrderByDescending(x => x.Score)
            .ThenBy(x => x.Article.Title)
            .Take(4)
            .Select(x => new
            {
                id = x.Article.Id,
                title = x.Article.Title,
                category = x.Article.Category.ToViLabel(),
                snippet = x.Article.Snippet
            })
            .ToList();

        return Ok(matches);
    }

    [HttpGet]
    [AuthorizeRoles(RoleNames.Staff, RoleNames.Leader, RoleNames.Admin)]
    public IActionResult Create()
    {
        return View(new KnowledgeArticleFormViewModel());
    }

    [HttpGet]
    [AuthorizeRoles(RoleNames.Staff, RoleNames.Leader, RoleNames.Admin)]
    public async Task<IActionResult> PromoteFromTicket(int id)
    {
        var ticket = await _dbContext.Tickets.AsNoTracking().FirstOrDefaultAsync(t => t.Id == id);
        if (ticket == null) return NotFound();

        if (User.IsInRole(RoleNames.Staff) && ticket.AssignedToId != CurrentUserId)
            return Forbid();

        return View("Create", new KnowledgeArticleFormViewModel
        {
            Title = ticket.Title,
            Symptoms = ticket.Title,
            Content = string.IsNullOrWhiteSpace(ticket.ResolutionNote)
                ? ticket.Description
                : $"Triệu chứng:\n{ticket.Description}\n\nCách khắc phục:\n{ticket.ResolutionNote}",
            Category = ticket.Category,
            Visibility = KbVisibility.Public,
            SourceTicketId = ticket.Id
        });
    }

    [HttpPost]
    [AuthorizeRoles(RoleNames.Staff, RoleNames.Leader, RoleNames.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Create(KnowledgeArticleFormViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var res = KnowledgeArticle.Create(
            model.Title,
            model.Symptoms,
            model.Content,
            model.Category,
            model.Visibility,
            CurrentUserId!.Value,
            model.SourceTicketId);

        if (res.IsFailure)
        {
            ModelState.AddModelError(string.Empty, res.Error.Description);
            return View(model);
        }

        await _dbContext.KnowledgeArticles.AddAsync(res.Value);
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã lưu bài hướng dẫn.";
        return RedirectToAction(nameof(Details), new { id = res.Value.Id });
    }

    [HttpGet]
    [AuthorizeRoles(RoleNames.Staff, RoleNames.Leader, RoleNames.Admin)]
    public async Task<IActionResult> Edit(int id)
    {
        var article = await _dbContext.KnowledgeArticles.FindAsync(id);
        if (article == null) return NotFound();

        if (User.IsInRole(RoleNames.Staff) && article.Visibility == KbVisibility.Internal && article.AuthorId != CurrentUserId)
            return Forbid();

        return View(new KnowledgeArticleFormViewModel
        {
            Id = article.Id,
            Title = article.Title,
            Symptoms = article.Symptoms,
            Content = article.Content,
            Category = article.Category,
            Visibility = article.Visibility,
            SourceTicketId = article.SourceTicketId
        });
    }

    [HttpPost]
    [AuthorizeRoles(RoleNames.Staff, RoleNames.Leader, RoleNames.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Edit(KnowledgeArticleFormViewModel model)
    {
        if (!ModelState.IsValid)
            return View(model);

        var article = await _dbContext.KnowledgeArticles.FindAsync(model.Id);
        if (article == null) return NotFound();

        if (User.IsInRole(RoleNames.Staff) && article.Visibility == KbVisibility.Internal && article.AuthorId != CurrentUserId)
            return Forbid();

        var res = article.Update(model.Title, model.Symptoms, model.Content, model.Category, model.Visibility);
        if (res.IsFailure)
        {
            ModelState.AddModelError(string.Empty, res.Error.Description);
            return View(model);
        }

        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã cập nhật bài hướng dẫn.";
        return RedirectToAction(nameof(Details), new { id = article.Id });
    }

    [HttpPost]
    [AuthorizeRoles(RoleNames.Leader, RoleNames.Admin)]
    [ValidateAntiForgeryToken]
    public async Task<IActionResult> Delete(int id)
    {
        var article = await _dbContext.KnowledgeArticles.FindAsync(id);
        if (article == null) return NotFound();

        _dbContext.KnowledgeArticles.Remove(article);
        await _dbContext.SaveChangesAsync();

        TempData["SuccessMessage"] = "Đã xóa bài hướng dẫn.";
        return RedirectToAction(nameof(Index));
    }
}
