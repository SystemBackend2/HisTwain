using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;
using NTwain;
using NTwain.Data;
using TwainScanner.Models;

namespace TwainScanner.Components
{
    public static class TwainScannerService
    {
        private static readonly SemaphoreSlim _scanLock = new SemaphoreSlim(1, 1);

        public static List<ResponseAllDevice> GetAllDevices()
        {
            var result = new List<ResponseAllDevice>();
            Exception? err = null;
            var done = new ManualResetEventSlim(false);

            var t = new Thread(() =>
            {
                try
                {
                    var session = CreateSession();
                    var rc = session.Open();
                    Program.Log($"[TWAIN] GetAllDevices session.Open rc={rc}");
                    int i = 1;
                    foreach (var src in session.GetSources())
                    {
                        // Skip WIA and HP TWAIN USB (legacy, always returns Cancel)
                        if (src.Name.StartsWith("WIA-", StringComparison.OrdinalIgnoreCase) ||
                            src.Name.Equals("HP TWAIN USB", StringComparison.OrdinalIgnoreCase))
                        {
                            Program.Log($"[TWAIN] Skip: {src.Name}");
                            continue;
                        }
                        result.Add(new ResponseAllDevice { deviceID = i.ToString(), deviceName = src.Name });
                        Program.Log($"[TWAIN] Device[{i}]: {src.Name}");
                        i++;
                    }
                    session.Close();
                }
                catch (Exception ex)
                {
                    err = ex;
                    Program.Log($"[TWAIN] GetAllDevices error: {ex.Message}");
                }
                finally { done.Set(); }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            done.Wait(TimeSpan.FromSeconds(30));
            if (err != null) throw err;
            return result;
        }

        public static void ScanStreaming(ScanParam param, Action<ResponseScanner> onPage)
        {
            Program.Log("[TWAIN] Waiting for scan lock...");
            _scanLock.Wait();
            Program.Log("[TWAIN] Scan lock acquired");

            try
            {
                bool isDuplex = Convert.ToBoolean(param.duplex);
                int resolution = int.TryParse(param.dpi, out var dpiVal) ? dpiVal : 300;
                int colorMode = ParseColorMode(param.color);
                Program.Log($"[TWAIN] ScanStart: scanner={param.scannerID} dpi={resolution} color={param.color} duplex={isDuplex}");

                var pages = new List<byte[]>();
                Exception? scanEx = null;
                var allDone = new ManualResetEventSlim(false);


                var scanThread = new Thread(() =>
                {
                    try
                    {
                        // Resolve scanner name once using a temporary session
                        string scannerName = ResolveScannerName(param.scannerID);
                        if (scannerName == null) throw new Exception($"Scanner not found: {param.scannerID}");
                        Program.Log($"[TWAIN] Resolved scanner: {scannerName}");

                        var pixelType = colorMode == 1 ? PixelType.BlackWhite : colorMode == 2 ? PixelType.Gray : PixelType.RGB;

                        // HP driver: new session per page — loop until feeder empty or open/enable fails
                        for (int pageLoop = 0; pageLoop < 200; pageLoop++)
                        {
                            int pagesBefore = pages.Count;
                            var pageDone = new ManualResetEventSlim(false);
                            DataSource? ds = null;
                            TwainSession? session = null;
                            try
                            {
                                session = CreateSession();
                                var openRc = session.Open();
                                if (openRc != ReturnCode.Success) { Program.Log($"[TWAIN] session.Open={openRc} — done"); break; }

                                var sources = session.GetSources().ToList();
                                ds = sources.FirstOrDefault(s => s.Name.Equals(scannerName, StringComparison.OrdinalIgnoreCase));
                                if (ds == null) { Program.Log("[TWAIN] DS not found in new session — done"); break; }

                                session.TransferReady += (s, e) => { Program.Log($"[TWAIN] TransferReady pending={e.PendingTransferCount}"); e.CancelAll = false; };
                                session.DataTransferred += (s, e) =>
                                {
                                    try
                                    {
                                        byte[]? jpg = null;
                                        if (e.NativeData != IntPtr.Zero) jpg = NativeToBitmapJpeg(e.NativeData);
                                        else { var imgStream = e.GetNativeImageStream(); if (imgStream != null) { using var ms = new MemoryStream(); imgStream.CopyTo(ms); jpg = ConvertToJpeg(ms.ToArray()); } }
                                        if (jpg != null && jpg.Length > 0) { pages.Add(jpg); Program.Log($"[TWAIN] Page {pages.Count} received size={jpg.Length}"); }
                                    }
                                    catch (Exception ex) { Program.Log($"[TWAIN] DataTransferred error: {ex.Message}"); }
                                };
                                session.TransferError += (s, e) => Program.Log($"[TWAIN] TransferError: {e.Exception?.Message} | rc={e.ReturnCode}");
                                session.SourceDisabled += (s, e) => { Program.Log($"[TWAIN] SourceDisabled pages={pages.Count}"); pageDone.Set(); };

                                var dsRc = ds.Open();
                                Program.Log($"[TWAIN] ds.Open={dsRc} ({ds.Name}) loop={pageLoop}");
                                if (dsRc != ReturnCode.Success)
                                {
                                    Program.Log("[TWAIN] ds.Open failed — ADF empty, done");
                                    break;
                                }

                                try { ds.Capabilities.CapIndicators.SetValue(BoolType.False); } catch { }
                                try { ds.Capabilities.ICapXResolution.SetValue(new TWFix32 { Whole = (short)resolution }); } catch { }
                                try { ds.Capabilities.ICapYResolution.SetValue(new TWFix32 { Whole = (short)resolution }); } catch { }
                                try { ds.Capabilities.CapXferCount.SetValue(1); } catch { } // 1 page per session for HP
                                try { ds.Capabilities.ICapPixelType.SetValue(pixelType); } catch { }
                                SetPaperSize(ds, param.paperSize);
                                try { ds.Capabilities.CapDuplexEnabled.SetValue(isDuplex ? BoolType.True : BoolType.False); } catch { }
                                bool hasFeeder = false;
                                try { hasFeeder = ds.Capabilities.CapFeederEnabled.IsSupported; } catch { }
                                if (hasFeeder) { try { ds.Capabilities.CapFeederEnabled.SetValue(BoolType.True); } catch { } try { ds.Capabilities.CapAutoFeed.SetValue(BoolType.True); } catch { } }
                                Program.Log($"[TWAIN] Caps set loop={pageLoop} feeder={hasFeeder}");

                                var enableRc = ds.Enable(SourceEnableMode.NoUI, false, IntPtr.Zero);
                                Program.Log($"[TWAIN] Enable loop={pageLoop} rc={enableRc}");
                                if (enableRc != ReturnCode.Success)
                                {
                                    Program.Log("[TWAIN] Enable failed — ADF empty, done");
                                    break;
                                }

                                var deadline = DateTime.Now.AddSeconds(30);
                                while (!pageDone.IsSet && DateTime.Now < deadline) { Application.DoEvents(); Thread.Sleep(20); }
                                if (!pageDone.IsSet) { Program.Log("[TWAIN] Page timeout"); break; }

                                if (pages.Count == pagesBefore) { Program.Log("[TWAIN] No new page — ADF done"); break; }
                                Program.Log($"[TWAIN] Page loop={pageLoop} ok, total={pages.Count}");
                            }
                            finally
                            {
                                try { ds?.Close(); } catch { }
                                try { session?.Close(); } catch { }
                                try { session?.ForceStepDown(2); } catch { }
                            }
                            Thread.Sleep(300);
                        }
                    }
                    catch (Exception ex) { scanEx = ex; Program.Log($"[TWAIN] Error: {ex.Message}"); }
                    finally { allDone.Set(); }
                });
                scanThread.SetApartmentState(ApartmentState.STA);
                scanThread.Start();
                allDone.Wait(TimeSpan.FromSeconds(130));

                if (scanEx != null) throw scanEx;

                Program.Log($"[TWAIN] Total pages: {pages.Count}");
                int seq = 1;
                foreach (var pageBytes in pages)
                {
                    string b64 = Convert.ToBase64String(pageBytes);
                    string? qr = Convert.ToBoolean(param.barcode) ? ScanQRCode.Decode(b64) : null;
                    onPage(new ResponseScanner
                    {
                        seq = seq.ToString(),
                        barcode = Convert.ToBoolean(param.barcode),
                        resultBarcode = qr,
                        dataUrl = "data:image/jpeg;base64," + b64,
                        pathFile = $"scan_{seq}.jpg",
                        current = seq,
                        total = pages.Count,
                        status = "Accepted"
                    });
                    Program.Log($"[TWAIN] Sent page {seq}");
                    seq++;
                }
            }
            finally
            {
                _scanLock.Release();
                Program.Log("[TWAIN] Scan lock released");
            }
        }

        private static string ResolveScannerName(string? scannerID)
        {
            string? name = null;
            var done = new ManualResetEventSlim(false);
            var t = new Thread(() =>
            {
                TwainSession? session = null;
                try
                {
                    session = CreateSession();
                    if (session.Open() != ReturnCode.Success) return;
                    var sources = session.GetSources().ToList();
                    var twainSources = sources.Where(s =>
                        !s.Name.StartsWith("WIA-", StringComparison.OrdinalIgnoreCase) &&
                        !s.Name.Equals("HP TWAIN USB", StringComparison.OrdinalIgnoreCase)).ToList();
                    if (int.TryParse(scannerID, out int idx) && idx >= 1 && idx <= twainSources.Count)
                        name = twainSources[idx - 1].Name;
                    else
                        name = twainSources.FirstOrDefault(s => s.Name.Equals(scannerID, StringComparison.OrdinalIgnoreCase))?.Name
                            ?? twainSources.FirstOrDefault(s => s.Name.Contains(scannerID ?? "", StringComparison.OrdinalIgnoreCase))?.Name;
                    // fallback: try all sources (including WIA-skipped) if still not found
                    if (name == null)
                        name = sources.FirstOrDefault(s => s.Name.Contains(scannerID ?? "", StringComparison.OrdinalIgnoreCase))?.Name;
                }
                catch { }
                finally
                {
                    try { session?.Close(); } catch { }
                    try { session?.ForceStepDown(2); } catch { }
                    done.Set();
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            done.Wait(TimeSpan.FromSeconds(10));
            return name!;
        }

        private static bool CheckFeederLoaded(string? scannerID, int pagesScanned)
        {
            // Quick check: open session and read CapFeederLoaded
            bool loaded = false;
            var done = new ManualResetEventSlim(false);
            var t = new Thread(() =>
            {
                TwainSession? session = null;
                DataSource? ds = null;
                try
                {
                    session = CreateSession();
                    if (session.Open() != ReturnCode.Success) return;
                    var sources = session.GetSources().ToList();
                    if (int.TryParse(scannerID, out int idx) && idx >= 1 && idx <= sources.Count)
                        ds = sources[idx - 1];
                    else
                        ds = sources.FirstOrDefault(s => !s.Name.StartsWith("WIA-", StringComparison.OrdinalIgnoreCase)
                            && (s.Name.Equals(scannerID, StringComparison.OrdinalIgnoreCase) || s.Name.Contains(scannerID ?? "", StringComparison.OrdinalIgnoreCase)));
                    if (ds == null) return;
                    if (ds.Open() != ReturnCode.Success)
                    {
                        foreach (var c in sources)
                        {
                            if (c.Name.StartsWith("WIA-", StringComparison.OrdinalIgnoreCase)) continue;
                            if (c.Open() == ReturnCode.Success) { ds = c; break; }
                        }
                    }
                    if (ds == null) return;
                    try { loaded = ds.Capabilities.CapFeederLoaded.GetCurrent() == BoolType.True; } catch { loaded = true; /* assume loaded if cap not supported */ }
                    Program.Log($"[TWAIN] CheckFeeder: {ds.Name} loaded={loaded}");
                }
                catch { loaded = false; }
                finally
                {
                    try { ds?.Close(); } catch { }
                    try { session?.Close(); } catch { }
                    try { session?.ForceStepDown(2); } catch { }
                    done.Set();
                }
            });
            t.SetApartmentState(ApartmentState.STA);
            t.Start();
            done.Wait(TimeSpan.FromSeconds(10));
            return loaded;
        }


        private static TwainSession CreateSession()
        {
            // old DSM (twain_32.dll) works better with HP ScanJet Pro 2000 s1
            // new DSM (twaindsm.dll) causes TransferError=Failure with HP driver
            NTwain.PlatformInfo.Current.PreferNewDSM = false;
            
            var appId = TWIdentity.CreateFromAssembly(DataGroups.Image, typeof(TwainScannerService).Assembly);
            var session = new TwainSession(appId);
            
            // Log DSM info for debugging
            Program.Log($"[TWAIN] DSM: old={NTwain.PlatformInfo.Current.PreferNewDSM} bit={Environment.Is64BitProcess}");
            
            return session;
        }

        private static int ParseColorMode(string? color)
        {
            return color?.ToUpperInvariant() switch
            {
                "BW" or "BLACKWHITE" or "BLACK" => 1,
                "GRAY" or "GRAYSCALE" => 2,
                _ => 3
            };
        }

        private static void SetPaperSize(DataSource ds, string? paperSize)
        {
            try
            {
                var size = paperSize?.ToUpperInvariant() switch
                {
                    "A3" => SupportedSize.A3,
                    "A5" => SupportedSize.A5,
                    "B4" => SupportedSize.IsoB4,
                    "B5" => SupportedSize.IsoB5,
                    _ => SupportedSize.A4
                };
                ds.Capabilities.ICapSupportedSizes.SetValue(size);
            }
            catch { }
        }

        private static byte[] ConvertToJpeg(byte[] raw)
        {
            try
            {
                using var ms = new MemoryStream(raw);
                using var bmp = new Bitmap(ms);
                using var outMs = new MemoryStream();
                bmp.Save(outMs, ImageFormat.Jpeg);
                return outMs.ToArray();
            }
            catch
            {
                return raw;
            }
        }

        private static byte[] NativeToBitmapJpeg(IntPtr hDib)
        {
            try
            {
                IntPtr pDib = GlobalLock(hDib);
                if (pDib == IntPtr.Zero) return Array.Empty<byte>();

                try
                {
                    var bmi = Marshal.PtrToStructure<BITMAPINFOHEADER>(pDib);
                    int width = bmi.biWidth;
                    int height = Math.Abs(bmi.biHeight);
                    int bpp = bmi.biBitCount;

                    int colorTableSize = 0;
                    if (bpp <= 8) colorTableSize = (1 << bpp) * 4;

                    int dataOffset = Marshal.SizeOf<BITMAPINFOHEADER>() + colorTableSize;
                    IntPtr pixelPtr = IntPtr.Add(pDib, dataOffset);

                    PixelFormat pf = bpp switch
                    {
                        1 => PixelFormat.Format1bppIndexed,
                        8 => PixelFormat.Format8bppIndexed,
                        24 => PixelFormat.Format24bppRgb,
                        32 => PixelFormat.Format32bppRgb,
                        _ => PixelFormat.Format24bppRgb
                    };

                    int stride = ((width * bpp + 31) / 32) * 4;

                    using var bmp = new Bitmap(width, height, stride, pf, pixelPtr);

                    if (bpp <= 8)
                    {
                        IntPtr colorTablePtr = IntPtr.Add(pDib, Marshal.SizeOf<BITMAPINFOHEADER>());
                        var palette = bmp.Palette;
                        for (int i = 0; i < palette.Entries.Length; i++)
                        {
                            var rgbq = Marshal.PtrToStructure<RGBQUAD>(IntPtr.Add(colorTablePtr, i * 4));
                            palette.Entries[i] = Color.FromArgb(rgbq.rgbRed, rgbq.rgbGreen, rgbq.rgbBlue);
                        }
                        bmp.Palette = palette;
                    }

                    // DIB is bottom-up, flip
                    if (bmi.biHeight > 0)
                        bmp.RotateFlip(RotateFlipType.RotateNoneFlipY);

                    using var ms = new MemoryStream();
                    bmp.Save(ms, ImageFormat.Jpeg);
                    return ms.ToArray();
                }
                finally
                {
                    GlobalUnlock(hDib);
                    GlobalFree(hDib);
                }
            }
            catch (Exception ex)
            {
                Program.Log($"[TWAIN] NativeToBitmapJpeg error: {ex.Message}");
                return Array.Empty<byte>();
            }
        }

        [DllImport("kernel32.dll")] private static extern IntPtr GlobalLock(IntPtr hMem);
        [DllImport("kernel32.dll")] private static extern bool GlobalUnlock(IntPtr hMem);
        [DllImport("kernel32.dll")] private static extern IntPtr GlobalFree(IntPtr hMem);

        [StructLayout(LayoutKind.Sequential)]
        private struct BITMAPINFOHEADER
        {
            public uint biSize;
            public int biWidth;
            public int biHeight;
            public ushort biPlanes;
            public ushort biBitCount;
            public uint biCompression;
            public uint biSizeImage;
            public int biXPelsPerMeter;
            public int biYPelsPerMeter;
            public uint biClrUsed;
            public uint biClrImportant;
        }

        [StructLayout(LayoutKind.Sequential)]
        private struct RGBQUAD
        {
            public byte rgbBlue;
            public byte rgbGreen;
            public byte rgbRed;
            public byte rgbReserved;
        }
    }
}
