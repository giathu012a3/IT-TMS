using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

/// <summary>
/// Mức độ ưu tiên của yêu cầu hỗ trợ (quyết định hạn cam kết SLA DueAt).
/// </summary>
public enum TicketPriority
{
    [Display(Name = "Thấp")]
    Low = 1,

    [Display(Name = "Trung bình")]
    Medium = 2,

    [Display(Name = "Cao")]
    High = 3,

    [Display(Name = "Khẩn cấp")]
    Critical = 4
}
