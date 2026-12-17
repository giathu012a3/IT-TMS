using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.Enums;

/// <summary>
/// Vai trò người dùng trong hệ thống IT-TMS.
/// </summary>
public enum UserRole
{
    [Display(Name = "Người dùng")]
    User = 1,

    [Display(Name = "Kỹ thuật viên")]
    Staff = 2,

    [Display(Name = "Trưởng nhóm")]
    Leader = 3,

    [Display(Name = "Quản trị viên")]
    Admin = 4
}
