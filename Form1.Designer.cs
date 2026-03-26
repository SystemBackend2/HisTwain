namespace TwainScanner
{
    partial class Form1
    {
        private System.ComponentModel.IContainer components = null;
        private Button btnUpdate;
        private Label lblVersion;

        protected override void Dispose(bool disposing)
        {
            if (disposing && (components != null))
                components.Dispose();
            base.Dispose(disposing);
        }

        private void InitializeComponent()
        {
            components = new System.ComponentModel.Container();
            btnHide = new Button();
            btnUpdate = new Button();
            lblVersion = new Label();
            notifyIcon1 = new NotifyIcon(components);
            trayMenu = new ContextMenuStrip(components);
            trayMenuShow = new ToolStripMenuItem();
            trayMenuExit = new ToolStripMenuItem();
            labelStatus = new Label();
            trayMenu.SuspendLayout();
            SuspendLayout();

            // btnHide
            btnHide.Location = new Point(12, 60);
            btnHide.Name = "btnHide";
            btnHide.Size = new Size(160, 30);
            btnHide.TabIndex = 0;
            btnHide.Text = "Hide to Tray";
            btnHide.UseVisualStyleBackColor = true;
            btnHide.Click += btnHide_Click;

            // btnUpdate
            btnUpdate.Location = new Point(12, 100);
            btnUpdate.Name = "btnUpdate";
            btnUpdate.Size = new Size(160, 30);
            btnUpdate.TabIndex = 1;
            btnUpdate.Text = "Check Update";
            btnUpdate.UseVisualStyleBackColor = true;
            btnUpdate.Click += btnUpdate_Click;

            // lblVersion
            lblVersion.AutoSize = true;
            lblVersion.Location = new Point(12, 138);
            lblVersion.Name = "lblVersion";
            lblVersion.Size = new Size(160, 15);
            lblVersion.Text = "Version: -";

            // labelStatus
            labelStatus.AutoSize = true;
            labelStatus.Location = new Point(12, 20);
            labelStatus.Name = "labelStatus";
            labelStatus.Size = new Size(200, 15);
            labelStatus.Text = "TwainScanner — API: 8300 | WS: 8100";

            // notifyIcon1
            notifyIcon1.ContextMenuStrip = trayMenu;
            notifyIcon1.Text = "TwainScanner";
            notifyIcon1.Visible = true;
            notifyIcon1.DoubleClick += notifyIcon1_DoubleClick;

            // trayMenu
            trayMenu.Items.AddRange(new ToolStripItem[] { trayMenuShow, trayMenuExit });
            trayMenu.Name = "trayMenu";
            trayMenu.Size = new Size(120, 48);

            // trayMenuShow
            trayMenuShow.Name = "trayMenuShow";
            trayMenuShow.Size = new Size(119, 22);
            trayMenuShow.Text = "Show";
            trayMenuShow.Click += trayMenuShow_Click;

            // trayMenuExit
            trayMenuExit.Name = "trayMenuExit";
            trayMenuExit.Size = new Size(119, 22);
            trayMenuExit.Text = "Exit";
            trayMenuExit.Click += trayMenuExit_Click;

            // Form1
            AutoScaleDimensions = new SizeF(7F, 15F);
            AutoScaleMode = AutoScaleMode.Font;
            ClientSize = new Size(200, 165);
            Controls.Add(lblVersion);
            Controls.Add(btnUpdate);
            Controls.Add(labelStatus);
            Controls.Add(btnHide);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            Name = "Form1";
            Text = "TwainScanner";
            Load += Form1_Load;
            Resize += Form1_Resize;
            trayMenu.ResumeLayout(false);
            ResumeLayout(false);
            PerformLayout();
        }

        private Button btnHide;
        private NotifyIcon notifyIcon1;
        private ContextMenuStrip trayMenu;
        private ToolStripMenuItem trayMenuShow;
        private ToolStripMenuItem trayMenuExit;
        private Label labelStatus;
    }
}
