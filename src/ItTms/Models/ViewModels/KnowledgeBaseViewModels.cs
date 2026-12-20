using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.ViewModels;

public class KnowledgeArticleItemViewModel
{
    public int Id { get; set; }
    public string Title { get; set; } = string.Empty;
    public string Symptoms { get; set; } = string.Empty;
    public string Content { get; set; } = string.Empty;
    public TicketCategory Category { get; set; }
    public KbVisibility Visibility { get; set; }
    public int? SourceTicketId { get; set; }
    public string AuthorName { get; set; } = string.Empty;
    public int ViewCount { get; set; }
    public DateTime UpdatedAt { get; set; }
}

public class KnowledgeArticleFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập tiêu đề bài hướng dẫn.")]
    [StringLength(180)]
    [Display(Name = "Tiêu đề")]
    public string Title { get; set; } = string.Empty;

    [StringLength(1000)]
    [Display(Name = "Từ khóa / Triệu chứng thường gặp")]
    public string Symptoms { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập nội dung các bước xử lý.")]
    [Display(Name = "Các bước xử lý")]
    public string Content { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Danh mục")]
    public TicketCategory Category { get; set; } = TicketCategory.Software;

    [Required]
    [Display(Name = "Phạm vi hiển thị")]
    public KbVisibility Visibility { get; set; } = KbVisibility.Public;

    public int? SourceTicketId { get; set; }
}
