using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>现代分段式选项卡（v3.1 自绘）：顶部圆角胶囊页签（选中浅蓝底 + 强调色加粗，悬停浅灰底），
    /// 下方内容区为无边框 Panel（不再使用原生 TabControl 的 3D 边框、页签竖线与滚动条）。
    /// 全部像素按 LogicalToDeviceUnits 换算，融入现有 UiDpi。</summary>
    public class UiTabs : Control
    {
        private sealed class Page
        {
            public string Text;
            public Panel Body;
            public Rectangle TabRect;
        }

        private readonly List<Page> _pages = new List<Page>();
        private int _selected = -1;
        private int _hover = -1;

        /// <summary>切换页签前触发，可取消（例如锁定的「文件」页）。</summary>
        public event EventHandler<TabSelectingEventArgs> Selecting;

        public UiTabs()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.WindowBack;
            TabStop = false;
            HandleCreated += delegate { PerformLayout(); Invalidate(); };
        }

        public int TabCount { get { return _pages.Count; } }

        public int SelectedIndex
        {
            get { return _selected; }
            set
            {
                if (value < 0 || value >= _pages.Count) return;
                if (_selected == value) return;
                if (!_pages[value].Body.Enabled) return;
                TabSelectingEventArgs args = new TabSelectingEventArgs(value);
                if (Selecting != null) Selecting(this, args);
                if (args.Cancel) return;
                _selected = value;
                for (int i = 0; i < _pages.Count; i++) _pages[i].Body.Visible = i == _selected;
                if (_selected >= 0 && _selected < _pages.Count) _pages[_selected].Body.BringToFront();
                Invalidate();
            }
        }

        public Panel AddPage(string text)
        {
            var body = new Panel();
            body.BackColor = UiTheme.CardBack;
            body.Visible = false;
            body.Location = new Point(0, HeaderHeight);
            body.Size = new Size(ClientSize.Width, Math.Max(0, ClientSize.Height - HeaderHeight));
            body.Anchor = AnchorStyles.Top | AnchorStyles.Bottom | AnchorStyles.Left | AnchorStyles.Right;
            Controls.Add(body);
            Page p = new Page();
            p.Text = text ?? "";
            p.Body = body;
            _pages.Add(p);
            if (_selected < 0) { _selected = 0; body.Visible = true; }
            PerformLayout();
            Invalidate();
            return body;
        }

        public Panel GetPage(int i) { return i >= 0 && i < _pages.Count ? _pages[i].Body : null; }
        public string GetPageText(int i) { return i >= 0 && i < _pages.Count ? _pages[i].Text : ""; }
        public void SetPageText(int i, string text)
        {
            if (i < 0 || i >= _pages.Count) return;
            _pages[i].Text = text ?? "";
            PerformLayout();
            Invalidate();
        }

        private int HeaderHeight { get { return LogicalToDeviceUnits(34); } }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            int hh = HeaderHeight;
            for (int i = 0; i < _pages.Count; i++)
            {
                Panel b = _pages[i].Body;
                b.Location = new Point(0, hh);
                b.Size = new Size(Math.Max(0, ClientSize.Width), Math.Max(0, ClientSize.Height - hh));
            }
            LayoutTabs();
        }

        private void LayoutTabs()
        {
            int x = LogicalToDeviceUnits(2);
            int y = LogicalToDeviceUnits(3);
            int h = LogicalToDeviceUnits(28);
            int gap = LogicalToDeviceUnits(4);
            using (Font bold = new Font(Font, FontStyle.Bold))
            {
                for (int i = 0; i < _pages.Count; i++)
                {
                    Font f = i == _selected ? bold : Font;
                    int tw = TextRenderer.MeasureText(_pages[i].Text, f).Width;
                    int w = tw + LogicalToDeviceUnits(24);
                    _pages[i].TabRect = new Rectangle(x, y, w, h);
                    x += w + gap;
                }
            }
        }

        private int HitTab(Point pt)
        {
            for (int i = 0; i < _pages.Count; i++)
                if (_pages[i].TabRect.Contains(pt)) return i;
            return -1;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            int h = HitTab(e.Location);
            if (h != _hover)
            {
                _hover = h;
                Cursor = h >= 0 ? Cursors.Hand : Cursors.Default;
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hover != -1) { _hover = -1; Cursor = Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            int h = HitTab(e.Location);
            if (h >= 0) SelectedIndex = h;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.CardBack);
            using (Font bold = new Font(Font, FontStyle.Bold))
            {
                for (int i = 0; i < _pages.Count; i++)
                {
                    Page p = _pages[i];
                    bool sel = i == _selected;
                    if (p.TabRect.Width <= 0) LayoutTabs();
                    bool dis = !p.Body.Enabled;
                    bool hov = i == _hover && !sel && !dis;
                    Rectangle r = p.TabRect;
                    if (r.Width <= 0) continue;
                    int rad = LogicalToDeviceUnits(8);
                    if (sel || hov)
                    {
                        GraphicsPath gp = UiTheme.RoundedPath(r, rad);
                        try
                        {
                            Color bg = dis ? Color.FromArgb(0xEF, 0xEF, 0xEF)
                                : (sel ? UiTheme.AccentSoft : Color.FromArgb(0xF2, 0xF2, 0xF2));
                            using (SolidBrush b = new SolidBrush(bg)) g.FillPath(b, gp);
                        }
                        finally { gp.Dispose(); }
                    }
                    Font f = sel ? bold : Font;
                    Color c = dis ? UiTheme.TextDisabled : (sel ? UiTheme.Accent : UiTheme.TextPrimary);
                    TextRenderer.DrawText(g, p.Text, f, r, c,
                        TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    if (sel)
                    {
                        int bw = LogicalToDeviceUnits(18);
                        int bh = LogicalToDeviceUnits(2);
                        Rectangle bar = new Rectangle(r.Left + (r.Width - bw) / 2, r.Bottom - bh - LogicalToDeviceUnits(3), bw, bh);
                        using (GraphicsPath bp = UiTheme.RoundedPath(bar, bh / 2))
                        using (SolidBrush sb = new SolidBrush(UiTheme.Accent))
                            g.FillPath(sb, bp);
                    }
                }
            }
        }
    }

    /// <summary>选项卡切换前事件参数（Cancel=true 阻止切换）。</summary>
    public class TabSelectingEventArgs : EventArgs
    {
        public int Index;
        public bool Cancel;
        public TabSelectingEventArgs(int index) { Index = index; }
    }
}
