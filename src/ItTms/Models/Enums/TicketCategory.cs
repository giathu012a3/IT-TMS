using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

/// <summary>
/// Danh mục phân loại sự cố kỹ thuật.
/// </summary>
public enum TicketCategory
{
    [Display(Name = "Phần cứng")]
    Hardware = 1,

    [Display(Name = "Phần mềm")]
    Software = 2,

    [Display(Name = "Mạng")]
    Network = 3,

    [Display(Name = "Tài khoản")]
    Account = 4,

    [Display(Name = "Khác")]
    Other = 5
}
