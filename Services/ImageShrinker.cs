using SkiaSharp;

namespace BCIT_Social.Services;

/// <summary>
/// Makes small WebP copies of uploaded images, so pages don't send full-size photos.
/// </summary>
public static class ImageShrinker
{
    private const int WEBP_QUALITY = 78;

    // Animations lose their movement when re-encoded, so ones up to this size are sent as they are.
    // Bigger ones are shown as a still image.
    private const int MAX_ANIMATED_BYTES = 5 * 1024 * 1024; // 5 MB

    // Decoding needs 4 bytes of memory per pixel, and the free App Service plan only has 1 GB.
    private const long MAX_DECODED_PIXELS = 50_000_000;

    /// <summary>
    /// Shrinks an image to fit inside a square, keeping its proportions and rotation.
    /// </summary>
    /// <param name="original">The original image file.</param>
    /// <param name="maxSide">The longest side allowed, in pixels.</param>
    /// <returns>A WebP file, or null when the original should be used as it is.</returns>
    public static byte[]? Shrink(byte[] original, int maxSide)
    {
        using var data = SKData.CreateCopy(original);
        using var codec = SKCodec.Create(data);
        if (codec is null || (codec.FrameCount > 1 && original.Length <= MAX_ANIMATED_BYTES))
        {
            return null;
        }

        var full = codec.Info;
        var scale = Math.Min(1f, (float)maxSide / Math.Max(full.Width, full.Height));

        // JPEG and WebP can be decoded at a reduced size, which saves a lot of memory.
        // Decode at up to twice the final size so the result stays sharp.
        var decodeSize = codec.GetScaledDimensions(Math.Min(1f, scale * 2));
        if ((long)decodeSize.Width * decodeSize.Height > MAX_DECODED_PIXELS)
        {
            return null;
        }

        using var srgb = SKColorSpace.CreateSrgb();
        using var decoded = new SKBitmap(new SKImageInfo(
            decodeSize.Width, decodeSize.Height, SKColorType.Rgba8888, SKAlphaType.Premul, srgb));
        var result = codec.GetPixels(decoded.Info, decoded.GetPixels());
        if (result is not (SKCodecResult.Success or SKCodecResult.IncompleteInput))
        {
            return null;
        }

        var width = Math.Max(1, (int)Math.Round(full.Width * scale));
        var height = Math.Max(1, (int)Math.Round(full.Height * scale));

        // Phones save photos sideways with a note saying how to turn them. The copy has no such note,
        // so turn the pixels instead.
        var sideways = codec.EncodedOrigin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop
            or SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var uprightInfo = new SKImageInfo(
            sideways ? height : width, sideways ? width : height, SKColorType.Rgba8888, SKAlphaType.Premul, srgb);

        using var surface = SKSurface.Create(uprightInfo);
        if (surface is null)
        {
            return null;
        }

        surface.Canvas.Clear(SKColors.Transparent);
        surface.Canvas.SetMatrix(UprightMatrix(codec.EncodedOrigin, uprightInfo.Width, uprightInfo.Height));
        using var decodedImage = SKImage.FromBitmap(decoded);
        surface.Canvas.DrawImage(
            decodedImage,
            new SKRect(0, 0, width, height),
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear));

        using var snapshot = surface.Snapshot();
        using var encoded = snapshot.Encode(SKEncodedImageFormat.Webp, WEBP_QUALITY);
        return encoded is null || encoded.Size >= original.Length ? null : encoded.ToArray();
    }

    // Turns an image the right way up. Width and height are those of the upright image.
    private static SKMatrix UprightMatrix(SKEncodedOrigin origin, float width, float height) => origin switch
    {
        SKEncodedOrigin.TopRight => new SKMatrix(-1, 0, width, 0, 1, 0, 0, 0, 1),
        SKEncodedOrigin.BottomRight => new SKMatrix(-1, 0, width, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.BottomLeft => new SKMatrix(1, 0, 0, 0, -1, height, 0, 0, 1),
        SKEncodedOrigin.LeftTop => new SKMatrix(0, 1, 0, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightTop => new SKMatrix(0, -1, width, 1, 0, 0, 0, 0, 1),
        SKEncodedOrigin.RightBottom => new SKMatrix(0, -1, width, -1, 0, height, 0, 0, 1),
        SKEncodedOrigin.LeftBottom => new SKMatrix(0, 1, 0, -1, 0, height, 0, 0, 1),
        _ => SKMatrix.Identity,
    };
}
