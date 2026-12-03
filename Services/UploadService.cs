using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using SkiaSharp;

namespace BCIT_Social.Services;

/// <summary>
/// Minimum dimensions required for an uploaded image.
/// </summary>
public sealed record MinimumImageDimensions(int Width, int Height);

/// <summary>
/// Metadata for a file after it has been stored in Blob Storage.
/// </summary>
public sealed record UploadedFile(
    string StorageKey,
    string OriginalFileName,
    string ContentType,
    long FileSizeBytes);

/// <summary>
/// An image that is ready to send to the browser.
/// </summary>
public sealed record StoredImage(Stream Content, string ContentType);

public class UploadService
{
    // Valid formats for each purpose
    private static readonly String[] _communityValidFormats = { ".png", ".jpg", ".jpeg", ".webp" };
    private static readonly String[] _profileValidFormats = { ".png", ".jpg", ".jpeg", ".webp" };
    private static readonly String[] _postValidFormats = { ".png", ".jpg", ".jpeg", ".webp", ".gif" };

    // Maximum file sizes for each purpose
    private const int PROFILE_MAX_SIZE_BYTES = 10 * 1024 * 1024; // 10 MB
    private const int COMMUNITY_MAX_SIZE_BYTES = 10 * 1024 * 1024; // 10 MB
    private const int POST_MAX_SIZE_BYTES = 20 * 1024 * 1024; // 20 MB

    // Minimum image dimensions for each purpose. lowkey this is hardcoded 300x300 for everything idk min res for specifics
    private const int MIN_IMAGE_WIDTH = 300;
    private const int MIN_IMAGE_HEIGHT = 300;

    private const int COMMUNITY_MIN_IMAGE_WIDTH = 800;
    private const int COMMUNITY_MIN_IMAGE_HEIGHT = 200;

    // Longest side of the small copies that pages show, in pixels.
    private const int PROFILE_SMALL_SIDE = 400;
    private const int COMMUNITY_SMALL_SIDE = 1600;
    private const int POST_SMALL_SIDE = 1280;

    // Small copies are stored next to the originals under this prefix.
    private const string SMALL_COPY_PREFIX = "small/";

    // Shrinking uses a lot of memory, so only one image is shrunk at a time.
    private static readonly SemaphoreSlim _shrinkLock = new(1, 1);

    private readonly string _containerName;
    private readonly BlobServiceClient _blobServiceClient;
    private readonly ILogger<UploadService> _logger;

    /// <summary>
    /// Description: Initializes the UploadService with Azure Blob Storage configuration.
    /// </summary>
    /// <param name="configuration">The application's configuration.</param>
    /// <param name="logger">Logs problems with saving small copies.</param>
    public UploadService(IConfiguration configuration, ILogger<UploadService> logger)
    {
        _logger = logger;
        ArgumentNullException.ThrowIfNull(configuration);
        ValidateAzureConfiguration(configuration);

        var connectionString = configuration["AzureStorage:ConnectionString"]!;
        _containerName = configuration["AzureStorage:ContainerName"]!;

        _blobServiceClient = new BlobServiceClient(connectionString);
    }

    /// <summary>
    /// Validates and stores an image in Blob Storage. The caller is responsible
    /// for saving the returned metadata on the appropriate database entity.
    /// </summary>
    /// <param name="file">The uploaded file.</param>
    /// <param name="purpose">The purpose of the upload (e.g., "profilepicture", "community image", "post image").</param>
    /// <param name="cancellationToken">A cancellation token.</param>
    /// <returns>Metadata for the stored file.</returns>
    public async Task<UploadedFile> UploadAsync(
        IFormFile? file,
        string purpose,
        CancellationToken cancellationToken = default)
    {
        ValidateFile(file!, purpose);

        var originalFileName = Path.GetFileName(file!.FileName);
        var extension = Path.GetExtension(originalFileName).ToLowerInvariant();
        var storageKey = $"{Guid.NewGuid():N}{extension}";

        await using var stream = file.OpenReadStream();
        if (!stream.CanSeek)
        {
            throw new NotSupportedException("The uploaded file stream must support seeking.");
        }

        stream.Position = 0;

        var contentType = ValidateImage(stream, extension, purpose, cancellationToken);

        stream.Position = 0;

        var blob = _blobServiceClient
            .GetBlobContainerClient(_containerName)
            .GetBlobClient(storageKey);

        await blob.UploadAsync(
            stream,
            new BlobUploadOptions
            {
                HttpHeaders = new BlobHttpHeaders { ContentType = contentType }
            },
            cancellationToken);

        // Make the small copy now so the first person to see the photo doesn't have to wait for it.
        // This can't be cancelled, because the caller needs the storage key to delete the original.
        await _shrinkLock.WaitAsync(CancellationToken.None);
        try
        {
            stream.Position = 0;
            using var original = new MemoryStream();
            await stream.CopyToAsync(original, CancellationToken.None);
            await SaveSmallCopyAsync(storageKey, original.ToArray(), contentType, purpose);
        }
        finally
        {
            _shrinkLock.Release();
        }

        return new UploadedFile(
            storageKey,
            originalFileName,
            contentType,
            file.Length);
    }

