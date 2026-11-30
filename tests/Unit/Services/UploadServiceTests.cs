using System.Text;
using BCIT_Social.Services;
using SkiaSharp;

namespace BCIT_Social.Tests.Unit.Services;

/// <summary>
/// Unit tests for image format, file size, and resolution validation in <see cref="UploadService"/> (UT-09, UT-10, UT-11).
/// </summary>
public class UploadServiceTests
{
    private const int MB = 1024 * 1024;

    private static IFormFile CreateFormFile(string fileName, long length)
    {
        return new FormFile(Stream.Null, 0, length, "file", fileName);
    }

    private static MemoryStream CreateEncodedImage(int width, int height, SKEncodedImageFormat format)
    {
        if (format == SKEncodedImageFormat.Gif)
        {
            // SkiaSharp does not encode GIFs via SKImage.Encode, so emit a minimal valid GIF89a stream.
            byte[] gifBytes =
            [
                // Header: "GIF89a"
                0x47, 0x49, 0x46, 0x38, 0x39, 0x61,
                // Logical Screen Descriptor: width, height, GCT flag (2 colors), bg, aspect
                (byte)(width & 0xFF), (byte)((width >> 8) & 0xFF),
                (byte)(height & 0xFF), (byte)((height >> 8) & 0xFF),
                0x80, 0x00, 0x00,
                // Global Color Table (2 RGB entries)
                0x00, 0x00, 0x00, 0xFF, 0xFF, 0xFF,
                // Image Descriptor: separator, left, top, width, height, packed
                0x2C,
                0x00, 0x00, 0x00, 0x00,
                (byte)(width & 0xFF), (byte)((width >> 8) & 0xFF),
                (byte)(height & 0xFF), (byte)((height >> 8) & 0xFF),
                0x00,
                // Table Based Image Data: LZW min code size, sub-block, terminator, trailer
                0x02, 0x02, 0x44, 0x01, 0x00, 0x3B,
            ];

            return new MemoryStream(gifBytes);
        }

        using var bitmap = new SKBitmap(width, height);
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, 80)
            ?? throw new InvalidOperationException($"Could not encode test image as {format}.");

