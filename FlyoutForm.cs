using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Text;
using System.Windows.Forms;

namespace GravitySound
{
    public sealed class FlyoutForm : Form
    {
        private readonly AudioEngine _engine;
        private readonly AppSettings _settings;
        private readonly Action _openSettingsAction;
        private readonly Action _openAboutAction;

        private ThemePalette _palette;
        private Panel _scrollHost;
        private FlowLayoutPanel _devicesContainer;
        private Label _toastLabel;
        private ToolTip _toolTip;
        private Timer _pollTimer;
        private Timer _peakPollTimer;
        private Timer _animTimer;
        private Timer _toastTimer;

        private bool _showAllDevices;
        private List<AudioDeviceInfo> _devices = new List<AudioDeviceInfo>();
        private string _lastStructureSignature = string.Empty;

        private readonly Dictionary<string, DeviceCardRefs> _deviceCards = new Dictionary<string, DeviceCardRefs>(StringComparer.OrdinalIgnoreCase);

        // Smooth pointer-driven drag-and-drop state
        private bool _dragCandidateActive;
        private bool _isDraggingApp;
        private bool _contextMenuOpen;
        private Control _dragCaptureControl;
        private Point _dragStartScreen;
        private AppSessionInfo _dragApp;
        private string _hoveredDropDeviceId;
        private DragOverlayForm _dragOverlay;
        private DateTime _lastHideTimeUtc = DateTime.MinValue;

        private readonly Font _fontDeviceName = new Font("Segoe UI", 9f, FontStyle.Regular);
        private readonly Font _fontChevron = new Font("Segoe UI", 9.5f, FontStyle.Bold);
        private readonly Font _fontMute = new Font("Segoe UI Emoji", 10.5f);
        private readonly Font _fontMasterNum = new Font("Segoe UI", 10.5f, FontStyle.Regular);
        private readonly Font _fontAppNum = new Font("Segoe UI", 9.5f, FontStyle.Regular);
        private readonly Font _fontToast = new Font("Segoe UI", 8.2f, FontStyle.Bold);

        private sealed class DeviceCardRefs
        {
            public string DeviceId;
            public string FriendlyName;
            public string ShortName;
            public Panel CardPanel;
            public VolumeSliderControl MasterSlider;
            public Label VolumeNumberLabel;
            public Button MuteButton;
            public Dictionary<string, AppRowRefs> AppRows = new Dictionary<string, AppRowRefs>(StringComparer.OrdinalIgnoreCase);
        }

        private sealed class AppRowRefs
        {
            public AppSessionInfo Session;
            public Panel RowPanel;
            public VolumeSliderControl Slider;
            public Label NumberLabel;
            public PictureBox IconBox;
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_COMPOSITED;
                return cp;
            }
        }

        public DateTime LastHideTimeUtc
        {
            get { return _lastHideTimeUtc; }
        }

        public FlyoutForm(AudioEngine engine, AppSettings settings, Action openSettingsAction, Action openAboutAction)
        {
            _engine = engine;
            _settings = settings;
            _openSettingsAction = openSettingsAction;
            _openAboutAction = openAboutAction;
            _showAllDevices = settings.ShowAllDevicesInFlyout;
            _palette = GravityTheme.GetPalette(settings.Theme);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            KeyPreview = true;
            Width = 344;
            Height = 320;
            Padding = new Padding(1);
            BackColor = _palette.WindowBack;

            _toolTip = new ToolTip();
            _toolTip.InitialDelay = 250;
            _toolTip.ReshowDelay = 100;

            BuildChrome();

            _pollTimer = new Timer();
            _pollTimer.Interval = 350;
            _pollTimer.Tick += OnPollTick;

            _peakPollTimer = new Timer();
            _peakPollTimer.Interval = 33;
            _peakPollTimer.Tick += OnPeakPollTick;

            _animTimer = new Timer();
            _animTimer.Interval = 16;
            _animTimer.Tick += OnAnimTick;

            _toastTimer = new Timer();
            _toastTimer.Interval = 2000;
            _toastTimer.Tick += delegate
            {
                _toastTimer.Stop();
                _toastLabel.Visible = false;
            };

            _dragOverlay = new DragOverlayForm(_palette);
        }

        private void BuildChrome()
        {
            _toastLabel = new Label();
            _toastLabel.Dock = DockStyle.None;
            _toastLabel.Height = 26;
            _toastLabel.Width = Width - 24;
            _toastLabel.TextAlign = ContentAlignment.MiddleCenter;
            _toastLabel.Font = _fontToast;
            _toastLabel.Visible = false;

            _scrollHost = new Panel();
            _scrollHost.Dock = DockStyle.Fill;
            _scrollHost.AutoScroll = false;
            _scrollHost.Padding = new Padding(0);

            _devicesContainer = new FlowLayoutPanel();
            _devicesContainer.FlowDirection = FlowDirection.TopDown;
            _devicesContainer.WrapContents = false;
            _devicesContainer.AutoSize = true;
            _devicesContainer.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            _devicesContainer.Location = new Point(0, 0);
            _devicesContainer.Width = Width - 2;

            _scrollHost.Controls.Add(_devicesContainer);

            Controls.Add(_scrollHost);
            Controls.Add(_toastLabel);
            _toastLabel.BringToFront();

            ApplyTheme();
        }

