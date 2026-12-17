using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

public enum ResolutionCode
{
    [Display(Name = "Đã khắc phục triệt để")]
    Fixed = 1,

    [Display(Name = "Giải pháp tạm thời")]
    Workaround = 2,

    [Display(Name = "Lỗi thao tác người dùng")]
    UserError = 3,

    [Display(Name = "Thay thế phần cứng")]
    HardwareReplaced = 4,

    [Display(Name = "Đã cấp quyền / Tài khoản")]
    AccessGranted = 5,

    [Display(Name = "Chuyển nhà cung cấp / Hãng")]
    VendorEscalation = 6,

    [Display(Name = "Yêu cầu trùng lặp")]
    Duplicate = 7
}
