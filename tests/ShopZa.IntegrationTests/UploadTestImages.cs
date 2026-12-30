using SkiaSharp;

namespace ShopZa.IntegrationTests;

internal static class UploadTestImages
{
    public static byte[] JpegWithGps()
    {
        using var bitmap = new SKBitmap(1, 1);
        bitmap.Erase(SKColors.White);
        using var encoded = bitmap.Encode(SKEncodedImageFormat.Jpeg, 100);
        var jpeg = encoded.ToArray();
        // EXIF GPS IFD with synthetic latitude and longitude.
        var gpsExif = Convert.FromHexString(
            "FFE1008845786966000049492A0008000000010025880400010000001A00000000000000" +
            "0400010002000200000053000000020005000300000050000000030002000200000045000000" +
            "0400050003000000680000000000000021000000010000003700000001000000D204000064000000" +
            "12000000010000001900000001000000800D000064000000");
        return jpeg[..2].Concat(gpsExif).Concat(jpeg[2..]).ToArray();
    }
}
