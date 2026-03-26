using Microsoft.Extensions.Configuration;

namespace TwainScanner.Components
{
    public static class AutoUpdateService
    {
        private static System.Threading.Timer? _timer;
        private static volatile bool _updating = false;

        public static void Start(IConfiguration config)
        {
            var section = config.GetSection("AutoUpdate");
            bool enabled = section.GetValue<bool>("Enabled");
            if (!enabled) { Program.Log("[AutoUpdate] Disabled"); return; }

            int intervalMin = section.GetValue<int>("CheckIntervalMinutes");
            if (intervalMin <= 0) intervalMin = 30;

            Program.Log($"[AutoUpdate] Started, checking every {intervalMin} min");

            _timer = new System.Threading.Timer(_ =>
            {
                if (_updating) return;
                try { CheckAndUpdate(config); }
                catch (Exception ex) { Program.Log($"[AutoUpdate] Timer error: {ex.Message}"); }
            }, null, TimeSpan.FromSeconds(10), TimeSpan.FromMinutes(intervalMin));
        }

        public static string CheckManual(IConfiguration config)
        {
            try
            {
                return CheckAndUpdate(config);
            }
            catch (Exception ex)
            {
                Program.Log($"[AutoUpdate] Manual check error: {ex.Message}");
                return $"Error: {ex.Message}";
            }
        }

        private static volatile bool _restarting = false;

        private static string CheckAndUpdate(IConfiguration config)
        {
            if (_updating || _restarting) return "กำลัง update อยู่...";
            _updating = true;
            try
            {
                string result = DoCheckAndUpdate(config);
                return result;
            }
            finally
            {
                if (!_restarting) _updating = false;
            }
        }

        private static string DoCheckAndUpdate(IConfiguration config)
        {
            var section = config.GetSection("AutoUpdate");
            string? sourcePath = section["SourcePath"];

            if (string.IsNullOrWhiteSpace(sourcePath))
            {
                Program.Log("[AutoUpdate] SourcePath not configured");
                return "SourcePath not configured";
            }

            string remoteVersionFile = Path.Combine(sourcePath, "version.txt");
            string remoteExeFile = Path.Combine(sourcePath, "TwainScanner.exe");

            try
            {
                if (!File.Exists(remoteVersionFile))
                {
                    Program.Log($"[AutoUpdate] version.txt not found at {remoteVersionFile}");
                    return $"ไม่พบ version.txt ที่ {remoteVersionFile}";
                }
            }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                Program.Log($"[AutoUpdate] SourcePath inaccessible, skipping: {ex.Message}");
                return "skip";
            }

            string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName!;
            string localVersionFile = Path.Combine(Path.GetDirectoryName(exePath)!, "version.txt");
            string currentVersion = File.Exists(localVersionFile)
                ? File.ReadAllText(localVersionFile).Trim()
                : GetLocalVersion(exePath);
            string remoteVersion;
            try { remoteVersion = File.ReadAllText(remoteVersionFile).Trim(); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                Program.Log($"[AutoUpdate] Cannot read version.txt, skipping: {ex.Message}");
                return "skip";
            }

            Program.Log($"[AutoUpdate] Local={currentVersion} Remote={remoteVersion}");

            if (remoteVersion == currentVersion)
            {
                Program.Log("[AutoUpdate] Already up to date");
                return $"เป็น version ล่าสุดแล้ว ({currentVersion})";
            }

            if (!File.Exists(remoteExeFile))
            {
                Program.Log($"[AutoUpdate] TwainScanner.exe not found at {remoteExeFile}");
                return $"ไม่พบ TwainScanner.exe ที่ {remoteExeFile}";
            }

            Program.Log($"[AutoUpdate] New version found ({remoteVersion}), copying from {remoteExeFile}");

            string tempPath = exePath + ".new";
            string batchPath = Path.Combine(Path.GetDirectoryName(exePath)!, "_update.bat");

            try { File.Copy(remoteExeFile, tempPath, overwrite: true); }
            catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
            {
                Program.Log($"[AutoUpdate] Cannot copy exe, skipping: {ex.Message}");
                return "skip";
            }
            Program.Log($"[AutoUpdate] Copied to {tempPath}");

            File.WriteAllText(batchPath,
                $"@echo off\r\n" +
                $"timeout /t 3 /nobreak >nul\r\n" +
                $"move /y \"{tempPath}\" \"{exePath}\"\r\n" +
                $"copy /y \"{remoteVersionFile}\" \"{localVersionFile}\"\r\n" +
                $"start \"\" \"{exePath}\"\r\n" +
                $"del \"%~f0\"\r\n");

            Program.Log("[AutoUpdate] Launching updater, restarting...");
            _restarting = true;
            _timer?.Change(Timeout.Infinite, Timeout.Infinite);
            System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo
            {
                FileName = batchPath,
                CreateNoWindow = true,
                UseShellExecute = false
            });

            Application.Exit();
            return "restart";
            // _updating stays true — no further checks after this point
        }

        private static string GetLocalVersion(string exePath)
        {
            try
            {
                var vi = System.Diagnostics.FileVersionInfo.GetVersionInfo(exePath);
                return vi.FileVersion?.Trim() ?? "0.0.0.0";
            }
            catch { return "0.0.0.0"; }
        }
    }
}
