using System.Diagnostics;

namespace WeatherStation.Services;

/// <summary>
/// Stores images the user picks with the MAUI FilePicker. The picked file is copied into
/// AppDataDirectory/images because the original may be moved, deleted, or (on Android) only
/// readable for a short time through a temporary content URI.
/// </summary>
public class ImageStorageService
{
    private static readonly string[] AllowedExtensions = [".jpg", ".jpeg", ".png", ".gif", ".bmp", ".webp"];
    private const long MaxBytes = 15 * 1024 * 1024; // 15 MB is plenty for a background photo

    private readonly string _folder;

    public ImageStorageService()
    {
        _folder = Path.Combine(FileSystem.AppDataDirectory, "images");
        Directory.CreateDirectory(_folder);
    }

    /// <summary>Asks the user for an image. Returns null if they cancel.</summary>
    public async Task<FileResult?> PickImageAsync()
    {
        var result = await FilePicker.Default.PickAsync(new PickOptions
        {
            PickerTitle = "Choose a photo",
            FileTypes = FilePickerFileType.Images,
        });
        return result;
    }

    /// <exception cref="InvalidOperationException">If the file is not a usable image.</exception>
    public async Task<string> SaveCopyAsync(FileResult picked, string namePrefix)
    {
        string extension = Path.GetExtension(picked.FileName).ToLowerInvariant();
        if (!AllowedExtensions.Contains(extension))
            throw new InvalidOperationException("That file type is not supported. Please choose a JPG or PNG image.");

        string target = Path.Combine(_folder, $"{namePrefix}-{Guid.NewGuid():N}{extension}");

        await using (var source = await picked.OpenReadAsync())
        await using (var destination = File.Create(target))
        {
            await source.CopyToAsync(destination);
        }

        var info = new FileInfo(target);
        if (info.Length == 0 || info.Length > MaxBytes)
        {
            TryDelete(target);
            throw new InvalidOperationException(info.Length == 0
                ? "That image file is empty."
                : "That image is too large (over 15 MB).");
        }

        return target;
    }

    public void TryDelete(string? path)
    {
        if (string.IsNullOrEmpty(path))
            return;
        try
        {
            if (File.Exists(path))
                File.Delete(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            Debug.WriteLine($"[ImageStorage] Could not delete {path}: {ex.Message}");
        }
    }
}