        public void ApplyTheme()
        {
            _palette = GravityTheme.GetPalette(_settings.Theme);
            BackColor = _palette.WindowBack;
            _scrollHost.BackColor = _palette.WindowBack;
            _devicesContainer.BackColor = _palette.WindowBack;

            _toastLabel.BackColor = _palette.ToastBack;
            _toastLabel.ForeColor = _palette.Accent;

            if (IsHandleCreated)
            {
                GravityTheme.ApplyWindowChrome(this, _palette.IsDark);
            }

            _lastStructureSignature = string.Empty;
            if (Visible)
            {
                RefreshDevices(true);
            }
            Invalidate();
        }

        public void ShowFlyoutNearTaskbar()
        {
            ApplyTheme();
            RefreshDevices(true);
            PositionNearTaskbar();

            Show();
            NativeMethods.SetForegroundWindow(Handle);
            Activate();
            _pollTimer.Start();
            _peakPollTimer.Start();
            _animTimer.Start();
        }

        public void HideFlyout()
        {
            CancelAppDrag();
            _animTimer.Stop();
            _peakPollTimer.Stop();
            _pollTimer.Stop();
            _lastHideTimeUtc = DateTime.UtcNow;
            Hide();
        }

        private void PositionNearTaskbar()
        {
            Point anchor = Cursor.Position;
            Screen screen = Screen.FromPoint(anchor);
            Rectangle work = screen.WorkingArea;
            Rectangle bounds = screen.Bounds;
            int margin = 10;

            int contentHeight = _devicesContainer.Height + 4;
            int maxH = (int)(work.Height * 0.88);
            int targetH = Math.Max(120, Math.Min(maxH, contentHeight));
            if (Height != targetH)
            {
                Height = targetH;
            }

            int innerW = Width - 2;
            if (_devicesContainer.Width != innerW)
            {
                _devicesContainer.Width = innerW;
                foreach (Control c in _devicesContainer.Controls)
                {
                    c.Width = innerW;
                    foreach (Control child in c.Controls)
                    {
                        if (child is Panel && child.Height == 38)
                        {
                            child.Width = innerW;
                        }
                    }
                }
            }
            _devicesContainer.Top = 0;

            if (_toastLabel != null)
            {
                _toastLabel.Location = new Point(12, Height - _toastLabel.Height - 8);
                _toastLabel.Width = Width - 24;
            }

            int x = work.Right - Width - margin;
            int y = work.Bottom - Height - margin;

            if (work.Top > bounds.Top)
            {
                y = work.Top + margin;
            }
            else if (work.Bottom < bounds.Bottom)
            {
                y = work.Bottom - Height - margin;
            }
            else if (work.Left > bounds.Left)
            {
                x = work.Left + margin;
                y = work.Bottom - Height - margin;
            }
            else if (work.Right < bounds.Right)
            {
                x = work.Right - Width - margin;
                y = work.Bottom - Height - margin;
            }
            else
            {
                NativeMethods.APPBARDATA abd = new NativeMethods.APPBARDATA();
                abd.cbSize = System.Runtime.InteropServices.Marshal.SizeOf(typeof(NativeMethods.APPBARDATA));
                IntPtr res = NativeMethods.SHAppBarMessage(NativeMethods.ABM_GETTASKBARPOS, ref abd);
                if (res != IntPtr.Zero && abd.uEdge == NativeMethods.ABE_TOP)
                {
                    y = work.Top + margin;
                }
                else if (res != IntPtr.Zero && abd.uEdge == NativeMethods.ABE_LEFT)
                {
                    x = work.Left + margin;
                }
            }

            if (x < work.Left + margin) x = work.Left + margin;
            if (y < work.Top + margin) y = work.Top + margin;

            if (Location.X != x || Location.Y != y)
            {
                Location = new Point(x, y);
            }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            GravityTheme.ApplyWindowChrome(this, _palette.IsDark);
        }

        protected override void OnDeactivate(EventArgs e)
        {
            base.OnDeactivate(e);
            if (!_isDraggingApp && !_contextMenuOpen && Visible)
            {
                HideFlyout();
            }
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Escape)
            {
                if (_isDraggingApp)
                {
                    CancelAppDrag();
                }
                else
                {
                    HideFlyout();
                }
                e.Handled = true;
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            using (Pen borderPen = new Pen(_palette.BorderColor, 1f))
            {
                e.Graphics.DrawRectangle(borderPen, 0, 0, Width - 1, Height - 1);
            }
        }

        private void OnPollTick(object sender, EventArgs e)
        {
            if (!Visible || _isDraggingApp || AnySliderDragging())
            {
                return;
            }
            RefreshDevices(false);
        }

