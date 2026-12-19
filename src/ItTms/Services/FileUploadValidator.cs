using System.Text;

namespace ItTms.Services;

/// <summary>
/// Kiểm tra phần mở rộng và chữ ký nhị phân (magic bytes) tệp tải lên, ánh xạ MIME an toàn phía server.
/// </summary>
public static class FileUploadValidator
{
    private static readonly Dictionary<string, string> AllowedMimeTypes = new(StringComparer.OrdinalIgnoreCase)
    {
        [".png"] = "image/png",
        [".jpg"] = "image/jpeg",
        [".jpeg"] = "image/jpeg",
        [".pdf"] = "application/pdf",
        [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
        [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
        [".txt"] = "text/plain; charset=utf-8"
    };

    public static async Task<Result<string>> ValidateAndGetSafeMimeAsync(
        IFormFile file,
        CancellationToken cancellationToken = default)
    {
        if (file == null || file.Length <= 0)
            return Result<string>.Failure(new Error("UPLOAD_EMPTY", "Tệp đính kèm không có dữ liệu.", ErrorType.Validation));

        if (file.Length > Attachment.MaxFileSizeBytes)
            return Result<string>.Failure(new Error("UPLOAD_TOO_LARGE", "Dung lượng tệp vượt quá giới hạn 16MB.", ErrorType.Validation));

        var ext = Path.GetExtension(file.FileName)?.Trim().ToLowerInvariant() ?? string.Empty;
        if (!AllowedMimeTypes.TryGetValue(ext, out var safeMime))
        {
            return Result<string>.Failure(new Error(
                "UPLOAD_EXT_BLOCKED",
                "Định dạng tệp không được hỗ trợ. Chỉ chấp nhận PNG, JPG, PDF, DOCX, XLSX, TXT.",
                ErrorType.Validation));
        }

        await using var stream = file.OpenReadStream();
        var headerLen = ext == ".txt" ? (int)Math.Min(file.Length, 4096) : 8;
        var buffer = new byte[headerLen];
        var read = await ReadAtMostAsync(stream, buffer, cancellationToken);

        var matches = ext switch
        {
            ".png" => read >= 8 &&
                      buffer[0] == 0x89 && buffer[1] == 0x50 && buffer[2] == 0x4E && buffer[3] == 0x47 &&
                      buffer[4] == 0x0D && buffer[5] == 0x0A && buffer[6] == 0x1A && buffer[7] == 0x0A,
            ".jpg" or ".jpeg" => read >= 3 &&
                                 buffer[0] == 0xFF && buffer[1] == 0xD8 && buffer[2] == 0xFF,
            ".pdf" => read >= 4 &&
                      buffer[0] == 0x25 && buffer[1] == 0x50 && buffer[2] == 0x44 && buffer[3] == 0x46,
            ".docx" or ".xlsx" => read >= 4 &&
                                  buffer[0] == 0x50 && buffer[1] == 0x4B && buffer[2] == 0x03 && buffer[3] == 0x04,
            ".txt" => IsValidPlainText(buffer.AsSpan(0, read)),
            _ => false
        };

        if (!matches)
        {
            return Result<string>.Failure(new Error(
                "UPLOAD_SIGNATURE_MISMATCH",
                "Nội dung tệp không khớp với định dạng khai báo.",
                ErrorType.Validation));
        }

        return Result<string>.Success(safeMime);
    }

    public static bool TryGetSafeMimeForStoredExtension(string fileName, out string safeMime)
    {
        var ext = Path.GetExtension(fileName)?.Trim().ToLowerInvariant() ?? string.Empty;
        return AllowedMimeTypes.TryGetValue(ext, out safeMime!);
    }

    private static async Task<int> ReadAtMostAsync(Stream stream, byte[] buffer, CancellationToken ct)
    {
        var total = 0;
        while (total < buffer.Length)
        {
            var n = await stream.ReadAsync(buffer.AsMemory(total, buffer.Length - total), ct);
            if (n == 0) break;
            total += n;
        }
        return total;
    }

    private static bool IsValidPlainText(ReadOnlySpan<byte> sample)
    {
        foreach (var b in sample)
        {
            if (b == 0x00) return false;
        }

        try
        {
            _ = new UTF8Encoding(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true).GetString(sample);
            return true;
        }
        catch (DecoderFallbackException)
        {
            return false;
        }
    }
}
