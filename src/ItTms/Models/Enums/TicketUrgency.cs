using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

public enum TicketUrgency
{
    [Display(Name = "Không gấp")]
    Low = 1,

    [Display(Name = "Bình thường")]
    Medium = 2,

    [Display(Name = "Cần xử lý gấp")]
    High = 3
}
