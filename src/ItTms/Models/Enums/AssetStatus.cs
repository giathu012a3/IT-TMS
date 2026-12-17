using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

public enum AssetStatus
{
    [Display(Name = "Đang sử dụng")]
    InUse = 1,

    [Display(Name = "Trong kho")]
    InStock = 2,

    [Display(Name = "Đang sửa chữa")]
    InRepair = 3,

    [Display(Name = "Ngừng sử dụng")]
    Retired = 4
}
