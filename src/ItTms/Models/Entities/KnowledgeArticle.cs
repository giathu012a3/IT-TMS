namespace ItTms.Models.Entities;

public class KnowledgeArticle : EntityBase<int>
{
    private KnowledgeArticle() { }

    public string Title { get; private set; } = string.Empty;
    public string Symptoms { get; private set; } = string.Empty;
    public string Content { get; private set; } = string.Empty;
    public TicketCategory Category { get; private set; } = TicketCategory.Other;
    public KbVisibility Visibility { get; private set; } = KbVisibility.Public;
    public int? SourceTicketId { get; private set; }
    public int AuthorId { get; private set; }
    public int ViewCount { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public virtual User Author { get; private set; } = null!;
    public virtual Ticket? SourceTicket { get; private set; }

    public static Result<KnowledgeArticle> Create(
        string title,
        string symptoms,
        string content,
        TicketCategory category,
        KbVisibility visibility,
        int authorId,
        int? sourceTicketId = null)
    {
        if (string.IsNullOrWhiteSpace(title))
            return Result<KnowledgeArticle>.Failure(new Error("KB_TITLE_REQUIRED", "Tiêu đề bài hướng dẫn không được để trống.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(content))
            return Result<KnowledgeArticle>.Failure(new Error("KB_CONTENT_REQUIRED", "Nội dung hướng dẫn không được để trống.", ErrorType.Validation));

        if (authorId <= 0)
            return Result<KnowledgeArticle>.Failure(new Error("KB_AUTHOR_INVALID", "Tác giả không hợp lệ.", ErrorType.Validation));

        var now = DateTime.UtcNow;
        return Result<KnowledgeArticle>.Success(new KnowledgeArticle
        {
            Title = title.Trim(),
            Symptoms = string.IsNullOrWhiteSpace(symptoms) ? title.Trim() : symptoms.Trim(),
            Content = content.Trim(),
            Category = category,
            Visibility = visibility,
            AuthorId = authorId,
            SourceTicketId = sourceTicketId,
            ViewCount = 0,
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    public Result Update(
        string title,
        string symptoms,
        string content,
        TicketCategory category,
        KbVisibility visibility)
    {
        if (string.IsNullOrWhiteSpace(title))
            return Result.Failure(new Error("KB_TITLE_REQUIRED", "Tiêu đề bài hướng dẫn không được để trống.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(content))
            return Result.Failure(new Error("KB_CONTENT_REQUIRED", "Nội dung hướng dẫn không được để trống.", ErrorType.Validation));

        Title = title.Trim();
        Symptoms = string.IsNullOrWhiteSpace(symptoms) ? title.Trim() : symptoms.Trim();
        Content = content.Trim();
        Category = category;
        Visibility = visibility;
        UpdatedAt = DateTime.UtcNow;
        return Result.Success();
    }

    public void IncrementViews() => ViewCount++;
}
