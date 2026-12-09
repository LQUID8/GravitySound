using System;
using System.Diagnostics;
using System.Drawing;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GravitySoundSetup
{
    internal static class SetupProgram
    {
        private const string APP_NAME = "Gravity Sound";
        private const string PUBLISHER = "LQUID8";
        private const string APP_VERSION = "1.0.0";
        private const string EXE_NAME = "GravitySound.exe";
        private const string UNINSTALL_KEY = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\LQUID8_GravitySound";
        private const string RUN_KEY = @"Software\Microsoft\Windows\CurrentVersion\Run";

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int attrValue, int attrSize);

        [DllImport("user32.dll")]
        private static extern bool SetProcessDPIAware();

        [STAThread]
        private static void Main(string[] args)
        {
            try { SetProcessDPIAware(); } catch { }
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);

            bool uninstallMode = false;
            if (args != null)
            {
                for (int i = 0; i < args.Length; i++)
                {
                    if (string.Equals(args[i], "/uninstall", StringComparison.OrdinalIgnoreCase)
                        || string.Equals(args[i], "--uninstall", StringComparison.OrdinalIgnoreCase))
                    {
                        uninstallMode = true;
                        break;
                    }
                }
            }

            if (uninstallMode)
            {
                RunUninstall();
                return;
            }

            Application.Run(new SetupForm());
        }

        internal static string InstallDirectory
        {
            get
            {
                string localAppData = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
                return Path.Combine(Path.Combine(localAppData, PUBLISHER), "GravitySound");
            }
        }

        internal static Image LoadEmbeddedLogo()
        {
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                string[] names = asm.GetManifestResourceNames();
                for (int i = 0; i < names.Length; i++)
                {
                    if (names[i].EndsWith("lquid8_logo.png", StringComparison.OrdinalIgnoreCase))
                    {
                        using (Stream s = asm.GetManifestResourceStream(names[i]))
                        {
                            if (s != null)
                            {
                                using (Image img = Image.FromStream(s))
                                {
                                    return new Bitmap(img);
                                }
                            }
                        }
                    }
                }
            }
            catch
            {
            }
            return null;
        }

        internal static void StopRunningApp()
        {
            try
            {
                Process[] procs = Process.GetProcessesByName("GravitySound");
                for (int i = 0; i < procs.Length; i++)
                {
                    try
                    {
                        procs[i].Kill();
                        procs[i].WaitForExit(3000);
                    }
                    catch
                    {
                    }
                }
            }
            catch
            {
            }
        }

        internal static void Install(bool startWithWindows, bool createDesktopShortcut, bool launchAfter)
        {
            StopRunningApp();

            string installDir = InstallDirectory;
            if (!Directory.Exists(installDir))
            {
                Directory.CreateDirectory(installDir);
            }

            string targetExe = Path.Combine(installDir, EXE_NAME);
            ExtractEmbeddedExe(targetExe);

            // Copy setup executable as Uninstaller
            string uninstallerPath = Path.Combine(installDir, "Uninstall.exe");
            string currentSetupExe = Process.GetCurrentProcess().MainModule.FileName;
            if (!string.Equals(currentSetupExe, uninstallerPath, StringComparison.OrdinalIgnoreCase))
            {
                try
                {
                    File.Copy(currentSetupExe, uninstallerPath, true);
                }
                catch
                {
                }
            }

            // Start Menu shortcut
            string startMenuPrograms = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
            string startMenuDir = Path.Combine(startMenuPrograms, APP_NAME);
            if (!Directory.Exists(startMenuDir))
            {
                Directory.CreateDirectory(startMenuDir);
            }
            CreateShortcut(Path.Combine(startMenuDir, APP_NAME + ".lnk"), targetExe, "", "Gravity Sound by LQUID8");

            // Optional Desktop shortcut
            if (createDesktopShortcut)
            {
                string desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                CreateShortcut(Path.Combine(desktop, APP_NAME + ".lnk"), targetExe, "", "Gravity Sound by LQUID8");
            }

            // Windows Startup registration
            using (RegistryKey runKey = Registry.CurrentUser.CreateSubKey(RUN_KEY))
            {
                if (runKey != null)
                {
                    if (startWithWindows)
                    {
                        runKey.SetValue("GravitySound", "\"" + targetExe + "\" --minimized", RegistryValueKind.String);
                    }
                    else if (runKey.GetValue("GravitySound") != null)
                    {
                        runKey.DeleteValue("GravitySound", false);
                    }
                }
            }

            // Register in Windows Apps & Features (Add/Remove Programs)
            using (RegistryKey uninst = Registry.CurrentUser.CreateSubKey(UNINSTALL_KEY))
            {
                if (uninst != null)
                {
                    uninst.SetValue("DisplayName", APP_NAME);
                    uninst.SetValue("DisplayVersion", APP_VERSION);
                    uninst.SetValue("Publisher", PUBLISHER);
                    uninst.SetValue("InstallLocation", installDir);
                    uninst.SetValue("DisplayIcon", targetExe + ",0");
                    uninst.SetValue("UninstallString", "\"" + uninstallerPath + "\" /uninstall");
                    uninst.SetValue("NoModify", 1, RegistryValueKind.DWord);
                    uninst.SetValue("NoRepair", 1, RegistryValueKind.DWord);
                }
            }

            if (launchAfter)
            {
                try
                {
                    Process.Start(new ProcessStartInfo(targetExe) { UseShellExecute = true });
                }
                catch
                {
                }
            }
        }

        private static void ExtractEmbeddedExe(string outputPath)
        {
            Assembly asm = Assembly.GetExecutingAssembly();
            string[] names = asm.GetManifestResourceNames();
            string match = null;
            for (int i = 0; i < names.Length; i++)
            {
                if (names[i].EndsWith(EXE_NAME, StringComparison.OrdinalIgnoreCase))
                {
                    match = names[i];
                    break;
                }
            }

            if (match == null)
            {
                throw new InvalidOperationException("Embedded GravitySound.exe payload not found.");
            }

            for (int attempt = 0; attempt < 3; attempt++)
            {
                try
                {
                    using (Stream src = asm.GetManifestResourceStream(match))
                    using (FileStream dst = File.Create(outputPath))
                    {
                        src.CopyTo(dst);
                    }
                    return;
                }
                catch
                {
                    if (attempt == 2) throw;
                    System.Threading.Thread.Sleep(250);
                }
            }
        }

        private static void CreateShortcut(string shortcutPath, string targetPath, string arguments, string description)
        {
            try
            {
                Type shellType = Type.GetTypeFromProgID("WScript.Shell");
                if (shellType == null) return;
                object shell = Activator.CreateInstance(shellType);
                object shortcut = shellType.InvokeMember("CreateShortcut", BindingFlags.InvokeMethod, null, shell, new object[] { shortcutPath });
                Type scType = shortcut.GetType();
                scType.InvokeMember("TargetPath", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath });
                scType.InvokeMember("WorkingDirectory", BindingFlags.SetProperty, null, shortcut, new object[] { Path.GetDirectoryName(targetPath) });
                scType.InvokeMember("Arguments", BindingFlags.SetProperty, null, shortcut, new object[] { arguments });
                scType.InvokeMember("Description", BindingFlags.SetProperty, null, shortcut, new object[] { description });
                scType.InvokeMember("IconLocation", BindingFlags.SetProperty, null, shortcut, new object[] { targetPath + ",0" });
                scType.InvokeMember("Save", BindingFlags.InvokeMethod, null, shortcut, null);
                Marshal.FinalReleaseComObject(shortcut);
                Marshal.FinalReleaseComObject(shell);
            }
            catch
            {
            }
        }

        private static void RunUninstall()
        {
            DialogResult res = MessageBox.Show(
                "Uninstall Gravity Sound by LQUID8?",
                "Uninstall Gravity Sound",
                MessageBoxButtons.YesNo,
                MessageBoxIcon.Question);

            if (res != DialogResult.Yes) return;

            StopRunningApp();

            // Remove Startup entry
            try
            {
                using (RegistryKey runKey = Registry.CurrentUser.OpenSubKey(RUN_KEY, true))
                {
                    if (runKey != null && runKey.GetValue("GravitySound") != null)
                    {
                        runKey.DeleteValue("GravitySound", false);
                    }
                }
            }
            catch { }

            // Remove Uninstall registry entry
            try { Registry.CurrentUser.DeleteSubKeyTree(UNINSTALL_KEY, false); } catch { }

            // Remove Shortcuts
            try
            {
                string desktopLink = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), APP_NAME + ".lnk");
                if (File.Exists(desktopLink)) File.Delete(desktopLink);
            }
            catch { }

            try
            {
                string startMenuDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), APP_NAME);
                if (Directory.Exists(startMenuDir)) Directory.Delete(startMenuDir, true);
            }
            catch { }

            // Schedule install folder cleanup after uninstaller exits
            try
            {
                string dir = InstallDirectory;
                ProcessStartInfo psi = new ProcessStartInfo("cmd.exe", "/c ping 127.0.0.1 -n 2 >nul & rmdir /s /q \"" + dir + "\"");
                psi.WindowStyle = ProcessWindowStyle.Hidden;
                psi.CreateNoWindow = true;
                Process.Start(psi);
            }
            catch { }

            MessageBox.Show("Gravity Sound has been uninstalled.", "Gravity Sound", MessageBoxButtons.OK, MessageBoxIcon.Information);
        }

        private sealed class SetupForm : Form
        {
            private CheckBox _chkStartup;
            private CheckBox _chkDesktop;
            private CheckBox _chkLaunch;
            private Button _btnInstall;
            private Label _statusLabel;

            public SetupForm()
            {
                Text = "Gravity Sound Setup — LQUID8";
                FormBorderStyle = FormBorderStyle.FixedDialog;
                MaximizeBox = false;
                MinimizeBox = false;
                StartPosition = FormStartPosition.CenterScreen;
                ClientSize = new Size(460, 390);
                BackColor = Color.FromArgb(20, 22, 28);
                ForeColor = Color.FromArgb(242, 245, 250);
                Font = new Font("Segoe UI", 9f);

                try
                {
                    Icon = Icon.ExtractAssociatedIcon(Process.GetCurrentProcess().MainModule.FileName);
                }
                catch { }

                BuildUI();
            }

            protected override void OnHandleCreated(EventArgs e)
            {
                base.OnHandleCreated(e);
                try
                {
                    int dark = 1;
                    DwmSetWindowAttribute(Handle, 20, ref dark, sizeof(int));
                    int round = 2;
                    DwmSetWindowAttribute(Handle, 33, ref round, sizeof(int));
                }
                catch { }
            }

            private void BuildUI()
            {
                Panel header = new Panel();
                header.Dock = DockStyle.Top;
                header.Height = 112;
                header.BackColor = Color.FromArgb(28, 33, 44);

                Image logo = LoadEmbeddedLogo();
                if (logo != null)
                {
                    PictureBox pb = new PictureBox();
                    pb.Image = logo;
                    pb.SizeMode = PictureBoxSizeMode.Zoom;
                    pb.Size = new Size(76, 76);
                    pb.Location = new Point(22, 18);
                    pb.BackColor = Color.Transparent;
                    header.Controls.Add(pb);
                }

                Label title = new Label();
                title.Text = "Gravity Sound";
                title.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
                title.ForeColor = Color.White;
                title.AutoSize = true;
                title.Location = new Point(114, 24);
                header.Controls.Add(title);

                Label sub = new Label();
                sub.Text = "Version 1.0.0  •  Developed by LQUID8\r\nWindows 10 & 11 Per-App Volume & Drag-and-Drop Audio Router";
                sub.Font = new Font("Segoe UI", 8.5f);
                sub.ForeColor = Color.FromArgb(158, 174, 198);
                sub.Location = new Point(116, 56);
                sub.Size = new Size(330, 38);
                header.Controls.Add(sub);

                Controls.Add(header);

                int y = 128;
                Label pathLbl = new Label();
                pathLbl.Text = "Install folder: " + InstallDirectory;
                pathLbl.ForeColor = Color.FromArgb(154, 164, 182);
                pathLbl.Font = new Font("Segoe UI", 8f);
                pathLbl.AutoEllipsis = true;
                pathLbl.Location = new Point(24, y);
                pathLbl.Size = new Size(412, 18);
                Controls.Add(pathLbl);
                y += 28;

                _chkStartup = CreateOption("Start Gravity Sound automatically when Windows opens", true, 24, y);
                Controls.Add(_chkStartup);
                y += 30;

                _chkDesktop = CreateOption("Create a Desktop shortcut", true, 24, y);
                Controls.Add(_chkDesktop);
                y += 30;

                _chkLaunch = CreateOption("Launch Gravity Sound after installation", true, 24, y);
                Controls.Add(_chkLaunch);
                y += 38;

                _statusLabel = new Label();
                _statusLabel.Text = "Ready to install Gravity Sound.";
                _statusLabel.ForeColor = Color.FromArgb(56, 182, 255);
                _statusLabel.Font = new Font("Segoe UI", 8.5f, FontStyle.Bold);
                _statusLabel.Location = new Point(24, y);
                _statusLabel.Size = new Size(412, 20);
                Controls.Add(_statusLabel);

                Panel footer = new Panel();
                footer.Dock = DockStyle.Bottom;
                footer.Height = 56;
                footer.BackColor = Color.FromArgb(26, 30, 39);

                Button btnCancel = new Button();
                btnCancel.Text = "Cancel";
                btnCancel.FlatStyle = FlatStyle.Flat;
                btnCancel.FlatAppearance.BorderColor = Color.FromArgb(62, 70, 88);
                btnCancel.BackColor = Color.FromArgb(34, 39, 50);
                btnCancel.ForeColor = Color.White;
                btnCancel.Size = new Size(92, 32);
                btnCancel.Location = new Point(246, 12);
                btnCancel.Cursor = Cursors.Hand;
                btnCancel.Click += delegate { Close(); };
                footer.Controls.Add(btnCancel);

                _btnInstall = new Button();
                _btnInstall.Text = "Install";
                _btnInstall.FlatStyle = FlatStyle.Flat;
                _btnInstall.FlatAppearance.BorderSize = 0;
                _btnInstall.BackColor = Color.FromArgb(0, 128, 224);
                _btnInstall.ForeColor = Color.White;
                _btnInstall.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
                _btnInstall.Size = new Size(100, 32);
                _btnInstall.Location = new Point(346, 12);
                _btnInstall.Cursor = Cursors.Hand;
                _btnInstall.Click += OnInstallClicked;
                footer.Controls.Add(_btnInstall);

                Controls.Add(footer);
            }

            private CheckBox CreateOption(string text, bool isChecked, int x, int y)
            {
                CheckBox chk = new CheckBox();
                chk.Text = text;
                chk.Checked = isChecked;
                chk.AutoSize = true;
                chk.Location = new Point(x, y);
                chk.ForeColor = Color.FromArgb(236, 240, 248);
                return chk;
            }

            private void OnInstallClicked(object sender, EventArgs e)
            {
                _btnInstall.Enabled = false;
                _statusLabel.Text = "Installing Gravity Sound...";
                Application.DoEvents();

                try
                {
                    Install(_chkStartup.Checked, _chkDesktop.Checked, _chkLaunch.Checked);
                    _statusLabel.Text = "Installation complete!";
                    MessageBox.Show(
                        "Gravity Sound by LQUID8 has been installed!\n\nLook for the speaker icon in your taskbar system tray.",
                        "Installation Complete",
                        MessageBoxButtons.OK,
                        MessageBoxIcon.Information);
                    Close();
                }
                catch (Exception ex)
                {
                    _btnInstall.Enabled = true;
                    _statusLabel.Text = "Installation failed.";
                    MessageBox.Show("Installation failed:\n" + ex.Message, "Gravity Sound Setup", MessageBoxButtons.OK, MessageBoxIcon.Error);
                }
            }
        }
    }
}
