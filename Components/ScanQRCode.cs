using ZXing;
using ZXing.Windows.Compatibility;

namespace TwainScanner.Components
{
    public static class ScanQRCode
    {
        public static string? Decode(string base64Image)
        {
            try
            {
                byte[] imageBytes = Convert.FromBase64String(base64Image);
                using var ms = new System.IO.MemoryStream(imageBytes);
                using var bmp = new System.Drawing.Bitmap(ms);
                var reader = new BarcodeReader();
                var result = reader.Decode(bmp);
                return result?.Text;
            }
            catch
            {
                return null;
            }
        }
    }
}
