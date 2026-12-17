using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

public enum TicketImpact
{
    [Display(Name = "Chỉ mình tôi")]
    Individual = 1,

    [Display(Name = "Một phòng ban")]
    Department = 2,

    [Display(Name = "Toàn công ty")]
    CompanyWide = 3
}
