using SkiaSharp;

namespace ShopZa.Infrastructure.Uploads;

public sealed class SkiaSharpImageProcessor : IImageProcessor
{
    private const int MaximumPixels = 25_000_000;
    private const int MaximumDisplaySide = 2000;
    private const int MaximumThumbnailSide = 400;

    public async Task<ProcessedImage> ProcessAsync(
        Stream content,
        long maximumSizeBytes,
        CancellationToken cancellationToken,
        bool resizeForDisplay = true)
    {
        await using var input = new MemoryStream();
        var buffer = new byte[81920];
        int bytesRead;
        while ((bytesRead = await content.ReadAsync(buffer, cancellationToken)) > 0)
        {
            if (input.Length + bytesRead > maximumSizeBytes)
                throw new InvalidDataException("The image must be 5 MB or smaller.");
            await input.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
        }

        var bytes = input.ToArray();
        if (bytes.Length == 0)
            throw new InvalidDataException("The image is empty.");

        using var codec = SKCodec.Create(new MemoryStream(bytes));
        if (codec is null)
            throw new InvalidDataException("The image could not be decoded.");

        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0 ||
            (long)info.Width * info.Height > MaximumPixels)
            throw new InvalidDataException("The image pixel dimensions exceed the allowed limit.");

        var bitmapInfo = new SKImageInfo(info.Width, info.Height, SKColorType.Rgba8888, SKAlphaType.Premul);
        using var source = new SKBitmap(bitmapInfo);
        if (codec.GetPixels(bitmapInfo, source.GetPixels()) != SKCodecResult.Success)
            throw new InvalidDataException("The image could not be decoded.");

        using var oriented = ApplyOrientation(source, codec.EncodedOrigin);
        using var display = Resize(oriented, resizeForDisplay ? MaximumDisplaySide : int.MaxValue);
        using var thumbnail = Resize(oriented, MaximumThumbnailSide);

        var format = GetOutputFormat(bytes);
        var displayBytes = Encode(display, format);
        var thumbnailBytes = Encode(thumbnail, format);
        var contentType = format switch
        {
            SKEncodedImageFormat.Png => "image/png",
            SKEncodedImageFormat.Webp => "image/webp",
            _ => "image/jpeg"
        };
        return new ProcessedImage(displayBytes, thumbnailBytes, contentType);
    }

    private static SKEncodedImageFormat GetOutputFormat(ReadOnlySpan<byte> bytes)
    {
        if (bytes.StartsWith(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            return SKEncodedImageFormat.Png;
        if (bytes.Length >= 12 && bytes[..4].SequenceEqual("RIFF"u8) &&
            bytes[8..12].SequenceEqual("WEBP"u8))
            return SKEncodedImageFormat.Webp;
        return SKEncodedImageFormat.Jpeg;
    }

    private static SKBitmap ApplyOrientation(SKBitmap source, SKEncodedOrigin origin)
    {
        var width = source.Width;
        var height = source.Height;
        var rotated = origin is SKEncodedOrigin.LeftTop or SKEncodedOrigin.RightTop or
            SKEncodedOrigin.RightBottom or SKEncodedOrigin.LeftBottom;
        var result = new SKBitmap(rotated ? height : width, rotated ? width : height);
        using var canvas = new SKCanvas(result);
        var matrix = origin switch
        {
            SKEncodedOrigin.TopLeft => new SKMatrix { ScaleX = 1, ScaleY = 1, Persp2 = 1 },
            SKEncodedOrigin.TopRight => new SKMatrix { ScaleX = -1, ScaleY = 1, TransX = width, Persp2 = 1 },
            SKEncodedOrigin.BottomRight => new SKMatrix { ScaleX = -1, ScaleY = -1, TransX = width, TransY = height, Persp2 = 1 },
            SKEncodedOrigin.BottomLeft => new SKMatrix { ScaleX = 1, ScaleY = -1, TransY = height, Persp2 = 1 },
            SKEncodedOrigin.LeftTop => new SKMatrix { SkewX = 1, SkewY = 1, Persp2 = 1 },
            SKEncodedOrigin.RightTop => new SKMatrix { SkewX = -1, SkewY = 1, TransX = height, Persp2 = 1 },
            SKEncodedOrigin.RightBottom => new SKMatrix { SkewX = -1, SkewY = -1, TransX = height, TransY = width, Persp2 = 1 },
            SKEncodedOrigin.LeftBottom => new SKMatrix { SkewX = 1, SkewY = -1, TransY = width, Persp2 = 1 },
            _ => throw new InvalidDataException("The image orientation is invalid.")
        };
        canvas.SetMatrix(matrix);
        canvas.DrawBitmap(source, 0, 0);
        return result;
    }

    private static SKBitmap Resize(SKBitmap source, int maximumSide)
    {
        var longestSide = Math.Max(source.Width, source.Height);
        if (longestSide <= maximumSide)
        {
            var copy = new SKBitmap(source.Info);
            source.CopyTo(copy);
            return copy;
        }

        var scale = (double)maximumSide / longestSide;
        var width = Math.Max(1, (int)Math.Round(source.Width * scale));
        var height = Math.Max(1, (int)Math.Round(source.Height * scale));
        var resized = source.Resize(
            new SKImageInfo(width, height),
            new SKSamplingOptions(SKCubicResampler.Mitchell));
        return resized ?? throw new InvalidDataException("The image could not be resized.");
    }

    private static byte[] Encode(SKBitmap bitmap, SKEncodedImageFormat format)
    {
        using var image = SKImage.FromBitmap(bitmap);
        using var data = image.Encode(format, format == SKEncodedImageFormat.Png ? 100 : 82);
        if (data is null)
            throw new InvalidDataException("The image could not be re-encoded.");
        return data.ToArray();
    }
}
