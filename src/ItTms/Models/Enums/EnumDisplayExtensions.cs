using System.Collections.Concurrent;
using System.ComponentModel.DataAnnotations;
using System.Reflection;

namespace ItTms.Models.Enums;

/// <summary>
/// Chuyển giá trị enum sang nhãn tiếng Việt và lớp badge dùng chung toàn giao diện.
/// </summary>
public static class EnumDisplayExtensions
{
    private static readonly ConcurrentDictionary<Enum, string> LabelCache = new();

    public static string ToViLabel(this Enum value)
    {
        return LabelCache.GetOrAdd(value, static e =>
        {
            var member = e.GetType().GetMember(e.ToString()).FirstOrDefault();
            var display = member?.GetCustomAttribute<DisplayAttribute>();
            return display?.GetName() ?? e.ToString();
        });
    }

    public static string ToViRoleLabel(string? roleName) => roleName switch
    {
        RoleNames.Admin => "Quản trị viên",
        RoleNames.Leader => "Trưởng nhóm IT",
        RoleNames.Staff => "Kỹ thuật viên",
        RoleNames.User => "Nhân viên",
        _ => roleName ?? "—"
    };

    public static string ToPriorityBadgeClass(this TicketPriority priority) => priority switch
    {
        TicketPriority.Critical => "bg-danger",
        TicketPriority.High => "bg-warning",
        TicketPriority.Medium => "bg-primary",
        _ => "bg-secondary-subtle"
    };
}
