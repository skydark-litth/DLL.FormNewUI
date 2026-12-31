using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>
    /// 现代自绘下拉框（v3.2）：圆角浅边框 + 右侧矢量箭头 + 自绘下拉列表（圆角浮层、悬停浅蓝、选中强调色加粗、可滚轮滚动）。
    /// 支持 DropDownList（只选）与 DropDown（可输入，内部无边框 TextBox）两种模式；
    /// 常用成员与 ComboBox 对齐：Items / SelectedIndex / SelectedItem / Text / DropDownStyle /
    /// SelectedIndexChanged / SelectionChangeCommitted / TextChanged / DropDown / KeyDown / Leave。
    /// 下拉浮层为不抢焦点的无激活弹窗（WS_EX_NOACTIVATE），因此不会触发输入框的 Leave。
    /// 像素统一按 LogicalToDeviceUnits 换算。
    /// </summary>
    public class UiCombo : Control
    {
        // ---------------- 项集合 ----------------
        public sealed class ItemCollection
        {
            private readonly List<string> _items = new List<string>();
            private readonly UiCombo _owner;
            internal ItemCollection(UiCombo owner) { _owner = owner; }
            public int Count { get { return _items.Count; } }
            public string this[int index] { get { return _items[index]; } }
            public void Add(string item)
            {
                _items.Add(item ?? "");
                _owner.OnItemsChanged();
            }
            public void AddRange(string[] items)
            {
                if (items == null) return;
                for (int i = 0; i < items.Length; i++) _items.Add(items[i] ?? "");
                _owner.OnItemsChanged();
            }
            public void Clear()
            {
                _items.Clear();
                _owner.OnItemsCleared();
            }
            public int IndexOf(string item)
            {
                for (int i = 0; i < _items.Count; i++)
                    if (string.Equals(_items[i], item, StringComparison.Ordinal)) return i;
                return -1;
            }
            public bool Contains(string item) { return IndexOf(item) >= 0; }
            internal string[] ToArray() { return _items.ToArray(); }
        }

        // ---------------- 下拉浮层 ----------------
        private sealed class ComboPopup : Form
        {
            private readonly UiCombo _owner;
            private int _hover = -1;
            private int _scroll;
            private const int MaxRows = 10;

            public ComboPopup(UiCombo owner)
            {
                _owner = owner;
                FormBorderStyle = FormBorderStyle.None;
                ShowInTaskbar = false;
                StartPosition = FormStartPosition.Manual;
                BackColor = UiTheme.CardBack;
                DoubleBuffered = true;
                SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                    | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            }

            protected override bool ShowWithoutActivation { get { return true; } }

            private const int WM_MOUSEACTIVATE = 0x0021;
            private const int MA_NOACTIVATE = 3;

            /// <summary>
            /// 拦截 WM_MOUSEACTIVATE 返回 MA_NOACTIVATE：点击下拉项时不激活浮层，
            /// 避免主窗体收到 Deactivate 后把浮层提前关闭，导致「下拉无法选择任何选项」。
            /// </summary>
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_MOUSEACTIVATE) { m.Result = (IntPtr)MA_NOACTIVATE; return; }
                base.WndProc(ref m);
            }

            protected override CreateParams CreateParams
            {
                get
                {
                    CreateParams cp = base.CreateParams;
                    cp.ExStyle |= 0x08000000;   // WS_EX_NOACTIVATE：不抢焦点
                    cp.ExStyle |= 0x00000080;   // WS_EX_TOOLWINDOW
                    cp.ExStyle &= ~0x00040000;  // 去掉 WS_EX_APPWINDOW
                    return cp;
                }
            }

            private int RowH { get { return LogicalToDeviceUnits(30); } }
            private int PadY { get { return LogicalToDeviceUnits(5); } }

            public int VisibleRows
            {
                get
                {
                    int n = _owner.Items.Count;
                    return n < MaxRows ? n : MaxRows;
                }
            }

            public void SetHover(int index)
            {
                if (index == _hover) return;
                _hover = index;
                EnsureVisible(index);
                Invalidate();
            }

            public int HoverIndex { get { return _hover; } }

            private void EnsureVisible(int index)
            {
                if (index < 0) return;
                int vis = VisibleRows;
                if (index < _scroll) _scroll = index;
                else if (index >= _scroll + vis) _scroll = index - vis + 1;
                int max = Math.Max(0, _owner.Items.Count - vis);
                if (_scroll < 0) _scroll = 0;
                if (_scroll > max) _scroll = max;
            }

            protected override void OnResize(EventArgs e)
            {
                base.OnResize(e);
                int r = LogicalToDeviceUnits(8);
                if (Width > 0 && Height > 0)
                {
                    using (GraphicsPath gp = UiTheme.RoundedPath(new Rectangle(0, 0, Width, Height), r))
                        Region = new Region(gp);
                }
            }

            protected override void OnPaint(PaintEventArgs e)
            {
                Graphics g = e.Graphics;
                g.SmoothingMode = SmoothingMode.AntiAlias;
                int w = ClientSize.Width, h = ClientSize.Height;
                g.Clear(UiTheme.CardBack);
                int rh = RowH, py = PadY;
                int count = _owner.Items.Count;
                int first = _scroll;
                using (Font bold = new Font(Font, FontStyle.Bold))
                {
                    for (int i = first; i < count; i++)
                    {
                        int y = py + (i - first) * rh;
                        if (y >= h - py) break;
                        Rectangle rr = new Rectangle(LogicalToDeviceUnits(4), y, w - LogicalToDeviceUnits(8), rh);
                        bool hov = i == _hover;
                        bool sel = i == _owner.SelectedIndex;
                        if (hov)
                        {
                            using (GraphicsPath hp = UiTheme.RoundedPath(rr, LogicalToDeviceUnits(4)))
                            using (SolidBrush sb = new SolidBrush(UiTheme.AccentSoft))
                                g.FillPath(sb, hp);
                        }
                        Rectangle tr = new Rectangle(rr.Left + LogicalToDeviceUnits(8), rr.Top, rr.Width - LogicalToDeviceUnits(16), rr.Height);
                        TextRenderer.DrawText(g, _owner.Items[i], sel ? bold : Font, tr,
                            sel ? UiTheme.Accent : UiTheme.TextPrimary,
                            TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                    }
                }
                // 溢出时画细滚动指示条
                if (count > VisibleRows)
                {
                    int view = VisibleRows * rh;
                    int trackH = h - py * 2;
                    int barH = Math.Max(LogicalToDeviceUnits(24), (int)(trackH * (double)view / (count * rh)));
                    int maxScroll = Math.Max(1, count - VisibleRows);
                    int barY = py + (int)((trackH - barH) * (_scroll / (double)maxScroll));
                    int bw = LogicalToDeviceUnits(5);
                    Rectangle br = new Rectangle(w - bw - LogicalToDeviceUnits(3), barY, bw, barH);
                    using (GraphicsPath bp = UiTheme.RoundedPath(br, bw / 2))
                    using (SolidBrush sb = new SolidBrush(Color.FromArgb(0xC8, 0xC8, 0xC8)))
                        g.FillPath(sb, bp);
                }
                // 1px 圆角描边（内缩 1px）
                using (GraphicsPath op = UiTheme.RoundedPath(new Rectangle(0, 0, w - 1, h - 1), LogicalToDeviceUnits(8)))
                using (Pen p = new Pen(Color.FromArgb(0xD0, 0xD0, 0xD0), 1f))
                    g.DrawPath(p, op);
            }

            private int ItemAt(Point pt)
            {
                int rh = RowH, py = PadY;
                if (pt.Y < py) return -1;
                int idx = _scroll + (pt.Y - py) / rh;
                if (idx < 0 || idx >= _owner.Items.Count) return -1;
                return idx;
            }

            protected override void OnMouseMove(MouseEventArgs e)
            {
                base.OnMouseMove(e);
                SetHover(ItemAt(e.Location));
            }

            protected override void OnMouseLeave(EventArgs e)
            {
                base.OnMouseLeave(e);
                SetHover(-1);
            }

            protected override void OnMouseDown(MouseEventArgs e)
            {
                base.OnMouseDown(e);
                if (e.Button != MouseButtons.Left) return;
                int idx = ItemAt(e.Location);
                if (idx >= 0) _owner.PickFromPopup(idx);
            }

            protected override void OnMouseWheel(MouseEventArgs e)
            {
                base.OnMouseWheel(e);
                if (_owner.Items.Count <= VisibleRows) return;
                _scroll -= Math.Sign(e.Delta);
                int max = Math.Max(0, _owner.Items.Count - VisibleRows);
                if (_scroll < 0) _scroll = 0;
                if (_scroll > max) _scroll = max;
                Invalidate();
            }
        }

        // ---------------- 状态 ----------------
        private readonly ItemCollection _items;
        private ComboBoxStyle _style = ComboBoxStyle.DropDownList;
        private int _selectedIndex = -1;
        private bool _hover;
        private TextBox _edit;
        private bool _suppressText;
        private ComboPopup _popup;
        private Form _ownerForm;

        /// <summary>下拉项集合（Add / Clear / Count / 索引器 / IndexOf / Contains）。</summary>
        public ItemCollection Items { get { return _items; } }

        public UiCombo()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.CardBack;
            TabStop = true;
            _items = new ItemCollection(this);
        }

        public ComboBoxStyle DropDownStyle
        {
            get { return _style; }
            set
            {
                if (_style == value) return;
                _style = value;
                EnsureEdit();
                Invalidate();
            }
        }

        private void EnsureEdit()
        {
            if (_style != ComboBoxStyle.DropDown) return;
            if (_edit != null) return;
            _edit = new TextBox();
            _edit.BorderStyle = BorderStyle.None;
            _edit.BackColor = UiTheme.CardBack;
            _edit.ForeColor = UiTheme.TextPrimary;
            _edit.TabStop = true;
            _edit.TextChanged += delegate
            {
                if (_suppressText) return;
                OnTextChanged(EventArgs.Empty);
            };
            _edit.Leave += delegate { RaiseLeave(); };
            _edit.GotFocus += delegate { Invalidate(); };
            _edit.LostFocus += delegate { Invalidate(); CloseDropDown(); };
            _edit.KeyDown += delegate(object s, KeyEventArgs e) { OnKeyDown(e); };
            _edit.MouseEnter += delegate { _hover = true; Invalidate(); };
            _edit.MouseLeave += delegate { _hover = false; Invalidate(); };
            Controls.Add(_edit);
            LayoutEdit();
        }

        private void RaiseLeave()
        {
            base.OnLeave(EventArgs.Empty);
        }

        private void LayoutEdit()
        {
            if (_edit == null) return;
            int padL = LogicalToDeviceUnits(9);
            int padR = LogicalToDeviceUnits(26);
            int bw = Math.Max(10, ClientSize.Width - padL - padR);
            int bh = _edit.PreferredHeight;
            if (bh < 1) bh = _edit.Height;
            int by = Math.Max(0, (ClientSize.Height - bh) / 2);
            _edit.SetBounds(padL, by, bw, bh);
            ApplyEditColors();
        }

        private void ApplyEditColors()
        {
            if (_edit == null) return;
            Color back = !Enabled ? Color.FromArgb(0xF2, 0xF2, 0xF2) : UiTheme.CardBack;
            Color fore = !Enabled ? UiTheme.TextDisabled : UiTheme.TextPrimary;
            if (_edit.BackColor != back) _edit.BackColor = back;
            if (_edit.ForeColor != fore) _edit.ForeColor = fore;
        }

        // ---------------- 对外成员 ----------------

        public int SelectedIndex
        {
            get { return _selectedIndex; }
            set
            {
                int v = value;
                if (v < -1) v = -1;
                if (v >= _items.Count) v = _items.Count - 1;
                if (_selectedIndex == v) return;
                _selectedIndex = v;
                if (_edit != null)
                {
                    string t = v >= 0 && v < _items.Count ? _items[v] : "";
                    SetEditText(t);
                }
                Invalidate();
                if (SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
            }
        }

        public object SelectedItem
        {
            get { return _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : null; }
        }

        public override string Text
        {
            get
            {
                if (_edit != null) return _edit.Text;
                return _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : "";
            }
            set
            {
                string v = value ?? "";
                if (_edit != null)
                {
                    SetEditText(v);
                    return;
                }
                int idx = _items.IndexOf(v);
                if (idx >= 0) SelectedIndex = idx;
            }
        }

        private void SetEditText(string text)
        {
            if (_edit == null) return;
            if (string.Equals(_edit.Text, text, StringComparison.Ordinal)) return;
            _suppressText = true;
            try { _edit.Text = text; }
            finally { _suppressText = false; }
        }

        public new bool Focused
        {
            get { return _edit != null ? _edit.Focused : base.Focused; }
        }

        public void FocusInput()
        {
            if (_edit != null) _edit.Focus(); else Focus();
        }

        // ---------------- 事件 ----------------
        public event EventHandler SelectedIndexChanged;
        public event EventHandler SelectionChangeCommitted;
        public event EventHandler DropDown;

        internal void OnItemsChanged()
        {
            Invalidate();
        }

        internal void OnItemsCleared()
        {
            bool had = _selectedIndex != -1;
            _selectedIndex = -1;
            if (_edit != null) SetEditText("");
            if (_popup != null) CloseDropDown();
            Invalidate();
            if (had && SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
        }

        // ---------------- 下拉浮层控制 ----------------

        private bool IsOpen { get { return _popup != null; } }

        public void OpenDropDown()
        {
            if (!Enabled) return;
            if (_popup != null) { CloseDropDown(); return; }
            if (DropDown != null) DropDown(this, EventArgs.Empty);
            if (_items.Count == 0) return;
            _ownerForm = FindForm();
            if (_ownerForm == null) return;
            ComboPopup p = new ComboPopup(this);
            p.Font = Font;
            int padX = p.LogicalToDeviceUnits(12);
            int maxW = Width;
            for (int i = 0; i < _items.Count; i++)
            {
                int w = TextRenderer.MeasureText(_items[i], Font).Width + padX * 2 + p.LogicalToDeviceUnits(22);
                if (w > maxW) maxW = w;
            }
            int rows = p.VisibleRows;
            int h = rows * p.LogicalToDeviceUnits(30) + p.LogicalToDeviceUnits(10) + 2;
            p.Size = new Size(maxW, h);
            p.SetHover(_selectedIndex);
            // 屏幕定位：优先下方，空间不足翻到上方，左右钳制在工作区内
            Point screenPt = PointToScreen(new Point(0, Height));
            Rectangle wa = Screen.FromControl(this).WorkingArea;
            int x = screenPt.X;
            int y = screenPt.Y + 2;
            if (x + maxW > wa.Right) x = Math.Max(wa.Left, wa.Right - maxW);
            if (y + h > wa.Bottom)
            {
                int above = PointToScreen(new Point(0, 0)).Y - h - 2;
                if (above >= wa.Top) y = above; else y = Math.Max(wa.Top, wa.Bottom - h);
            }
            p.Location = new Point(x, y);
            _popup = p;
            p.Show(_ownerForm);
            _ownerForm.Move += OnOwnerMovedOrResized;
            _ownerForm.Resize += OnOwnerMovedOrResized;
            _ownerForm.Deactivate += OnOwnerDeactivate;
            _ownerForm.FormClosing += OnOwnerClosing;
            Invalidate();
        }

        public void CloseDropDown()
        {
            if (_popup == null) return;
            ComboPopup p = _popup;
            _popup = null;
            Form of = _ownerForm;
            _ownerForm = null;
            if (of != null)
            {
                of.Move -= OnOwnerMovedOrResized;
                of.Resize -= OnOwnerMovedOrResized;
                of.Deactivate -= OnOwnerDeactivate;
                of.FormClosing -= OnOwnerClosing;
            }
            try { p.Hide(); } catch { }
            // 若正处在浮层自身的鼠标消息里，同步 Dispose 会让后续鼠标抬起消息落到已释放窗口，改为消息空闲后再释放
            if (of != null && of.IsHandleCreated && !of.IsDisposed)
            {
                try
                {
                    of.BeginInvoke((MethodInvoker)delegate { try { p.Dispose(); } catch { } });
                }
                catch { try { p.Dispose(); } catch { } }
            }
            else { try { p.Dispose(); } catch { } }
            Invalidate();
        }

        private void OnOwnerMovedOrResized(object s, EventArgs e) { CloseDropDown(); }
        private void OnOwnerDeactivate(object s, EventArgs e)
        {
            // 浮层为不激活窗口，正常点击不会让主窗体失活；只有真正切到其它窗口才关闭
            if (_popup != null && _popup.Visible && _popup.Bounds.Contains(Cursor.Position)) return;
            CloseDropDown();
        }
        private void OnOwnerClosing(object s, FormClosingEventArgs e) { CloseDropDown(); }

        internal void PickFromPopup(int index)
        {
            if (index < 0 || index >= _items.Count) { CloseDropDown(); return; }
            bool changed = _selectedIndex != index;
            if (_edit != null)
            {
                // 可输入模式：选中即把文字填回输入框
                _selectedIndex = index;
                SetEditText(_items[index]);
                Invalidate();
                if (changed && SelectedIndexChanged != null) SelectedIndexChanged(this, EventArgs.Empty);
                OnTextChanged(EventArgs.Empty);
            }
            else
            {
                SelectedIndex = index;
            }
            CloseDropDown();
            if (SelectionChangeCommitted != null) SelectionChangeCommitted(this, EventArgs.Empty);
            if (_edit != null) _edit.Focus(); else Focus();
        }

        private void MoveHighlight(int delta)
        {
            if (_popup == null) return;
            int cur = _popup.HoverIndex;
            int n = _items.Count;
            int next = cur < 0 ? (delta > 0 ? 0 : n - 1) : Math.Max(0, Math.Min(n - 1, cur + delta));
            _popup.SetHover(next);
        }

        private void CommitHighlight()
        {
            if (_popup == null) return;
            int idx = _popup.HoverIndex;
            if (idx < 0) idx = _selectedIndex;
            if (idx >= 0) PickFromPopup(idx); else CloseDropDown();
        }

        // ---------------- 输入 / 焦点 ----------------

        protected override bool IsInputKey(Keys keyData)
        {
            Keys k = keyData & Keys.KeyCode;
            if (k == Keys.Up || k == Keys.Down || k == Keys.F4) return true;
            return base.IsInputKey(keyData);
        }

        protected override void OnKeyDown(KeyEventArgs e)
        {
            base.OnKeyDown(e);
            if (!Enabled) return;
            if (e.KeyCode == Keys.Down || e.KeyCode == Keys.Up)
            {
                if (_popup != null) { MoveHighlight(e.KeyCode == Keys.Down ? 1 : -1); e.Handled = true; return; }
                if (_edit == null)
                {
                    // 列表模式：方向键直接切换选中项
                    if (_items.Count == 0) return;
                    int cur = _selectedIndex;
                    int next = cur < 0 ? (e.KeyCode == Keys.Down ? 0 : _items.Count - 1)
                        : Math.Max(0, Math.Min(_items.Count - 1, cur + (e.KeyCode == Keys.Down ? 1 : -1)));
                    if (next != cur)
                    {
                        SelectedIndex = next;
                        if (SelectionChangeCommitted != null) SelectionChangeCommitted(this, EventArgs.Empty);
                    }
                    e.Handled = true;
                    return;
                }
                // 可输入模式：方向键打开下拉并定位
                OpenDropDown();
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.F4 || (e.KeyCode == Keys.Down && e.Alt))
            {
                OpenDropDown();
                e.Handled = true;
                return;
            }
            if (e.KeyCode == Keys.Enter)
            {
                if (_popup != null) { CommitHighlight(); e.Handled = true; e.SuppressKeyPress = true; }
                return;
            }
            if (e.KeyCode == Keys.Escape)
            {
                if (_popup != null) { CloseDropDown(); e.Handled = true; e.SuppressKeyPress = true; }
                return;
            }
            if (e.KeyCode == Keys.Space && _edit == null && _popup == null)
            {
                OpenDropDown();
                e.Handled = true;
                e.SuppressKeyPress = true;
            }
        }

        protected override void OnGotFocus(EventArgs e)
        {
            base.OnGotFocus(e);
            Invalidate();
        }

        protected override void OnLostFocus(EventArgs e)
        {
            base.OnLostFocus(e);
            CloseDropDown();
            Invalidate();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            if (_edit != null) _edit.Enabled = Enabled;
            if (!Enabled) CloseDropDown();
            ApplyEditColors();
            Invalidate();
        }

        protected override void OnVisibleChanged(EventArgs e)
        {
            base.OnVisibleChanged(e);
            if (!Visible) CloseDropDown();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (_edit != null) { try { _edit.Font = Font; } catch { } }
            LayoutEdit();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutEdit();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutEdit();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutEdit();
        }

        protected override void OnMouseEnter(EventArgs e)
        {
            base.OnMouseEnter(e);
            _hover = true;
            Invalidate();
        }

        protected override void OnMouseLeave(EventArgs e)
        {
            base.OnMouseLeave(e);
            _hover = false;
            Invalidate();
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            if (_edit != null)
            {
                int arrowX = ClientSize.Width - LogicalToDeviceUnits(26);
                if (e.X >= arrowX) OpenDropDown();
                else _edit.Focus();
            }
            else
            {
                Focus();
                OpenDropDown();
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (!Enabled || _edit != null || _items.Count == 0) return;
            // 未展开时滚轮直接切换选中项（与原生 ComboBox 一致）
            int cur = _selectedIndex < 0 ? 0 : _selectedIndex;
            int next = Math.Max(0, Math.Min(_items.Count - 1, cur - Math.Sign(e.Delta)));
            if (next != _selectedIndex) SelectedIndex = next;
        }

        // ---------------- 绘制 ----------------

        private Color EffectiveBack()
        {
            if (!Enabled) return Color.FromArgb(0xF2, 0xF2, 0xF2);
            return UiTheme.CardBack;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.ParentBackColor(this));
            int rad = LogicalToDeviceUnits(UiTheme.Radius);
            using (GraphicsPath path = UiTheme.RoundedPath(new Rectangle(0, 0, w, h), rad))
            using (SolidBrush br = new SolidBrush(EffectiveBack()))
                g.FillPath(br, path);
            bool focus = Focused || _popup != null;
            Color border = !Enabled ? Color.FromArgb(0xE8, 0xE8, 0xE8)
                : (focus ? UiTheme.Accent : (_hover ? Color.FromArgb(0xB8, 0xB8, 0xB8) : UiTheme.ButtonBorder));
            float penW = focus ? (float)(DeviceDpi / 96.0 * 1.5) : 1f;
            Rectangle rcS = new Rectangle(1, 1, Math.Max(1, w - 2), Math.Max(1, h - 2));
            using (GraphicsPath ps = UiTheme.RoundedPath(rcS, Math.Max(2, rad - 1)))
            using (Pen p = new Pen(border, penW))
                g.DrawPath(p, ps);

            // 箭头（矢量 V 形，避免系统小三角的锯齿感）
            int aw = LogicalToDeviceUnits(9);
            int ah = LogicalToDeviceUnits(5);
            int ax = w - LogicalToDeviceUnits(10) - aw;
            int ay = (h - ah) / 2;
            Color arrowColor = !Enabled ? Color.FromArgb(0xC0, 0xC0, 0xC0) : (_popup != null ? UiTheme.Accent : UiTheme.TextSecondary);
            using (Pen ap = new Pen(arrowColor, (float)(DeviceDpi / 96.0 * 1.5)))
            {
                ap.StartCap = LineCap.Round; ap.EndCap = LineCap.Round; ap.LineJoin = LineJoin.Round;
                g.DrawLines(ap, new PointF[]
                {
                    new PointF(ax, ay), new PointF(ax + aw / 2f, ay + ah), new PointF(ax + aw, ay)
                });
            }

            // 列表模式绘制当前项文字（可输入模式由内部 TextBox 显示）
            if (_edit == null)
            {
                string text = _selectedIndex >= 0 && _selectedIndex < _items.Count ? _items[_selectedIndex] : "";
                int padL = LogicalToDeviceUnits(10);
                int padR = LogicalToDeviceUnits(28);
                Rectangle tr = new Rectangle(padL, 0, Math.Max(1, w - padL - padR), h);
                TextRenderer.DrawText(g, text, Font, tr, Enabled ? UiTheme.TextPrimary : UiTheme.TextDisabled,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
            }
        }
    }
}