    private static string ValidateImage(
        Stream stream,
        string extension,
        string purpose,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        // Inspect metadata without decoding pixels or closing the stream used by Blob Storage.
        using var managedStream = new SKManagedStream(stream, disposeManagedStream: false);
        using var codec = SKCodec.Create(managedStream);
        if (codec is null)
        {
            throw new ArgumentException("The uploaded file is not a valid image.", "file");
        }

        cancellationToken.ThrowIfCancellationRequested();

        var contentType = codec.EncodedFormat switch
        {
            SKEncodedImageFormat.Png when extension == ".png" => "image/png",
            SKEncodedImageFormat.Jpeg when extension is ".jpg" or ".jpeg" => "image/jpeg",
            SKEncodedImageFormat.Webp when extension == ".webp" => "image/webp",
            SKEncodedImageFormat.Gif when extension == ".gif" => "image/gif",
            _ => throw new ArgumentException("The file extension does not match the image content.", "file")
        };

        var minimumDimensions = GetMinimumImageDimensions(purpose);
        var imageInfo = codec.Info;
        if (imageInfo.Width < minimumDimensions.Width || imageInfo.Height < minimumDimensions.Height)
        {
            throw new ArgumentException(
                $"Image must be at least {minimumDimensions.Width}x{minimumDimensions.Height} pixels.", "file");
        }

        return contentType;
    }

    // Delete: uploaded blob
    /// <summary>
    /// Description: Deletes an uploaded image from Blob Storage.
    /// Author: Justin Chik
    /// </summary>
    /// <param name="storageKey">The key of the blob to delete.</param>
    /// <param name="cancellationToken">A token that can cancel the delete operation.</param>
    /// <returns>A task representing the asynchronous delete operation.</returns>
    public async Task DeleteAsync(string storageKey, CancellationToken cancellationToken = default)
    {
        if (string.IsNullOrWhiteSpace(storageKey))
        {
            return;
        }

        var container = _blobServiceClient.GetBlobContainerClient(_containerName);
        await container.GetBlobClient(storageKey).DeleteIfExistsAsync(cancellationToken: cancellationToken);
        await container.GetBlobClient(SMALL_COPY_PREFIX + storageKey)
            .DeleteIfExistsAsync(cancellationToken: cancellationToken);
    }

    /// <summary>
    /// Description: Downloads the small copy of an image from Blob Storage.
    /// Images without one yet (uploaded before small copies existed) get it here.
    /// Author: Justin Chik
    /// </summary>
    /// <param name="storageKey">The key of the original image.</param>
    /// <param name="contentType">The content type of the original image.</param>
    /// <param name="purpose">The purpose the image was uploaded for, which decides its size.</param>
    /// <param name="cancellationToken">A token that can cancel the download operation.</param>
    /// <returns>The image to show.</returns>
    public async Task<StoredImage> DownloadAsync(
        string storageKey,
        string contentType,
        string purpose,
        CancellationToken cancellationToken = default)
    {
        var smallCopy = await TryDownloadSmallCopyAsync(storageKey, cancellationToken);
        if (smallCopy != null)
        {
            return smallCopy;
        }

        await _shrinkLock.WaitAsync(cancellationToken);
        try
        {
            // Another request may have made it while this one was waiting.
            smallCopy = await TryDownloadSmallCopyAsync(storageKey, cancellationToken);
            if (smallCopy != null)
            {
                return smallCopy;
            }

            var original = await _blobServiceClient
                .GetBlobContainerClient(_containerName)
                .GetBlobClient(storageKey)
                .DownloadContentAsync(cancellationToken);
            return await SaveSmallCopyAsync(
                storageKey, original.Value.Content.ToArray(), contentType, purpose);
        }
        finally
        {
            _shrinkLock.Release();
        }
    }

    // Returns null when the image has no small copy yet.
    private async Task<StoredImage?> TryDownloadSmallCopyAsync(string storageKey, CancellationToken cancellationToken)
    {
        try
        {
            var response = await _blobServiceClient
                .GetBlobContainerClient(_containerName)
                .GetBlobClient(SMALL_COPY_PREFIX + storageKey)
                .DownloadStreamingAsync(cancellationToken: cancellationToken);
            return new StoredImage(response.Value.Content, response.Value.Details.ContentType);
        }
        catch (RequestFailedException exception) when (exception.Status == StatusCodes.Status404NotFound)
        {
            return null;
        }
    }

    // Shrinks an image and stores the result. Images that can't get smaller are stored as they are,
    // so they aren't processed again on every request.
    private async Task<StoredImage> SaveSmallCopyAsync(
        string storageKey,
        byte[] original,
        string contentType,
        string purpose)
    {
        var shrunk = ImageShrinker.Shrink(original, GetSmallSide(purpose));
        var content = shrunk ?? original;
        var smallContentType = shrunk == null ? contentType : "image/webp";

        try
        {
            await _blobServiceClient
                .GetBlobContainerClient(_containerName)
                .GetBlobClient(SMALL_COPY_PREFIX + storageKey)
                .UploadAsync(
                    new BinaryData(content),
                    new BlobUploadOptions { HttpHeaders = new BlobHttpHeaders { ContentType = smallContentType } });
        }
        catch (RequestFailedException exception)
        {
            // The image can still be shown. The next request tries to save it again.
            _logger.LogWarning(exception, "Could not save the small copy of image {Key}.", storageKey);
        }

        return new StoredImage(new MemoryStream(content), smallContentType);
    }

