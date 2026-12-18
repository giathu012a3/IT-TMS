namespace ItTms.Models.Entities;

public class Asset : EntityBase<int>
{
    private Asset() { }

    public string AssetTag { get; private set; } = string.Empty;
    public string Name { get; private set; } = string.Empty;
    public string Hostname { get; private set; } = string.Empty;
    public AssetType Type { get; private set; } = AssetType.Laptop;
    public string? IpAddress { get; private set; }
    public string Location { get; private set; } = string.Empty;
    public AssetStatus Status { get; private set; } = AssetStatus.InUse;
    public int? AssignedUserId { get; private set; }
    public bool IsShared { get; private set; }
    public string? Notes { get; private set; }
    public DateTime CreatedAt { get; private set; }
    public DateTime UpdatedAt { get; private set; }

    public virtual User? AssignedUser { get; private set; }
    public virtual ICollection<Ticket> Tickets { get; private set; } = new List<Ticket>();

    public static Result<Asset> Create(
        string assetTag,
        string name,
        string hostname,
        AssetType type,
        string location,
        AssetStatus status = AssetStatus.InUse,
        string? ipAddress = null,
        int? assignedUserId = null,
        bool isShared = false,
        string? notes = null)
    {
        if (string.IsNullOrWhiteSpace(assetTag))
            return Result<Asset>.Failure(new Error("ASSET_TAG_REQUIRED", "Mã tài sản không được để trống.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(name))
            return Result<Asset>.Failure(new Error("ASSET_NAME_REQUIRED", "Tên thiết bị không được để trống.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(hostname))
            return Result<Asset>.Failure(new Error("ASSET_HOSTNAME_REQUIRED", "Tên máy (Hostname) không được để trống.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(location))
            return Result<Asset>.Failure(new Error("ASSET_LOCATION_REQUIRED", "Vị trí đặt thiết bị không được để trống.", ErrorType.Validation));

        var now = DateTime.UtcNow;
        return Result<Asset>.Success(new Asset
        {
            AssetTag = assetTag.Trim().ToUpperInvariant(),
            Name = name.Trim(),
            Hostname = hostname.Trim(),
            Type = type,
            IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim(),
            Location = location.Trim(),
            Status = status,
            AssignedUserId = isShared ? null : assignedUserId,
            IsShared = isShared,
            Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim(),
            CreatedAt = now,
            UpdatedAt = now
        });
    }

    public Result Update(
        string name,
        string hostname,
        AssetType type,
        string location,
        AssetStatus status,
        string? ipAddress,
        int? assignedUserId,
        bool isShared,
        string? notes)
    {
        if (string.IsNullOrWhiteSpace(name))
            return Result.Failure(new Error("ASSET_NAME_REQUIRED", "Tên thiết bị không được để trống.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(hostname))
            return Result.Failure(new Error("ASSET_HOSTNAME_REQUIRED", "Tên máy (Hostname) không được để trống.", ErrorType.Validation));

        if (string.IsNullOrWhiteSpace(location))
            return Result.Failure(new Error("ASSET_LOCATION_REQUIRED", "Vị trí đặt thiết bị không được để trống.", ErrorType.Validation));

        Name = name.Trim();
        Hostname = hostname.Trim();
        Type = type;
        Location = location.Trim();
        Status = status;
        IpAddress = string.IsNullOrWhiteSpace(ipAddress) ? null : ipAddress.Trim();
        IsShared = isShared;
        AssignedUserId = isShared ? null : assignedUserId;
        Notes = string.IsNullOrWhiteSpace(notes) ? null : notes.Trim();
        UpdatedAt = DateTime.UtcNow;
        return Result.Success();
    }
}
