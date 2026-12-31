using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Globalization;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>
    /// 现代自绘数值框（v3.4）：与 UiText 同款圆角浅边框 + 内部无边框输入框，
    /// 右侧上下箭头步进（支持点击、滚轮、键盘 ↑/↓、失焦/回车提交并钳制到 [Minimum, Maximum]）。
    /// 对外常用成员与 NumericUpDown 一致（Value / Minimum / Maximum / DecimalPlaces / Increment / ValueChanged）。
    /// 像素统一按 LogicalToDeviceUnits 换算，DPI 缩放后由 LayoutBox/ScaleControl 重排内部输入框。
    /// </summary>
    public class UiNumeric : Control
    {
        private readonly TextBox _box;
        private bool _hover;
        private bool _hotUp, _hotDown;
        private bool _updating;
        private decimal _value;
        private decimal _minimum;
        private decimal _maximum = 100m;
        private decimal _increment = 1m;
        private int _decimalPlaces;

        public UiNumeric()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            BackColor = UiTheme.CardBack;
            TabStop = false;
            _box = new TextBox();
            _box.BorderStyle = BorderStyle.None;
            _box.BackColor = UiTheme.CardBack;
            _box.ForeColor = UiTheme.TextPrimary;
            _box.TabStop = true;
            _box.TextChanged += delegate { OnBoxTextChanged(); };
            _box.Leave += delegate { CommitText(); RaiseLeave(); };
            _box.KeyDown += delegate(object s, KeyEventArgs e) { OnBoxKeyDown(e); };
            _box.GotFocus += delegate { Invalidate(); };
            _box.LostFocus += delegate { CommitText(); Invalidate(); };
            _box.MouseEnter += delegate { _hover = true; Invalidate(); };
            _box.MouseLeave += delegate { _hover = false; Invalidate(); };
            Controls.Add(_box);
            WriteText();
        }

        // ---------------- 对外成员 ----------------

        public decimal Value
        {
            get { return _value; }
            set { SetValueInternal(value, true); }
        }

        public decimal Minimum
        {
            get { return _minimum; }
            set
            {
                _minimum = value;
                if (_maximum < _minimum) _maximum = _minimum;
                SetValueInternal(_value, true);
            }
        }

        public decimal Maximum
        {
            get { return _maximum; }
            set
            {
                _maximum = value;
                if (_minimum > _maximum) _minimum = _maximum;
                SetValueInternal(_value, true);
            }
        }

        public int DecimalPlaces
        {
            get { return _decimalPlaces; }
            set
            {
                int v = Math.Max(0, Math.Min(4, value));
                if (_decimalPlaces == v) return;
                _decimalPlaces = v;
                SetValueInternal(_value, true);
            }
        }

        public decimal Increment
        {
            get { return _increment; }
            set { if (value > 0m) _increment = value; }
        }

        public event EventHandler ValueChanged;

        /// <summary>焦点是否在内部输入框上。</summary>
        public new bool Focused
        {
            get { return _box != null && _box.Focused; }
        }

        public void SelectAll()
        {
            _box.SelectAll();
        }

        public void FocusInput()
        {
            _box.Focus();
        }

        /// <summary>内部无边框 TextBox（供特殊场景直接访问，一般不需要）。</summary>
        public TextBox Inner { get { return _box; } }

        // ---------------- 数值逻辑 ----------------

        private decimal Clamp(decimal v)
        {
            if (v < _minimum) v = _minimum;
            if (v > _maximum) v = _maximum;
            return v;
        }

        private static bool TryParse(string s, out decimal d)
        {
            s = (s ?? "").Trim();
            if (s.Length == 0) { d = 0m; return false; }
            if (decimal.TryParse(s, NumberStyles.Number, CultureInfo.CurrentCulture, out d)) return true;
            return decimal.TryParse(s, NumberStyles.Number, CultureInfo.InvariantCulture, out d);
        }

        private string FormatValue()
        {
            return _value.ToString("F" + _decimalPlaces, CultureInfo.CurrentCulture);
        }

        private void SetValueInternal(decimal v, bool writeText)
        {
            v = Clamp(v);
            if (_decimalPlaces >= 0) v = Math.Round(v, _decimalPlaces, MidpointRounding.AwayFromZero);
            bool changed = v != _value;
            _value = v;
            if (writeText) WriteText();
            if (changed && ValueChanged != null) ValueChanged(this, EventArgs.Empty);
        }

        private void WriteText()
        {
            if (_box == null) return;
            string t = FormatValue();
            if (string.Equals(_box.Text, t, StringComparison.Ordinal)) return;
            _updating = true;
            try { _box.Text = t; }
            finally { _updating = false; }
        }

        private void OnBoxTextChanged()
        {
            if (_updating) return;
            decimal d;
            if (!TryParse(_box.Text, out d)) return;
            d = Clamp(d);
            if (_decimalPlaces > 0) d = Math.Round(d, _decimalPlaces, MidpointRounding.AwayFromZero);
            else d = Math.Round(d, 0, MidpointRounding.AwayFromZero);
            if (d != _value)
            {
                _value = d;
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        /// <summary>把输入框文本提交为数值：有效则钳制/取整后格式化，无效则还原为当前值。</summary>
        private void CommitText()
        {
            decimal d;
            if (TryParse(_box.Text, out d)) SetValueInternal(d, true);
            else WriteText();
        }

        private void Step(int dir)
        {
            if (!Enabled) return;
            decimal baseVal = _value;
            decimal parsed;
            if (TryParse(_box.Text, out parsed)) baseVal = Clamp(parsed);
            SetValueInternal(baseVal + _increment * dir, true);
        }

        private void OnBoxKeyDown(KeyEventArgs e)
        {
            if (!Enabled) { OnKeyDown(e); return; }
            if (e.KeyCode == Keys.Up) { Step(1); e.Handled = true; e.SuppressKeyPress = true; return; }
            if (e.KeyCode == Keys.Down) { Step(-1); e.Handled = true; e.SuppressKeyPress = true; return; }
            if (e.KeyCode == Keys.Enter) { CommitText(); e.Handled = true; e.SuppressKeyPress = true; return; }
            OnKeyDown(e);
        }

        // ---------------- 布局与缩放 ----------------

        private int ArrowWidthPx()
        {
            return LogicalToDeviceUnits(18);
        }

        private void ApplyColors()
        {
            if (_box == null) return;
            Color back = !Enabled ? Color.FromArgb(0xF2, 0xF2, 0xF2) : UiTheme.CardBack;
            Color fore = !Enabled ? UiTheme.TextDisabled : UiTheme.TextPrimary;
            if (_box.BackColor != back) _box.BackColor = back;
            if (_box.ForeColor != fore) _box.ForeColor = fore;
            if (_box.Enabled != Enabled) _box.Enabled = Enabled;
        }

        private void LayoutBox()
        {
            if (_box == null) return;
            try { if (!ReferenceEquals(_box.Font, Font)) _box.Font = Font; }
            catch { }
            int padL = LogicalToDeviceUnits(8);
            int padR = ArrowWidthPx() + LogicalToDeviceUnits(2);
            int bw = Math.Max(10, ClientSize.Width - padL - padR);
            int bh = _box.PreferredHeight;
            if (bh < 1) bh = _box.Height;
            int by = Math.Max(0, (ClientSize.Height - bh) / 2);
            _box.SetBounds(padL, by, bw, bh);
            ApplyColors();
        }

        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            LayoutBox();
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            ApplyColors();
            LayoutBox();
            Invalidate();
        }

        protected override void OnFontChanged(EventArgs e)
        {
            base.OnFontChanged(e);
            if (_box != null)
            {
                try { _box.Font = Font; } catch { }
            }
            LayoutBox();
            Invalidate();
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            LayoutBox();
            Invalidate();
        }

        protected override void OnLayout(LayoutEventArgs e)
        {
            base.OnLayout(e);
            LayoutBox();
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            LayoutBox();
        }

        // ---------------- 鼠标交互 ----------------

        private bool InArrowZone(int x)
        {
            return x >= ClientSize.Width - ArrowWidthPx() && x < ClientSize.Width - LogicalToDeviceUnits(1);
        }

        private bool IsUpHalf(int y)
        {
            return y < ClientSize.Height / 2;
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
            _hotUp = false;
            _hotDown = false;
            Invalidate();
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!Enabled) return;
            bool inZone = InArrowZone(e.X);
            bool up = inZone && IsUpHalf(e.Y);
            bool down = inZone && !IsUpHalf(e.Y);
            if (up != _hotUp || down != _hotDown)
            {
                _hotUp = up;
                _hotDown = down;
                Invalidate();
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (!Enabled || e.Button != MouseButtons.Left) return;
            if (InArrowZone(e.X))
            {
                Step(IsUpHalf(e.Y) ? 1 : -1);
                return;
            }
            _box.Focus();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            Step(e.Delta > 0 ? 1 : -1);
        }

        // ---------------- 绘制 ----------------

        private void DrawChevron(Graphics g, int cx, int cy, bool up, Color color)
        {
            int halfW = LogicalToDeviceUnits(4);
            int dy = LogicalToDeviceUnits(2);
            float penW = LogicalToDeviceUnits(2) * 0.75f;
            if (penW < 1.5f) penW = 1.5f;
            using (Pen p = new Pen(color, penW))
            {
                p.StartCap = LineCap.Round;
                p.EndCap = LineCap.Round;
                p.LineJoin = LineJoin.Round;
                PointF[] pts = up
                    ? new PointF[] { new PointF(cx - halfW, cy + dy), new PointF(cx, cy - dy), new PointF(cx + halfW, cy + dy) }
                    : new PointF[] { new PointF(cx - halfW, cy - dy), new PointF(cx, cy + dy), new PointF(cx + halfW, cy - dy) };
                g.DrawLines(p, pts);
            }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.ParentBackColor(this));
            int rad = LogicalToDeviceUnits(UiTheme.Radius);
            Color back = !Enabled ? Color.FromArgb(0xF2, 0xF2, 0xF2) : UiTheme.CardBack;
            using (GraphicsPath path = UiTheme.RoundedPath(new Rectangle(0, 0, w, h), rad))
            using (SolidBrush br = new SolidBrush(back))
                g.FillPath(br, path);

            // 右侧上下箭头区
            int aw = ArrowWidthPx();
            int ax = w - aw;
            int mid = h / 2;
            if (Enabled && (_hotUp || _hotDown))
            {
                int inset = LogicalToDeviceUnits(2);
                Rectangle hr = _hotUp
                    ? new Rectangle(ax + inset, inset + LogicalToDeviceUnits(1), aw - inset * 2, mid - inset - LogicalToDeviceUnits(1))
                    : new Rectangle(ax + inset, mid, aw - inset * 2, mid - inset - LogicalToDeviceUnits(1));
                using (GraphicsPath hp = UiTheme.RoundedPath(hr, LogicalToDeviceUnits(4)))
                using (SolidBrush hb = new SolidBrush(Color.FromArgb(0xE8, 0xEE, 0xF8)))
                    g.FillPath(hb, hp);
            }
            Color arrowUp = (_hotUp && Enabled) ? UiTheme.Accent : (!Enabled ? Color.FromArgb(0xB8, 0xB8, 0xB8) : UiTheme.TextSecondary);
            Color arrowDn = (_hotDown && Enabled) ? UiTheme.Accent : (!Enabled ? Color.FromArgb(0xB8, 0xB8, 0xB8) : UiTheme.TextSecondary);
            int cx = ax + aw / 2 - LogicalToDeviceUnits(1);
            DrawChevron(g, cx, (int)(h * 0.31), true, arrowUp);
            DrawChevron(g, cx, (int)(h * 0.69), false, arrowDn);

            // 边框（与 UiText 一致：悬停加深、聚焦强调色）
            bool focus = _box != null && _box.Focused;
            Color border = !Enabled ? Color.FromArgb(0xE8, 0xE8, 0xE8)
                : (focus ? UiTheme.Accent : (_hover ? Color.FromArgb(0xB8, 0xB8, 0xB8) : UiTheme.ButtonBorder));
            float penW = focus ? (float)(DeviceDpi / 96.0 * 1.5) : 1f;
            Rectangle rcS = new Rectangle(1, 1, Math.Max(1, w - 2), Math.Max(1, h - 2));
            using (GraphicsPath ps = UiTheme.RoundedPath(rcS, Math.Max(2, rad - 1)))
            using (Pen p = new Pen(border, penW))
                g.DrawPath(p, ps);
        }

        private void RaiseLeave()
        {
            base.OnLeave(EventArgs.Empty);
        }
    }
}