    private static int GetSmallSide(string purpose)
    {
        return purpose.ToLowerInvariant() switch
        {
            "profile" => PROFILE_SMALL_SIDE,
            "community" => COMMUNITY_SMALL_SIDE,
            "post" => POST_SMALL_SIDE,
            _ => throw new ArgumentException("Unknown upload purpose.", nameof(purpose)),
        };
    }

    /**
    * Gets the maximum file size in bytes for a given purpose.
    * @param purpose The purpose of the upload (e.g., "profilepicture", "community image", "post image").
    * @return The maximum file size in bytes.
    * @throws ArgumentException if the purpose is not recognized.
    */
    private int GetMaxSizeBytes(String purpose)
    {
        return purpose.ToLowerInvariant() switch
        {
            "profile" => PROFILE_MAX_SIZE_BYTES,
            "community" => COMMUNITY_MAX_SIZE_BYTES,
            "post" => POST_MAX_SIZE_BYTES,
            _ => throw new ArgumentException("Unknown upload purpose.", nameof(purpose)),
        };
    }

    /**
    * Checks if the file size is valid for a given purpose.
    * @param file The uploaded file.
    * @param purpose The purpose of the upload (e.g., "profilepicture", "community image", "post image").
    * @return True if the file size is valid for the given purpose, false otherwise.
    */
    private bool IsValidSize(IFormFile file, String purpose)
    {
        int maxSizeBytes = GetMaxSizeBytes(purpose);
        return file.Length <= maxSizeBytes;
    }

    private static MinimumImageDimensions GetMinimumImageDimensions(String purpose)
    {
        return purpose.ToLowerInvariant() switch
        {
            "profile" => new MinimumImageDimensions(MIN_IMAGE_WIDTH, MIN_IMAGE_HEIGHT),
            "community" => new MinimumImageDimensions(COMMUNITY_MIN_IMAGE_WIDTH, COMMUNITY_MIN_IMAGE_HEIGHT),
            "post" => new MinimumImageDimensions(MIN_IMAGE_WIDTH, MIN_IMAGE_HEIGHT),
            _ => throw new ArgumentException("Unknown upload purpose.", nameof(purpose))
        };
    }

    /**
    * Validates the Azure Blob Storage configuration.
    * @param configuration The application configuration.
    * @throws ArgumentNullException if the configuration is null.
    * @throws InvalidOperationException if any required configuration is missing or invalid.
    */
    private static void ValidateAzureConfiguration(IConfiguration configuration)
    {
        if (configuration is null)
        {
            throw new ArgumentNullException(nameof(configuration));
        }

        if (string.IsNullOrWhiteSpace(configuration["AzureStorage:ConnectionString"]))
        {
            throw new InvalidOperationException(
                "AzureStorage:ConnectionString is not configured.");
        }

        if (string.IsNullOrWhiteSpace(configuration["AzureStorage:ContainerName"]))
        {
            throw new InvalidOperationException(
                "AzureStorage:ContainerName is not configured.");
        }
    }

    /**
    * Validates the file for upload based on its size and format.
    * @param file The file to validate.
    * @param purpose The purpose of the upload (e.g., "profilepicture", "community image", "post image").
    * @throws ArgumentException if the file is null, empty, has an invalid format, or exceeds the maximum size for the given purpose.
    */
    private void ValidateFile(IFormFile file, String purpose)
    {
        if (file is null || file.Length == 0)
        {
            throw new ArgumentException("Choose a file to upload.");
        }
        if (!IsValidFormat(file, purpose))
        {
            throw new ArgumentException("Invalid file format.");
        }
        if (!IsValidSize(file, purpose))
        {
            throw new ArgumentException(
                $"The file is too large. Maximum size is {GetMaxSizeBytes(purpose) / (1024 * 1024)} MB.");
        }
    }

    /**
    * Checks if the file format is valid for a given purpose.
    * @param file The uploaded file.
    * @param purpose The purpose of the upload (e.g., "profilepicture", "community image", "post image").
    * @return True if the file format is valid for the given purpose, false otherwise.
    */
    private static bool IsValidFormat(IFormFile file, String purpose)
    {
        String fileFormat = Path.GetExtension(Path.GetFileName(file.FileName)).ToLowerInvariant();
        String normalizedPurpose = purpose.ToLowerInvariant();
        if (normalizedPurpose == "post")
        {
            return _postValidFormats.Contains(fileFormat);
        }
        else if (normalizedPurpose == "community")
        {
            return _communityValidFormats.Contains(fileFormat);
        }
        else if (normalizedPurpose == "profile")
        {
            return _profileValidFormats.Contains(fileFormat);
        }
        else
        {
            return false;
        }
    }

}
