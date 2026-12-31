using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>
    /// 统一风格的圆角进度条（v3.0 方案 A）：浅灰圆角底轨 + 强调色圆角填充 + 条内文字（单行居中，可两行），
    /// 支持滚动动画（替代原 ProgressBarStyle.Marquee）。保留 ProgressBar 的 Minimum/Maximum/Value API。
    /// </summary>
    public class UiProgressBar : ProgressBar
    {
        private string _line1;
        private string _line2;
        private Font _textFont;
        private bool _marquee;
        private int _marqueeOffset;
        private Timer _timer;

        public UiProgressBar()
        {
            SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        /// <summary>条内文字字体；null 用控件字体。</summary>
        public Font TextFont
        {
            get { return _textFont; }
            set { _textFont = value; Invalidate(); }
        }

        public void SetText(string line1, string line2)
        {
            _line1 = line1;
            _line2 = line2;
            Invalidate();
        }

        public void ClearText() { SetText(null, null); }

        public void SetMarquee(bool marquee)
        {
            if (_marquee == marquee) return;
            _marquee = marquee;
            if (marquee)
            {
                if (_timer == null)
                {
                    _timer = new Timer();
                    _timer.Interval = 40;
                    _timer.Tick += delegate
                    {
                        _marqueeOffset = (_marqueeOffset + 8) % Math.Max(1, ClientSize.Width + 40);
                        Invalidate();
                    };
                }
                _timer.Start();
            }
            else if (_timer != null) _timer.Stop();
            Invalidate();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Invalidate();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _timer != null) { _timer.Stop(); _timer.Dispose(); _timer = null; }
            base.Dispose(disposing);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            if (Width <= 0 || Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color outer = Color.White;
            Control p = Parent;
            while (p != null)
            {
                if (p.BackColor.A == 255 && p.GetType() != typeof(ProgressBar)) { outer = p.BackColor; break; }
                p = p.Parent;
            }
            g.Clear(outer);
            int w = ClientSize.Width, h = ClientSize.Height;
            int r = LogicalToDeviceUnits(6);
            Rectangle rc = new Rectangle(1, 1, Math.Max(1, w - 2), Math.Max(1, h - 2));
            GraphicsPath path = UiTheme.RoundedPath(rc, r);
            try
            {
                using (SolidBrush track = new SolidBrush(Color.FromArgb(0xE6, 0xE6, 0xE6))) g.FillPath(track, path);
                if (_marquee)
                {
                    int bw = Math.Max(LogicalToDeviceUnits(48), w / 3);
                    int x = _marqueeOffset % Math.Max(1, w + bw) - bw;
                    Region old = g.Clip;
                    g.SetClip(path, CombineMode.Intersect);
                    if (x < w && x + bw > 0)
                    {
                        using (SolidBrush mb = new SolidBrush(UiTheme.Accent))
                            g.FillRectangle(mb, Math.Max(0, x), 0, Math.Min(w, x + bw) - Math.Max(0, x), h);
                    }
                    g.Clip = old;
                    using (Pen bp = new Pen(UiTheme.CardBorder, 1f)) g.DrawPath(bp, path);
                }
                else
                {
                    int min = Minimum, max = Maximum, val = Value;
                    if (max > min && val > min)
                    {
                        int fillW = (int)Math.Round((w - 2) * Math.Min(1.0, (val - min) / (double)(max - min)));
                        if (fillW > 0)
                        {
                            g.SetClip(path, CombineMode.Intersect);
                            using (SolidBrush fb = new SolidBrush(UiTheme.Accent))
                                g.FillRectangle(fb, 1, 1, fillW, h - 2);
                            g.ResetClip();
                        }
                    }
                    using (Pen bp = new Pen(UiTheme.CardBorder, 1f)) g.DrawPath(bp, path);
                }
            }
            finally { path.Dispose(); }

            if (_marquee) return;
            bool has1 = !string.IsNullOrEmpty(_line1), has2 = !string.IsNullOrEmpty(_line2);
            if (!has1 && !has2) return;
            Font f = _textFont ?? Font;
            int pad = LogicalToDeviceUnits(8);
            if (has1 && !has2)
            {
                TextRenderer.DrawText(g, _line1, f, new Rectangle(pad, 0, w - pad * 2, h), UiTheme.TextPrimary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine
                    | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                return;
            }
            int lh = TextRenderer.MeasureText("国Ag", f).Height;
            if (lh * 2 > h) lh = h / 2;
            int y1 = (h - lh * 2) / 2;
            if (has1) TextRenderer.DrawText(g, _line1, f, new Rectangle(pad, y1, w - pad * 2, lh), UiTheme.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
            if (has2) TextRenderer.DrawText(g, _line2, f, new Rectangle(pad, y1 + lh, w - pad * 2, lh), UiTheme.TextPrimary,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.SingleLine | TextFormatFlags.NoPrefix);
        }
    }
}
