using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

/// <summary>
/// Trạng thái hoạt động của tài khoản người dùng.
/// </summary>
public enum UserStatus
{
    [Display(Name = "Đang hoạt động")]
    Active = 1,

    [Display(Name = "Đã khóa")]
    Inactive = 2
}