        private void OnPeakPollTick(object sender, EventArgs e)
        {
            if (!Visible || !_settings.ShowPeakMeters || _isDraggingApp)
            {
                return;
            }

            Dictionary<string, float> devPeaks;
            Dictionary<string, float> sessPeaks;
            _engine.GetLivePeaks(out devPeaks, out sessPeaks);

            foreach (KeyValuePair<string, DeviceCardRefs> kv in _deviceCards)
            {
                float dp;
                devPeaks.TryGetValue(kv.Key, out dp);
                kv.Value.MasterSlider.Peak = dp;

                foreach (KeyValuePair<string, AppRowRefs> rkv in kv.Value.AppRows)
                {
                    float sp;
                    sessPeaks.TryGetValue(kv.Key + "|" + rkv.Key, out sp);
                    rkv.Value.Slider.Peak = sp;
                }
            }
        }

        private void OnAnimTick(object sender, EventArgs e)
        {
            if (!Visible || !_settings.ShowPeakMeters)
            {
                return;
            }

            foreach (DeviceCardRefs card in _deviceCards.Values)
            {
                if (card.MasterSlider != null)
                {
                    card.MasterSlider.StepPeakAnimation();
                }
                foreach (AppRowRefs row in card.AppRows.Values)
                {
                    if (row.Slider != null)
                    {
                        row.Slider.StepPeakAnimation();
                    }
                }
            }
        }

        private bool AnySliderDragging()
        {
            foreach (DeviceCardRefs card in _deviceCards.Values)
            {
                if (card.MasterSlider != null && card.MasterSlider.IsUserDragging)
                {
                    return true;
                }
                foreach (AppRowRefs row in card.AppRows.Values)
                {
                    if (row.Slider != null && row.Slider.IsUserDragging)
                    {
                        return true;
                    }
                }
            }
            return false;
        }

        private void RefreshDevices(bool forceRebuild)
        {
            _engine.UseLogarithmicVolume = _settings.UseLogarithmicVolume;
            List<AudioDeviceInfo> snapshot = _engine.GetPlaybackDevicesSnapshot();
            _devices = snapshot;

            string sig = ComputeStructureSignature(snapshot);
            if (forceRebuild || !string.Equals(sig, _lastStructureSignature, StringComparison.Ordinal))
            {
                _lastStructureSignature = sig;
                bool freeze = IsHandleCreated && Visible;
                if (freeze)
                {
                    NativeMethods.SendMessage(Handle, NativeMethods.WM_SETREDRAW, IntPtr.Zero, IntPtr.Zero);
                }
                try
                {
                    RebuildDeviceUI(snapshot);
                    if (Visible)
                    {
                        PositionNearTaskbar();
                    }
                }
                finally
                {
                    if (freeze)
                    {
                        NativeMethods.SendMessage(Handle, NativeMethods.WM_SETREDRAW, new IntPtr(1), IntPtr.Zero);
                        Invalidate(true);
                        Update();
                    }
                }
            }
            else
            {
                UpdateLiveValuesInPlace(snapshot);
            }
        }

        private string ComputeStructureSignature(List<AudioDeviceInfo> devices)
        {
            StringBuilder sb = new StringBuilder();
            sb.Append(_showAllDevices ? "ALL|" : "DEF|");
            for (int i = 0; i < devices.Count; i++)
            {
                AudioDeviceInfo d = devices[i];
                if (_settings.IsDeviceHidden(d.Id)) continue;
                sb.Append(d.Id).Append(':').Append(d.IsDefault ? '1' : '0').Append(':').Append(d.FriendlyName).Append('[');
                for (int j = 0; j < d.Sessions.Count; j++)
                {
                    AppSessionInfo s = d.Sessions[j];
                    sb.Append(s.GroupKey).Append(',');
                }
                sb.Append("];");
            }
            return sb.ToString();
        }

        private void UpdateLiveValuesInPlace(List<AudioDeviceInfo> snapshot)
        {
            for (int i = 0; i < snapshot.Count; i++)
            {
                AudioDeviceInfo d = snapshot[i];
                DeviceCardRefs card;
                if (!_deviceCards.TryGetValue(d.Id, out card)) continue;

                if (!card.MasterSlider.IsUserDragging)
                {
                    card.MasterSlider.Value = d.Volume;
                    card.MasterSlider.IsMuted = d.IsMuted;
                    card.MasterSlider.ShowPeakMeter = _settings.ShowPeakMeters;
                    card.MasterSlider.Peak = d.Peak;
                    card.VolumeNumberLabel.Text = FormatVolumeNumber(d.Volume, d.IsMuted);
                    card.VolumeNumberLabel.ForeColor = d.IsMuted ? _palette.MutedColor : _palette.TextPrimary;
                    card.MuteButton.Text = d.IsMuted ? "\uD83D\uDD07" : "\uD83D\uDD0A";
                    card.MuteButton.ForeColor = d.IsMuted ? _palette.MutedColor : _palette.TextPrimary;
                }

                for (int j = 0; j < d.Sessions.Count; j++)
                {
                    AppSessionInfo s = d.Sessions[j];
                    AppRowRefs row;
                    if (!card.AppRows.TryGetValue(s.GroupKey, out row)) continue;
                    row.Session = s;
                    if (!row.Slider.IsUserDragging)
                    {
                        row.Slider.Value = s.Volume;
                        row.Slider.IsMuted = s.IsMuted;
                        row.Slider.ShowPeakMeter = _settings.ShowPeakMeters;
                        row.Slider.Peak = s.Peak;
                        row.NumberLabel.Text = FormatVolumeNumber(s.Volume, s.IsMuted);
                        row.NumberLabel.ForeColor = s.IsMuted ? _palette.MutedColor : _palette.TextSecondary;
                    }
                }
            }
        }

