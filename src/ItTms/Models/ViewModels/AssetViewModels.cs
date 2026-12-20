using System.ComponentModel.DataAnnotations;

namespace ItTms.Models.ViewModels;

public class AssetListItemViewModel
{
    public int Id { get; set; }
    public string AssetTag { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Hostname { get; set; } = string.Empty;
    public AssetType Type { get; set; }
    public string? IpAddress { get; set; }
    public string Location { get; set; } = string.Empty;
    public AssetStatus Status { get; set; }
    public string? AssignedUserName { get; set; }
    public bool IsShared { get; set; }
    public int LinkedTicketsCount { get; set; }
}

public class AssetFormViewModel
{
    public int Id { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập mã tài sản.")]
    [StringLength(40)]
    [Display(Name = "Mã tài sản")]
    public string AssetTag { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập tên thiết bị.")]
    [StringLength(120)]
    [Display(Name = "Tên thiết bị")]
    public string Name { get; set; } = string.Empty;

    [Required(ErrorMessage = "Vui lòng nhập Hostname.")]
    [StringLength(100)]
    [Display(Name = "Hostname")]
    public string Hostname { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Loại thiết bị")]
    public AssetType Type { get; set; } = AssetType.Laptop;

    [StringLength(45)]
    [Display(Name = "Địa chỉ IP")]
    public string? IpAddress { get; set; }

    [Required(ErrorMessage = "Vui lòng nhập vị trí.")]
    [StringLength(120)]
    [Display(Name = "Phòng / Vị trí")]
    public string Location { get; set; } = string.Empty;

    [Required]
    [Display(Name = "Tình trạng")]
    public AssetStatus Status { get; set; } = AssetStatus.InUse;

    [Display(Name = "Người sử dụng")]
    public int? AssignedUserId { get; set; }

    [Display(Name = "Thiết bị dùng chung")]
    public bool IsShared { get; set; }

    [StringLength(500)]
    [Display(Name = "Ghi chú cấu hình")]
    public string? Notes { get; set; }
}

public class AssetDetailsViewModel
{
    public AssetListItemViewModel Asset { get; set; } = new();
    public string? Notes { get; set; }
    public DateTime UpdatedAt { get; set; }
    public List<TicketListItemViewModel> LinkedTickets { get; set; } = [];
}
