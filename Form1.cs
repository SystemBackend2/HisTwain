using TwainScanner.WebSocket;

namespace TwainScanner
{
    public partial class Form1 : Form
    {
        public static Form1? Instance { get; private set; }

        public Form1()
        {
            Instance = this;
            InitializeComponent();

            var icon = System.Drawing.Icon.ExtractAssociatedIcon(
                System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName!)
                ?? SystemIcons.Application;
            notifyIcon1.Icon = icon;
            this.Icon = icon;
        }

        private void Form1_Load(object sender, EventArgs e)
        {
            var screen = Screen.PrimaryScreen!.WorkingArea;
            Location = new Point(screen.Right - Width - 16, screen.Bottom - Height - 16);
            Hide();

            string exeDir = AppDomain.CurrentDomain.BaseDirectory;
            string versionFile = Path.Combine(exeDir, "version.txt");
            string version = File.Exists(versionFile)
                ? File.ReadAllText(versionFile).Trim()
                : System.Diagnostics.FileVersionInfo.GetVersionInfo(
                    System.Diagnostics.Process.GetCurrentProcess().MainModule!.FileName!).FileVersion ?? "0.0.0.0";
            lblVersion.Text = $"Version: {version}";

            Thread wsThread = new Thread(() =>
            {
                try
                {
                    var ws = new WebSocketHandler("127.0.0.1", 8100);
                    ws.Run();
                }
                catch (Exception ex)
                {
                    Program.Log("[WebSocket][ERROR] " + ex);
                }
            });
            wsThread.IsBackground = true;
            wsThread.Start();
        }

        private bool _forceClose = false;

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_forceClose)
            {
                e.Cancel = true;
                HideToTray();
                return;
            }
            base.OnFormClosing(e);
        }

        private void Form1_Resize(object sender, EventArgs e)
        {
            if (WindowState == FormWindowState.Minimized)
                HideToTray();
        }

        private void btnHide_Click(object sender, EventArgs e) => HideToTray();

        private void btnUpdate_Click(object sender, EventArgs e)
        {
            btnUpdate.Enabled = false;
            btnUpdate.Text = "Checking...";

            Task.Run(() =>
            {
                string result = Components.AutoUpdateService.CheckManual(Program.Configuration);
                Invoke(() =>
                {
                    btnUpdate.Enabled = true;
                    btnUpdate.Text = "Check Update";
                    if (result != "restart" && result != "skip")
                        MessageBox.Show(result, "Auto Update", MessageBoxButtons.OK, MessageBoxIcon.Information);
                });
            });
        }

        private void notifyIcon1_DoubleClick(object sender, EventArgs e) => ShowFromTray();

        private void trayMenuShow_Click(object sender, EventArgs e) => ShowFromTray();

        private void trayMenuExit_Click(object sender, EventArgs e)
        {
            _forceClose = true;
            notifyIcon1.Visible = false;
            Application.Exit();
        }

        private void HideToTray()
        {
            Hide();
            notifyIcon1.ShowBalloonTip(1500, "TwainScanner", "กำลังรันอยู่ที่ API: 8300 | WebSocket: 8100", ToolTipIcon.Info);
        }

        private void ShowFromTray()
        {
            var screen = Screen.PrimaryScreen!.WorkingArea;
            Location = new Point(screen.Right - Width - 16, screen.Bottom - Height - 16);
            Show();
            WindowState = FormWindowState.Normal;
            Activate();
        }
    }
}