        private void RebuildDeviceUI(List<AudioDeviceInfo> snapshot)
        {
            SuspendLayout();
            _devicesContainer.SuspendLayout();

            try
            {
                _toolTip.RemoveAll();
                while (_devicesContainer.Controls.Count > 0)
                {
                    Control old = _devicesContainer.Controls[0];
                    _devicesContainer.Controls.RemoveAt(0);
                    old.Dispose();
                }
                _deviceCards.Clear();

                if (snapshot.Count == 0)
                {
                    Label empty = new Label();
                    empty.Text = "No active audio outputs";
                    empty.ForeColor = _palette.TextSecondary;
                    empty.Font = new Font("Segoe UI", 9.5f);
                    empty.AutoSize = true;
                    empty.Margin = new Padding(14, 24, 14, 24);
                    _devicesContainer.Controls.Add(empty);
                    return;
                }

                List<AudioDeviceInfo> visibleDevices = new List<AudioDeviceInfo>();
                for (int i = 0; i < snapshot.Count; i++)
                {
                    if (!_settings.IsDeviceHidden(snapshot[i].Id))
                    {
                        visibleDevices.Add(snapshot[i]);
                    }
                }
                if (visibleDevices.Count == 0 && snapshot.Count > 0)
                {
                    visibleDevices.AddRange(snapshot);
                }

                int cardWidth = Width - 2;
                int renderedIndex = 0;
                for (int i = 0; i < visibleDevices.Count; i++)
                {
                    AudioDeviceInfo dev = visibleDevices[i];
                    if (!_showAllDevices && !dev.IsDefault && dev.Sessions.Count == 0)
                    {
                        continue;
                    }

                    Panel cardPanel = CreateDeviceCard(dev, cardWidth, renderedIndex == 0 && visibleDevices.Count > 1);
                    _devicesContainer.Controls.Add(cardPanel);
                    renderedIndex++;
                }
            }
            finally
            {
                _devicesContainer.ResumeLayout(true);
                ResumeLayout(true);
            }
        }

