using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: AssemblyTitle("RixorTill Setup")]
[assembly: AssemblyProduct("RixorTill")]
[assembly: AssemblyVersion("1.1.1.0")]
[assembly: AssemblyFileVersion("1.1.1.0")]

namespace RixorTillInstaller
{
    public class SetupForm : Form
    {
        private readonly string _installDir;
        private readonly string _installExe;
        private readonly string _desktopShortcut;
        private readonly string _startMenuShortcut;
        private CheckBox _desktopChk;
        private CheckBox _startMenuChk;
        private CheckBox _startupChk;
        private CheckBox _launchChk;
        private Label _statusLbl;
        private Button _installBtn;
        private Button _uninstallBtn;

        public SetupForm()
        {
            _installDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "RixorTill");
            _installExe = Path.Combine(_installDir, "RixorTill.exe");
            _desktopShortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "RixorTill.lnk");
            _startMenuShortcut = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.StartMenu), "Programs", "RixorTill.lnk");

            Text = "RixorTill Setup v1.1.1";
            Size = new Size(490, 360);
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Color.FromArgb(12, 16, 23);
            ForeColor = Color.FromArgb(238, 242, 247);
            Font = new Font("Segoe UI", 9.2f);
            Icon = CreateAppIcon();

            BuildUi();
        }

        private Icon CreateAppIcon()
        {
            try
            {
                Icon extracted = Icon.ExtractAssociatedIcon(Application.ExecutablePath);
                if (extracted != null) return extracted;
            }
            catch { }
            using (var bmp = new Bitmap(32, 32))
            using (var g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                g.Clear(Color.FromArgb(12, 16, 23));
                using (var accent = new SolidBrush(Color.FromArgb(34, 211, 238)))
                using (var slate = new SolidBrush(Color.FromArgb(56, 75, 102)))
                {
                    g.FillRectangle(accent, 3, 3, 14, 26);
                    g.FillRectangle(slate, 19, 3, 10, 12);
                    g.FillRectangle(slate, 19, 17, 10, 12);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }

        private void BuildUi()
        {
            var banner = new Panel
            {
                Dock = DockStyle.Top,
                Height = 76,
                BackColor = Color.FromArgb(20, 27, 38)
            };
            Controls.Add(banner);

            var logo = new PictureBox
            {
                Image = Icon.ToBitmap(),
                SizeMode = PictureBoxSizeMode.Zoom,
                Size = new Size(44, 44),
                Location = new Point(22, 16),
                BackColor = Color.Transparent
            };
            banner.Controls.Add(logo);

            var title = new Label
            {
                Text = "Install RixorTill",
                Font = new Font("Segoe UI", 16f, FontStyle.Bold),
                ForeColor = Color.FromArgb(34, 211, 238),
                AutoSize = true,
                Location = new Point(76, 14)
            };
            var sub = new Label
            {
                Text = "14 Tiling Modes  •  Smooth Animated Window Opening",
                Font = new Font("Segoe UI", 8.8f),
                ForeColor = Color.FromArgb(148, 163, 184),
                AutoSize = true,
                Location = new Point(78, 46)
            };
            banner.Controls.Add(title);
            banner.Controls.Add(sub);

            var pathLbl = new Label
            {
                Text = "Install folder:  " + _installDir,
                Location = new Point(24, 96),
                Size = new Size(430, 24),
                ForeColor = Color.FromArgb(203, 213, 225)
            };
            Controls.Add(pathLbl);

            _desktopChk = new CheckBox
            {
                Text = "Show RixorTill shortcut on Desktop",
                Checked = true,
                AutoSize = true,
                Location = new Point(24, 130),
                ForeColor = Color.FromArgb(226, 232, 240)
            };
            _startMenuChk = new CheckBox
            {
                Text = "Add RixorTill to Start Menu",
                Checked = true,
                AutoSize = true,
                Location = new Point(24, 156),
                ForeColor = Color.FromArgb(226, 232, 240)
            };
            _startupChk = new CheckBox
            {
                Text = "Run in background automatically on Windows startup",
                Checked = true,
                AutoSize = true,
                Location = new Point(24, 182),
                ForeColor = Color.FromArgb(56, 189, 248)
            };
            _launchChk = new CheckBox
            {
                Text = "Launch RixorTill right after installation",
                Checked = true,
                AutoSize = true,
                Location = new Point(24, 208),
                ForeColor = Color.FromArgb(226, 232, 240)
            };
            Controls.Add(_desktopChk);
            Controls.Add(_startMenuChk);
            Controls.Add(_startupChk);
            Controls.Add(_launchChk);

            _statusLbl = new Label
            {
                Text = File.Exists(_installExe) ? "RixorTill is already installed. Click Install to update." : "Ready to install.",
                Location = new Point(24, 236),
                Size = new Size(430, 22),
                ForeColor = Color.FromArgb(148, 163, 184)
            };
            Controls.Add(_statusLbl);

            _installBtn = new Button
            {
                Text = File.Exists(_installExe) ? "Update & Install" : "Install",
                Location = new Point(24, 264),
                Size = new Size(160, 38),
                BackColor = Color.FromArgb(34, 211, 238),
                ForeColor = Color.FromArgb(6, 19, 31),
                FlatStyle = FlatStyle.Flat,
                Font = new Font("Segoe UI", 9.8f, FontStyle.Bold),
                Cursor = Cursors.Hand
            };
            _installBtn.FlatAppearance.BorderSize = 0;
            _installBtn.Click += InstallBtn_Click;
            Controls.Add(_installBtn);

            _uninstallBtn = new Button
            {
                Text = "Uninstall",
                Location = new Point(196, 264),
                Size = new Size(110, 38),
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.FromArgb(226, 232, 240),
                FlatStyle = FlatStyle.Flat,
                Enabled = File.Exists(_installExe) || File.Exists(_desktopShortcut),
                Cursor = Cursors.Hand
            };
            _uninstallBtn.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
            _uninstallBtn.Click += UninstallBtn_Click;
            Controls.Add(_uninstallBtn);

            var closeBtn = new Button
            {
                Text = "Close",
                Location = new Point(352, 264),
                Size = new Size(96, 38),
                BackColor = Color.FromArgb(30, 41, 59),
                ForeColor = Color.FromArgb(203, 213, 225),
                FlatStyle = FlatStyle.Flat,
                Cursor = Cursors.Hand
            };
            closeBtn.FlatAppearance.BorderColor = Color.FromArgb(51, 65, 85);
            closeBtn.Click += (s, e) => Close();
            Controls.Add(closeBtn);
        }

        private void InstallBtn_Click(object sender, EventArgs e)
        {
            try
            {
                StopRunningApp();
                Directory.CreateDirectory(_installDir);

                using (Stream resource = Assembly.GetExecutingAssembly().GetManifestResourceStream("RixorTill.exe"))
                {
                    if (resource == null)
                    {
                        throw new InvalidOperationException("Embedded RixorTill.exe payload not found.");
                    }
                    using (FileStream fs = File.Create(_installExe))
                    {
                        resource.CopyTo(fs);
                    }
                }

                if (_desktopChk.Checked)
                {
                    CreateShortcut(_desktopShortcut, _installExe, _installDir, "RixorTill — Multi-Mode Tiling Manager");
                }
                if (_startMenuChk.Checked)
                {
                    CreateShortcut(_startMenuShortcut, _installExe, _installDir, "RixorTill — Multi-Mode Tiling Manager");
                }

                SetStartupRegistry(_startupChk.Checked, _installExe);
                RegisterUninstallEntry(_installDir, _installExe);

                _statusLbl.Text = "Installed successfully! Shortcut created on Desktop.";
                _statusLbl.ForeColor = Color.FromArgb(52, 211, 153);
                _uninstallBtn.Enabled = true;

                if (_launchChk.Checked)
                {
                    Process.Start(new ProcessStartInfo
                    {
                        FileName = _installExe,
                        WorkingDirectory = _installDir,
                        UseShellExecute = true
                    });
                }
            }
            catch (Exception ex)
            {
                _statusLbl.Text = "Install failed: " + ex.Message;
                _statusLbl.ForeColor = Color.FromArgb(251, 113, 133);
                MessageBox.Show(ex.Message, "RixorTill Setup Error", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }

        private void UninstallBtn_Click(object sender, EventArgs e)
        {
            try
            {
                StopRunningApp();
                SetStartupRegistry(false, _installExe);
                RemoveUninstallEntry();
                if (File.Exists(_desktopShortcut)) File.Delete(_desktopShortcut);
                if (File.Exists(_startMenuShortcut)) File.Delete(_startMenuShortcut);
                if (Directory.Exists(_installDir)) Directory.Delete(_installDir, true);

                _statusLbl.Text = "RixorTill has been uninstalled.";
                _statusLbl.ForeColor = Color.FromArgb(52, 211, 153);
                _uninstallBtn.Enabled = false;
                _installBtn.Text = "Install";
            }
            catch (Exception ex)
            {
                _statusLbl.Text = "Uninstall failed: " + ex.Message;
                _statusLbl.ForeColor = Color.FromArgb(251, 113, 133);
            }
        }

        private static void RegisterUninstallEntry(string installDir, string exePath)
        {
            using (var key = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\RixorTill"))
            {
                if (key == null) return;
                key.SetValue("DisplayName", "RixorTill");
                key.SetValue("DisplayVersion", "1.1.1");
                key.SetValue("Publisher", "RixorTill");
                key.SetValue("DisplayIcon", exePath + ",0");
                key.SetValue("InstallLocation", installDir);
                key.SetValue("UninstallString", "\"" + exePath + "\" --uninstall");
                key.SetValue("NoModify", 1, RegistryValueKind.DWord);
                key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
            }
        }

        private static void RemoveUninstallEntry()
        {
            try
            {
                Registry.CurrentUser.DeleteSubKeyTree(@"Software\Microsoft\Windows\CurrentVersion\Uninstall\RixorTill", false);
            }
            catch { }
        }

        private static void SetStartupRegistry(bool enable, string exePath)
        {
            using (var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run", true))
            {
                if (key == null) return;
                if (enable)
                {
                    key.SetValue("RixorTill", "\"" + exePath + "\" --background");
                }
                else
                {
                    key.DeleteValue("RixorTill", false);
                }
            }
        }

        private static void StopRunningApp()
        {
            foreach (var proc in Process.GetProcessesByName("RixorTill"))
            {
                try
                {
                    proc.Kill();
                    proc.WaitForExit(2000);
                }
                catch { }
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string workingDir, string description)
        {
            Type shellType = Type.GetTypeFromProgID("WScript.Shell");
            if (shellType == null) throw new InvalidOperationException("Windows Script Host is unavailable.");
            object shell = Activator.CreateInstance(shellType);
            object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
            Type scType = shortcut.GetType();
            scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
            scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { workingDir });
            scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
            scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath + ",0" });
            scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
        }
    }

    internal static class Program
    {
        [STAThread]
        private static void Main()
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new SetupForm());
        }
    }
}
