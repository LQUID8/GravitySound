using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GravitySound
{
    public sealed class SettingsAndAboutForm : Form
    {
        private readonly AudioEngine _engine;
        private readonly AppSettings _settings;
        private readonly Action _onSettingsChanged;
        private ThemePalette _palette;

        private TabControl _tabs;
        private CheckBox _chkStartup;
        private CheckBox _chkShowAllDevices;
        private CheckBox _chkPeakMeters;
        private CheckBox _chkLogVolume;
        private CheckBox _chkRememberRules;
        private CheckBox _chkMediaHover;
        private ComboBox _cmbTheme;
        private Label _statusNote;
        private PictureBox _aboutLogoBox;

        private CheckedListBox _devicesChecklist;
        private List<AudioDeviceInfo> _allDevices = new List<AudioDeviceInfo>();
        private ListBox _rulesList;

        private CheckBox _chkEnableSwitchHotkey;
        private TextBox _txtSwitchHotkey;
        private ComboBox _cmbPrimaryDevice;
        private ComboBox _cmbSecondaryDevice;
        private CheckBox _chkEnableMuteHotkey;
        private TextBox _txtMuteHotkey;

        private sealed class DeviceComboItem
        {
            public string Id;
            public string Name;

            public override string ToString()
            {
                return Name;
            }
        }

        public SettingsAndAboutForm(AudioEngine engine, AppSettings settings, Action onSettingsChanged, int initialTabIndex)
        {
            _engine = engine;
            _settings = settings;
            _onSettingsChanged = onSettingsChanged;
            _palette = GravityTheme.GetPalette(settings.Theme);

            Text = "Gravity Sound — Settings & About";
            Icon = GravityTheme.LoadApplicationIcon();
            FormBorderStyle = FormBorderStyle.FixedDialog;
            MaximizeBox = false;
            MinimizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(500, 480);
            Font = new Font("Segoe UI", 9f);
            BackColor = _palette.WindowBack;
            ForeColor = _palette.TextPrimary;

            BuildUI();

            if (initialTabIndex >= 0 && initialTabIndex < _tabs.TabPages.Count)
            {
                _tabs.SelectedIndex = initialTabIndex;
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            GravityTheme.ApplyWindowChrome(this, _palette.IsDark);
        }

        private void BuildUI()
        {
            _tabs = new TabControl();
            _tabs.Dock = DockStyle.Fill;
            _tabs.Padding = new Point(12, 6);

            TabPage generalPage = CreateTabPage("General");
            BuildGeneralTab(generalPage);

            TabPage devicesPage = CreateTabPage("Devices & Rules");
            BuildDevicesAndRulesTab(devicesPage);

            TabPage hotkeysPage = CreateTabPage("Hotkeys");
            BuildHotkeysTab(hotkeysPage);

            TabPage aboutPage = CreateTabPage("About");
            BuildAboutTab(aboutPage);

            _tabs.TabPages.Add(generalPage);
            _tabs.TabPages.Add(devicesPage);
            _tabs.TabPages.Add(hotkeysPage);
            _tabs.TabPages.Add(aboutPage);

            Panel footer = new Panel();
            footer.Dock = DockStyle.Bottom;
            footer.Height = 48;
            footer.BackColor = _palette.CardBack;
            footer.Padding = new Padding(14, 8, 14, 8);

            _statusNote = new Label();
            _statusNote.Text = string.Empty;
            _statusNote.ForeColor = _palette.Accent;
            _statusNote.Font = new Font("Segoe UI", 8.2f, FontStyle.Bold);
            _statusNote.Location = new Point(14, 15);
            _statusNote.Size = new Size(360, 18);
            footer.Controls.Add(_statusNote);

            Button closeBtn = new Button();
            closeBtn.Text = "Close";
            closeBtn.FlatStyle = FlatStyle.Flat;
            closeBtn.BackColor = _palette.Accent;
            closeBtn.ForeColor = Color.White;
            closeBtn.FlatAppearance.BorderSize = 0;
            closeBtn.Size = new Size(92, 30);
            closeBtn.Location = new Point(ClientSize.Width - 108, 9);
            closeBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            closeBtn.Cursor = Cursors.Hand;
            closeBtn.Click += delegate { Close(); };
            footer.Controls.Add(closeBtn);

            Controls.Add(_tabs);
            Controls.Add(footer);
        }

        private TabPage CreateTabPage(string title)
        {
            TabPage page = new TabPage(title);
            page.BackColor = _palette.WindowBack;
            page.ForeColor = _palette.TextPrimary;
            page.Padding = new Padding(16);
            return page;
        }

        private void BuildGeneralTab(TabPage page)
        {
            int y = 16;
            page.Controls.Add(CreateSectionHeader("Startup & Behavior", 16, y));
            y += 28;

            _chkStartup = CreateCheckBox("Start Gravity Sound automatically when Windows starts", _settings.StartWithWindows, 18, y);
            _chkStartup.CheckedChanged += delegate
            {
                bool ok = StartupManager.SetEnabled(_chkStartup.Checked, null);
                _settings.StartWithWindows = _chkStartup.Checked && ok;
                _settings.Save();
                UpdateStatus(_settings.StartWithWindows ? "Windows startup enabled." : "Windows startup disabled.");
            };
            page.Controls.Add(_chkStartup);
            y += 30;

            _chkShowAllDevices = CreateCheckBox("Show all visible output devices in flyout (for drag-and-drop)", _settings.ShowAllDevicesInFlyout, 18, y);
            _chkShowAllDevices.CheckedChanged += delegate
            {
                _settings.ShowAllDevicesInFlyout = _chkShowAllDevices.Checked;
                _settings.Save();
                NotifyChanged();
            };
            page.Controls.Add(_chkShowAllDevices);
            y += 30;

            _chkRememberRules = CreateCheckBox("Remember app output device when dragged or moved", _settings.RememberMovedAppOutputs, 18, y);
            _chkRememberRules.CheckedChanged += delegate
            {
                _settings.RememberMovedAppOutputs = _chkRememberRules.Checked;
                _settings.Save();
                UpdateStatus(_settings.RememberMovedAppOutputs ? "App routing rules enabled." : "App routing rules paused.");
            };
            page.Controls.Add(_chkRememberRules);
            y += 30;

            _chkPeakMeters = CreateCheckBox("Show smooth real-time audio meters under sliders", _settings.ShowPeakMeters, 18, y);
            _chkPeakMeters.CheckedChanged += delegate
            {
                _settings.ShowPeakMeters = _chkPeakMeters.Checked;
                _settings.Save();
                NotifyChanged();
            };
            page.Controls.Add(_chkPeakMeters);
            y += 30;

            _chkLogVolume = CreateCheckBox("Use logarithmic volume curve", _settings.UseLogarithmicVolume, 18, y);
            _chkLogVolume.CheckedChanged += delegate
            {
                _settings.UseLogarithmicVolume = _chkLogVolume.Checked;
                _settings.Save();
                NotifyChanged();
            };
            page.Controls.Add(_chkLogVolume);
            y += 30;

            _chkMediaHover = CreateCheckBox("Show mini media player when hovering over tray icon", _settings.EnableMediaHoverPopup, 18, y);
            _chkMediaHover.CheckedChanged += delegate
            {
                _settings.EnableMediaHoverPopup = _chkMediaHover.Checked;
                _settings.Save();
                UpdateStatus(_settings.EnableMediaHoverPopup ? "Tray media hover enabled." : "Tray media hover disabled.");
            };
            page.Controls.Add(_chkMediaHover);
            y += 36;

            Label lblTheme = new Label();
            lblTheme.Text = "Appearance theme:";
            lblTheme.AutoSize = true;
            lblTheme.Location = new Point(18, y + 3);
            lblTheme.ForeColor = _palette.TextPrimary;
            page.Controls.Add(lblTheme);

            _cmbTheme = new ComboBox();
            _cmbTheme.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbTheme.Items.AddRange(new object[] { "Auto (Match Windows)", "Dark", "Light" });
            _cmbTheme.SelectedIndex = (int)_settings.Theme;
            _cmbTheme.Location = new Point(148, y);
            _cmbTheme.Width = 185;
            _cmbTheme.SelectedIndexChanged += delegate
            {
                _settings.Theme = (ThemeMode)_cmbTheme.SelectedIndex;
                _settings.Save();
                NotifyChanged();
                UpdateStatus("Theme updated.");
            };
            page.Controls.Add(_cmbTheme);
        }

        private void BuildDevicesAndRulesTab(TabPage page)
        {
            _allDevices = _engine.GetPlaybackDevicesSnapshot();

            int y = 12;
            page.Controls.Add(CreateSectionHeader("Visible Output Devices (uncheck to hide unused outputs)", 14, y));
            y += 24;

            _devicesChecklist = new CheckedListBox();
            _devicesChecklist.CheckOnClick = true;
            _devicesChecklist.BackColor = _palette.CardBack;
            _devicesChecklist.ForeColor = _palette.TextPrimary;
            _devicesChecklist.BorderStyle = BorderStyle.FixedSingle;
            _devicesChecklist.Location = new Point(14, y);
            _devicesChecklist.Size = new Size(444, 130);

            for (int i = 0; i < _allDevices.Count; i++)
            {
                AudioDeviceInfo dev = _allDevices[i];
                bool isVisible = !_settings.IsDeviceHidden(dev.Id);
                _devicesChecklist.Items.Add(dev.FriendlyName, isVisible);
            }

            _devicesChecklist.ItemCheck += delegate(object s, ItemCheckEventArgs e)
            {
                if (e.Index >= 0 && e.Index < _allDevices.Count)
                {
                    bool willBeVisible = (e.NewValue == CheckState.Checked);
                    _settings.SetDeviceHidden(_allDevices[e.Index].Id, !willBeVisible);
                    _settings.Save();
                    BeginInvoke((Action)delegate
                    {
                        if (IsDisposed) return;
                        NotifyChanged();
                        UpdateStatus(willBeVisible ? "Output device shown." : "Output device hidden from flyout.");
                    });
                }
            };
            page.Controls.Add(_devicesChecklist);
            y += 144;

            page.Controls.Add(CreateSectionHeader("Remembered App Output Rules", 14, y));
            y += 24;

            _rulesList = new ListBox();
            _rulesList.BackColor = _palette.CardBack;
            _rulesList.ForeColor = _palette.TextPrimary;
            _rulesList.BorderStyle = BorderStyle.FixedSingle;
            _rulesList.Location = new Point(14, y);
            _rulesList.Size = new Size(444, 120);
            RefreshRulesList();
            page.Controls.Add(_rulesList);
            y += 128;

            Button btnRemoveRule = CreateActionButton("Remove Selected Rule", 14, y, 160);
            btnRemoveRule.Click += delegate
            {
                int idx = _rulesList.SelectedIndex;
                if (idx >= 0 && _settings.RoutingRules != null && idx < _settings.RoutingRules.Count)
                {
                    _settings.RoutingRules.RemoveAt(idx);
                    _settings.Save();
                    RefreshRulesList();
                    UpdateStatus("Routing rule removed.");
                }
            };
            page.Controls.Add(btnRemoveRule);

            Button btnClearRules = CreateActionButton("Clear All Rules", 184, y, 130);
            btnClearRules.Click += delegate
            {
                if (_settings.RoutingRules != null)
                {
                    _settings.RoutingRules.Clear();
                    _settings.Save();
                    RefreshRulesList();
                    UpdateStatus("All routing rules cleared.");
                }
            };
            page.Controls.Add(btnClearRules);
        }

        private void RefreshRulesList()
        {
            _rulesList.Items.Clear();
            if (_settings.RoutingRules == null || _settings.RoutingRules.Count == 0)
            {
                _rulesList.Items.Add("(No saved rules yet — drag an app onto an output device to create one)");
                return;
            }

            for (int i = 0; i < _settings.RoutingRules.Count; i++)
            {
                AppRoutingRule r = _settings.RoutingRules[i];
                _rulesList.Items.Add((r.AppName ?? r.AppKey) + "  ->  " + (r.TargetDeviceName ?? r.TargetDeviceId));
            }
        }

        private void BuildHotkeysTab(TabPage page)
        {
            int y = 14;
            page.Controls.Add(CreateSectionHeader("One-Key Output Switcher", 14, y));
            y += 26;

            _chkEnableSwitchHotkey = CreateCheckBox("Enable global hotkey to toggle between two outputs", _settings.EnableSwitchHotkey, 16, y);
            page.Controls.Add(_chkEnableSwitchHotkey);
            y += 28;

            Label lblHk1 = new Label { Text = "Switch hotkey:", AutoSize = true, Location = new Point(20, y + 4), ForeColor = _palette.TextPrimary };
            page.Controls.Add(lblHk1);

            _txtSwitchHotkey = CreateHotkeyInput(_settings.SwitchHotkeyText, 148, y, 190);
            page.Controls.Add(_txtSwitchHotkey);
            y += 34;

            Label lblP1 = new Label { Text = "Output A (Primary):", AutoSize = true, Location = new Point(20, y + 4), ForeColor = _palette.TextPrimary };
            page.Controls.Add(lblP1);
            _cmbPrimaryDevice = CreateDeviceSelector(148, y, 306, _settings.PrimaryOutputDeviceId);
            page.Controls.Add(_cmbPrimaryDevice);
            y += 32;

            Label lblP2 = new Label { Text = "Output B (Secondary):", AutoSize = true, Location = new Point(20, y + 4), ForeColor = _palette.TextPrimary };
            page.Controls.Add(lblP2);
            _cmbSecondaryDevice = CreateDeviceSelector(148, y, 306, _settings.SecondaryOutputDeviceId);
            page.Controls.Add(_cmbSecondaryDevice);
            y += 44;

            page.Controls.Add(CreateSectionHeader("Mute Hotkey", 14, y));
            y += 26;

            _chkEnableMuteHotkey = CreateCheckBox("Enable global hotkey to mute / unmute default output", _settings.EnableMuteHotkey, 16, y);
            page.Controls.Add(_chkEnableMuteHotkey);
            y += 28;

            Label lblHk2 = new Label { Text = "Mute hotkey:", AutoSize = true, Location = new Point(20, y + 4), ForeColor = _palette.TextPrimary };
            page.Controls.Add(lblHk2);

            _txtMuteHotkey = CreateHotkeyInput(_settings.MuteHotkeyText, 148, y, 190);
            page.Controls.Add(_txtMuteHotkey);
            y += 42;

            Button btnApplyHotkeys = CreateActionButton("Apply Hotkeys", 16, y, 140);
            btnApplyHotkeys.Click += delegate
            {
                _settings.EnableSwitchHotkey = _chkEnableSwitchHotkey.Checked;
                _settings.SwitchHotkeyText = _txtSwitchHotkey.Text.Trim();
                DeviceComboItem p1 = _cmbPrimaryDevice.SelectedItem as DeviceComboItem;
                DeviceComboItem p2 = _cmbSecondaryDevice.SelectedItem as DeviceComboItem;
                _settings.PrimaryOutputDeviceId = p1 != null ? p1.Id : string.Empty;
                _settings.SecondaryOutputDeviceId = p2 != null ? p2.Id : string.Empty;

                _settings.EnableMuteHotkey = _chkEnableMuteHotkey.Checked;
                _settings.MuteHotkeyText = _txtMuteHotkey.Text.Trim();
                _settings.Save();
                NotifyChanged();
                UpdateStatus("Hotkeys saved and registered.");
            };
            page.Controls.Add(btnApplyHotkeys);

            Label lblTip = new Label();
            lblTip.Text = "Click a hotkey box and press a key combo (e.g. Ctrl+Alt+S). Leave Output A/B on Auto to cycle all visible outputs.";
            lblTip.ForeColor = _palette.TextSecondary;
            lblTip.Font = new Font("Segoe UI", 8f);
            lblTip.Location = new Point(16, y + 36);
            lblTip.Size = new Size(440, 32);
            page.Controls.Add(lblTip);
        }

        private TextBox CreateHotkeyInput(string initialText, int x, int y, int width)
        {
            TextBox tb = new TextBox();
            tb.Text = initialText ?? string.Empty;
            tb.ReadOnly = true;
            tb.BackColor = _palette.CardBack;
            tb.ForeColor = _palette.TextPrimary;
            tb.Location = new Point(x, y);
            tb.Width = width;
            tb.KeyDown += delegate(object s, KeyEventArgs e)
            {
                e.SuppressKeyPress = true;
                string formatted = HotkeyParser.Format(e);
                if (!string.IsNullOrEmpty(formatted))
                {
                    tb.Text = formatted;
                }
            };
            return tb;
        }

        private ComboBox CreateDeviceSelector(int x, int y, int width, string selectedId)
        {
            ComboBox cmb = new ComboBox();
            cmb.DropDownStyle = ComboBoxStyle.DropDownList;
            cmb.Location = new Point(x, y);
            cmb.Width = width;

            cmb.Items.Add(new DeviceComboItem { Id = string.Empty, Name = "(Auto — Cycle Visible Outputs)" });
            int selectedIdx = 0;
            for (int i = 0; i < _allDevices.Count; i++)
            {
                AudioDeviceInfo dev = _allDevices[i];
                cmb.Items.Add(new DeviceComboItem { Id = dev.Id, Name = dev.FriendlyName });
                if (!string.IsNullOrEmpty(selectedId) && string.Equals(dev.Id, selectedId, StringComparison.OrdinalIgnoreCase))
                {
                    selectedIdx = i + 1;
                }
            }
            cmb.SelectedIndex = selectedIdx;
            return cmb;
        }

        private void BuildAboutTab(TabPage page)
        {
            _aboutLogoBox = new PictureBox();
            _aboutLogoBox.Image = GravityTheme.LoadEmbeddedBrandLogo();
            _aboutLogoBox.SizeMode = PictureBoxSizeMode.Zoom;
            _aboutLogoBox.Size = new Size(104, 104);
            _aboutLogoBox.Location = new Point((450 - 104) / 2, 16);
            _aboutLogoBox.BackColor = Color.Transparent;
            page.Controls.Add(_aboutLogoBox);

            Label appTitle = new Label();
            appTitle.Text = "Gravity Sound";
            appTitle.Font = new Font("Segoe UI", 16f, FontStyle.Bold);
            appTitle.ForeColor = _palette.TextPrimary;
            appTitle.TextAlign = ContentAlignment.MiddleCenter;
            appTitle.Location = new Point(16, 128);
            appTitle.Size = new Size(430, 32);
            page.Controls.Add(appTitle);

            Label versionLabel = new Label();
            versionLabel.Text = "Version 1.0.0  •  Windows 10 & Windows 11";
            versionLabel.Font = new Font("Segoe UI", 9f);
            versionLabel.ForeColor = _palette.TextSecondary;
            versionLabel.TextAlign = ContentAlignment.MiddleCenter;
            versionLabel.Location = new Point(16, 160);
            versionLabel.Size = new Size(430, 20);
            page.Controls.Add(versionLabel);

            Panel devStamp = new Panel();
            devStamp.BackColor = _palette.CardBack;
            devStamp.Location = new Point(86, 192);
            devStamp.Size = new Size(290, 52);

            Label devTitle = new Label();
            devTitle.Text = "DEVELOPED BY";
            devTitle.Font = new Font("Segoe UI", 7.5f, FontStyle.Bold);
            devTitle.ForeColor = _palette.TextSecondary;
            devTitle.TextAlign = ContentAlignment.MiddleCenter;
            devTitle.Location = new Point(0, 6);
            devTitle.Size = new Size(290, 14);
            devStamp.Controls.Add(devTitle);

            Label devName = new Label();
            devName.Text = "LQUID8";
            devName.Font = new Font("Segoe UI", 14f, FontStyle.Bold);
            devName.ForeColor = _palette.Accent;
            devName.TextAlign = ContentAlignment.MiddleCenter;
            devName.Location = new Point(0, 20);
            devName.Size = new Size(290, 26);
            devStamp.Controls.Add(devName);
            page.Controls.Add(devStamp);

            Label desc = new Label();
            desc.Text =
                "Lightweight per-application volume control and instant drag-and-drop audio output routing for Windows.\r\n\r\n" +
                "• Drag any app directly onto another output source to route it\r\n" +
                "• Scroll the mouse wheel over any app or output row to adjust volume\r\n" +
                "• Click any output device name to switch your default playback device\r\n" +
                "• Runs quietly in the background with minimal memory usage";
            desc.Font = new Font("Segoe UI", 8.6f);
            desc.ForeColor = _palette.TextSecondary;
            desc.Location = new Point(28, 258);
            desc.Size = new Size(412, 118);
            page.Controls.Add(desc);
        }

        private Label CreateSectionHeader(string text, int x, int y)
        {
            Label lbl = new Label();
            lbl.Text = text;
            lbl.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            lbl.ForeColor = _palette.Accent;
            lbl.AutoSize = true;
            lbl.Location = new Point(x, y);
            return lbl;
        }

        private CheckBox CreateCheckBox(string text, bool isChecked, int x, int y)
        {
            CheckBox chk = new CheckBox();
            chk.Text = text;
            chk.Checked = isChecked;
            chk.AutoSize = true;
            chk.Location = new Point(x, y);
            chk.ForeColor = _palette.TextPrimary;
            return chk;
        }

        private Button CreateActionButton(string text, int x, int y, int width)
        {
            Button btn = new Button();
            btn.Text = text;
            btn.FlatStyle = FlatStyle.Flat;
            btn.BackColor = _palette.CardBack;
            btn.ForeColor = _palette.TextPrimary;
            btn.FlatAppearance.BorderColor = _palette.BorderColor;
            btn.FlatAppearance.BorderSize = 1;
            btn.Size = new Size(width, 28);
            btn.Location = new Point(x, y);
            btn.Cursor = Cursors.Hand;
            return btn;
        }

        private void UpdateStatus(string msg)
        {
            if (_statusNote != null)
            {
                _statusNote.Text = msg;
            }
        }

        private void NotifyChanged()
        {
            if (_onSettingsChanged != null)
            {
                _onSettingsChanged();
            }
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _aboutLogoBox != null && _aboutLogoBox.Image != null)
            {
                _aboutLogoBox.Image.Dispose();
                _aboutLogoBox.Image = null;
            }
            base.Dispose(disposing);
        }
    }
}