        private Panel CreateDeviceCard(AudioDeviceInfo dev, int cardWidth, bool showExpandChevron)
        {
            DeviceCardRefs refs = new DeviceCardRefs();
            refs.DeviceId = dev.Id;
            refs.FriendlyName = dev.FriendlyName;
            refs.ShortName = dev.ShortName;

            Panel card = new Panel();
            card.Width = cardWidth;
            card.BackColor = _palette.WindowBack;
            card.Margin = new Padding(0);
            card.Padding = new Padding(0);
            card.Tag = dev.Id;
            refs.CardPanel = card;

            int headerBandHeight = 72;
            card.Paint += delegate(object s, PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                bool isHoverDrop = _isDraggingApp && string.Equals(_hoveredDropDeviceId, dev.Id, StringComparison.OrdinalIgnoreCase);

                // Top output section band (slightly elevated shade, matching clean Windows 11 flyout)
                Color topColor = isHoverDrop ? _palette.DropZoneFill : _palette.CardBack;
                using (SolidBrush topBr = new SolidBrush(topColor))
                {
                    g.FillRectangle(topBr, 0, 0, card.Width, headerBandHeight);
                }

                if (isHoverDrop)
                {
                    using (SolidBrush bodyBr = new SolidBrush(_palette.DropZoneFill))
                    {
                        g.FillRectangle(bodyBr, 0, headerBandHeight, card.Width, card.Height - headerBandHeight);
                    }
                    using (Pen accentPen = new Pen(_palette.Accent, 2f))
                    {
                        g.DrawRectangle(accentPen, 1, 1, card.Width - 3, card.Height - 3);
                    }
                }
                else
                {
                    using (Pen sep = new Pen(_palette.BorderColor, 1f))
                    {
                        g.DrawLine(sep, 0, card.Height - 1, card.Width, card.Height - 1);
                    }
                }
            };

            string devIdCopy = dev.Id;
            string devShortCopy = dev.ShortName;

            // 1. Device name (clicking switches default output)
            Label nameLabel = new Label();
            nameLabel.Text = dev.FriendlyName;
            nameLabel.Font = _fontDeviceName;
            nameLabel.ForeColor = dev.IsDefault ? _palette.Accent : _palette.TextSecondary;
            nameLabel.BackColor = Color.Transparent;
            nameLabel.AutoEllipsis = true;
            nameLabel.Location = new Point(12, 10);
            nameLabel.Size = new Size(cardWidth - (showExpandChevron ? 46 : 24), 18);
            nameLabel.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            nameLabel.Cursor = dev.IsDefault ? Cursors.Default : Cursors.Hand;
            if (!dev.IsDefault)
            {
                _toolTip.SetToolTip(nameLabel, "Click to set as default output");
                nameLabel.Click += delegate
                {
                    if (_engine.SetDefaultDevice(devIdCopy))
                    {
                        ShowToast("Default -> " + devShortCopy);
                        _lastStructureSignature = string.Empty;
                        RefreshDevices(true);
                    }
                };
            }
            card.Controls.Add(nameLabel);

            // Optional subtle chevron to collapse/expand extra devices
            if (showExpandChevron)
            {
                Button expandBtn = new Button();
                expandBtn.Text = _showAllDevices ? "\u2303" : "\u2304";
                expandBtn.FlatStyle = FlatStyle.Flat;
                expandBtn.FlatAppearance.BorderSize = 0;
                expandBtn.FlatAppearance.MouseOverBackColor = _palette.CardHoverBack;
                expandBtn.BackColor = Color.Transparent;
                expandBtn.ForeColor = _palette.TextSecondary;
                expandBtn.Font = _fontChevron;
                expandBtn.Size = new Size(24, 22);
                expandBtn.Location = new Point(cardWidth - 32, 7);
                expandBtn.Anchor = AnchorStyles.Top | AnchorStyles.Right;
                expandBtn.Cursor = Cursors.Hand;
                expandBtn.TabStop = false;
                _toolTip.SetToolTip(expandBtn, _showAllDevices ? "Show default output only" : "Show all outputs");
                expandBtn.Click += delegate
                {
                    _showAllDevices = !_showAllDevices;
                    _settings.ShowAllDevicesInFlyout = _showAllDevices;
                    _settings.Save();
                    _lastStructureSignature = string.Empty;
                    RefreshDevices(true);
                };
                card.Controls.Add(expandBtn);
            }

            // 2. Master volume slider row
            int masterY = 36;
            Button muteBtn = new Button();
            muteBtn.Text = dev.IsMuted ? "\uD83D\uDD07" : "\uD83D\uDD0A";
            muteBtn.FlatStyle = FlatStyle.Flat;
            muteBtn.FlatAppearance.BorderSize = 0;
            muteBtn.FlatAppearance.MouseOverBackColor = _palette.CardHoverBack;
            muteBtn.BackColor = Color.Transparent;
            muteBtn.ForeColor = dev.IsMuted ? _palette.MutedColor : _palette.TextPrimary;
            muteBtn.Font = _fontMute;
            muteBtn.Size = new Size(28, 26);
            muteBtn.Location = new Point(10, masterY);
            muteBtn.Cursor = Cursors.Hand;
            muteBtn.TabStop = false;
            refs.MuteButton = muteBtn;

            VolumeSliderControl masterSlider = new VolumeSliderControl(_palette);
            masterSlider.Value = dev.Volume;
            masterSlider.IsMuted = dev.IsMuted;
            masterSlider.ShowPeakMeter = _settings.ShowPeakMeters;
            masterSlider.Peak = dev.Peak;
            masterSlider.Location = new Point(44, masterY + 1);
            masterSlider.Size = new Size(cardWidth - 96, 24);
            masterSlider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            masterSlider.BackColor = Color.Transparent;
            refs.MasterSlider = masterSlider;

            Label numLabel = new Label();
            numLabel.Text = FormatVolumeNumber(dev.Volume, dev.IsMuted);
            numLabel.Font = _fontMasterNum;
            numLabel.ForeColor = dev.IsMuted ? _palette.MutedColor : _palette.TextPrimary;
            numLabel.BackColor = Color.Transparent;
            numLabel.TextAlign = ContentAlignment.MiddleRight;
            numLabel.Location = new Point(cardWidth - 48, masterY + 2);
            numLabel.Size = new Size(36, 22);
            numLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;
            refs.VolumeNumberLabel = numLabel;

            muteBtn.Click += delegate
            {
                bool nextMute = !masterSlider.IsMuted;
                masterSlider.IsMuted = nextMute;
                muteBtn.Text = nextMute ? "\uD83D\uDD07" : "\uD83D\uDD0A";
                muteBtn.ForeColor = nextMute ? _palette.MutedColor : _palette.TextPrimary;
                numLabel.Text = FormatVolumeNumber(masterSlider.Value, nextMute);
                numLabel.ForeColor = nextMute ? _palette.MutedColor : _palette.TextPrimary;
                _engine.SetDeviceMute(devIdCopy, nextMute);
            };

            masterSlider.ValueChanged += delegate(object s, float val)
            {
                masterSlider.IsMuted = false;
                muteBtn.Text = "\uD83D\uDD0A";
                muteBtn.ForeColor = _palette.TextPrimary;
                numLabel.Text = FormatVolumeNumber(val, false);
                numLabel.ForeColor = _palette.TextPrimary;
                _engine.SetDeviceVolume(devIdCopy, val);
            };

            card.Controls.Add(muteBtn);
            card.Controls.Add(masterSlider);
            card.Controls.Add(numLabel);

            // 3. Per-app rows
            int y = headerBandHeight + 4;
            if (dev.Sessions.Count > 0)
            {
                for (int j = 0; j < dev.Sessions.Count; j++)
                {
                    AppSessionInfo app = dev.Sessions[j];
                    Panel rowPanel = CreateAppRow(dev.Id, app, cardWidth, refs);
                    rowPanel.Location = new Point(0, y);
                    card.Controls.Add(rowPanel);
                    y += rowPanel.Height;
                }
                y += 4;
            }
            else
            {
                y += 2;
            }

            card.Height = y;
            _deviceCards[dev.Id] = refs;
            return card;
        }

