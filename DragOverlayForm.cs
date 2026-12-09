using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace GravitySound
{
    public sealed class DragOverlayForm : Form
    {
        private string _appName;
        private string _targetDeviceName;
        private Image _appIcon;
        private ThemePalette _palette;

        protected override bool ShowWithoutActivation
        {
            get { return true; }
        }

        protected override CreateParams CreateParams
        {
            get
            {
                CreateParams cp = base.CreateParams;
                cp.ExStyle |= NativeMethods.WS_EX_TOOLWINDOW
                            | NativeMethods.WS_EX_TOPMOST
                            | NativeMethods.WS_EX_NOACTIVATE
                            | NativeMethods.WS_EX_TRANSPARENT
                            | NativeMethods.WS_EX_LAYERED;
                return cp;
            }
        }

        public DragOverlayForm(ThemePalette palette)
        {
            _palette = palette;
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.Manual;
            ShowInTaskbar = false;
            TopMost = true;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint, true);
            Opacity = 0.92;
            Size = new Size(236, 52);
            BackColor = palette.CardBack;
        }

        public void BeginDragPreview(string appName, Image icon, ThemePalette palette, Point screenPoint)
        {
            _appName = appName ?? "Application";
            _appIcon = icon;
            _targetDeviceName = null;
            _palette = palette;
            BackColor = palette.CardBack;
            UpdatePosition(screenPoint);
            if (!Visible)
            {
                Show();
            }
            Invalidate();
        }

        public void UpdateDragTarget(string targetDeviceName, Point screenPoint)
        {
            bool changed = !string.Equals(_targetDeviceName, targetDeviceName, StringComparison.Ordinal);
            _targetDeviceName = targetDeviceName;
            UpdatePosition(screenPoint);
            if (changed)
            {
                Invalidate();
            }
        }

        private void UpdatePosition(Point screenPoint)
        {
            Location = new Point(screenPoint.X + 14, screenPoint.Y - 26);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            base.OnPaint(e);
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = System.Drawing.Text.TextRenderingHint.ClearTypeGridFit;

            Rectangle rect = new Rectangle(1, 1, Width - 3, Height - 3);
            bool hasTarget = !string.IsNullOrEmpty(_targetDeviceName);

            using (GraphicsPath path = GravityTheme.CreateRoundedRect(rect, 10))
            using (SolidBrush bg = new SolidBrush(hasTarget ? _palette.DropZoneFill : _palette.CardBack))
            using (Pen border = new Pen(hasTarget ? _palette.Accent : _palette.BorderColor, hasTarget ? 2f : 1.2f))
            {
                g.FillPath(bg, path);
                g.DrawPath(border, path);
            }

            int textX = 12;
            if (_appIcon != null)
            {
                g.DrawImage(_appIcon, new Rectangle(12, 14, 24, 24));
                textX = 44;
            }

            using (Font titleFont = new Font("Segoe UI", 9f, FontStyle.Bold))
            using (Font subFont = new Font("Segoe UI", 8f, FontStyle.Regular))
            using (SolidBrush titleBrush = new SolidBrush(_palette.TextPrimary))
            using (SolidBrush subBrush = new SolidBrush(hasTarget ? _palette.Accent : _palette.TextSecondary))
            {
                string title = _appName.Length > 22 ? _appName.Substring(0, 20) + "..." : _appName;
                g.DrawString(title, titleFont, titleBrush, new PointF(textX, 8));

                string sub = hasTarget
                    ? "Drop -> " + (_targetDeviceName.Length > 18 ? _targetDeviceName.Substring(0, 16) + "..." : _targetDeviceName)
                    : "Drag onto an output source";
                g.DrawString(sub, subFont, subBrush, new PointF(textX, 27));
            }
        }
    }
}
