using System.Security.Cryptography;
using System.Text;

namespace PigFarmAI.Web.Services;

public sealed class AccountAvatarStore(IWebHostEnvironment environment)
{
    public const int MaxBytes = 2 * 1024 * 1024;
    private readonly string _directory = Path.Combine(environment.ContentRootPath, "App_Data", "avatars");

    public bool Exists(string userId) => !string.IsNullOrEmpty(userId) && File.Exists(GetPath(userId));

    public long? GetVersion(string? userId)
    {
        if (string.IsNullOrEmpty(userId)) return null;
        var path = GetPath(userId);
        return File.Exists(path) ? File.GetLastWriteTimeUtc(path).Ticks : null;
    }

    public async Task<bool> SaveAsync(string userId, IFormFile file, CancellationToken cancellationToken)
    {
        if (file.Length <= 0 || file.Length > MaxBytes) return false;

        using var buffer = new MemoryStream((int)file.Length);
        await file.CopyToAsync(buffer, cancellationToken);
        var bytes = buffer.ToArray();
        if (GetContentType(bytes) == null) return false;

        Directory.CreateDirectory(_directory);
        var temporary = Path.Combine(_directory, $"{Guid.NewGuid():N}.tmp");
        try
        {
            await File.WriteAllBytesAsync(temporary, bytes, cancellationToken);
            File.Move(temporary, GetPath(userId), overwrite: true);
        }
        finally
        {
            File.Delete(temporary);
        }

        return true;
    }

    public async Task<(byte[] Bytes, string ContentType)?> ReadAsync(string userId, CancellationToken cancellationToken)
    {
        var path = GetPath(userId);
        try
        {
            await using var stream = new FileStream(path, FileMode.Open, FileAccess.Read,
                FileShare.Read | FileShare.Delete, bufferSize: 4096, useAsync: true);
            if (stream.Length <= 0 || stream.Length > MaxBytes) return null;

            var bytes = new byte[(int)stream.Length];
            await stream.ReadExactlyAsync(bytes, cancellationToken);
            var contentType = GetContentType(bytes);
            return contentType == null ? null : (bytes, contentType);
        }
        catch (FileNotFoundException) { return null; }
        catch (DirectoryNotFoundException) { return null; }
    }

    public void Remove(string userId)
    {
        var path = GetPath(userId);
        if (File.Exists(path)) File.Delete(path);
    }

    private string GetPath(string userId)
    {
        var key = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(userId)));
        return Path.Combine(_directory, $"{key}.avatar");
    }

    internal static string? GetContentType(ReadOnlySpan<byte> bytes)
    {
        ReadOnlySpan<byte> pngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
        if (bytes.Length >= 45 && bytes.StartsWith(pngSignature) &&
            bytes.Slice(12, 4).SequenceEqual("IHDR"u8) && bytes.Slice(bytes.Length - 8, 4).SequenceEqual("IEND"u8))
            return "image/png";

        if (bytes.Length >= 4 && bytes[0] == 0xff && bytes[1] == 0xd8 && bytes[2] == 0xff &&
            bytes[^2] == 0xff && bytes[^1] == 0xd9)
            return "image/jpeg";

        return null;
    }
}