        private Panel CreateAppRow(string deviceId, AppSessionInfo app, int rowWidth, DeviceCardRefs parentCard)
        {
            Panel row = new Panel();
            row.Size = new Size(rowWidth, 38);
            row.BackColor = Color.Transparent;
            row.Cursor = app.IsSystemSounds ? Cursors.Default : Cursors.SizeAll;

            bool hovered = false;
            row.Paint += delegate(object s, PaintEventArgs e)
            {
                if (hovered)
                {
                    using (SolidBrush br = new SolidBrush(_palette.AppRowHoverBack))
                    {
                        e.Graphics.FillRectangle(br, 0, 0, row.Width, row.Height);
                    }
                }
            };

            PictureBox iconBox = new PictureBox();
            iconBox.Image = app.AppIcon;
            iconBox.SizeMode = PictureBoxSizeMode.Zoom;
            iconBox.Size = new Size(22, 22);
            iconBox.Location = new Point(14, 8);
            iconBox.BackColor = Color.Transparent;
            _toolTip.SetToolTip(iconBox, app.IsSystemSounds
                ? app.DisplayName
                : app.DisplayName + " (drag to another output to move)");

            VolumeSliderControl slider = new VolumeSliderControl(_palette);
            slider.Value = app.Volume;
            slider.IsMuted = app.IsMuted;
            slider.ShowPeakMeter = _settings.ShowPeakMeters;
            slider.Peak = app.Peak;
            slider.Location = new Point(44, 7);
            slider.Size = new Size(rowWidth - 96, 24);
            slider.Anchor = AnchorStyles.Top | AnchorStyles.Left | AnchorStyles.Right;
            slider.BackColor = Color.Transparent;

            Label numLabel = new Label();
            numLabel.Text = FormatVolumeNumber(app.Volume, app.IsMuted);
            numLabel.Font = _fontAppNum;
            numLabel.ForeColor = app.IsMuted ? _palette.MutedColor : _palette.TextSecondary;
            numLabel.BackColor = Color.Transparent;
            numLabel.TextAlign = ContentAlignment.MiddleRight;
            numLabel.Location = new Point(rowWidth - 48, 8);
            numLabel.Size = new Size(36, 22);
            numLabel.Anchor = AnchorStyles.Top | AnchorStyles.Right;

            AppRowRefs rowRefs = new AppRowRefs();
            rowRefs.Session = app;
            rowRefs.RowPanel = row;
            rowRefs.Slider = slider;
            rowRefs.NumberLabel = numLabel;
            rowRefs.IconBox = iconBox;

            slider.ValueChanged += delegate(object s, float val)
            {
                slider.IsMuted = false;
                numLabel.Text = FormatVolumeNumber(val, false);
                numLabel.ForeColor = _palette.TextSecondary;
                _engine.SetAppVolume(deviceId, rowRefs.Session, val);
            };

            // Click icon/number to mute-unmute (when not dragging), or drag anywhere on row/icon to route to another output
            MouseEventHandler startDragHandler = delegate(object s, MouseEventArgs e)
            {
                if (e.Button == MouseButtons.Left)
                {
                    if (!app.IsSystemSounds)
                    {
                        BeginDragCandidate(rowRefs.Session, Cursor.Position, s as Control);
                    }
                }
                else if (e.Button == MouseButtons.Right && !app.IsSystemSounds)
                {
                    ShowAppContextMenu(rowRefs.Session, Cursor.Position);
                }
            };

            MouseEventHandler moveDragHandler = delegate(object s, MouseEventArgs e)
            {
                if (!app.IsSystemSounds)
                {
                    HandleDragPointerMove(Cursor.Position);
                }
            };

            MouseEventHandler upDragHandler = delegate(object s, MouseEventArgs e)
            {
                bool wasDragging = _isDraggingApp;
                if (!app.IsSystemSounds)
                {
                    CompleteOrCancelDrag(Cursor.Position);
                }
                // Simple click on icon toggles mute
                if (!wasDragging && e.Button == MouseButtons.Left && s == iconBox)
                {
                    bool nextMute = !slider.IsMuted;
                    slider.IsMuted = nextMute;
                    numLabel.Text = FormatVolumeNumber(slider.Value, nextMute);
                    numLabel.ForeColor = nextMute ? _palette.MutedColor : _palette.TextSecondary;
                    _engine.SetAppMute(deviceId, rowRefs.Session, nextMute);
                }
            };

            EventHandler enterHandler = delegate { hovered = true; row.Invalidate(); };
            EventHandler leaveHandler = delegate { hovered = false; row.Invalidate(); };

            Control[] handles = new Control[] { row, iconBox, numLabel };
            for (int k = 0; k < handles.Length; k++)
            {
                handles[k].Cursor = app.IsSystemSounds ? Cursors.Hand : Cursors.SizeAll;
                handles[k].MouseDown += startDragHandler;
                handles[k].MouseMove += moveDragHandler;
                handles[k].MouseUp += upDragHandler;
                handles[k].MouseEnter += enterHandler;
                handles[k].MouseLeave += leaveHandler;
            }

            row.Controls.Add(iconBox);
            row.Controls.Add(slider);
            row.Controls.Add(numLabel);

            parentCard.AppRows[app.GroupKey] = rowRefs;
            return row;
        }

