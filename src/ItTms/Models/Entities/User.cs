using System.Net.Mail;
using System.Text.RegularExpressions;

namespace ItTms.Models.Entities;

public partial class User : AggregateRoot<int>
{
    public const int MaxFailedLoginAttempts = 5;
    public static readonly TimeSpan LockoutDuration = TimeSpan.FromMinutes(15);

    private User() { }

    public string Username { get; private set; } = string.Empty;
    public string Email { get; private set; } = string.Empty;
    public string PasswordHash { get; private set; } = string.Empty;
    public string FullName { get; private set; } = string.Empty;
    public UserRole Role { get; private set; }
    public UserStatus Status { get; private set; } = UserStatus.Active;
    public string? Department { get; private set; }
    public string SecurityStamp { get; private set; } = Guid.NewGuid().ToString("N");
    public int FailedLoginCount { get; private set; }
    public DateTime? LockoutEnd { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime? UpdatedAt { get; private set; }

    public bool IsActive => Status == UserStatus.Active;

    public virtual ICollection<Ticket> CreatedTickets { get; private set; } = new List<Ticket>();
    public virtual ICollection<Ticket> AssignedTickets { get; private set; } = new List<Ticket>();
    public virtual ICollection<Comment> Comments { get; private set; } = new List<Comment>();
    public virtual ICollection<Notification> Notifications { get; private set; } = new List<Notification>();
    public virtual ICollection<SystemLog> SystemLogs { get; private set; } = new List<SystemLog>();

    [GeneratedRegex("^[a-zA-Z0-9._-]{3,80}$", RegexOptions.Compiled)]
    private static partial Regex UsernamePattern();

    private static bool IsValidEmail(string email, out string normalizedEmail)
    {
        normalizedEmail = email.Trim().ToLowerInvariant();
        if (normalizedEmail.Contains(".."))
            return false;

        if (!MailAddress.TryCreate(normalizedEmail, out var parsedEmail))
            return false;

        return parsedEmail.Address == normalizedEmail
            && !parsedEmail.Host.StartsWith('.')
            && !parsedEmail.Host.EndsWith('.')
            && !parsedEmail.User.StartsWith('.')
            && !parsedEmail.User.EndsWith('.');
    }

    public static Result<User> Create(
        string username,
        string email,
        string passwordHash,
        string fullName,
        UserRole role,
        string? department = null,
        UserStatus status = UserStatus.Active)
    {
        if (string.IsNullOrWhiteSpace(username))
            return Result<User>.Failure(new Error("USER_USERNAME_REQUIRED", "Tên đăng nhập không được để trống.", ErrorType.Validation));

        var trimmedUsername = username.Trim();
        if (!UsernamePattern().IsMatch(trimmedUsername))
            return Result<User>.Failure(new Error("USER_USERNAME_INVALID", "Tên đăng nhập dài 3-80 ký tự và chỉ gồm chữ, số, '.', '_', '-'.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(email))
            return Result<User>.Failure(new Error("USER_EMAIL_REQUIRED", "Email không được để trống.", ErrorType.Validation));

        if (email.Length > 150)
            return Result<User>.Failure(new Error("USER_EMAIL_TOO_LONG", "Email không vượt quá 150 ký tự.", ErrorType.Validation));

        if (!IsValidEmail(email, out var normalizedEmail))
            return Result<User>.Failure(new Error("USER_EMAIL_INVALID", "Định dạng địa chỉ email không hợp lệ.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(passwordHash))
            return Result<User>.Failure(new Error("USER_PASSWORD_REQUIRED", "Mật khẩu đã băm không được để trống.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(fullName))
            return Result<User>.Failure(new Error("USER_FULLNAME_REQUIRED", "Họ và tên không được để trống.", ErrorType.Validation));

        var user = new User
        {
            Username = trimmedUsername.ToLowerInvariant(),
            Email = normalizedEmail,
            PasswordHash = passwordHash,
            FullName = fullName.Trim(),
            Role = role,
            Status = status,
            Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim(),
            SecurityStamp = Guid.NewGuid().ToString("N"),
            CreatedAt = DateTime.UtcNow
        };

        return Result<User>.Success(user);
    }

    public Result UpdatePassword(string newPasswordHash)
    {
        if (string.IsNullOrWhiteSpace(newPasswordHash))
            return Result.Failure(new Error("USER_PASSWORD_EMPTY", "Mật khẩu mới không được để trống.", ErrorType.Validation));

        PasswordHash = newPasswordHash;
        RotateSecurityStamp();
        return Result.Success();
    }

    public Result UpdateEmail(string email)
    {
        if (string.IsNullOrWhiteSpace(email))
            return Result.Failure(new Error("USER_EMAIL_REQUIRED", "Email không được để trống.", ErrorType.Validation));

        if (email.Length > 150 || !IsValidEmail(email, out var normalizedEmail))
            return Result.Failure(new Error("USER_EMAIL_INVALID", "Định dạng địa chỉ email không hợp lệ.", ErrorType.Validation));

        Email = normalizedEmail;
        UpdatedAt = DateTime.UtcNow;
        return Result.Success();
    }

    public Result UpdateProfile(string fullName, string? department)
    {
        if (string.IsNullOrWhiteSpace(fullName))
            return Result.Failure(new Error("USER_FULLNAME_REQUIRED", "Họ và tên không được để trống.", ErrorType.Validation));

        FullName = fullName.Trim();
        Department = string.IsNullOrWhiteSpace(department) ? null : department.Trim();
        UpdatedAt = DateTime.UtcNow;
        return Result.Success();
    }

    public Result ChangeRole(UserRole newRole)
    {
        if (Role != newRole)
        {
            Role = newRole;
            RotateSecurityStamp();
        }
        return Result.Success();
    }

    public Result Activate()
    {
        Status = UserStatus.Active;
        FailedLoginCount = 0;
        LockoutEnd = null;
        RotateSecurityStamp();
        return Result.Success();
    }

    public Result Deactivate(int operatingAdminId)
    {
        if (Id == operatingAdminId)
            return Result.Failure(new Error("ADMIN_CANNOT_DEACTIVATE_SELF", "Quản trị viên không thể tự vô hiệu hóa tài khoản của chính mình.", ErrorType.Forbidden));

        Status = UserStatus.Inactive;
        RotateSecurityStamp();
        AddDomainEvent(new UserDeactivatedEvent(Id, operatingAdminId, null, UpdatedAt!.Value));
        return Result.Success();
    }

    public bool IsLockedOut(DateTime utcNow) =>
        LockoutEnd.HasValue && LockoutEnd.Value > DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);

    public void RecordFailedLogin(DateTime utcNow)
    {
        var now = DateTime.SpecifyKind(utcNow, DateTimeKind.Utc);
        if (LockoutEnd.HasValue && LockoutEnd.Value <= now)
        {
            FailedLoginCount = 0;
            LockoutEnd = null;
        }

        FailedLoginCount++;
        if (FailedLoginCount >= MaxFailedLoginAttempts)
        {
            LockoutEnd = now.Add(LockoutDuration);
        }
        UpdatedAt = now;
    }

    public void ResetFailedLogins()
    {
        if (FailedLoginCount > 0 || LockoutEnd.HasValue)
        {
            FailedLoginCount = 0;
            LockoutEnd = null;
            UpdatedAt = DateTime.UtcNow;
        }
    }

    public void RotateSecurityStamp()
    {
        SecurityStamp = Guid.NewGuid().ToString("N");
        UpdatedAt = DateTime.UtcNow;
    }
}
