namespace TwainScanner.Models
{
    public class ResponseScanner
    {
        public string seq { get; set; }
        public bool barcode { get; set; } = false;
        public string dataUrl { get; set; }
        public string? resultBarcode { get; set; }
        public string pathFile { get; set; }
        public float? percentage { get; set; }
        public string? status { get; set; } = "rejected";
        public int? current { get; set; }
        public int? total { get; set; }
    }

    public class ResponseAllDevice
    {
        public string deviceID { get; set; }
        public string deviceName { get; set; }
    }
}
