using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

public enum AssetType
{
    [Display(Name = "Laptop")]
    Laptop = 1,

    [Display(Name = "Máy tính bàn")]
    Desktop = 2,

    [Display(Name = "Máy in / Scan")]
    Printer = 3,

    [Display(Name = "Thiết bị mạng")]
    NetworkDevice = 4,

    [Display(Name = "Màn hình")]
    Monitor = 5,

    [Display(Name = "Thiết bị khác")]
    Other = 6
}
