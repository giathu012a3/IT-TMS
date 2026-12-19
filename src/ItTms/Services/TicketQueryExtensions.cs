using Microsoft.EntityFrameworkCore;

namespace ItTms.Services;

/// <summary>
/// Projection và ánh xạ dữ liệu Ticket dùng chung cho các Controller.
/// </summary>
public static class TicketQueryExtensions
{
    public static IQueryable<TicketListItemViewModel> SelectListItem(this IQueryable<Ticket> query)
    {
        return query.Select(t => new TicketListItemViewModel
        {
            Id = t.Id,
            Title = t.Title,
            Type = t.Type,
            Priority = t.Priority,
            Category = t.Category,
            StatusId = t.StatusId,
            StatusName = t.Status.Name,
            StatusLabel = t.Status.Label,
            StatusColorClass = t.Status.ColorClass,
            CreatorId = t.CreatorId,
            CreatorName = t.Creator.FullName,
            AssignedToId = t.AssignedToId,
            AssignedToName = t.AssignedTo != null ? t.AssignedTo.FullName : null,
            AssetTag = t.Asset != null ? t.Asset.AssetTag : null,
            Location = t.Location,
            IsEscalated = t.IsEscalated,
            EscalationReason = t.EscalationReason,
            CreatedAt = t.CreatedAt,
            FirstResponseDueAt = t.FirstResponseDueAt,
            FirstRespondedAt = t.FirstRespondedAt,
            DueAt = t.DueAt,
            ResolvedAt = t.ResolvedAt,
            FeedbackRating = t.Feedback != null ? t.Feedback.Rating : null
        });
    }

    public static Task<Ticket?> LoadDetailsTicketAsync(this IQueryable<Ticket> query, int id, CancellationToken ct = default)
    {
        return query
            .AsNoTracking()
            .Include(t => t.Status)
            .Include(t => t.Creator)
            .Include(t => t.AssignedTo)
            .Include(t => t.Asset)
            .Include(t => t.Attachments)
            .Include(t => t.Feedback)
            .Include(t => t.Comments)
                .ThenInclude(c => c.User)
            .FirstOrDefaultAsync(t => t.Id == id, ct);
    }

    public static TicketDetailsViewModel ToDetailsViewModel(this Ticket ticket, bool includeInternalComments)
    {
        var comments = ticket.Comments
            .Where(c => includeInternalComments || !c.IsInternal)
            .OrderBy(c => c.CreatedAt)
            .Select(c => new CommentItemViewModel
            {
                Id = c.Id,
                UserId = c.UserId,
                AuthorName = c.User.FullName,
                AuthorRole = c.User.Role.ToString(),
                Content = c.Content,
                IsInternal = c.IsInternal,
                CreatedAt = c.CreatedAt
            })
            .ToList();

        var attachments = ticket.Attachments
            .OrderByDescending(a => a.CreatedAt)
            .Select(a => new AttachmentItemViewModel
            {
                Id = a.Id,
                FileName = a.FileName,
                OriginalFileName = a.OriginalFileName,
                ContentType = a.ContentType,
                FileSize = a.FileSize,
                CreatedAt = a.CreatedAt
            })
            .ToList();

        return new TicketDetailsViewModel
        {
            Id = ticket.Id,
            Title = ticket.Title,
            Description = ticket.Description,
            Type = ticket.Type,
            Impact = ticket.Impact,
            Urgency = ticket.Urgency,
            Priority = ticket.Priority,
            Category = ticket.Category,
            StatusId = ticket.StatusId,
            StatusName = ticket.Status.Name,
            StatusLabel = ticket.Status.Label,
            StatusColorClass = ticket.Status.ColorClass,
            CanComment = ticket.CanComment(),
            CreatorId = ticket.CreatorId,
            CreatorName = ticket.Creator.FullName,
            CreatorEmail = ticket.Creator.Email,
            CreatorDepartment = ticket.Creator.Department,
            AssignedToId = ticket.AssignedToId,
            AssignedToName = ticket.AssignedTo?.FullName,
            AssignedToEmail = ticket.AssignedTo?.Email,
            AssetId = ticket.AssetId,
            AssetTag = ticket.Asset?.AssetTag,
            AssetName = ticket.Asset?.Name,
            AssetHostname = ticket.Asset?.Hostname,
            AssetIp = ticket.Asset?.IpAddress,
            Location = ticket.Location,
            CreatedAt = ticket.CreatedAt,
            FirstResponseDueAt = ticket.FirstResponseDueAt,
            FirstRespondedAt = ticket.FirstRespondedAt,
            DueAt = ticket.DueAt,
            SlaPausedAt = ticket.SlaPausedAt,
            TotalPausedMinutes = ticket.TotalPausedMinutes,
            ResolvedAt = ticket.ResolvedAt,
            ClosedAt = ticket.ClosedAt,
            AutoClosed = ticket.AutoClosed,
            RejectionReason = ticket.RejectionReason,
            ResolutionCode = ticket.ResolutionCode,
            ResolutionNote = ticket.ResolutionNote,
            IsEscalated = ticket.IsEscalated,
            EscalationReason = ticket.EscalationReason,
            EscalatedAt = ticket.EscalatedAt,
            Comments = comments,
            Attachments = attachments,
            Feedback = ticket.Feedback != null ? new FeedbackItemViewModel
            {
                Id = ticket.Feedback.Id,
                Rating = ticket.Feedback.Rating,
                Comment = ticket.Feedback.Comment,
                CreatedAt = ticket.Feedback.CreatedAt
            } : null
        };
    }

    public static async Task<Result<object>> SaveCommentAsync(
        ItTmsDbContext db,
        Ticket ticket,
        int userId,
        string? fallbackRole,
        string? fallbackName,
        string content,
        bool isInternal)
    {
        var commentResult = Comment.Create(ticket.Id, userId, content, isInternal);
        if (commentResult.IsFailure)
            return Result<object>.Failure(commentResult.Error);

        var comment = commentResult.Value;
        ticket.Comments.Add(comment);
        await db.Comments.AddAsync(comment);
        await db.SaveChangesAsync();

        ticket.AddDomainEvent(new CommentAddedEvent(
            comment.Id,
            ticket.Id,
            userId,
            comment.Content,
            comment.IsInternal,
            comment.CreatedAt));

        await db.SaveChangesAsync();

        var author = await db.Users.AsNoTracking()
            .Where(u => u.Id == userId)
            .Select(u => new { u.FullName, u.Role })
            .FirstOrDefaultAsync();

        var rawRole = author?.Role.ToString() ?? fallbackRole ?? RoleNames.User;
        object payload = new
        {
            id = comment.Id,
            ticketId = ticket.Id,
            authorId = userId,
            authorUserId = userId,
            authorName = author?.FullName ?? fallbackName ?? "Nhân viên",
            authorRole = EnumDisplayExtensions.ToViRoleLabel(rawRole),
            content = comment.Content,
            createdAt = comment.CreatedAt,
            isInternal = comment.IsInternal,
            formattedTime = "Vừa xong"
        };

        return Result<object>.Success(payload);
    }

    public static string GetUploadRoot(IWebHostEnvironment env)
    {
        var dataDir = Environment.GetEnvironmentVariable("IT_TMS_DATA_DIR");
        var root = !string.IsNullOrWhiteSpace(dataDir)
            ? Path.Combine(dataDir, "uploads", "tickets")
            : Path.Combine(env.ContentRootPath, "App_Data", "uploads", "tickets");
        return Path.GetFullPath(root);
    }
}
