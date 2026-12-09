using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;
using Microsoft.Win32;

namespace GravitySound
{
    public class ThemePalette
    {
        public bool IsDark { get; set; }
        public Color WindowBack { get; set; }
        public Color CardBack { get; set; }
        public Color CardHoverBack { get; set; }
        public Color AppRowBack { get; set; }
        public Color AppRowHoverBack { get; set; }
        public Color BorderColor { get; set; }
        public Color Accent { get; set; }
        public Color AccentSoft { get; set; }
        public Color DropZoneFill { get; set; }
        public Color TextPrimary { get; set; }
        public Color TextSecondary { get; set; }
        public Color SliderTrack { get; set; }
        public Color PeakMeter { get; set; }
        public Color MutedColor { get; set; }
        public Color ToastBack { get; set; }
    }

    public static class GravityTheme
    {
        public static bool SystemUsesLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("SystemUsesLightTheme");
                        if (val is int)
                        {
                            return ((int)val) == 1;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static bool AppsUseLightTheme()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize", false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("AppsUseLightTheme");
                        if (val is int)
                        {
                            return ((int)val) == 1;
                        }
                    }
                }
            }
            catch
            {
            }
            return false;
        }

        public static ThemePalette GetPalette(ThemeMode mode)
        {
            bool useLight = (mode == ThemeMode.Light) || (mode == ThemeMode.Auto && AppsUseLightTheme());
            if (useLight)
            {
                return new ThemePalette
                {
                    IsDark = false,
                    WindowBack = Color.FromArgb(243, 245, 249),
                    CardBack = Color.FromArgb(255, 255, 255),
                    CardHoverBack = Color.FromArgb(247, 250, 255),
                    AppRowBack = Color.FromArgb(246, 248, 252),
                    AppRowHoverBack = Color.FromArgb(236, 243, 255),
                    BorderColor = Color.FromArgb(218, 224, 234),
                    Accent = Color.FromArgb(0, 120, 212),
                    AccentSoft = Color.FromArgb(224, 240, 255),
                    DropZoneFill = Color.FromArgb(214, 236, 255),
                    TextPrimary = Color.FromArgb(24, 28, 36),
                    TextSecondary = Color.FromArgb(100, 110, 126),
                    SliderTrack = Color.FromArgb(214, 220, 230),
                    PeakMeter = Color.FromArgb(110, 195, 255),
                    MutedColor = Color.FromArgb(214, 69, 80),
                    ToastBack = Color.FromArgb(28, 34, 46)
                };
            }

            return new ThemePalette
            {
                IsDark = true,
                WindowBack = Color.FromArgb(20, 22, 28),
                CardBack = Color.FromArgb(30, 34, 43),
                CardHoverBack = Color.FromArgb(36, 41, 52),
                AppRowBack = Color.FromArgb(38, 43, 54),
                AppRowHoverBack = Color.FromArgb(46, 53, 68),
                BorderColor = Color.FromArgb(56, 63, 79),
                Accent = Color.FromArgb(56, 182, 255),
                AccentSoft = Color.FromArgb(34, 62, 86),
                DropZoneFill = Color.FromArgb(28, 72, 104),
                TextPrimary = Color.FromArgb(242, 245, 250),
                TextSecondary = Color.FromArgb(154, 164, 182),
                SliderTrack = Color.FromArgb(62, 70, 88),
                PeakMeter = Color.FromArgb(72, 214, 168),
                MutedColor = Color.FromArgb(238, 92, 104),
                ToastBack = Color.FromArgb(14, 17, 23)
            };
        }

        public static void ApplyWindowChrome(Form form, bool isDark)
        {
            if (form == null || !form.IsHandleCreated) return;
            try
            {
                int darkVal = isDark ? 1 : 0;
                NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_USE_IMMERSIVE_DARK_MODE, ref darkVal, sizeof(int));
            }
            catch
            {
            }
            try
            {
                int roundVal = NativeMethods.DWMWCP_ROUND;
                NativeMethods.DwmSetWindowAttribute(form.Handle, NativeMethods.DWMWA_WINDOW_CORNER_PREFERENCE, ref roundVal, sizeof(int));
            }
            catch
            {
            }
        }

        public static GraphicsPath CreateRoundedRect(Rectangle bounds, int radius)
        {
            GraphicsPath path = new GraphicsPath();
            int d = radius * 2;
            if (d > bounds.Width) d = bounds.Width;
            if (d > bounds.Height) d = bounds.Height;
            if (d <= 0)
            {
                path.AddRectangle(bounds);
                return path;
            }
            path.AddArc(bounds.X, bounds.Y, d, d, 180, 90);
            path.AddArc(bounds.Right - d, bounds.Y, d, d, 270, 90);
            path.AddArc(bounds.Right - d, bounds.Bottom - d, d, d, 0, 90);
            path.AddArc(bounds.X, bounds.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        public static Image CreateFallbackAppBadge(bool isSystemSounds)
        {
            Bitmap bmp = new Bitmap(24, 24);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                g.SmoothingMode = SmoothingMode.AntiAlias;
                Color bg = isSystemSounds ? Color.FromArgb(56, 140, 230) : Color.FromArgb(92, 108, 134);
                using (GraphicsPath path = CreateRoundedRect(new Rectangle(1, 1, 21, 21), 6))
                using (SolidBrush br = new SolidBrush(bg))
                {
                    g.FillPath(br, path);
                }

                using (Pen p = new Pen(Color.White, 1.8f))
                {
                    if (isSystemSounds)
                    {
                        // Small speaker glyph
                        Point[] cone = new Point[]
                        {
                            new Point(6, 10),
                            new Point(9, 10),
                            new Point(13, 6),
                            new Point(13, 18),
                            new Point(9, 14),
                            new Point(6, 14)
                        };
                        g.FillPolygon(Brushes.White, cone);
                        g.DrawArc(p, 13, 8, 5, 8, -50, 100);
                    }
                    else
                    {
                        // Music note glyph
                        g.DrawLine(p, 10, 15, 10, 7);
                        g.DrawLine(p, 10, 7, 16, 6);
                        g.DrawLine(p, 16, 6, 16, 14);
                        g.FillEllipse(Brushes.White, 7, 14, 4, 3);
                        g.FillEllipse(Brushes.White, 13, 13, 4, 3);
                    }
                }
            }
            return bmp;
        }

        public static Icon CreateTrayIcon(float volume, bool isMuted, bool lightTaskbar)
        {
            int size = 32;
            using (Bitmap bmp = new Bitmap(size, size))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    Color fg = lightTaskbar ? Color.FromArgb(24, 28, 36) : Color.White;
                    Color mutedAccent = Color.FromArgb(238, 92, 104);

                    // Speaker body
                    PointF[] body = new PointF[]
                    {
                        new PointF(3f, 12f),
                        new PointF(8.5f, 12f),
                        new PointF(15f, 6f),
                        new PointF(15f, 26f),
                        new PointF(8.5f, 20f),
                        new PointF(3f, 20f)
                    };
                    using (SolidBrush br = new SolidBrush(fg))
                    {
                        g.FillPolygon(br, body);
                    }

                    if (isMuted || volume <= 0.005f)
                    {
                        using (Pen p = new Pen(isMuted ? mutedAccent : fg, 2.6f))
                        {
                            p.StartCap = LineCap.Round;
                            p.EndCap = LineCap.Round;
                            g.DrawLine(p, 19f, 11f, 28f, 21f);
                            g.DrawLine(p, 28f, 11f, 19f, 21f);
                        }
                    }
                    else
                    {
                        using (Pen p = new Pen(fg, 2.3f))
                        {
                            p.StartCap = LineCap.Round;
                            p.EndCap = LineCap.Round;

                            if (volume > 0.01f)
                            {
                                g.DrawArc(p, 15f, 11f, 6f, 10f, -55, 110);
                            }
                            if (volume >= 0.35f)
                            {
                                g.DrawArc(p, 15f, 7.5f, 11f, 17f, -55, 110);
                            }
                            if (volume >= 0.70f)
                            {
                                g.DrawArc(p, 15f, 4f, 15.5f, 24f, -55, 110);
                            }
                        }
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }

        public static Image LoadEmbeddedBrandLogo()
        {
            try
            {
                System.Reflection.Assembly asm = System.Reflection.Assembly.GetExecutingAssembly();
                string[] names = asm.GetManifestResourceNames();
                for (int i = 0; i < names.Length; i++)
                {
                    if (names[i].EndsWith("lquid8_logo.png", StringComparison.OrdinalIgnoreCase))
                    {
                        using (System.IO.Stream stream = asm.GetManifestResourceStream(names[i]))
                        {
                            if (stream != null)
                            {
                                using (Image img = Image.FromStream(stream))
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

            using (Icon fallback = CreateAppLogoIcon())
            {
                return fallback.ToBitmap();
            }
        }

        public static Icon LoadApplicationIcon()
        {
            try
            {
                string exePath = System.Diagnostics.Process.GetCurrentProcess().MainModule.FileName;
                if (!string.IsNullOrEmpty(exePath) && System.IO.File.Exists(exePath))
                {
                    Icon exeIcon = Icon.ExtractAssociatedIcon(exePath);
                    if (exeIcon != null)
                    {
                        return exeIcon;
                    }
                }
            }
            catch
            {
            }
            return CreateAppLogoIcon();
        }

        public static Icon CreateAppLogoIcon()
        {
            int size = 64;
            using (Bitmap bmp = new Bitmap(size, size))
            {
                using (Graphics g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);

                    using (GraphicsPath bg = CreateRoundedRect(new Rectangle(2, 2, 60, 60), 16))
                    using (LinearGradientBrush br = new LinearGradientBrush(
                        new Rectangle(0, 0, 64, 64),
                        Color.FromArgb(24, 134, 245),
                        Color.FromArgb(18, 52, 112),
                        45f))
                    {
                        g.FillPath(br, bg);
                    }

                    // Stylized Gravity Sound wave + speaker orb
                    using (SolidBrush white = new SolidBrush(Color.White))
                    {
                        PointF[] speaker = new PointF[]
                        {
                            new PointF(14f, 25f),
                            new PointF(22f, 25f),
                            new PointF(32f, 16f),
                            new PointF(32f, 48f),
                            new PointF(22f, 39f),
                            new PointF(14f, 39f)
                        };
                        g.FillPolygon(white, speaker);
                    }

                    using (Pen wavePen = new Pen(Color.FromArgb(132, 232, 255), 3.6f))
                    {
                        wavePen.StartCap = LineCap.Round;
                        wavePen.EndCap = LineCap.Round;
                        g.DrawArc(wavePen, 30f, 22f, 12f, 20f, -55, 110);
                        g.DrawArc(wavePen, 30f, 15f, 21f, 34f, -55, 110);
                    }
                }

                IntPtr hIcon = bmp.GetHicon();
                try
                {
                    using (Icon temp = Icon.FromHandle(hIcon))
                    {
                        return (Icon)temp.Clone();
                    }
                }
                finally
                {
                    NativeMethods.DestroyIcon(hIcon);
                }
            }
        }
    }

    public sealed class VolumeSliderControl : Control
    {
        private float _value;
        private float _targetPeak;
        private float _displayPeak;
        private float _peakHold;
        private int _peakHoldFrames;
        private bool _muted;
        private bool _dragging;
        private bool _hovered;
        private ThemePalette _palette;
        private DateTime _lastComNotifyUtc = DateTime.MinValue;
        private bool _hasPendingNotify;

        public event EventHandler<float> ValueChanged;

        public float Value
        {
            get { return _value; }
            set
            {
                float clamped = value < 0f ? 0f : (value > 1f ? 1f : value);
                if (Math.Abs(_value - clamped) > 0.001f)
                {
                    _value = clamped;
                    Invalidate();
                }
            }
        }

        public float Peak
        {
            get { return _targetPeak; }
            set
            {
                float clamped = value < 0f ? 0f : (value > 1f ? 1f : value);
                _targetPeak = clamped;
                if (clamped > _displayPeak)
                {
                    // Instant-feel attack when sound kicks in
                    _displayPeak = _displayPeak + (clamped - _displayPeak) * 0.6f;
                    if (_displayPeak > _peakHold)
                    {
                        _peakHold = _displayPeak;
                        _peakHoldFrames = 14;
                    }
                    Invalidate();
                }
            }
        }

        public bool StepPeakAnimation()
        {
            if (_muted || !ShowPeakMeter)
            {
                if (_displayPeak > 0.001f || _peakHold > 0.001f)
                {
                    _displayPeak = 0f;
                    _peakHold = 0f;
                    Invalidate();
                    return true;
                }
                return false;
            }

            float prevDisplay = _displayPeak;
            float prevHold = _peakHold;

            if (_targetPeak > _displayPeak)
            {
                _displayPeak += (_targetPeak - _displayPeak) * 0.58f;
            }
            else
            {
                // Smooth exponential decay (~60fps)
                _displayPeak = _displayPeak * 0.85f + _targetPeak * 0.15f;
                if (_displayPeak < 0.003f && _targetPeak < 0.003f)
                {
                    _displayPeak = 0f;
                }
            }

            if (_displayPeak >= _peakHold)
            {
                _peakHold = _displayPeak;
                _peakHoldFrames = 14;
            }
            else if (_peakHoldFrames > 0)
            {
                _peakHoldFrames--;
            }
            else
            {
                _peakHold *= 0.92f;
                if (_peakHold < 0.004f) _peakHold = 0f;
            }

            if (Math.Abs(_displayPeak - prevDisplay) > 0.0015f || Math.Abs(_peakHold - prevHold) > 0.002f)
            {
                Invalidate();
                return true;
            }
            return false;
        }

        public bool IsMuted
        {
            get { return _muted; }
            set
            {
                if (_muted != value)
                {
                    _muted = value;
                    Invalidate();
                }
            }
        }

        public bool ShowPeakMeter { get; set; }

        public bool IsUserDragging
        {
            get { return _dragging; }
        }

        public VolumeSliderControl(ThemePalette palette)
        {
            _palette = palette;
            ShowPeakMeter = true;
            SetStyle(
                ControlStyles.AllPaintingInWmPaint |
                ControlStyles.OptimizedDoubleBuffer |
                ControlStyles.ResizeRedraw |
                ControlStyles.UserPaint |
                ControlStyles.SupportsTransparentBackColor,
                true);
            Cursor = Cursors.Hand;
            Height = 24;
            TabStop = false;
        }

        public void SetPalette(ThemePalette palette)
        {
            _palette = palette;
            Invalidate();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hovered = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hovered = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left)
            {
                _dragging = true;
                Capture = true;
                UpdateValueFromX(e.X);
            }
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging)
            {
                UpdateValueFromX(e.X);
            }
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging)
            {
                _dragging = false;
                Capture = false;
                if (_hasPendingNotify)
                {
                    _hasPendingNotify = false;
                    _lastComNotifyUtc = DateTime.UtcNow;
                    EventHandler<float> handler = ValueChanged;
                    if (handler != null) handler(this, _value);
                }
                Invalidate();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            HandledMouseEventArgs handled = e as HandledMouseEventArgs;
            if (handled != null)
            {
                handled.Handled = true;
            }
            float step = e.Delta > 0 ? 0.04f : -0.04f;
            SetValueAndNotify(_value + step);
        }

        public void NudgeVolume(int wheelDelta)
        {
            float step = wheelDelta > 0 ? 0.04f : -0.04f;
            SetValueAndNotify(_value + step);
        }

        private void UpdateValueFromX(int x)
        {
            int pad = 8;
            int usable = Math.Max(1, Width - pad * 2);
            float ratio = (float)(x - pad) / usable;
            SetValueAndNotify(ratio);
        }

        private void SetValueAndNotify(float next)
        {
            if (next < 0f) next = 0f;
            if (next > 1f) next = 1f;
            if (Math.Abs(next - _value) > 0.001f)
            {
                _value = next;
                Invalidate();

                // Coalesce COM audio writes to ~50 Hz during rapid mouse dragging so the thumb glides at 100% UI FPS
                DateTime now = DateTime.UtcNow;
                if (!_dragging || (now - _lastComNotifyUtc).TotalMilliseconds >= 18)
                {
                    _hasPendingNotify = false;
                    _lastComNotifyUtc = now;
                    EventHandler<float> handler = ValueChanged;
                    if (handler != null)
                    {
                        handler(this, _value);
                    }
                }
                else
                {
                    _hasPendingNotify = true;
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            float pad = 8f;
            float trackH = 4f;
            float trackW = Math.Max(8f, Width - pad * 2f);
            float trackY = (Height - trackH) / 2f;

            // Background track
            Rectangle trackRect = new Rectangle((int)pad, (int)trackY, (int)trackW, (int)trackH);
            using (GraphicsPath trackPath = GravityTheme.CreateRoundedRect(trackRect, 2))
            using (SolidBrush br = new SolidBrush(_palette.SliderTrack))
            {
                g.FillPath(br, trackPath);
            }

            // Filled volume bar (sub-pixel smooth)
            float fillW = trackW * _value;
            if (fillW > 0.5f)
            {
                float drawW = Math.Max(4f, fillW);
                Color fillColor = _muted ? _palette.MutedColor : _palette.Accent;
                using (SolidBrush br = new SolidBrush(fillColor))
                {
                    g.FillRectangle(br, pad, trackY, drawW, trackH);
                    g.FillEllipse(br, pad - 1.5f, trackY, 3f, trackH);
                }
            }

            // Live smooth peak meter bar right beneath the slider track
            if (ShowPeakMeter && !_muted && (_displayPeak > 0.004f || _peakHold > 0.004f))
            {
                float peakY = trackY + trackH + 2.5f;
                float peakW = trackW * Math.Min(1f, _displayPeak * _value);
                if (peakW > 2f)
                {
                    RectangleF peakRect = new RectangleF(pad, peakY, peakW, 3f);
                    Color peakStart = Color.FromArgb(46, 196, 182);
                    Color peakEnd = _palette.PeakMeter;
                    using (LinearGradientBrush pbr = new LinearGradientBrush(peakRect, peakStart, peakEnd, LinearGradientMode.Horizontal))
                    {
                        g.FillRectangle(pbr, peakRect);
                    }
                }

                // Subtle floating peak-hold indicator
                float holdX = pad + trackW * Math.Min(1f, _peakHold * _value);
                if (holdX > pad + 3f && holdX > pad + peakW + 1f)
                {
                    using (SolidBrush hbr = new SolidBrush(Color.FromArgb(190, _palette.PeakMeter)))
                    {
                        g.FillRectangle(hbr, holdX - 2f, peakY, 2f, 3f);
                    }
                }
            }

            // Sub-pixel smooth thumb
            float thumbSize = (_dragging || _hovered) ? 14f : 11f;
            float thumbX = pad + fillW - thumbSize / 2f;
            float thumbY = (Height - thumbSize) / 2f;

            using (SolidBrush outer = new SolidBrush(_muted ? _palette.MutedColor : _palette.Accent))
            {
                g.FillEllipse(outer, thumbX, thumbY, thumbSize, thumbSize);
            }

            float innerSize = Math.Max(2f, thumbSize - 6f);
            using (SolidBrush center = new SolidBrush(Color.White))
            {
                g.FillEllipse(center, thumbX + 3f, thumbY + 3f, innerSize, innerSize);
            }
        }
    }
}