        var stream = new MemoryStream();
        data.SaveTo(stream);
        stream.Position = 0;
        return stream;
    }

    // UT-09
    [Theory]
    [InlineData("post", "photo.png", true)]
    [InlineData("post", "photo.jpg", true)]
    [InlineData("post", "photo.jpeg", true)]
    [InlineData("post", "photo.webp", true)]
    [InlineData("post", "photo.gif", true)]
    [InlineData("post", "PHOTO.PNG", true)]
    [InlineData("post", "PHOTO.JPEG", true)]
    [InlineData("post", "photo.bmp", false)]
    [InlineData("post", "photo.svg", false)]
    [InlineData("post", "doc.pdf", false)]
    [InlineData("post", "notes.txt", false)]
    [InlineData("post", "noextension", false)]
    [InlineData("profile", "avatar.png", true)]
    [InlineData("profile", "avatar.jpg", true)]
    [InlineData("profile", "avatar.jpeg", true)]
    [InlineData("profile", "avatar.webp", true)]
    [InlineData("profile", "avatar.gif", false)]
    [InlineData("profile", "avatar.bmp", false)]
    [InlineData("profile", "avatar.txt", false)]
    [InlineData("community", "banner.png", true)]
    [InlineData("community", "banner.jpg", true)]
    [InlineData("community", "banner.jpeg", true)]
    [InlineData("community", "banner.webp", true)]
    [InlineData("community", "banner.gif", false)]
    [InlineData("community", "banner.svg", false)]
    [InlineData("avatar", "photo.png", false)]
    public void IsValidFormat_AcceptsOnlyAllowedImageFormatsPerPurpose(
        string purpose,
        string fileName,
        bool expected)
    {
        var file = CreateFormFile(fileName, 1024);

        UploadService.IsValidFormat(file, purpose).ShouldBe(expected);
    }

    // UT-09
    [Theory]
    [InlineData(SKEncodedImageFormat.Png, ".png", "image/png")]
    [InlineData(SKEncodedImageFormat.Jpeg, ".jpg", "image/jpeg")]
    [InlineData(SKEncodedImageFormat.Jpeg, ".jpeg", "image/jpeg")]
    [InlineData(SKEncodedImageFormat.Webp, ".webp", "image/webp")]
    [InlineData(SKEncodedImageFormat.Gif, ".gif", "image/gif")]
    public void ValidateImage_AcceptsMatchingImageFormats(
        SKEncodedImageFormat format,
        string extension,
        string expectedContentType)
    {
        using var stream = CreateEncodedImage(300, 300, format);

        var contentType = UploadService.ValidateImage(stream, extension, "post", CancellationToken.None);

        contentType.ShouldBe(expectedContentType);
    }

    // UT-09
    [Fact]
    public void ValidateImage_RejectsMismatchedExtensionAndNonImageBytes()
    {
        using var pngStream = CreateEncodedImage(300, 300, SKEncodedImageFormat.Png);
        var mismatchEx = Should.Throw<ArgumentException>(() =>
            UploadService.ValidateImage(pngStream, ".jpg", "post", CancellationToken.None));
        mismatchEx.Message.ShouldContain("does not match the image content");

        using var invalidStream = new MemoryStream(Encoding.UTF8.GetBytes("not an image"));
        var invalidEx = Should.Throw<ArgumentException>(() =>
            UploadService.ValidateImage(invalidStream, ".png", "post", CancellationToken.None));
        invalidEx.Message.ShouldContain("not a valid image");
    }

    // UT-10
    [Theory]
    [InlineData("profile", 10 * MB, true)]
    [InlineData("profile", 10 * MB + 1, false)]
    [InlineData("community", 10 * MB, true)]
    [InlineData("community", 10 * MB + 1, false)]
    [InlineData("post", 20 * MB, true)]
    [InlineData("post", 20 * MB + 1, false)]
    public void IsValidSize_EnforcesMaxFileSizePerPurpose(
        string purpose,
        long sizeBytes,
        bool expected)
    {
        var file = CreateFormFile("image.png", sizeBytes);

        UploadService.IsValidSize(file, purpose).ShouldBe(expected);
    }

    // UT-10
    [Fact]
    public void ValidateFile_RejectsEmptyOversizedInvalidFormatAndUnknownPurpose()
    {
        var emptyEx = Should.Throw<ArgumentException>(() =>
            UploadService.ValidateFile(CreateFormFile("empty.png", 0), "profile"));
        emptyEx.Message.ShouldContain("Choose a file to upload.");

        var formatEx = Should.Throw<ArgumentException>(() =>
            UploadService.ValidateFile(CreateFormFile("animated.gif", 1024), "profile"));
        formatEx.Message.ShouldContain("Invalid file format.");

        var profileTooLarge = Should.Throw<ArgumentException>(() =>
            UploadService.ValidateFile(CreateFormFile("avatar.png", 10 * MB + 1), "profile"));
        profileTooLarge.Message.ShouldContain("10 MB");

        var communityTooLarge = Should.Throw<ArgumentException>(() =>
            UploadService.ValidateFile(CreateFormFile("banner.png", 10 * MB + 1), "community"));
        communityTooLarge.Message.ShouldContain("10 MB");

        var postTooLarge = Should.Throw<ArgumentException>(() =>
            UploadService.ValidateFile(CreateFormFile("photo.png", 20 * MB + 1), "post"));
        postTooLarge.Message.ShouldContain("20 MB");

        Should.Throw<ArgumentException>(() => UploadService.GetMaxSizeBytes("unknown"));
    }

    // UT-11
    [Theory]
    [InlineData("community", 800, 200)]
    [InlineData("profile", 300, 300)]
    [InlineData("post", 300, 300)]
    public void GetMinimumImageDimensions_ReturnsExpectedMinimumsPerPurpose(
        string purpose,
        int expectedWidth,
        int expectedHeight)
    {
        var dimensions = UploadService.GetMinimumImageDimensions(purpose);

        dimensions.Width.ShouldBe(expectedWidth);
        dimensions.Height.ShouldBe(expectedHeight);
    }

    // UT-11
    [Fact]
    public void GetMinimumImageDimensions_RejectsUnknownPurpose()
    {
        Should.Throw<ArgumentException>(() => UploadService.GetMinimumImageDimensions("unknown"));
    }

    // UT-11
    [Theory]
    [InlineData("community", 800, 200, true, 800, 200)]
    [InlineData("community", 799, 200, false, 800, 200)]
    [InlineData("community", 800, 199, false, 800, 200)]
    [InlineData("profile", 300, 300, true, 300, 300)]
    [InlineData("profile", 299, 300, false, 300, 300)]
    [InlineData("profile", 300, 299, false, 300, 300)]
    [InlineData("post", 300, 300, true, 300, 300)]
    [InlineData("post", 299, 300, false, 300, 300)]
    [InlineData("post", 300, 299, false, 300, 300)]
    public void ValidateImage_EnforcesMinimumResolutionPerPurpose(
        string purpose,
        int width,
        int height,
        bool shouldPass,
        int minWidth,
        int minHeight)
    {
        using var stream = CreateEncodedImage(width, height, SKEncodedImageFormat.Png);

        if (shouldPass)
        {
            UploadService.ValidateImage(stream, ".png", purpose, CancellationToken.None)
                .ShouldBe("image/png");
        }
        else
        {
            var ex = Should.Throw<ArgumentException>(() =>
                UploadService.ValidateImage(stream, ".png", purpose, CancellationToken.None));
            ex.Message.ShouldContain($"{minWidth}x{minHeight}");
        }
    }
}
