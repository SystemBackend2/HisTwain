using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using TwainScanner.Models;

namespace TwainScanner.Components
{
    // WIA COM interop — works via WIA Automation Layer (wiaaut.dll)
    // For HP scanners that have broken TWAIN ADF behavior
    public static class WiaScannerService
    {
        private static readonly SemaphoreSlim _lock = new SemaphoreSlim(1, 1);

        // WIA Device type constants
        private const int WIA_DEVICE_TYPE_SCANNER = 1;
        private const int WIA_SCAN_COLOR_MODE = 0;
        private const int WIA_SCAN_GRAYSCALE_MODE = 1;
        private const int WIA_SCAN_BW_MODE = 4;

        // WIA Property IDs
        private const int HORIZONTAL_RESOLUTION = 6147;
        private const int VERTICAL_RESOLUTION = 6148;
        private const int HORIZONTAL_EXTENT = 6151;
        private const int VERTICAL_EXTENT = 6152;
        private const int DATA_TYPE = 4103;
        private const int BITS_PER_PIXEL = 4104;
        private const int PAGES = 3096;
        private const int DOCUMENT_HANDLING_SELECT = 3088;
        private const int FEEDER = 1;
        private const int FLATBED = 2;
        private const int DUPLEX = 4;

        public static List<byte[]> ScanAllPages(string deviceId, int resolution, int colorMode, bool isDuplex)
        {
            _lock.Wait();
            try
            {
                var result = new List<byte[]>();
                Exception? err = null;
                var done = new ManualResetEventSlim(false);

                var t = new Thread(() =>
                {
                    try
                    {
                        Type? wiaType = Type.GetTypeFromProgID("WIA.DeviceManager");
                        if (wiaType == null) throw new Exception("WIA not available");

                        dynamic wiaManager = Activator.CreateInstance(wiaType)!;
                        dynamic? device = null;

                        // Find device by ID or index
                        var devices = wiaManager.DeviceInfos;
                        for (int i = 1; i <= devices.Count; i++)
                        {
                            dynamic info = devices[i];
                            Program.Log($"[WIA] Device[{i}]: {info.DeviceID} type={info.Type}");
                            if (info.Type != WIA_DEVICE_TYPE_SCANNER) continue;

                            if (deviceId == i.ToString() || info.DeviceID == deviceId ||
                                info.Properties["Name"].Value.ToString().Contains(deviceId, StringComparison.OrdinalIgnoreCase))
                            {
                                device = info.Connect();
                                Program.Log($"[WIA] Connected: {info.Properties["Name"].Value}");
                                break;
                            }
                        }

                        if (device == null) throw new Exception($"WIA device not found: {deviceId}");

                        // Set document handling (feeder or flatbed)
                        bool hasFeeder = false;
                        try
                        {
                            int handling = device.Properties[DOCUMENT_HANDLING_SELECT.ToString()].Value;
                            hasFeeder = true;
                            Program.Log($"[WIA] DocumentHandling={handling}");
                            SetProperty(device.Properties, DOCUMENT_HANDLING_SELECT, isDuplex ? FEEDER | DUPLEX : FEEDER);
                        }
                        catch { Program.Log("[WIA] No feeder property — flatbed mode"); }

                        // Get first item (scan source)
                        dynamic item = device.Items[1];

                        // Set resolution
                        SetProperty(item.Properties, HORIZONTAL_RESOLUTION, resolution);
                        SetProperty(item.Properties, VERTICAL_RESOLUTION, resolution);
                        Program.Log($"[WIA] Resolution={resolution}");

                        // Set color mode
                        int dataType = colorMode == 1 ? WIA_SCAN_BW_MODE : colorMode == 2 ? WIA_SCAN_GRAYSCALE_MODE : WIA_SCAN_COLOR_MODE;
                        SetProperty(item.Properties, DATA_TYPE, dataType);
                        Program.Log($"[WIA] ColorMode={dataType}");

                        // Set pages = 0 (all pages from ADF)
                        try { SetProperty(device.Properties, PAGES, 0); } catch { }

                        // Scan all pages
                        Type? transferType = Type.GetTypeFromProgID("WIA.ImageFile");
                        int pageNum = 0;

                        while (true)
                        {
                            try
                            {
                                Program.Log($"[WIA] Scanning page {pageNum + 1}...");
                                dynamic imgFile = item.Transfer("{B96B3CAB-0728-11D3-9D7B-0000F81EF32E}"); // BMP format GUID
                                byte[] bmp = (byte[])imgFile.FileData.BinaryData;
                                byte[] jpg = ConvertBmpToJpeg(bmp);
                                if (jpg.Length > 0)
                                {
                                    result.Add(jpg);
                                    pageNum++;
                                    Program.Log($"[WIA] Page {pageNum} received size={jpg.Length}");
                                }
                            }
                            catch (COMException ex) when ((uint)ex.HResult == 0x80210003) // WIA_ERROR_PAPER_EMPTY
                            {
                                Program.Log($"[WIA] ADF empty after {pageNum} pages");
                                break;
                            }
                            catch (Exception ex)
                            {
                                Program.Log($"[WIA] Transfer error: {ex.Message} HResult=0x{ex.HResult:X8}");
                                if (pageNum > 0) break; // ADF likely empty
                                throw;
                            }
                        }

                        Program.Log($"[WIA] Total pages: {result.Count}");
                    }
                    catch (Exception ex) { err = ex; Program.Log($"[WIA] Error: {ex.Message}"); }
                    finally { done.Set(); }
                });
                t.SetApartmentState(ApartmentState.STA);
                t.Start();
                done.Wait(TimeSpan.FromSeconds(120));

                if (err != null) throw err;
                return result;
            }
            finally
            {
                _lock.Release();
            }
        }

        private static void SetProperty(dynamic properties, int propId, object value)
        {
            try { properties[propId.ToString()].Value = value; } catch { }
        }

        private static byte[] ConvertBmpToJpeg(byte[] bmpData)
        {
            using var ms = new MemoryStream(bmpData);
            using var bmp = new Bitmap(ms);
            using var outMs = new MemoryStream();
            var jpegCodec = ImageCodecInfo.GetImageDecoders()
                .FirstOrDefault(c => c.FormatID == ImageFormat.Jpeg.Guid);
            var encoderParams = new EncoderParameters(1);
            encoderParams.Param[0] = new EncoderParameter(Encoder.Quality, 85L);
            bmp.Save(outMs, jpegCodec!, encoderParams);
            return outMs.ToArray();
        }
    }
}
