namespace TwainScanner.Models
{
    public class ScanRequest
    {
        public string Type { get; set; }
        public ScanParam? Param { get; set; }
        public string? Url { get; set; }
    }

    public class ScanParam
    {
        public string scannerID { get; set; }
        public string dpi { get; set; }
        public string color { get; set; }
        public string barcode { get; set; }
        public string duplex { get; set; }
        public string paperSize { get; set; }
        public bool continueScan { get; set; }
        public bool autofeed { get; set; }
    }
}
