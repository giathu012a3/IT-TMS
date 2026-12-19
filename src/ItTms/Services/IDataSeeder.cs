namespace ItTms.Services;

public interface IDataSeeder
{
    /// <summary>
    /// Nạp dữ liệu trạng thái mặc định và tùy chọn dữ liệu mẫu phát triển.
    /// </summary>
    Task SeedAsync(bool seedSampleData = true, CancellationToken cancellationToken = default);
}