        private void BeginDragCandidate(AppSessionInfo app, Point screenPos, Control captureSource)
        {
            if (app == null || app.IsSystemSounds) return;
            _dragCandidateActive = true;
            _isDraggingApp = false;
            _dragStartScreen = screenPos;
            _dragApp = app;
            _hoveredDropDeviceId = null;
            _dragCaptureControl = captureSource;
            if (_dragCaptureControl != null)
            {
                _dragCaptureControl.MouseCaptureChanged += OnDragSourceCaptureChanged;
                _dragCaptureControl.Capture = true;
            }
        }

        private void OnDragSourceCaptureChanged(object sender, EventArgs e)
        {
            Control src = sender as Control;
            if (_dragCandidateActive && (src == null || !src.Capture))
            {
                CancelAppDrag();
            }
        }

        private void HandleDragPointerMove(Point screenPos)
        {
            if (!_dragCandidateActive || _dragApp == null) return;

            if (!_isDraggingApp)
            {
                int dx = Math.Abs(screenPos.X - _dragStartScreen.X);
                int dy = Math.Abs(screenPos.Y - _dragStartScreen.Y);
                if (dx < 5 && dy < 5)
                {
                    return;
                }

                _isDraggingApp = true;
                _dragOverlay.BeginDragPreview(_dragApp.DisplayName, _dragApp.AppIcon, _palette, screenPos);
            }

            string targetId = HitTestDropDeviceId(screenPos);
            if (!string.Equals(targetId, _hoveredDropDeviceId, StringComparison.OrdinalIgnoreCase))
            {
                _hoveredDropDeviceId = targetId;
                RefreshDropZoneHighlights();
            }

            string targetName = null;
            if (!string.IsNullOrEmpty(targetId))
            {
                DeviceCardRefs card;
                if (_deviceCards.TryGetValue(targetId, out card))
                {
                    targetName = card.ShortName;
                }
            }

            _dragOverlay.UpdateDragTarget(targetName, screenPos);
        }

        private void CompleteOrCancelDrag(Point screenPos)
        {
            if (!_dragCandidateActive) return;

            bool wasDragging = _isDraggingApp;
            AppSessionInfo app = _dragApp;
            string targetDeviceId = wasDragging ? HitTestDropDeviceId(screenPos) : null;

            CancelAppDrag();

            if (wasDragging && app != null && !string.IsNullOrEmpty(targetDeviceId)
                && !string.Equals(targetDeviceId, app.DeviceId, StringComparison.OrdinalIgnoreCase))
            {
                RouteAppWithFeedback(app, targetDeviceId);
            }
        }

        private void CancelAppDrag()
        {
            _dragCandidateActive = false;
            _isDraggingApp = false;
            _dragApp = null;
            _hoveredDropDeviceId = null;

            if (_dragCaptureControl != null)
            {
                try
                {
                    _dragCaptureControl.MouseCaptureChanged -= OnDragSourceCaptureChanged;
                    _dragCaptureControl.Capture = false;
                }
                catch { }
                _dragCaptureControl = null;
            }

            if (_dragOverlay != null && _dragOverlay.Visible)
            {
                _dragOverlay.Hide();
            }

            RefreshDropZoneHighlights();
        }

        private string HitTestDropDeviceId(Point screenPos)
        {
            if (_dragApp == null) return null;

            foreach (KeyValuePair<string, DeviceCardRefs> kv in _deviceCards)
            {
                if (string.Equals(kv.Key, _dragApp.DeviceId, StringComparison.OrdinalIgnoreCase))
                {
                    continue;
                }
                Rectangle screenRect = kv.Value.CardPanel.RectangleToScreen(kv.Value.CardPanel.ClientRectangle);
                if (screenRect.Contains(screenPos))
                {
                    return kv.Key;
                }
            }

            return null;
        }

        private void RefreshDropZoneHighlights()
        {
            foreach (KeyValuePair<string, DeviceCardRefs> kv in _deviceCards)
            {
                kv.Value.CardPanel.Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e == null || e.Delta == 0) return;

            Point screenPos = Cursor.Position;
            foreach (KeyValuePair<string, DeviceCardRefs> kv in _deviceCards)
            {
                DeviceCardRefs card = kv.Value;
                if (card.CardPanel == null || card.CardPanel.IsDisposed) continue;

                Rectangle cardRect = card.CardPanel.RectangleToScreen(card.CardPanel.ClientRectangle);
                if (!cardRect.Contains(screenPos)) continue;

                // Check if cursor is over a specific app row first
                foreach (KeyValuePair<string, AppRowRefs> rkv in card.AppRows)
                {
                    AppRowRefs row = rkv.Value;
                    if (row.RowPanel == null || row.RowPanel.IsDisposed) continue;
                    Rectangle rowRect = row.RowPanel.RectangleToScreen(row.RowPanel.ClientRectangle);
                    if (rowRect.Contains(screenPos))
                    {
                        row.Slider.NudgeVolume(e.Delta);
                        return;
                    }
                }

                // Otherwise adjust that output device's master volume
                card.MasterSlider.NudgeVolume(e.Delta);
                return;
            }
        }

