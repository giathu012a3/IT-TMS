using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

public enum KbVisibility
{
    [Display(Name = "Toàn công ty")]
    Public = 1,

    [Display(Name = "Nội bộ IT")]
    Internal = 2
}
