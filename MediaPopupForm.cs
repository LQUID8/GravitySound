using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GravitySound
{
    public sealed class MediaPopupForm : Form
    {
        private readonly AudioEngine _engine;
        private readonly AppSettings _settings;
        private ThemePalette _palette;

        private PictureBox _appIconBox;
        private Label _appNameLabel;
        private Label _mediaTitleLabel;
        private Button _btnPrev;
        private Button _btnPlayPause;
        private Button _btnNext;
        private Button _btnMute;
        private VolumeSliderControl _slider;
        private Label _numLabel;

        private string _currentDeviceId;
        private AppSessionInfo _currentApp;
        private bool _isPlayingVisual;
        private Image _fallbackIcon;

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW | NativeMethods.WS_EX_TOPMOST | NativeMethods.WS_EX_NOACTIVATE | NativeMethods.WS_EX_COMPOSITED;
                return cp;
            }
        }

        public MediaPopupForm(AudioEngine engine, AppSettings settings)
        {
            _engine = engine;
            _settings = settings;
            _palette = GravityTheme.GetPalette(settings.Theme);

            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            Size = new Size(312, 138);
            BackColor = _palette.CardBack;

            BuildUI();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            GravityTheme.ApplyWindowChrome(this, _palette.IsDark);
        }

        private void BuildUI()
        {
            _appIconBox = new PictureBox();
            _appIconBox.SizeMode = PictureBoxSizeMode.Zoom;
            _appIconBox.Size = new Size(18, 18);
            _appIconBox.Location = new Point(14, 12);
            _appIconBox.BackColor = Color.Transparent;
            Controls.Add(_appIconBox);

            _appNameLabel = new Label();
            _appNameLabel.Font = new Font("Segoe UI", 8.5f, FontStyle.Regular);
            _appNameLabel.AutoEllipsis = true;
            _appNameLabel.Location = new Point(38, 12);
            _appNameLabel.Size = new Size(258, 18);
            _appNameLabel.BackColor = Color.Transparent;
            Controls.Add(_appNameLabel);

            _mediaTitleLabel = new Label();
            _mediaTitleLabel.Font = new Font("Segoe UI", 9.5f, FontStyle.Bold);
            _mediaTitleLabel.AutoEllipsis = true;
            _mediaTitleLabel.Location = new Point(14, 34);
            _mediaTitleLabel.Size = new Size(284, 22);
            _mediaTitleLabel.BackColor = Color.Transparent;
            Controls.Add(_mediaTitleLabel);

            _btnPrev = CreateMediaButton("\u23EE", 86, 62);
            _btnPrev.Click += delegate { NativeMethods.SendMediaKey(NativeMethods.VK_MEDIA_PREV_TRACK); };
            Controls.Add(_btnPrev);

            _btnPlayPause = CreateMediaButton("\u23EF", 136, 62);
            _btnPlayPause.Click += delegate
            {
                NativeMethods.SendMediaKey(NativeMethods.VK_MEDIA_PLAY_PAUSE);
                _isPlayingVisual = !_isPlayingVisual;
                _btnPlayPause.Text = _isPlayingVisual ? "\u23F8" : "\u25B6";
            };
            Controls.Add(_btnPlayPause);

            _btnNext = CreateMediaButton("\u23ED", 186, 62);
            _btnNext.Click += delegate { NativeMethods.SendMediaKey(NativeMethods.VK_MEDIA_NEXT_TRACK); };
            Controls.Add(_btnNext);

            _btnMute = new Button();
            _btnMute.Text = "\uD83D\uDD0A";
            _btnMute.FlatStyle = FlatStyle.Flat;
            _btnMute.FlatAppearance.BorderSize = 0;
            _btnMute.BackColor = Color.Transparent;
            _btnMute.Font = new Font("Segoe UI Emoji", 9.5f);
            _btnMute.Size = new Size(26, 24);
            _btnMute.Location = new Point(12, 102);
            _btnMute.Cursor = Cursors.Hand;
            _btnMute.TabStop = false;
            _btnMute.Click += delegate
            {
                bool nextMute = !_slider.IsMuted;
                _slider.IsMuted = nextMute;
                UpdateMuteVisual(nextMute, _slider.Value);
                if (_currentApp != null && !string.IsNullOrEmpty(_currentDeviceId))
                {
                    _engine.SetAppMute(_currentDeviceId, _currentApp, nextMute);
                }
                else if (!string.IsNullOrEmpty(_currentDeviceId))
                {
                    _engine.SetDeviceMute(_currentDeviceId, nextMute);
                }
            };
            Controls.Add(_btnMute);

            _slider = new VolumeSliderControl(_palette);
            _slider.ShowPeakMeter = false;
            _slider.Location = new Point(42, 102);
            _slider.Size = new Size(218, 24);
            _slider.BackColor = Color.Transparent;
            _slider.ValueChanged += delegate(object s, float val)
            {
                _slider.IsMuted = false;
                UpdateMuteVisual(false, val);
                if (_currentApp != null && !string.IsNullOrEmpty(_currentDeviceId))
                {
                    _engine.SetAppVolume(_currentDeviceId, _currentApp, val);
                }
                else if (!string.IsNullOrEmpty(_currentDeviceId))
                {
                    _engine.SetDeviceVolume(_currentDeviceId, val);
                }
            };
            Controls.Add(_slider);

            _numLabel = new Label();
            _numLabel.Font = new Font("Segoe UI", 9.5f, FontStyle.Regular);
            _numLabel.TextAlign = ContentAlignment.MiddleRight;
            _numLabel.Location = new Point(262, 103);
            _numLabel.Size = new Size(36, 22);
            _numLabel.BackColor = Color.Transparent;
            Controls.Add(_numLabel);

            ApplyTheme();
        }

        private Button CreateMediaButton(string glyph, int x, int y)
        {
            Button btn = new Button();
            btn.Text = glyph;
            btn.FlatStyle = FlatStyle.Flat;
            btn.FlatAppearance.BorderSize = 0;
            btn.BackColor = Color.Transparent;
            btn.Font = new Font("Segoe UI Symbol", 12.5f, FontStyle.Regular);
            btn.Size = new Size(40, 32);
            btn.Location = new Point(x, y);
            btn.Cursor = Cursors.Hand;
            btn.TabStop = false;
            return btn;
        }

        public void ApplyTheme()
        {
            _palette = GravityTheme.GetPalette(_settings.Theme);
            BackColor = _palette.CardBack;
            _appNameLabel.ForeColor = _palette.TextSecondary;
            _mediaTitleLabel.ForeColor = _palette.TextPrimary;
            _slider.SetPalette(_palette);

            Button[] mediaBtns = new Button[] { _btnPrev, _btnPlayPause, _btnNext };
            for (int i = 0; i < mediaBtns.Length; i++)
            {
                mediaBtns[i].ForeColor = _palette.TextPrimary;
                mediaBtns[i].FlatAppearance.MouseOverBackColor = _palette.AppRowHoverBack;
            }
            _btnMute.FlatAppearance.MouseOverBackColor = _palette.AppRowHoverBack;

            if (IsHandleCreated)
            {
                GravityTheme.ApplyWindowChrome(this, _palette.IsDark);
            }
            Invalidate();
        }

        public void ShowNearCursor(Point anchorScreenPoint)
        {
            ApplyTheme();
            RefreshMediaTarget();
            PositionNearTray(anchorScreenPoint);
            if (!Visible)
            {
                Show();
            }
        }

        public void RefreshMediaTarget()
        {
            List<AudioDeviceInfo> devices = _engine.GetPlaybackDevicesSnapshot();
            AudioDeviceInfo bestDevice = null;
            AppSessionInfo bestApp = null;
            float bestPeak = -1f;

            for (int i = 0; i < devices.Count; i++)
            {
                AudioDeviceInfo d = devices[i];
                if (bestDevice == null || d.IsDefault)
                {
                    bestDevice = d;
                }

                for (int j = 0; j < d.Sessions.Count; j++)
                {
                    AppSessionInfo s = d.Sessions[j];
                    if (s.IsSystemSounds) continue;
                    if (s.IsActive)
                    {
                        float score = s.Peak + (string.IsNullOrEmpty(s.WindowTitle) ? 0f : 0.2f);
                        if (bestApp == null || score > bestPeak)
                        {
                            bestApp = s;
                            bestDevice = d;
                            bestPeak = score;
                        }
                    }
                }
            }

            if (bestApp != null)
            {
                _currentApp = bestApp;
                _currentDeviceId = bestApp.DeviceId;
                _appIconBox.Image = bestApp.AppIcon;
                _appNameLabel.Text = bestApp.DisplayName;
                _mediaTitleLabel.Text = string.IsNullOrEmpty(bestApp.WindowTitle) ? "Playing audio" : bestApp.WindowTitle;
                _isPlayingVisual = true;
                _btnPlayPause.Text = "\u23F8";
                _slider.Value = bestApp.Volume;
                _slider.IsMuted = bestApp.IsMuted;
                UpdateMuteVisual(bestApp.IsMuted, bestApp.Volume);
            }
            else if (bestDevice != null)
            {
                _currentApp = null;
                _currentDeviceId = bestDevice.Id;
                if (_fallbackIcon == null)
                {
                    _fallbackIcon = GravityTheme.CreateFallbackAppBadge(true);
                }
                _appIconBox.Image = _fallbackIcon;
                _appNameLabel.Text = bestDevice.ShortName;
                _mediaTitleLabel.Text = "No active media playing";
                _isPlayingVisual = false;
                _btnPlayPause.Text = "\u25B6";
                _slider.Value = bestDevice.Volume;
                _slider.IsMuted = bestDevice.IsMuted;
                UpdateMuteVisual(bestDevice.IsMuted, bestDevice.Volume);
            }
            else
            {
                _currentApp = null;
                _currentDeviceId = string.Empty;
                _appNameLabel.Text = "Gravity Sound";
                _mediaTitleLabel.Text = "No audio output";
                _slider.Value = 0f;
                UpdateMuteVisual(true, 0f);
            }
        }

        private void UpdateMuteVisual(bool muted, float val)
        {
            _btnMute.Text = muted ? "\uD83D\uDD07" : "\uD83D\uDD0A";
            _btnMute.ForeColor = muted ? _palette.MutedColor : _palette.TextPrimary;
            int pct = muted ? 0 : (int)Math.Round(val * 100f);
            _numLabel.Text = pct.ToString();
            _numLabel.ForeColor = muted ? _palette.MutedColor : _palette.TextPrimary;
        }

        private void PositionNearTray(Point anchorPoint)
        {
            Screen screen = Screen.FromPoint(anchorPoint);
            Rectangle work = screen.WorkingArea;
            Rectangle bounds = screen.Bounds;
            int margin = 8;

            int x = anchorPoint.X - Width / 2;
            int y = work.Bottom - Height - margin;

            if (work.Top > bounds.Top)
            {
                // Taskbar is at the TOP
                y = work.Top + margin;
            }
            else if (work.Bottom < bounds.Bottom)
            {
                // Taskbar is at the BOTTOM
                y = work.Bottom - Height - margin;
            }
            else if (work.Left > bounds.Left)
            {
                // Taskbar is on the LEFT
                x = work.Left + margin;
                y = anchorPoint.Y - Height / 2;
            }
            else if (work.Right < bounds.Right)
            {
                // Taskbar is on the RIGHT
                x = work.Right - Width - margin;
                y = anchorPoint.Y - Height / 2;
            }
            else
            {
                // Auto-hide taskbar fallback based on cursor proximity to screen edges
                if (anchorPoint.Y - bounds.Top < 120)
                {
                    y = Math.Max(bounds.Top + margin, anchorPoint.Y + 22);
                }
                else if (bounds.Bottom - anchorPoint.Y < 120)
                {
                    y = Math.Min(bounds.Bottom - Height - margin, anchorPoint.Y - Height - 22);
                }
                else if (anchorPoint.X - bounds.Left < 120)
                {
                    x = Math.Max(bounds.Left + margin, anchorPoint.X + 22);
                    y = anchorPoint.Y - Height / 2;
                }
                else
                {
                    x = Math.Min(bounds.Right - Width - margin, anchorPoint.X - Width - 22);
                    y = anchorPoint.Y - Height / 2;
                }
            }

            if (x + Width > work.Right - margin) x = work.Right - Width - margin;
            if (x < work.Left + margin) x = work.Left + margin;
            if (y + Height > work.Bottom - margin) y = work.Bottom - Height - margin;
            if (y < work.Top + margin) y = work.Top + margin;

            Location = new Point(x, y);
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (e != null && e.Delta != 0)
            {
                _slider.NudgeVolume(e.Delta);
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

        protected override void Dispose(bool disposing)
        {
            if (disposing && _fallbackIcon != null)
            {
                _fallbackIcon.Dispose();
                _fallbackIcon = null;
            }
            base.Dispose(disposing);
        }
    }
}
