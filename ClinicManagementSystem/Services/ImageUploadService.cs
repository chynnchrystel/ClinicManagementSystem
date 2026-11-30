namespace ClinicManagementSystem.Services;

public interface IImageUploadService
{
    /// <summary>Validates and stores an image. Returns the web path (e.g. /uploads/doctors/abc.jpg).</summary>
    Task<ServiceResult<string>> SaveDoctorImageAsync(IFormFile file);
    void Delete(string? webPath);
}

/// <summary>
/// Secure profile-image upload:
///  * max 2 MB, only .jpg/.jpeg/.png/.webp
///  * file signature ("magic bytes") must match the extension (blocks renamed executables)
///  * random file name, so users can never choose or overwrite server paths
/// </summary>
public class ImageUploadService : IImageUploadService
{
    public const long MaxBytes = 2 * 1024 * 1024;
    private const string Folder = "uploads/doctors";

    private static readonly Dictionary<string, byte[][]> Signatures = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = new[] { new byte[] { 0xFF, 0xD8, 0xFF } },
        [".jpeg"] = new[] { new byte[] { 0xFF, 0xD8, 0xFF } },
        [".png"] = new[] { new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A } },
        [".webp"] = new[] { "RIFF"u8.ToArray() }
    };

    private readonly IWebHostEnvironment _env;

    public ImageUploadService(IWebHostEnvironment env) => _env = env;

    public async Task<ServiceResult<string>> SaveDoctorImageAsync(IFormFile file)
    {
        if (file.Length == 0) return ServiceResult<string>.Fail("The uploaded file is empty.");
        if (file.Length > MaxBytes) return ServiceResult<string>.Fail("Profile images must be 2 MB or smaller.");

        var ext = Path.GetExtension(file.FileName);
        if (string.IsNullOrEmpty(ext) || !Signatures.TryGetValue(ext, out var sigs))
            return ServiceResult<string>.Fail("Only JPG, PNG or WEBP images are allowed.");

        await using (var stream = file.OpenReadStream())
        {
            var header = new byte[8];
            var read = await stream.ReadAsync(header);
            if (!sigs.Any(sig => read >= sig.Length && header.AsSpan(0, sig.Length).SequenceEqual(sig)))
                return ServiceResult<string>.Fail("The file content does not match a valid image format.");
        }

        var root = Path.Combine(_env.WebRootPath, Folder.Replace('/', Path.DirectorySeparatorChar));
        Directory.CreateDirectory(root);
        var fileName = $"{Guid.NewGuid():N}{ext.ToLowerInvariant()}";
        await using (var target = File.Create(Path.Combine(root, fileName)))
        {
            await file.CopyToAsync(target);
        }
        return ServiceResult<string>.Ok($"/{Folder}/{fileName}");
    }

    public void Delete(string? webPath)
    {
        if (string.IsNullOrWhiteSpace(webPath) || !webPath.StartsWith($"/{Folder}/")) return;
        var full = Path.GetFullPath(Path.Combine(_env.WebRootPath, webPath.TrimStart('/')));
        // Guard against path traversal: only delete inside the uploads folder.
        var allowedRoot = Path.GetFullPath(Path.Combine(_env.WebRootPath, "uploads", "doctors"));
        if (full.StartsWith(allowedRoot, StringComparison.OrdinalIgnoreCase) && File.Exists(full))
            File.Delete(full);
    }
}
