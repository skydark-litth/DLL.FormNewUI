using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>
    /// 现代自绘单行输入框（v3.2）：圆角浅边框 + 内部无边框 TextBox（垂直居中、左侧内边距），
    /// 只读浅灰底、禁用灰底灰字、悬停加深边框、聚焦强调色描边。
    /// 对外常用成员与 TextBox 一致（Text / ReadOnly / TextAlign / TextChanged / Leave / KeyDown / Focused 等），
    /// 窗体中可把 TextBox 字段直接换成 UiText。像素统一按 LogicalToDeviceUnits 换算。
    /// </summary>
    public class UiText : Control
    {
        private readonly TextBox _box;
        private bool _hover;
        private bool _boxLeaveHooked;

        public UiText()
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
            _box.TextChanged += delegate { OnTextChanged(EventArgs.Empty); };
            _box.Leave += delegate { OnBoxLeave(); };
            _box.KeyDown += delegate(object s, KeyEventArgs e) { OnKeyDown(e); };
            _box.GotFocus += delegate { Invalidate(); };
            _box.LostFocus += delegate { Invalidate(); };
            _box.MouseEnter += delegate { _hover = true; Invalidate(); };
            _box.MouseLeave += delegate { _hover = false; Invalidate(); };
            Controls.Add(_box);
        }

        /// <summary>输入框文字（代理内部 TextBox）。</summary>
        public override string Text
        {
            get { return _box == null ? "" : _box.Text; }
            set { if (_box != null) _box.Text = value ?? ""; }
        }

        /// <summary>只读：浅灰底 + 深灰字，不显示光标。</summary>
        public bool ReadOnly
        {
            get { return _box.ReadOnly; }
            set
            {
                if (_box.ReadOnly == value) return;
                _box.ReadOnly = value;
                ApplyColors();
                Invalidate();
            }
        }

        public HorizontalAlignment TextAlign
        {
            get { return _box.TextAlign; }
            set { _box.TextAlign = value; }
        }

        public int MaxLength
        {
            get { return _box.MaxLength; }
            set { _box.MaxLength = value; }
        }

        /// <summary>焦点是否在内部输入框上（表单里用 _txtX.Focused 判断）。</summary>
        public new bool Focused
        {
            get { return _box.Focused; }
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

        /// <summary>
        /// 窗体 UiDpi.Apply 调用 Form.Scale 时会按缩放比放大本控件的 Bounds；
        /// 内部输入框的位置/字号由 LayoutBox 按当前尺寸与字体重新换算（不走 WinForms 二次缩放）。
        /// </summary>
        protected override void ScaleControl(SizeF factor, BoundsSpecified specified)
        {
            base.ScaleControl(factor, specified);
            LayoutBox();
        }

        private void OnBoxLeave()
        {
            if (!_boxLeaveHooked) _boxLeaveHooked = true;
            base.OnLeave(EventArgs.Empty);
        }

        private Color EffectiveBack()
        {
            if (!Enabled) return Color.FromArgb(0xF2, 0xF2, 0xF2);
            if (_box != null && _box.ReadOnly) return Color.FromArgb(0xF7, 0xF7, 0xF7);
            return UiTheme.CardBack;
        }

        private void ApplyColors()
        {
            if (_box == null) return;
            Color back = EffectiveBack();
            Color fore = !Enabled ? UiTheme.TextDisabled : (_box.ReadOnly ? UiTheme.TextBody : UiTheme.TextPrimary);
            if (_box.BackColor != back) _box.BackColor = back;
            if (_box.ForeColor != fore) _box.ForeColor = fore;
        }

        protected override void OnEnabledChanged(EventArgs e)
        {
            base.OnEnabledChanged(e);
            ApplyColors();
            LayoutBox();
            Invalidate();
        }

        protected override void OnBackColorChanged(EventArgs e)
        {
            base.OnBackColorChanged(e);
            ApplyColors();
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

        private void LayoutBox()
        {
            if (_box == null) return;
            // 内部输入框字号随外层字体走（Form.Scale 会同时放大外层与本控件的字体）
            try
            {
                if (!ReferenceEquals(_box.Font, Font)) _box.Font = Font;
            }
            catch { }
            int padX = LogicalToDeviceUnits(9);
            int bw = Math.Max(10, ClientSize.Width - padX * 2);
            int bh = _box.PreferredHeight;
            if (bh < 1) bh = _box.Height;
            int by = Math.Max(0, (ClientSize.Height - bh) / 2);
            _box.SetBounds(padX, by, bw, bh);
            ApplyColors();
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
            if (Enabled && e.Button == MouseButtons.Left) _box.Focus();
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            int w = ClientSize.Width, h = ClientSize.Height;
            if (w <= 0 || h <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(UiTheme.ParentBackColor(this));
            int rad = LogicalToDeviceUnits(UiTheme.Radius);
            Color back = EffectiveBack();
            using (GraphicsPath path = UiTheme.RoundedPath(new Rectangle(0, 0, w, h), rad))
            using (SolidBrush br = new SolidBrush(back))
                g.FillPath(br, path);
            bool focus = _box != null && _box.Focused;
            Color border = !Enabled ? Color.FromArgb(0xE8, 0xE8, 0xE8)
                : (focus ? UiTheme.Accent : (_hover ? Color.FromArgb(0xB8, 0xB8, 0xB8) : UiTheme.ButtonBorder));
            float penW = focus ? (float)(DeviceDpi / 96.0 * 1.5) : 1f;
            Rectangle rcS = new Rectangle(1, 1, Math.Max(1, w - 2), Math.Max(1, h - 2));
            using (GraphicsPath ps = UiTheme.RoundedPath(rcS, Math.Max(2, rad - 1)))
            using (Pen p = new Pen(border, penW))
                g.DrawPath(p, ps);
        }
    }
}