        private void RouteAppWithFeedback(AppSessionInfo app, string targetDeviceId)
        {
            bool ok = _engine.MoveAppToDevice(app, targetDeviceId);
            if (ok)
            {
                string devName = targetDeviceId;
                string fullDevName = targetDeviceId;
                for (int i = 0; i < _devices.Count; i++)
                {
                    if (string.Equals(_devices[i].Id, targetDeviceId, StringComparison.OrdinalIgnoreCase))
                    {
                        devName = _devices[i].ShortName;
                        fullDevName = _devices[i].FriendlyName;
                        break;
                    }
                }

                if (_settings.RememberMovedAppOutputs)
                {
                    _settings.SetRoutingRule(app.GroupKey, app.DisplayName, targetDeviceId, fullDevName);
                    _settings.Save();
                }

                ShowToast(app.DisplayName + " -> " + devName);
                _lastStructureSignature = string.Empty;

                Timer refreshDelay = new Timer();
                refreshDelay.Interval = 220;
                refreshDelay.Tick += delegate
                {
                    refreshDelay.Stop();
                    refreshDelay.Dispose();
                    if (Visible)
                    {
                        RefreshDevices(true);
                    }
                };
                refreshDelay.Start();
            }
            else
            {
                ShowToast("Could not route " + app.DisplayName);
            }
        }

        private void ShowAppContextMenu(AppSessionInfo app, Point screenPos)
        {
            ContextMenuStrip menu = new ContextMenuStrip();
            ToolStripMenuItem header = new ToolStripMenuItem("Move \"" + app.DisplayName + "\" to:");
            header.Enabled = false;
            menu.Items.Add(header);
            menu.Items.Add(new ToolStripSeparator());

            for (int i = 0; i < _devices.Count; i++)
            {
                AudioDeviceInfo dev = _devices[i];
                ToolStripMenuItem item = new ToolStripMenuItem(dev.FriendlyName);
                bool isCurrent = string.Equals(dev.Id, app.DeviceId, StringComparison.OrdinalIgnoreCase);
                item.Checked = isCurrent;
                item.Enabled = !isCurrent;
                string targetId = dev.Id;
                item.Click += delegate
                {
                    RouteAppWithFeedback(app, targetId);
                };
                menu.Items.Add(item);
            }

            menu.Items.Add(new ToolStripSeparator());
            ToolStripMenuItem resetItem = new ToolStripMenuItem("Reset to Windows Default Output");
            resetItem.Click += delegate
            {
                if (_engine.ResetAppToDefaultDevice(app))
                {
                    _settings.RemoveRoutingRule(app.GroupKey);
                    _settings.Save();
                    ShowToast(app.DisplayName + " reset to Default");
                    _lastStructureSignature = string.Empty;
                    RefreshDevices(true);
                }
            };
            menu.Items.Add(resetItem);

            AppRoutingRule existingRule = _settings.FindRuleForApp(app.GroupKey);
            if (existingRule != null)
            {
                ToolStripMenuItem forgetItem = new ToolStripMenuItem("Forget saved rule (" + existingRule.TargetDeviceName + ")");
                forgetItem.Click += delegate
                {
                    _settings.RemoveRoutingRule(app.GroupKey);
                    _settings.Save();
                    ShowToast("Removed rule for " + app.DisplayName);
                };
                menu.Items.Add(forgetItem);
            }

            _contextMenuOpen = true;
            menu.Closed += delegate
            {
                _contextMenuOpen = false;
                menu.Dispose();
            };
            menu.Show(screenPos);
        }

        private void ShowToast(string message)
        {
            _toastLabel.Text = message;
            _toastLabel.Location = new Point(12, Height - _toastLabel.Height - 8);
            _toastLabel.Width = Width - 24;
            _toastLabel.Visible = true;
            _toastLabel.BringToFront();
            _toastTimer.Stop();
            _toastTimer.Start();
        }

        private static string FormatVolumeNumber(float value, bool muted)
        {
            if (muted) return "0";
            int pct = (int)Math.Round(value * 100f);
            if (pct < 0) pct = 0;
            if (pct > 100) pct = 100;
            return pct.ToString();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                if (_animTimer != null) _animTimer.Dispose();
                if (_peakPollTimer != null) _peakPollTimer.Dispose();
                if (_pollTimer != null) _pollTimer.Dispose();
                if (_toastTimer != null) _toastTimer.Dispose();
                if (_dragOverlay != null) _dragOverlay.Dispose();
                if (_toolTip != null) _toolTip.Dispose();
                _fontDeviceName.Dispose();
                _fontChevron.Dispose();
                _fontMute.Dispose();
                _fontMasterNum.Dispose();
                _fontAppNum.Dispose();
                _fontToast.Dispose();
            }
            base.Dispose(disposing);
        }
    }
}
