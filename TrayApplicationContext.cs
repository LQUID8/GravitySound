using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace GravitySound
{
    public sealed class TrayApplicationContext : ApplicationContext
    {
        private const int HOTKEY_SWITCH_OUTPUT = 1;
        private const int HOTKEY_MUTE_DEFAULT = 2;

        private readonly AudioEngine _engine;
        private readonly AppSettings _settings;
        private readonly NotifyIcon _trayIcon;
        private readonly ContextMenuStrip _trayMenu;
        private readonly FlyoutForm _flyout;
        private readonly MediaPopupForm _mediaPopup;
        private readonly Timer _traySyncTimer;
        private readonly Timer _hoverOpenTimer;
        private readonly Timer _hoverLeaveTimer;
        private readonly MessageWindow _ipcWindow;
        private readonly Dictionary<string, DateTime> _ruleCooldowns = new Dictionary<string, DateTime>(StringComparer.OrdinalIgnoreCase);

        private Point _lastTrayHoverPoint;
        private int _hoverOutsideTicks;

        private SettingsAndAboutForm _settingsForm;
        private Icon _currentTrayIcon;
        private Font _boldMenuFont;
        private int _lastTrayIconBucket = -999;
        private bool _lastLightTaskbar;
        private bool _exiting;
        private int _ruleTickCounter;

        private sealed class MessageWindow : NativeWindow
        {
            private readonly uint _showMessage;
            private readonly Action _onShow;
            private readonly Action<int> _onHotkey;

            public MessageWindow(uint showMessage, Action onShow, Action<int> onHotkey)
            {
                _showMessage = showMessage;
                _onShow = onShow;
                _onHotkey = onHotkey;
                CreateParams cp = new CreateParams();
                cp.Caption = "GravitySound_IPC_Host";
                CreateHandle(cp);
            }

            protected override void WndProc(ref Message m)
            {
                if (_showMessage != 0 && (uint)m.Msg == _showMessage)
                {
                    if (_onShow != null) _onShow();
                    return;
                }
                if (m.Msg == NativeMethods.WM_HOTKEY)
                {
                    if (_onHotkey != null) _onHotkey(m.WParam.ToInt32());
                    return;
                }
                base.WndProc(ref m);
            }
        }

        public TrayApplicationContext(uint showMessageId, bool startMinimized)
        {
            _settings = AppSettings.Load();
            _engine = new AudioEngine();
            _engine.UseLogarithmicVolume = _settings.UseLogarithmicVolume;

            _flyout = new FlyoutForm(_engine, _settings, delegate { OpenSettings(0); }, delegate { OpenSettings(3); });
            _mediaPopup = new MediaPopupForm(_engine, _settings);

            _trayMenu = new ContextMenuStrip();
            _trayMenu.Opening += OnTrayMenuOpening;

            _trayIcon = new NotifyIcon();
            _trayIcon.Text = "Gravity Sound";
            _trayIcon.ContextMenuStrip = _trayMenu;
            _trayIcon.MouseUp += OnTrayIconMouseUp;
            _trayIcon.MouseMove += OnTrayIconMouseMove;
            _trayIcon.Visible = true;

            _hoverOpenTimer = new Timer();
            _hoverOpenTimer.Interval = 220;
            _hoverOpenTimer.Tick += OnHoverOpenTick;

            _hoverLeaveTimer = new Timer();
            _hoverLeaveTimer.Interval = 150;
            _hoverLeaveTimer.Tick += OnHoverLeaveTick;

            UpdateTraySpeakerIcon(true);

            _engine.AudioTopologyChanged += delegate
            {
                try
                {
                    if (_flyout.IsHandleCreated && !_flyout.IsDisposed)
                    {
                        _flyout.BeginInvoke((Action)delegate
                        {
                            UpdateTraySpeakerIcon(false);
                            ApplySavedRoutingRules();
                        });
                    }
                }
                catch
                {
                }
            };

            // Low-overhead 2s tray icon sync + periodic auto-routing rule check
            _traySyncTimer = new Timer();
            _traySyncTimer.Interval = 2000;
            _traySyncTimer.Tick += delegate
            {
                if (_exiting) return;
                UpdateTraySpeakerIcon(false);
                _ruleTickCounter++;
                if ((_ruleTickCounter & 1) == 0)
                {
                    ApplySavedRoutingRules();
                }
            };
            _traySyncTimer.Start();

            _ipcWindow = new MessageWindow(
                showMessageId,
                delegate { ShowFlyout(); },
                OnHotkeyPressed);

            RegisterConfiguredHotkeys();

            if (!startMinimized)
            {
                Timer initialShow = new Timer();
                initialShow.Interval = 180;
                initialShow.Tick += delegate
                {
                    initialShow.Stop();
                    initialShow.Dispose();
                    ShowFlyout();
                };
                initialShow.Start();
            }
        }

        private void RegisterConfiguredHotkeys()
        {
            if (_ipcWindow == null || _ipcWindow.Handle == IntPtr.Zero) return;

            NativeMethods.UnregisterHotKey(_ipcWindow.Handle, HOTKEY_SWITCH_OUTPUT);
            NativeMethods.UnregisterHotKey(_ipcWindow.Handle, HOTKEY_MUTE_DEFAULT);

            if (_settings.EnableSwitchHotkey)
            {
                uint mods, vk;
                if (HotkeyParser.TryParse(_settings.SwitchHotkeyText, out mods, out vk))
                {
                    NativeMethods.RegisterHotKey(_ipcWindow.Handle, HOTKEY_SWITCH_OUTPUT, mods | NativeMethods.MOD_NOREPEAT, vk);
                }
            }

            if (_settings.EnableMuteHotkey)
            {
                uint mods, vk;
                if (HotkeyParser.TryParse(_settings.MuteHotkeyText, out mods, out vk))
                {
                    NativeMethods.RegisterHotKey(_ipcWindow.Handle, HOTKEY_MUTE_DEFAULT, mods | NativeMethods.MOD_NOREPEAT, vk);
                }
            }
        }

        private void OnHotkeyPressed(int hotkeyId)
        {
            if (_exiting) return;
            if (hotkeyId == HOTKEY_SWITCH_OUTPUT)
            {
                TogglePrimarySecondaryOutput();
            }
            else if (hotkeyId == HOTKEY_MUTE_DEFAULT)
            {
                _engine.ToggleDefaultMute();
                UpdateTraySpeakerIcon(true);
            }
        }

        private void TogglePrimarySecondaryOutput()
        {
            List<AudioDeviceInfo> devices = _engine.GetPlaybackDevicesSnapshot();
            if (devices.Count == 0) return;

            string currentDefaultId = string.Empty;
            for (int i = 0; i < devices.Count; i++)
            {
                if (devices[i].IsDefault)
                {
                    currentDefaultId = devices[i].Id;
                    break;
                }
            }

            string primary = _settings.PrimaryOutputDeviceId;
            string secondary = _settings.SecondaryOutputDeviceId;

            // If user hasn't picked specific favorites yet, cycle through visible devices
            if (string.IsNullOrEmpty(primary) || string.IsNullOrEmpty(secondary))
            {
                List<AudioDeviceInfo> visible = new List<AudioDeviceInfo>();
                for (int i = 0; i < devices.Count; i++)
                {
                    if (!_settings.IsDeviceHidden(devices[i].Id)) visible.Add(devices[i]);
                }
                if (visible.Count < 2) visible = devices;
                if (visible.Count >= 2)
                {
                    int idx = 0;
                    for (int i = 0; i < visible.Count; i++)
                    {
                        if (string.Equals(visible[i].Id, currentDefaultId, StringComparison.OrdinalIgnoreCase))
                        {
                            idx = (i + 1) % visible.Count;
                            break;
                        }
                    }
                    _engine.SetDefaultDevice(visible[idx].Id);
                    UpdateTraySpeakerIcon(true);
                }
                return;
            }

            string nextId = string.Equals(currentDefaultId, primary, StringComparison.OrdinalIgnoreCase)
                ? secondary
                : primary;

            _engine.SetDefaultDevice(nextId);
            UpdateTraySpeakerIcon(true);
        }

        private void ApplySavedRoutingRules()
        {
            if (!_settings.RememberMovedAppOutputs || _settings.RoutingRules == null || _settings.RoutingRules.Count == 0)
            {
                return;
            }

            List<AudioDeviceInfo> devices = _engine.GetPlaybackDevicesSnapshot();
            if (devices.Count < 2) return;

            HashSet<string> activeDeviceIds = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i < devices.Count; i++)
            {
                activeDeviceIds.Add(devices[i].Id);
            }

            DateTime now = DateTime.UtcNow;
            for (int i = 0; i < devices.Count; i++)
            {
                AudioDeviceInfo dev = devices[i];
                for (int j = 0; j < dev.Sessions.Count; j++)
                {
                    AppSessionInfo sess = dev.Sessions[j];
                    if (sess.IsSystemSounds) continue;

                    AppRoutingRule rule = _settings.FindRuleForApp(sess.GroupKey);
                    if (rule == null || string.IsNullOrEmpty(rule.TargetDeviceId)) continue;
                    if (!activeDeviceIds.Contains(rule.TargetDeviceId)) continue;
                    if (string.Equals(dev.Id, rule.TargetDeviceId, StringComparison.OrdinalIgnoreCase)) continue;

                    DateTime lastAttempt;
                    if (_ruleCooldowns.TryGetValue(sess.GroupKey, out lastAttempt) && (now - lastAttempt).TotalSeconds < 12)
                    {
                        continue;
                    }

                    _ruleCooldowns[sess.GroupKey] = now;
                    _engine.MoveAppToDevice(sess, rule.TargetDeviceId);
                }
            }
        }

        private void OnTrayIconMouseUp(object sender, MouseEventArgs e)
        {
            if (e.Button == MouseButtons.Left)
            {
                if (_flyout.Visible)
                {
                    _flyout.HideFlyout();
                }
                else if ((DateTime.UtcNow - _flyout.LastHideTimeUtc).TotalMilliseconds > 220)
                {
                    ShowFlyout();
                }
            }
            else if (e.Button == MouseButtons.Middle)
            {
                _engine.ToggleDefaultMute();
                UpdateTraySpeakerIcon(true);
            }
        }

        private void OnTrayIconMouseMove(object sender, MouseEventArgs e)
        {
            if (_exiting || !_settings.EnableMediaHoverPopup || _flyout.Visible) return;
            _lastTrayHoverPoint = Cursor.Position;
            _hoverOutsideTicks = 0;
            if (!_mediaPopup.Visible && !_hoverOpenTimer.Enabled)
            {
                _hoverOpenTimer.Start();
            }
        }

        private void OnHoverOpenTick(object sender, EventArgs e)
        {
            _hoverOpenTimer.Stop();
            if (_exiting || !_settings.EnableMediaHoverPopup || _flyout.Visible) return;

            Point now = Cursor.Position;
            if (Math.Abs(now.X - _lastTrayHoverPoint.X) <= 26 && Math.Abs(now.Y - _lastTrayHoverPoint.Y) <= 26)
            {
                _mediaPopup.ShowNearCursor(_lastTrayHoverPoint);
                _hoverOutsideTicks = 0;
                _hoverLeaveTimer.Start();
            }
        }

        private void OnHoverLeaveTick(object sender, EventArgs e)
        {
            if (_exiting || !_mediaPopup.Visible || _flyout.Visible)
            {
                _hoverLeaveTimer.Stop();
                if (_mediaPopup.Visible) _mediaPopup.Hide();
                return;
            }

            Point cur = Cursor.Position;
            Rectangle popupRect = _mediaPopup.Bounds;
            popupRect.Inflate(10, 10);
            bool nearTray = Math.Abs(cur.X - _lastTrayHoverPoint.X) <= 28 && Math.Abs(cur.Y - _lastTrayHoverPoint.Y) <= 28;

            if (popupRect.Contains(cur) || nearTray)
            {
                _hoverOutsideTicks = 0;
            }
            else
            {
                _hoverOutsideTicks++;
                if (_hoverOutsideTicks >= 2)
                {
                    _hoverLeaveTimer.Stop();
                    _mediaPopup.Hide();
                }
            }
        }

        private void ShowFlyout()
        {
            if (_exiting || _flyout == null || _flyout.IsDisposed) return;
            _hoverOpenTimer.Stop();
            _hoverLeaveTimer.Stop();
            if (_mediaPopup != null && _mediaPopup.Visible)
            {
                _mediaPopup.Hide();
            }
            _flyout.ShowFlyoutNearTaskbar();
            UpdateTraySpeakerIcon(false);
        }

        private void OnTrayMenuOpening(object sender, System.ComponentModel.CancelEventArgs e)
        {
            while (_trayMenu.Items.Count > 0)
            {
                ToolStripItem old = _trayMenu.Items[0];
                _trayMenu.Items.RemoveAt(0);
                old.Dispose();
            }

            if (_boldMenuFont == null)
            {
                _boldMenuFont = new Font(_trayMenu.Font, FontStyle.Bold);
            }

            ToolStripMenuItem openItem = new ToolStripMenuItem("Open Gravity Sound");
            openItem.Font = _boldMenuFont;
            openItem.Click += delegate { ShowFlyout(); };
            _trayMenu.Items.Add(openItem);

            _trayMenu.Items.Add(new ToolStripSeparator());

            List<AudioDeviceInfo> devices = _engine.GetPlaybackDevicesSnapshot();
            if (devices.Count > 0)
            {
                ToolStripMenuItem header = new ToolStripMenuItem("Default Output Source");
                header.Enabled = false;
                _trayMenu.Items.Add(header);

                for (int i = 0; i < devices.Count; i++)
                {
                    AudioDeviceInfo dev = devices[i];
                    if (_settings.IsDeviceHidden(dev.Id)) continue;
                    ToolStripMenuItem devItem = new ToolStripMenuItem(dev.FriendlyName);
                    devItem.Checked = dev.IsDefault;
                    string devId = dev.Id;
                    devItem.Click += delegate
                    {
                        _engine.SetDefaultDevice(devId);
                        UpdateTraySpeakerIcon(true);
                    };
                    _trayMenu.Items.Add(devItem);
                }

                _trayMenu.Items.Add(new ToolStripSeparator());
            }

            ToolStripMenuItem muteItem = new ToolStripMenuItem("Mute / Unmute Default Output");
            muteItem.Click += delegate
            {
                _engine.ToggleDefaultMute();
                UpdateTraySpeakerIcon(true);
            };
            _trayMenu.Items.Add(muteItem);

            _trayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem settingsItem = new ToolStripMenuItem("Settings...");
            settingsItem.Click += delegate { OpenSettings(0); };
            _trayMenu.Items.Add(settingsItem);

            ToolStripMenuItem aboutItem = new ToolStripMenuItem("About Gravity Sound (LQUID8)");
            aboutItem.Click += delegate { OpenSettings(3); };
            _trayMenu.Items.Add(aboutItem);

            _trayMenu.Items.Add(new ToolStripSeparator());

            ToolStripMenuItem exitItem = new ToolStripMenuItem("Exit Gravity Sound");
            exitItem.Click += delegate { ExitThread(); };
            _trayMenu.Items.Add(exitItem);
        }

        private void OpenSettings(int tabIndex)
        {
            if (_settingsForm != null && !_settingsForm.IsDisposed)
            {
                _settingsForm.Close();
                _settingsForm.Dispose();
            }

            _settingsForm = new SettingsAndAboutForm(_engine, _settings, delegate
            {
                _engine.UseLogarithmicVolume = _settings.UseLogarithmicVolume;
                RegisterConfiguredHotkeys();
                _flyout.ApplyTheme();
                UpdateTraySpeakerIcon(true);
            }, tabIndex);
            _settingsForm.Show();
            _settingsForm.BringToFront();
        }

        private void UpdateTraySpeakerIcon(bool force)
        {
            try
            {
                AudioDeviceInfo def = _engine.GetDefaultDeviceSummary();
                float vol = def != null ? def.Volume : 0f;
                bool muted = def != null ? def.IsMuted : true;
                bool lightTaskbar = GravityTheme.SystemUsesLightTheme();

                int pct = (int)Math.Round(vol * 100f);
                string devName = def != null && !string.IsNullOrEmpty(def.ShortName) ? def.ShortName : "No Output";
                string tip = "Gravity Sound: " + (muted ? "Muted" : pct.ToString() + "%") + " (" + devName + ")";
                if (tip.Length > 63) tip = tip.Substring(0, 63);
                _trayIcon.Text = tip;

                int bucket = muted ? -1 : (vol <= 0.01f ? 0 : (vol < 0.35f ? 1 : (vol < 0.70f ? 2 : 3)));
                if (!force && bucket == _lastTrayIconBucket && lightTaskbar == _lastLightTaskbar)
                {
                    return;
                }

                _lastTrayIconBucket = bucket;
                _lastLightTaskbar = lightTaskbar;

                Icon nextIcon = GravityTheme.CreateTrayIcon(vol, muted, lightTaskbar);
                Icon prev = _currentTrayIcon;
                _currentTrayIcon = nextIcon;
                _trayIcon.Icon = nextIcon;
                if (prev != null)
                {
                    prev.Dispose();
                }
            }
            catch
            {
            }
        }

        protected override void ExitThreadCore()
        {
            _exiting = true;
            try
            {
                if (_ipcWindow != null && _ipcWindow.Handle != IntPtr.Zero)
                {
                    NativeMethods.UnregisterHotKey(_ipcWindow.Handle, HOTKEY_SWITCH_OUTPUT);
                    NativeMethods.UnregisterHotKey(_ipcWindow.Handle, HOTKEY_MUTE_DEFAULT);
                    _ipcWindow.DestroyHandle();
                }
                if (_traySyncTimer != null)
                {
                    _traySyncTimer.Stop();
                    _traySyncTimer.Dispose();
                }
                if (_hoverOpenTimer != null)
                {
                    _hoverOpenTimer.Stop();
                    _hoverOpenTimer.Dispose();
                }
                if (_hoverLeaveTimer != null)
                {
                    _hoverLeaveTimer.Stop();
                    _hoverLeaveTimer.Dispose();
                }
                if (_mediaPopup != null && !_mediaPopup.IsDisposed)
                {
                    _mediaPopup.Close();
                    _mediaPopup.Dispose();
                }
                if (_trayIcon != null)
                {
                    _trayIcon.Visible = false;
                    _trayIcon.Dispose();
                }
                if (_currentTrayIcon != null)
                {
                    _currentTrayIcon.Dispose();
                }
                if (_boldMenuFont != null)
                {
                    _boldMenuFont.Dispose();
                    _boldMenuFont = null;
                }
                if (_flyout != null && !_flyout.IsDisposed)
                {
                    _flyout.Close();
                    _flyout.Dispose();
                }
                if (_settingsForm != null && !_settingsForm.IsDisposed)
                {
                    _settingsForm.Close();
                    _settingsForm.Dispose();
                }
                if (_engine != null)
                {
                    _engine.Dispose();
                }
            }
            catch
            {
            }

            base.ExitThreadCore();
        }
    }
}
