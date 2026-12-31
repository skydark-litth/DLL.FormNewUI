using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>现代自绘表格列表（v3.1）：无外框、浅灰圆角表头加粗、行高 30、悬停浅灰、选中浅蓝、细滚动条，
    /// 支持列宽拖动、右键菜单、双击、拖放与悬停多行提示。全部像素按 LogicalToDeviceUnits 换算，融入现有 UiDpi。</summary>
    public class UiList : Control
    {
        public sealed class Column
        {
            public string Text;
            public int Width;          // 逻辑像素
            public bool Stretch;       // 末列是否拉伸填满
        }

        public sealed class ColumnCollection
        {
            private readonly List<Column> _list = new List<Column>();
            public int Count { get { return _list.Count; } }
            public Column this[int i] { get { return _list[i]; } }
            public void Add(string text, int width) { _list.Add(new Column { Text = text, Width = width }); }
            public void Add(string text, int width, bool stretch) { _list.Add(new Column { Text = text, Width = width, Stretch = stretch }); }
        }

        private sealed class Row
        {
            public string[] Cells;
            public string Tip = "";
            public bool Selected;
        }

        public readonly ColumnCollection Columns = new ColumnCollection();
        private readonly List<Row> _rows = new List<Row>();
        private int _hoverRow = -1;
        private int _scroll;
        private bool _dragScroll;
        private int _dragScrollY;
        private int _dragScrollStart;
        private int _dragCol = -1;
        private int _dragStartX;
        private int _dragStartW;
        private int _dragStartWpx;
        private ToolTip _tip;

        /// <summary>选中行变化（多选时每次点击后触发一次）。</summary>
        public event EventHandler SelectedIndexChanged;
        /// <summary>用户拖动列标题边界改变了列宽。</summary>
        public event EventHandler ColumnWidthChanged;

        public UiList()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.CardBack;
            TabStop = true;
        }

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Up || k == Keys.Down || k == Keys.Home || k == Keys.End) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (e.KeyCode == Keys.Up || e.KeyCode == Keys.Down)
            {
                int cur = SelectedIndex;
                int next = cur < 0 ? 0 : Math.Max(0, Math.Min(_rows.Count - 1, cur + (e.KeyCode == Keys.Up ? -1 : 1)));
                if (_rows.Count == 0) return;
                SetSelected(next, true);
                EnsureVisible(next);
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                e.Handled = true;
            }
        }

        private void EnsureVisible(int row)
        {
            if (row < 0 || row >= _rows.Count) return;
            int view = ClientSize.Height - HeaderHeight - (ShowFrame ? LogicalToDeviceUnits(2) : 0);
            int y = row * RowHeight;
            if (y < _scroll) _scroll = y;
            else if (y + RowHeight > _scroll + view) _scroll = y + RowHeight - view;
            ClampScroll();
            Invalidate();
        }

        public bool MultiSelect { get; set; }
        /// <summary>是否自绘 1px 圆角外框（表头贴紧框内顶边，用于不在卡片边缘上的独立列表）。</summary>
        public bool ShowFrame { get; set; }

        /// <summary>是否紧贴外部卡片描边（表头圆角与卡片同弧度、直接画在控件边缘，用于队列等贴边卡片列表）。</summary>
        public bool CardEdge { get; set; }
        public int RowCount { get { return _rows.Count; } }

        public int SelectedIndex
        {
            get
            {
                for (int i = 0; i < _rows.Count; i++) if (_rows[i].Selected) return i;
                return -1;
            }
        }

        public List<int> SelectedIndices
        {
            get
            {
                var l = new List<int>();
                for (int i = 0; i < _rows.Count; i++) if (_rows[i].Selected) l.Add(i);
                return l;
            }
        }

        public void ClearRows()
        {
            _rows.Clear();
            _hoverRow = -1;
            _scroll = 0;
            Invalidate();
        }

        public void AddRow(string[] cells, string tip)
        {
            Row r = new Row();
            r.Cells = cells ?? new string[0];
            r.Tip = tip ?? "";
            _rows.Add(r);
            Invalidate();
        }

        public void SetCell(int row, int col, string text)
        {
            if (row < 0 || row >= _rows.Count) return;
            Row r = _rows[row];
            if (col < 0 || col >= r.Cells.Length) return;
            if (r.Cells[col] == text) return;
            r.Cells[col] = text;
            InvalidateRow(row);
        }

        public void SetTip(int row, string tip)
        {
            if (row < 0 || row >= _rows.Count) return;
            _rows[row].Tip = tip ?? "";
        }

        public void SetSelected(int row, bool selected)
        {
            if (row < 0 || row >= _rows.Count) return;
            if (!MultiSelect)
            {
                for (int i = 0; i < _rows.Count; i++) _rows[i].Selected = i == row && selected;
            }
            else _rows[row].Selected = selected;
            Invalidate();
        }

        public void ClearSelection()
        {
            for (int i = 0; i < _rows.Count; i++) _rows[i].Selected = false;
            Invalidate();
        }

        private int HeaderHeight { get { return LogicalToDeviceUnits(34); } }
        private int RowHeight { get { return LogicalToDeviceUnits(30); } }
        private int PadX { get { return LogicalToDeviceUnits(8); } }
        private int ScrollBarW { get { return LogicalToDeviceUnits(6); } }

        private int[] ColumnWidthsPx()
        {
            int n = Columns.Count;
            int[] w = new int[n];
            int total = 0;
            for (int i = 0; i < n; i++)
            {
                w[i] = Math.Max(LogicalToDeviceUnits(24), LogicalToDeviceUnits(Columns[i].Width));
                total += w[i];
            }
            // 末列拉伸：不足宽度时补足；超宽时按用户拖动宽度出现横向裁剪
            if (n > 0 && total < ClientSize.Width)
            {
                int last = n - 1;
                if (Columns[last].Stretch) w[last] += ClientSize.Width - total;
                else if (total < ClientSize.Width) w[last] += ClientSize.Width - total;
            }
            return w;
        }

        private int ContentHeight { get { return _rows.Count * RowHeight; } }

        private bool NeedVScroll { get { return ContentHeight > ClientSize.Height - HeaderHeight - (ShowFrame ? LogicalToDeviceUnits(2) : 0); } }

        private void ClampScroll()
        {
            int view = ClientSize.Height - HeaderHeight - (ShowFrame ? LogicalToDeviceUnits(2) : 0);
            int max = Math.Max(0, ContentHeight - view);
            if (_scroll < 0) _scroll = 0;
            if (_scroll > max) _scroll = max;
        }

        private int RowAt(Point pt)
        {
            int fy = ShowFrame ? LogicalToDeviceUnits(1) : 0;
            if (pt.Y < fy + HeaderHeight) return -1;
            int idx = (pt.Y - fy - HeaderHeight + _scroll) / RowHeight;
            if (idx < 0 || idx >= _rows.Count) return -1;
            return idx;
        }

        private int HeaderHit(Point pt, out int col)
        {
            col = -1;
            int fh = ShowFrame ? LogicalToDeviceUnits(1) : 0;
            if (pt.Y > fh + HeaderHeight) return -1;
            int[] w = ColumnWidthsPx();
            int x = 0;
            int tol = LogicalToDeviceUnits(5);
            for (int i = 0; i < w.Length; i++)
            {
                x += w[i];
                if (Math.Abs(pt.X - x) <= tol) { col = i; return col; }
            }
            return -1;
        }

        private void InvalidateRow(int row)
        {
            if (!IsHandleCreated) return;
            int fy = ShowFrame ? LogicalToDeviceUnits(1) : 0;
            Rectangle r = new Rectangle(0, fy + HeaderHeight + row * RowHeight - _scroll, ClientSize.Width, RowHeight);
            Invalidate(r);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragScroll)
            {
                int view = ClientSize.Height - HeaderHeight - (ShowFrame ? LogicalToDeviceUnits(2) : 0);
                int max = Math.Max(1, ContentHeight - view);
                int barH = Math.Max(LogicalToDeviceUnits(24), (int)(view * (double)view / ContentHeight));
                int track = Math.Max(1, view - barH);
                _scroll = _dragScrollStart + (int)((e.Y - _dragScrollY) * (double)max / track);
                ClampScroll();
                Invalidate();
                return;
            }
            if (_dragCol >= 0)
            {
                int dx = e.X - _dragStartX;
                if (dx != 0)
                {
                    int nwpx = Math.Max(LogicalToDeviceUnits(24), _dragStartWpx + dx);
                    int nw = Math.Max(24, (int)Math.Round(nwpx * 96.0 / Math.Max(96, DeviceDpi)));
                    if (nw != Columns[_dragCol].Width)
                    {
                        Columns[_dragCol].Width = nw;
                        Invalidate();
                        if (ColumnWidthChanged != null) ColumnWidthChanged(this, EventArgs.Empty);
                    }
                }
                return;
            }
            int c;
            if (HeaderHit(e.Location, out c) >= 0)
            {
                Cursor = Cursors.VSplit;
            }
            else Cursor = Cursors.Default;

            int r = RowAt(e.Location);
            if (r != _hoverRow)
            {
                _hoverRow = r;
                Invalidate();
                if (_tip == null) _tip = new ToolTip();
                _tip.SetToolTip(this, r >= 0 ? _rows[r].Tip : "");
            }
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            if (_hoverRow != -1) { _hoverRow = -1; Invalidate(); }
            Cursor = Cursors.Default;
        }

        private bool InScrollBar(Point pt)
        {
            if (!NeedVScroll) return false;
            return pt.X >= ClientSize.Width - ScrollBarW - LogicalToDeviceUnits(8);
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button == MouseButtons.Left && InScrollBar(e.Location))
            {
                _dragScroll = true;
                _dragScrollY = e.Y;
                _dragScrollStart = _scroll;
                Capture = true;
                return;
            }
            if (e.Button == MouseButtons.Right)
            {
                int r0 = RowAt(e.Location);
                if (r0 >= 0 && !_rows[r0].Selected)
                {
                    SetSelected(r0, true);
                    if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                }
                return;
            }
            if (e.Button != MouseButtons.Left) return;
            int c;
            if (HeaderHit(e.Location, out c) >= 0)
            {
                _dragCol = c;
                _dragStartX = e.X;
                _dragStartW = Columns[c].Width;
                int[] wpx = ColumnWidthsPx();
                _dragStartWpx = wpx[c];
                Capture = true;
                return;
            }
            int r = RowAt(e.Location);
            if (r < 0) return;
            bool ctrl = (ModifierKeys & Keys.Control) == Keys.Control;
            if (MultiSelect && ctrl)
            {
                _rows[r].Selected = !_rows[r].Selected;
            }
            else if (MultiSelect)
            {
                for (int i = 0; i < _rows.Count; i++) _rows[i].Selected = i == r;
            }
            else
            {
                for (int i = 0; i < _rows.Count; i++) _rows[i].Selected = i == r;
            }
            Invalidate();
            if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragCol >= 0)
            {
                _dragCol = -1;
                Capture = false;
                Cursor = Cursors.Default;
            }
            if (_dragScroll) { _dragScroll = false; Capture = false; }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!NeedVScroll) return;
            int step = RowHeight * 3;
            _scroll -= Math.Sign(e.Delta) * step;
            ClampScroll();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            ClampScroll();
            Invalidate();
        }

        /// <summary>
        /// CardEdge 模式：整个控件就是一张圆角卡片（白底 + 浅灰圆角表头 + 1px 圆角描边 + 行区 + 细滚动条）。
        /// 表头与描边同属一次绘制，不存在「列表控件与卡片分组两层边框」之间的缝隙。
        /// </summary>
        private void DrawAsCard(Graphics g, int w, int h)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int rad = LogicalToDeviceUnits(UiTheme.CardRadius);
            int hh = HeaderHeight;
            // 1) 整张卡片白底（圆角内清底）
            using (GraphicsPath card = UiTheme.RoundedPath(new Rectangle(0, 0, w, h), rad))
            using (SolidBrush wb = new SolidBrush(UiTheme.CardBack))
                g.FillPath(wb, card);
            // 2) 表头浅灰底：顶部跟随卡片圆角、底部直角
            int inner = Math.Max(0, rad - LogicalToDeviceUnits(1));
            Rectangle hr = new Rectangle(LogicalToDeviceUnits(1), LogicalToDeviceUnits(1),
                Math.Max(0, w - LogicalToDeviceUnits(2)), hh - LogicalToDeviceUnits(1));
            using (GraphicsPath hp = UiTheme.RoundedPath(hr, inner))
            using (SolidBrush hb = new SolidBrush(Color.FromArgb(0xF5, 0xF6, 0xF8)))
            {
                g.FillPath(hb, hp);
                if (inner > 0) g.FillRectangle(hb, hr.Left, hr.Top + inner, hr.Width, hr.Height - inner);
            }
            int[] cw = ColumnWidthsPx();
            int fx = LogicalToDeviceUnits(1), fw = Math.Max(0, w - LogicalToDeviceUnits(2));
            using (Font bold = new Font(Font, FontStyle.Bold))
            {
                int x = fx;
                for (int i = 0; i < Columns.Count; i++)
                {
                    Rectangle cr = new Rectangle(x + PadX, 0, Math.Max(0, cw[i] - PadX * 2), hh);
                    TextRenderer.DrawText(g, Columns[i].Text, bold, cr, UiTheme.TextPrimary,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    x += cw[i];
                }
            }
            DrawHeaderDividers(g, cw, fx, LogicalToDeviceUnits(1), hh);
            using (Pen div = new Pen(UiTheme.Divider)) g.DrawLine(div, fx, hh - 1, fx + fw, hh - 1);

            // 3) 行区
            int bottomInset = LogicalToDeviceUnits(1);
            Rectangle body = new Rectangle(fx, hh, fw, Math.Max(0, h - hh - bottomInset));
            Region old = g.Clip;
            g.SetClip(body);
            int rh = RowHeight;
            int first = Math.Max(0, _scroll / rh);
            for (int i = first; i < _rows.Count; i++)
            {
                int y = hh + i * rh - _scroll;
                if (y > h) break;
                Row row = _rows[i];
                Rectangle rr = new Rectangle(fx, y, fw, rh);
                Color bg = UiTheme.CardBack;
                if (row.Selected) bg = UiTheme.AccentSoft;
                else if (i == _hoverRow) bg = Color.FromArgb(0xF7, 0xF7, 0xF7);
                if (bg != UiTheme.CardBack)
                {
                    using (SolidBrush sb = new SolidBrush(bg)) g.FillRectangle(sb, rr);
                }
                int x = fx;
                for (int c = 0; c < Columns.Count && c < row.Cells.Length; c++)
                {
                    Rectangle cr = new Rectangle(x + PadX, y, Math.Max(0, cw[c] - PadX * 2), rh);
                    TextRenderer.DrawText(g, row.Cells[c] ?? "", Font, cr, UiTheme.TextPrimary,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    x += cw[c];
                }
                using (Pen sep = new Pen(Color.FromArgb(0xF0, 0xF0, 0xF0))) g.DrawLine(sep, fx, y + rh - 1, fx + fw, y + rh - 1);
            }
            g.Clip = old;

            // 4) 细滚动条
            if (NeedVScroll)
            {
                int view = h - hh - bottomInset * 2;
                int max = Math.Max(1, ContentHeight - view);
                int barH = Math.Max(LogicalToDeviceUnits(24), (int)(view * (double)view / ContentHeight));
                int barY = hh + (int)((view - barH) * (_scroll / (double)max));
                int bx = fx + fw - ScrollBarW - LogicalToDeviceUnits(2);
                using (GraphicsPath sp = UiTheme.RoundedPath(new Rectangle(bx, barY, ScrollBarW, barH), ScrollBarW / 2))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(0xC8, 0xC8, 0xC8)))
                    g.FillPath(sb, sp);
            }
            // 5) 卡片 1px 圆角描边（内缩 1 设备像素）
            Rectangle rcS = new Rectangle(1, 1, Math.Max(1, w - 2), Math.Max(1, h - 2));
            using (GraphicsPath fp = UiTheme.RoundedPath(rcS, Math.Max(2, rad - 1)))
            using (Pen pen = new Pen(UiTheme.CardBorder, 1f))
                g.DrawPath(pen, fp);
        }

        /// <summary>表头列间分隔线：在每列右缘画一条上下留白的灰色细线（末列不画），让各列标题有明确区分。</summary>
        private void DrawHeaderDividers(Graphics g, int[] cw, int fx, int fy, int hh)
        {
            int inset = LogicalToDeviceUnits(7);
            using (Pen pen = new Pen(Color.FromArgb(0xD8, 0xD9, 0xDC)))
            {
                int x = fx;
                for (int i = 0; i < Columns.Count - 1; i++)
                {
                    x += cw[i];
                    g.DrawLine(pen, x, fy + inset, x, fy + hh - inset);
                }
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            if (CardEdge)
            {
                DrawAsCard(g, w, h);
                return;
            }
            g.Clear(UiTheme.CardBack);
            int frame = ShowFrame ? LogicalToDeviceUnits(1) : 0;
            int hh = HeaderHeight;
            int[] cw = ColumnWidthsPx();
            int totalW = 0;
            for (int i = 0; i < cw.Length; i++) totalW += cw[i];

            // 表头：浅灰底（顶部圆角），加粗文字；ShowFrame 时贴紧外框内缘
            int fx = frame, fy = frame, fw = w - frame * 2;
            Rectangle hr = new Rectangle(fx, fy, fw, hh);
            // CardEdge：表头顶角与卡片描边内缘同弧度（CardRadius-1），与卡片圆角严丝合缝
            int headR = CardEdge ? Math.Max(0, LogicalToDeviceUnits(UiTheme.CardRadius - 1))
                : Math.Min(LogicalToDeviceUnits(8), hh / 2);
            using (GraphicsPath hp = UiTheme.RoundedPath(hr, headR))
            using (SolidBrush hb = new SolidBrush(Color.FromArgb(0xF5, 0xF6, 0xF8)))
            {
                g.FillPath(hb, hp);
                // 只保留上半圆角：下半用矩形补齐
                if (headR > 0) g.FillRectangle(hb, fx, fy + headR, fw, hh - headR);
            }
            using (Font bold = new Font(Font, FontStyle.Bold))
            {
                int x = fx;
                for (int i = 0; i < Columns.Count; i++)
                {
                    Rectangle cr = new Rectangle(x + PadX, fy, Math.Max(0, cw[i] - PadX * 2), hh);
                    TextRenderer.DrawText(g, Columns[i].Text, bold, cr, UiTheme.TextPrimary,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    x += cw[i];
                }
            }
            DrawHeaderDividers(g, cw, fx, fy, hh);
            using (Pen div = new Pen(UiTheme.Divider)) g.DrawLine(div, fx, fy + hh - 1, fx + fw, fy + hh - 1);

            // 行区裁剪
            Rectangle body = new Rectangle(fx, fy + hh, fw, h - fy - hh - frame);
            Region old = g.Clip;
            g.SetClip(body);
            int rh = RowHeight;
            int first = Math.Max(0, _scroll / rh);
            for (int i = first; i < _rows.Count; i++)
            {
                int y = fy + hh + i * rh - _scroll;
                if (y > h) break;
                Row row = _rows[i];
                Rectangle rr = new Rectangle(fx, y, fw, rh);
                Color bg = UiTheme.CardBack;
                if (row.Selected) bg = UiTheme.AccentSoft;
                else if (i == _hoverRow) bg = Color.FromArgb(0xF7, 0xF7, 0xF7);
                if (bg != UiTheme.CardBack)
                {
                    using (SolidBrush sb = new SolidBrush(bg)) g.FillRectangle(sb, rr);
                }
                int x = fx;
                for (int c = 0; c < Columns.Count && c < row.Cells.Length; c++)
                {
                    Rectangle cr = new Rectangle(x + PadX, y, Math.Max(0, cw[c] - PadX * 2), rh);
                    TextRenderer.DrawText(g, row.Cells[c] ?? "", Font, cr,
                        row.Selected ? UiTheme.TextPrimary : UiTheme.TextPrimary,
                        TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    x += cw[c];
                }
                using (Pen sep = new Pen(Color.FromArgb(0xF0, 0xF0, 0xF0))) g.DrawLine(sep, fx, y + rh - 1, fx + fw, y + rh - 1);
            }
            g.Clip = old;

            // 细滚动条
            if (NeedVScroll)
            {
                int view = h - hh - frame * 2;
                int max = Math.Max(1, ContentHeight - view);
                int barH = Math.Max(LogicalToDeviceUnits(24), (int)(view * (double)view / ContentHeight));
                int barY = fy + hh + (int)((view - barH) * (_scroll / (double)max));
                int bx = fx + fw - ScrollBarW - LogicalToDeviceUnits(2);
                using (GraphicsPath sp = UiTheme.RoundedPath(new Rectangle(bx, barY, ScrollBarW, barH), ScrollBarW / 2))
                using (SolidBrush sb = new SolidBrush(Color.FromArgb(0xC8, 0xC8, 0xC8)))
                    g.FillPath(sb, sp);
            }

            // 外框：1px 圆角细描边（ShowFrame）
            if (ShowFrame && w > 2 && h > 2)
            {
                Rectangle fr = new Rectangle(0, 0, w - 1, h - 1);
                using (GraphicsPath fp = UiTheme.RoundedPath(fr, LogicalToDeviceUnits(8)))
                using (Pen pen = new Pen(UiTheme.CardBorder, 1f))
                    g.DrawPath(pen, fp);
            }
        }
    }
}
