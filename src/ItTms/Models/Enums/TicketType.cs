using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

public enum TicketType
{
    [Display(Name = "Sự cố")]
    Incident = 1,

    [Display(Name = "Yêu cầu dịch vụ")]
    ServiceRequest = 2
}
