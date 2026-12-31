using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>
    /// Win11 风格浅色外观（方案 A：不引入第三方 UI 库，只改外观层，不改控件位置 / 尺寸 / 事件逻辑）。
    /// 1) 设计令牌：窗体底色、卡片底 / 边、分隔线、主 / 次文本、强调色、圆角半径、状态语义色。
    /// 2) 自绘皮肤：按钮（圆角卡片 / 主按钮强调色 / 功能卡片按钮带线性图标与选中态）、卡片面板、标签胶囊、
    ///    复选框 / 单选框（圆角框 + 强调色勾选）。全部像素按控件 LogicalToDeviceUnits 换算，融入现有 UiDpi。
    /// 3) DWM：窗口圆角 + Mica 背景（Windows 11 22H2+ 生效；旧系统或调用失败自动回退纯色，不影响使用）。
    /// 使用方法：窗体 InitializeUi 末尾 UiDpi.Apply(this) 之后调用 UiTheme.Apply(this)。
    /// </summary>
    /// <summary>
    /// 功能卡片按钮（UiTheme.MakeTile）的图标绘制委托：在 bounds 内以单色 color 绘制线性图标
    /// （建议按 24×24 逻辑网格设计，线宽取 g.DpiX / 96.0 * 1.8）。传 null 表示无图标。
    /// </summary>
    public delegate void UiTileIconPainter(Graphics g, Rectangle bounds, Color color);

    public static class UiTheme
    {
        // ---------------- 设计令牌（浅色 Win11） ----------------
        public static readonly Color WindowBack = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static readonly Color CardBack = Color.FromArgb(0xFF, 0xFF, 0xFF);
        public static readonly Color CardBorder = Color.FromArgb(0xE6, 0xE6, 0xE6);
        public static readonly Color Divider = Color.FromArgb(0xE5, 0xE5, 0xE5);
        public static readonly Color TextPrimary = Color.FromArgb(0x1A, 0x1A, 0x1A);
        public static readonly Color TextSecondary = Color.FromArgb(0x5C, 0x5C, 0x5C);
        public static readonly Color TextBody = Color.FromArgb(0x4A, 0x4A, 0x4A);
        public static readonly Color TextDisabled = Color.FromArgb(0x9A, 0x9A, 0x9A);
        public static readonly Color Accent = Color.FromArgb(0x00, 0x5F, 0xB8);
        public static readonly Color AccentHover = Color.FromArgb(0x1A, 0x6F, 0xC4);
        public static readonly Color AccentPressed = Color.FromArgb(0x00, 0x4E, 0x99);
        public static readonly Color AccentSoft = Color.FromArgb(0xE6, 0xF0, 0xFB);
        public static readonly Color ButtonBack = Color.FromArgb(0xFB, 0xFB, 0xFB);
        public static readonly Color ButtonBackHover = Color.FromArgb(0xEF, 0xEF, 0xEF);
        public static readonly Color ButtonBackPressed = Color.FromArgb(0xE3, 0xE3, 0xE3);
        public static readonly Color ButtonBorder = Color.FromArgb(0xD6, 0xD6, 0xD6);
        public static readonly Color IconIdle = Color.FromArgb(0x5F, 0x63, 0x68);

        // 状态语义色（浅色 Win11）：就绪 / 进行中 / 失败
        public static readonly Color Ok = Color.FromArgb(0x1F, 0x6F, 0x3F);
        public static readonly Color Warn = Color.FromArgb(0xB0, 0x50, 0x00);
        public static readonly Color Danger = Color.FromArgb(0xC0, 0x30, 0x30);

        public const int Radius = 6;        // 普通按钮 / 输入控件圆角（逻辑像素）
        public const int CardRadius = 8;    // 分组卡片圆角
        public const int TileRadius = 10;   // 功能卡片按钮圆角
        public const int ComboWidth = 160;  // 下拉框统一宽度（逻辑像素，v3.2 各窗体一致）

        // ---------------- 运行状态 ----------------
        private static readonly Dictionary<Control, SkinState> Skins = new Dictionary<Control, SkinState>();

        /// <summary>当前窗口是否已启用系统 Mica 背景（Windows 11 22H2+ 且 DWM 调用成功）。</summary>
        public static bool BackdropActive { get; private set; }

        private enum ButtonKind { Normal, Primary, Tile }

        private sealed class SkinState
        {
            public ButtonKind Kind = ButtonKind.Normal;
            public UiTileIconPainter Icon;
            public bool Selected;
            public bool Hover;
            public bool Pressed;
        }

        /// <summary>给窗体套用 Win11 外观：窗体底色 + DWM 圆角/Mica（控件皮肤由 SkinRecursive 挂接）。</summary>
        public static void Apply(Form form)
        {
            if (form == null || form.IsDisposed) return;
            try { form.BackColor = WindowBack; } catch { }
            ApplyDwm(form);
        }

        /// <summary>给控件树挂皮肤（在控件全部建好后调用；Form.Apply 后新建的控件也可再调一次）。</summary>
        public static void SkinRecursive(Control root)
        {
            if (root == null || root.IsDisposed) return;
            SkinControl(root);
            for (int i = 0; i < root.Controls.Count; i++) SkinRecursive(root.Controls[i]);
        }

        private static void SkinControl(Control c)
        {
            if (c == null || c is Form) return;
            if (Skins.ContainsKey(c)) return;
            if (c is Button) SkinButton((Button)c);
            else if (c is GroupBox) { if (!CardGroups.Contains(c)) SkinGroupBox((GroupBox)c); }
            else if (c is CheckBox) SkinCheck((CheckBox)c);
            else if (c is RadioButton) SkinRadio((RadioButton)c);
            else if (c is TextBoxBase) { try { if (((TextBoxBase)c).BorderStyle != BorderStyle.None) ((TextBoxBase)c).BorderStyle = BorderStyle.FixedSingle; } catch { } }
        }

        // ======================= 卡片面板 / 标签胶囊 =======================

        /// <summary>把面板登记为卡片（圆角白底 + 1px 边框），卡片内标题 / 标签由业务另放控件。</summary>
        public static void MakeCard(Panel p)
        {
            if (p == null) return;
            p.BackColor = CardBack;
            p.Paint += delegate(object s, PaintEventArgs e) { DrawCard(e.Graphics, p); };
        }

        /// <summary>覆盖卡片底色（用于表单类分组容器；卡片内子控件将继承该底色）。</summary>
        public static void MakeCard(Panel p, Color back)
        {
            if (p == null) return;
            p.BackColor = back;
            p.Paint += delegate(object s, PaintEventArgs e) { DrawCard(e.Graphics, p, back); };
        }

        /// <summary>
        /// 分组框改写为「卡片式分组」：GroupBox 自身不再绘制系统刻线边框，只负责承载子控件与标题；
        /// 背景画成白底圆角卡片、标题画在卡片内左上角，子控件由业务整体下移 INSET 逻辑像素让出标题区。
        /// 不改控件坐标/尺寸/事件，因此可安全地逐个窗体套用。
        /// </summary>
        public const int GroupTitleInset = 26;   // 卡片内标题占用的顶部高度（逻辑像素：内边距 8 + 标题行 ~18）
        public const int GroupSideInset = 8;     // 卡片左右/底部内边距（逻辑像素）
        public const int GroupShift = 0;         // v3.0 起卡片分组不画标题，子控件不再下移

        private static readonly HashSet<Control> CardGroups = new HashSet<Control>();

        public static void SkinGroupAsCard(GroupBox gb)
        {
            if (gb == null) return;
            if (CardGroups.Contains(gb)) return;
            CardGroups.Add(gb);
            // v3.0：无标题卡片，不再下移子控件
            if (GroupShift > 0 && !string.IsNullOrEmpty(gb.Text)) ShiftGroupChildren(gb, GroupShift);
            // 子控件（标签/复选框等）继承 GroupBox 底色：设为卡片白；外圈圆角与边距在 Paint 里用窗体底色清掉
            try { gb.BackColor = CardBack; } catch { }
            gb.Paint += delegate(object s, PaintEventArgs e) { DrawGroupAsCard(e.Graphics, gb); };
        }

        /// <summary>
        /// 把分组框改为「无边框透明容器」：不画卡片描边，仅用窗体底色清底。
        /// 用于让子控件（如队列 UiList.CardEdge）自己画整张圆角卡片，避免列表与卡片描边之间出现缝隙。
        /// </summary>
        public static void SkinGroupPlain(GroupBox gb)
        {
            if (gb == null) return;
            if (CardGroups.Contains(gb)) return;
            CardGroups.Add(gb);
            try { gb.BackColor = WindowBack; } catch { }
            gb.Paint += delegate(object s, PaintEventArgs e)
            {
                if (gb.Width > 0 && gb.Height > 0) e.Graphics.Clear(WindowBack);
            };
        }

        /// <summary>递归把控件树内全部 GroupBox 改为卡片式分组（在 UiDpi.Apply 之前调用）。</summary>
        public static void SkinAllGroupsAsCards(Control root)
        {
            if (root == null || root.IsDisposed) return;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control c = root.Controls[i];
                if (c is GroupBox) SkinGroupAsCard((GroupBox)c);
                SkinAllGroupsAsCards(c);
            }
        }

        /// <summary>隐藏分组框标题（v3.0 无标题卡片）：清空 Text。调用方负责把组高/控件坐标按无标题重排。</summary>
        public static void ClearGroupTitles(Control root)
        {
            if (root == null || root.IsDisposed) return;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control c = root.Controls[i];
                if (c is GroupBox) ((GroupBox)c).Text = "";
                ClearGroupTitles(c);
            }
        }

        /// <summary>无标题卡片内边距重排：把组内所有子控件上移 dy 逻辑像素，组高减 dy（v3.0 用，须在 UiDpi 之前调用）。</summary>
        public static void CompactGroup(GroupBox gb, int dy)
        {
            if (gb == null || dy <= 0) return;
            for (int i = 0; i < gb.Controls.Count; i++)
            {
                Control c = gb.Controls[i];
                c.Location = new Point(c.Left, c.Top - dy);
                if ((c.Anchor & AnchorStyles.Bottom) != AnchorStyles.None)
                    c.Height += dy;
            }
            gb.Text = "";
            gb.Height -= dy;
        }

        /// <summary>
        /// 把控件树内所有「默认底色」的普通 Panel / TabPage（BackColor 仍为系统默认浅灰 Control）改为窗体底色，
        /// 避免圆角卡片之间露出 #F0F0F0 生硬灰块；业务显式设置过底色的（如预览区白/黑、SRT 样式卡片）保持不变。
        /// 与 SkinAllGroupsAsCards 一样须在 UiDpi / SkinRecursive 之前调用。
        /// </summary>
        public static void NormalizePanelBacks(Control root)
        {
            if (root == null || root.IsDisposed) return;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control c = root.Controls[i];
                // #F0F0F0（原生 TabPage / 旧浅灰块）、#F3F3F3（旧窗体底）一律并入窗体白
                if ((c.GetType() == typeof(Panel) || c is TabPage || c is GroupBox)
                    && ((c.BackColor.R == 0xF0 && c.BackColor.G == 0xF0 && c.BackColor.B == 0xF0)
                        || (c.BackColor.R == 0xF3 && c.BackColor.G == 0xF3 && c.BackColor.B == 0xF3)))
                    c.BackColor = WindowBack;
                else if (c.GetType() == typeof(Panel) && c.BackColor.ToArgb() == SystemColors.Control.ToArgb())
                    c.BackColor = WindowBack;
                NormalizePanelBacks(c);
            }
        }

        private static void DrawGroupAsCard(Graphics g, GroupBox gb)
        {
            if (gb == null || gb.Width <= 0 || gb.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            // 圆角外圈露出窗体底色（窗体本身白，统一）：
            g.Clear(WindowBack);
            int pad = gb.LogicalToDeviceUnits(1);
            Rectangle card = new Rectangle(pad, pad, gb.ClientSize.Width - pad * 2, gb.ClientSize.Height - pad * 2);
            GraphicsPath path = RoundedPath(card, gb.LogicalToDeviceUnits(CardRadius));
            try
            {
                using (SolidBrush fill = new SolidBrush(CardBack)) g.FillPath(fill, path);
                using (Pen pen = new Pen(CardBorder, 1f)) g.DrawPath(pen, path);
            }
            finally { path.Dispose(); }
            // v3.0：卡片内不再绘制分组标题（各窗体的分组标题行已整体删除，内容区即为整张卡片）
        }

        /// <summary>
        /// 把分组框内全部未锚定（或仅锚定 Right）的子控件整体下移，为卡片内标题腾出顶部空间；
        /// GroupBox 高度同步增加，窗体高度由业务自行增加。子控件若锚定 Bottom 则不再下移（由业务保证不重叠）。
        /// 必须在 UiDpi.Apply 之前调用（单位是逻辑像素）。
        /// </summary>
        public static void ShiftGroupChildren(GroupBox gb, int dy)
        {
            if (gb == null || dy <= 0) return;
            for (int i = 0; i < gb.Controls.Count; i++)
            {
                Control c = gb.Controls[i];
                c.Location = new Point(c.Left, c.Top + dy);
                // 锚定到底部的子控件（随组高伸缩）下移后同步减高，使其底部仍贴合组底
                if ((c.Anchor & AnchorStyles.Bottom) != AnchorStyles.None)
                {
                    int nh = c.Height - dy;
                    if (nh > 0) c.Height = nh;
                }
            }
        }

        /// <summary>递归对控件树内全部 GroupBox 执行 CompactGroup（v3.0：把 v2.9 为标题下移的子控件上移回来并收紧组高）。</summary>
        public static void CompactAllGroups(Control root, int dy)
        {
            if (root == null || root.IsDisposed) return;
            for (int i = 0; i < root.Controls.Count; i++)
            {
                Control c = root.Controls[i];
                if (c is GroupBox) CompactGroup((GroupBox)c, dy);
                CompactAllGroups(c, dy);
            }
        }

        /// <summary>把面板登记为「输入框外框」（圆角浅边框 + 白底），用于包裹无边框的输入框 / 日志框，替代系统 3D 边。</summary>
        public static void MakeInputBox(Panel p)
        {
            if (p == null) return;
            p.BackColor = CardBack;
            p.Paint += delegate(object s, PaintEventArgs e) { DrawInputBox(e.Graphics, p); };
            p.Resize += delegate { p.Invalidate(); };
        }

        private static void DrawInputBox(Graphics g, Panel p)
        {
            if (p == null || p.Width <= 0 || p.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Rectangle rc = new Rectangle(0, 0, p.ClientSize.Width - 1, p.ClientSize.Height - 1);
            GraphicsPath path = RoundedPath(rc, p.LogicalToDeviceUnits(Radius));
            try
            {
                using (Pen pen = new Pen(CardBorder, 1f)) g.DrawPath(pen, path);
            }
            finally { path.Dispose(); }
        }

        private static void DrawCard(Graphics g, Panel p) { DrawCard(g, p, CardBack); }

        private static void DrawCard(Graphics g, Panel p, Color back)
        {
            if (p == null || p.Width <= 0 || p.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(WindowBack);
            int pad = p.LogicalToDeviceUnits(1);
            Rectangle rc = new Rectangle(pad, pad, p.ClientSize.Width - pad * 2, p.ClientSize.Height - pad * 2);
            GraphicsPath path = RoundedPath(rc, p.LogicalToDeviceUnits(CardRadius));
            try
            {
                using (SolidBrush fill = new SolidBrush(back)) g.FillPath(fill, path);
                using (Pen pen = new Pen(CardBorder, 1f)) g.DrawPath(pen, path);
            }
            finally { path.Dispose(); }
        }

        /// <summary>把标签登记为胶囊（圆角底 + 强调色文字）；底色用标签 BackColor、文字色用 ForeColor，字号用 Font。</summary>
        public static void MakePill(Label l)
        {
            if (l == null) return;
            l.Paint += delegate(object s, PaintEventArgs e) { DrawPill(e.Graphics, l); };
        }

        private static void DrawPill(Graphics g, Label l)
        {
            if (l == null || l.Width <= 0 || l.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(ParentBack(l));
            int r = l.LogicalToDeviceUnits(4);
            GraphicsPath path = RoundedPath(new Rectangle(0, 0, l.ClientSize.Width, l.ClientSize.Height), r);
            try
            {
                using (SolidBrush br = new SolidBrush(l.BackColor)) g.FillPath(br, path);
            }
            finally { path.Dispose(); }
            TextRenderer.DrawText(g, l.Text, l.Font, new Rectangle(0, 0, l.ClientSize.Width, l.ClientSize.Height),
                l.ForeColor, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
        }

        // ======================= 按钮 =======================

        /// <summary>把按钮登记为功能卡片按钮（大按钮，图标在上文字在下，支持选中态）。icon 为图标绘制委托，可为 null。</summary>
        public static void MakeTile(Button b, UiTileIconPainter icon)
        {
            if (b == null) return;
            SkinButton(b);
            SkinState st = Skins[b];
            st.Kind = ButtonKind.Tile;
            st.Icon = icon;
            b.Invalidate();
        }

        /// <summary>把按钮登记为无图标的功能卡片按钮。</summary>
        public static void MakeTile(Button b) { MakeTile(b, null); }

        /// <summary>把按钮登记为主操作按钮（强调色填充 + 白字）。</summary>
        public static void MakePrimary(Button b)
        {
            if (b == null) return;
            SkinButton(b);
            SkinState st = Skins[b];
            st.Kind = ButtonKind.Primary;
            b.Invalidate();
        }

        /// <summary>设置功能卡片按钮的选中态（仅影响绘制）。</summary>
        public static void SetSelected(Button b, bool selected)
        {
            if (b == null) return;
            SkinState st;
            if (!Skins.TryGetValue(b, out st)) return;
            if (st.Selected == selected) return;
            st.Selected = selected;
            if (b.IsHandleCreated && !b.IsDisposed) b.Invalidate();
        }

        private static void SkinButton(Button b)
        {
            var st = new SkinState();
            Skins[b] = st;
            b.FlatStyle = FlatStyle.Flat;
            b.FlatAppearance.BorderSize = 0;
            b.UseVisualStyleBackColor = false;
            try
            {
                // 原生 Flat 悬停 / 按下底色跟随当前底色，避免系统高亮盖掉自绘
                b.FlatAppearance.MouseOverBackColor = b.BackColor;
                b.FlatAppearance.MouseDownBackColor = b.BackColor;
            }
            catch { }
            b.MouseEnter += delegate { st.Hover = true; Invalidate(b); };
            b.MouseLeave += delegate { st.Hover = false; st.Pressed = false; Invalidate(b); };
            b.MouseDown += delegate(object s, MouseEventArgs e) { if (e.Button == MouseButtons.Left) { st.Pressed = true; Invalidate(b); } };
            b.MouseUp += delegate { st.Pressed = false; Invalidate(b); };
            b.EnabledChanged += delegate { Invalidate(b); };
            b.GotFocus += delegate { Invalidate(b); };
            b.LostFocus += delegate { Invalidate(b); };
            b.Paint += delegate(object s, PaintEventArgs e) { DrawButton(e.Graphics, b, st); };
        }

        private static void DrawButton(Graphics g, Button b, SkinState st)
        {
            if (b == null || b.Width <= 0 || b.Height <= 0) return;
            Color parentBack = ParentBack(b);
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.Clear(parentBack);

            int w = b.ClientSize.Width, h = b.ClientSize.Height;
            Rectangle rc = new Rectangle(0, 0, w, h);
            int r = b.LogicalToDeviceUnits(st.Kind == ButtonKind.Tile ? TileRadius : Radius);
            Color fill, border, fore;
            bool boldBorder = false;

            if (!b.Enabled)
            {
                if (st.Kind == ButtonKind.Primary) { fill = Color.FromArgb(0xE0, 0xE0, 0xE0); border = Color.FromArgb(0xE0, 0xE0, 0xE0); fore = TextDisabled; }
                else if (st.Kind == ButtonKind.Tile) { fill = Color.FromArgb(0xF7, 0xF7, 0xF7); border = Color.FromArgb(0xEA, 0xEA, 0xEA); fore = TextDisabled; }
                else { fill = Color.FromArgb(0xF2, 0xF2, 0xF2); border = Color.FromArgb(0xE6, 0xE6, 0xE6); fore = TextDisabled; }
            }
            else if (st.Kind == ButtonKind.Primary)
            {
                fill = st.Pressed ? AccentPressed : (st.Hover ? AccentHover : Accent);
                border = fill;
                fore = Color.White;
            }
            else if (st.Kind == ButtonKind.Tile)
            {
                if (st.Selected)
                {
                    // 选中：白底 + 强调色描边 + 左侧强调色竖条（见下）
                    fill = st.Pressed ? AccentSoft : (st.Hover ? Color.FromArgb(0xF4, 0xF8, 0xFD) : CardBack);
                    border = Accent;
                    fore = TextPrimary;
                    boldBorder = true;
                }
                else
                {
                    fill = st.Pressed ? ButtonBackPressed : (st.Hover ? ButtonBackHover : CardBack);
                    border = st.Hover ? Color.FromArgb(0xBD, 0xBD, 0xBD) : CardBorder;
                    fore = TextPrimary;
                }
            }
            else
            {
                fill = st.Pressed ? ButtonBackPressed : (st.Hover ? ButtonBackHover : ButtonBack);
                border = st.Hover ? Color.FromArgb(0xB8, 0xB8, 0xB8) : ButtonBorder;
                fore = TextPrimary;
            }

            // 填充用整块圆角（贴满控件），描边再用内缩 1 设备像素的路径：避免 1px 细边被控件边界裁掉一半
            GraphicsPath pathFill = RoundedPath(rc, r);
            Rectangle rcStroke = new Rectangle(1, 1, Math.Max(1, w - 2), Math.Max(1, h - 2));
            GraphicsPath path = RoundedPath(rcStroke, Math.Max(2, r - 1));
            try
            {
                using (SolidBrush br = new SolidBrush(fill)) g.FillPath(br, pathFill);
                using (Pen p = new Pen(border, boldBorder ? (float)(b.DeviceDpi / 96.0 * 1.5) : 1f)) g.DrawPath(p, path);
            }
            finally { path.Dispose(); pathFill.Dispose(); }

            if (st.Kind == ButtonKind.Tile && st.Selected && b.Enabled)
            {
                // 选中卡片左侧 3 逻辑像素强调色竖条（上下各缩进 16%）
                int bw = b.LogicalToDeviceUnits(3);
                int by = (int)Math.Round(h * 0.16);
                int bh = (int)Math.Round(h * 0.68);
                GraphicsPath bp = RoundedPath(new Rectangle(b.LogicalToDeviceUnits(1), by, bw, bh), bw / 2);
                try
                {
                    using (SolidBrush bb = new SolidBrush(Accent)) g.FillPath(bb, bp);
                }
                finally { bp.Dispose(); }
            }
            else if (b.Focused && b.Enabled && st.Kind != ButtonKind.Tile)
            {
                int inset = b.LogicalToDeviceUnits(2);
                Rectangle fr = new Rectangle(inset, inset, w - inset * 2, h - inset * 2);
                GraphicsPath fp = RoundedPath(fr, Math.Max(2, r - inset));
                try
                {
                    using (Pen p = new Pen(Color.FromArgb(110, st.Kind == ButtonKind.Primary ? Color.White : Accent), 1f)) g.DrawPath(p, fp);
                }
                finally { fp.Dispose(); }
            }

            TextFormatFlags flags = TextFlagsFor(b.TextAlign);
            if (st.Kind == ButtonKind.Tile && st.Icon != null)
            {
                // 图标在上、文字在下（整体垂直居中）：图标 28 逻辑像素，图标与文字间距 8
                int iconSize = b.LogicalToDeviceUnits(28);
                int gap = b.LogicalToDeviceUnits(8);
                Size ts = TextRenderer.MeasureText(b.Text, b.Font);
                int total = iconSize + gap + ts.Height;
                int top = Math.Max(0, (h - total) / 2);
                Color iconColor = !b.Enabled ? TextDisabled : (st.Selected ? Accent : IconIdle);
                st.Icon(g, new Rectangle((w - iconSize) / 2, top, iconSize, iconSize), iconColor);
                Rectangle tr = new Rectangle(0, top + iconSize + gap, w, ts.Height + b.LogicalToDeviceUnits(4));
                TextRenderer.DrawText(g, b.Text, b.Font, tr, fore,
                    flags | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
                return;
            }
            TextRenderer.DrawText(g, b.Text, b.Font, rc, fore,
                flags | TextFormatFlags.WordBreak | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        private static TextFormatFlags TextFlagsFor(ContentAlignment align)
        {
            TextFormatFlags h = TextFormatFlags.HorizontalCenter;
            TextFormatFlags v = TextFormatFlags.VerticalCenter;
            switch (align)
            {
                case ContentAlignment.TopLeft: h = TextFormatFlags.Left; v = TextFormatFlags.Top; break;
                case ContentAlignment.TopCenter: h = TextFormatFlags.HorizontalCenter; v = TextFormatFlags.Top; break;
                case ContentAlignment.TopRight: h = TextFormatFlags.Right; v = TextFormatFlags.Top; break;
                case ContentAlignment.MiddleLeft: h = TextFormatFlags.Left; v = TextFormatFlags.VerticalCenter; break;
                case ContentAlignment.MiddleCenter: h = TextFormatFlags.HorizontalCenter; v = TextFormatFlags.VerticalCenter; break;
                case ContentAlignment.MiddleRight: h = TextFormatFlags.Right; v = TextFormatFlags.VerticalCenter; break;
                case ContentAlignment.BottomLeft: h = TextFormatFlags.Left; v = TextFormatFlags.Bottom; break;
                case ContentAlignment.BottomCenter: h = TextFormatFlags.HorizontalCenter; v = TextFormatFlags.Bottom; break;
                case ContentAlignment.BottomRight: h = TextFormatFlags.Right; v = TextFormatFlags.Bottom; break;
            }
            return h | v;
        }

        // ======================= 分组框（圆角卡片） =======================

        private static void SkinGroupBox(GroupBox gb)
        {
            Skins[gb] = new SkinState();
            // 分组框内容区是白色卡片：把 BackColor 设为卡片白，内部标签 / 复选框等继承白色，不再出现灰底块
            try { gb.BackColor = CardBack; } catch { }
            gb.Paint += delegate(object s, PaintEventArgs e) { DrawGroupBox(e.Graphics, gb); };
        }

        private static void DrawGroupBox(Graphics g, GroupBox gb)
        {
            if (gb == null || gb.Width <= 0 || gb.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Control parent = gb.Parent;
            Color outer = parent != null && parent.BackColor.A == 255 ? parent.BackColor : WindowBack;
            g.Clear(outer);

            int pad = gb.LogicalToDeviceUnits(1);
            Rectangle card = new Rectangle(pad, pad, gb.ClientSize.Width - pad * 2, gb.ClientSize.Height - pad * 2);
            using (GraphicsPath path = RoundedPath(card, gb.LogicalToDeviceUnits(CardRadius)))
            {
                using (SolidBrush fill = new SolidBrush(CardBack)) g.FillPath(fill, path);
                using (Pen p = new Pen(CardBorder, 1f)) g.DrawPath(p, path);
            }
            // 标题压在卡片顶边上（与原生分组框标题位置一致，不占内部空间）
            if (!string.IsNullOrEmpty(gb.Text))
            {
                Size ts = TextRenderer.MeasureText(gb.Text, gb.Font);
                int x = gb.LogicalToDeviceUnits(12);
                int y = gb.LogicalToDeviceUnits(5);
                Rectangle tr = new Rectangle(x - gb.LogicalToDeviceUnits(4), y, ts.Width + gb.LogicalToDeviceUnits(8), ts.Height);
                using (SolidBrush tb = new SolidBrush(CardBack)) g.FillRectangle(tb, tr);
                TextRenderer.DrawText(g, gb.Text, gb.Font, tr, TextPrimary,
                    TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
            }
        }

        // ======================= 复选框 / 单选框 =======================

        private static void SkinCheck(CheckBox cb)
        {
            if (cb.Appearance != Appearance.Normal) return;
            Skins[cb] = new SkinState();
            cb.Paint += delegate(object s, PaintEventArgs e) { DrawCheck(e.Graphics, cb); };
        }

        private static void DrawCheck(Graphics g, CheckBox cb)
        {
            if (cb == null || cb.Width <= 0 || cb.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color back = ParentBack(cb);
            g.Clear(back);
            int box = cb.LogicalToDeviceUnits(16);
            int bx = cb.LogicalToDeviceUnits(1);
            int by = (cb.ClientSize.Height - box) / 2;
            if (by < 0) by = 0;
            using (GraphicsPath path = RoundedPath(new Rectangle(bx, by, box, box), cb.LogicalToDeviceUnits(4)))
            {
                using (SolidBrush br = new SolidBrush(cb.Checked ? Accent : CardBack)) g.FillPath(br, path);
                using (Pen p = new Pen(cb.Checked ? Accent : (cb.Enabled ? ButtonBorder : Color.FromArgb(0xDD, 0xDD, 0xDD)), 1f)) g.DrawPath(p, path);
            }
            if (cb.Checked) DrawCheckMark(g, new Rectangle(bx, by, box, box));
            int tx = bx + box + cb.LogicalToDeviceUnits(6);
            // 文字水平对齐跟随 TextAlign（默认 MiddleLeft=左对齐；MiddleRight 时文字右对齐到控件右缘，留 2 逻辑像素内缩）
            TextFormatFlags tf = TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis;
            ContentAlignment ta = cb.TextAlign;
            int rightInset = 0;
            if (ta == ContentAlignment.MiddleRight || ta == ContentAlignment.TopRight || ta == ContentAlignment.BottomRight)
            {
                tf |= TextFormatFlags.Right;
                rightInset = cb.LogicalToDeviceUnits(2);
            }
            else if (ta == ContentAlignment.MiddleCenter || ta == ContentAlignment.TopCenter || ta == ContentAlignment.BottomCenter)
                tf |= TextFormatFlags.HorizontalCenter;
            else
                tf |= TextFormatFlags.Left;
            Rectangle tr = new Rectangle(tx, 0, Math.Max(1, cb.ClientSize.Width - tx - rightInset), cb.ClientSize.Height);
            TextRenderer.DrawText(g, cb.Text, cb.Font, tr, cb.Enabled ? TextPrimary : TextDisabled, tf);
        }

        private static void DrawCheckMark(Graphics g, Rectangle box)
        {
            using (Pen p = new Pen(Color.White, Math.Max(1.6f, box.Width * 0.12f)))
            {
                p.StartCap = LineCap.Round; p.EndCap = LineCap.Round; p.LineJoin = LineJoin.Round;
                float x0 = box.Left + box.Width * 0.24f, y0 = box.Top + box.Height * 0.52f;
                float x1 = box.Left + box.Width * 0.43f, y1 = box.Top + box.Height * 0.72f;
                float x2 = box.Left + box.Width * 0.78f, y2 = box.Top + box.Height * 0.30f;
                g.DrawLines(p, new PointF[] { new PointF(x0, y0), new PointF(x1, y1), new PointF(x2, y2) });
            }
        }

        private static void SkinRadio(RadioButton rb)
        {
            Skins[rb] = new SkinState();
            rb.Paint += delegate(object s, PaintEventArgs e) { DrawRadio(e.Graphics, rb); };
        }

        private static void DrawRadio(Graphics g, RadioButton rb)
        {
            if (rb == null || rb.Width <= 0 || rb.Height <= 0) return;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            Color back = ParentBack(rb);
            g.Clear(back);
            int box = rb.LogicalToDeviceUnits(16);
            int bx = rb.LogicalToDeviceUnits(1);
            int by = (rb.ClientSize.Height - box) / 2;
            if (by < 0) by = 0;
            using (SolidBrush fill = new SolidBrush(rb.Checked ? Accent : CardBack)) g.FillEllipse(fill, bx, by, box, box);
            using (Pen p = new Pen(rb.Checked ? Accent : (rb.Enabled ? ButtonBorder : Color.FromArgb(0xDD, 0xDD, 0xDD)), 1f)) g.DrawEllipse(p, bx, by, box, box);
            if (rb.Checked)
            {
                int d = rb.LogicalToDeviceUnits(8);
                using (SolidBrush dot = new SolidBrush(Color.White)) g.FillEllipse(dot, bx + (box - d) / 2, by + (box - d) / 2, d, d);
            }
            int tx = bx + box + rb.LogicalToDeviceUnits(6);
            Rectangle tr = new Rectangle(tx, 0, Math.Max(1, rb.ClientSize.Width - tx), rb.ClientSize.Height);
            TextRenderer.DrawText(g, rb.Text, rb.Font, tr, rb.Enabled ? TextPrimary : TextDisabled,
                TextFormatFlags.Left | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix | TextFormatFlags.EndEllipsis);
        }

        // ======================= 工具 =======================

        private static void Invalidate(Control c)
        {
            try { if (c != null && !c.IsDisposed && c.IsHandleCreated) c.Invalidate(); } catch { }
        }

        /// <summary>取控件所在容器的实际底色（供自绘控件使用：分组框内容区为卡片白，其余取父控件底色）。</summary>
        public static Color ParentBackColor(Control c) { return ParentBack(c); }

        /// <summary>取控件所在容器的实际底色（分组框内容区为卡片白，其余取父控件底色）。</summary>
        private static Color ParentBack(Control c)
        {
            Control p = c != null ? c.Parent : null;
            while (p != null)
            {
                if (p is GroupBox) return CardBack;
                if (p.BackColor.A == 255) return p.BackColor;
                p = p.Parent;
            }
            return CardBack;
        }

        public static GraphicsPath RoundedPath(Rectangle rc, int r)
        {
            var path = new GraphicsPath();
            if (r <= 0 || rc.Width <= 0 || rc.Height <= 0) { path.AddRectangle(rc); return path; }
            if (r * 2 > rc.Width) r = rc.Width / 2;
            if (r * 2 > rc.Height) r = rc.Height / 2;
            int d = r * 2;
            path.AddArc(rc.Left, rc.Top, d, d, 180, 90);
            path.AddArc(rc.Right - d, rc.Top, d, d, 270, 90);
            path.AddArc(rc.Right - d, rc.Bottom - d, d, d, 0, 90);
            path.AddArc(rc.Left, rc.Bottom - d, d, d, 90, 90);
            path.CloseFigure();
            return path;
        }

        // ======================= 现代选项卡（下划线条） =======================

        /// <summary>给 TabControl 套用现代选项卡外观：白底无边框、未选灰字、选中强调色加粗 + 底部 2px 强调色下划线。</summary>
        public static void SkinTabs(TabControl tabs)
        {
            if (tabs == null) return;
            // 按最长页签文字实测宽度（固定宽度模式，避免文字被裁）
            int maxW = 60;
            for (int i = 0; i < tabs.TabPages.Count; i++)
            {
                int w = TextRenderer.MeasureText(tabs.TabPages[i].Text, tabs.Font).Width + 28;
                if (w > maxW) maxW = w;
            }
            tabs.DrawMode = TabDrawMode.OwnerDrawFixed;
            tabs.SizeMode = TabSizeMode.Fixed;
            tabs.ItemSize = new Size(maxW, 34);
            tabs.Padding = new Point(0, 0);
            tabs.DrawItem += delegate(object s, DrawItemEventArgs e)
            {
                if (e.Index < 0 || e.Index >= tabs.TabPages.Count) return;
                bool sel = e.Index == tabs.SelectedIndex;
                Rectangle tr = e.Bounds;
                using (SolidBrush bg = new SolidBrush(CardBack)) e.Graphics.FillRectangle(bg, tr);
                Font f = sel ? new Font(tabs.Font, FontStyle.Bold) : tabs.Font;
                Rectangle textRc = new Rectangle(tr.Left, tr.Top + 2, tr.Width, tr.Height - 6);
                TextRenderer.DrawText(e.Graphics, tabs.TabPages[e.Index].Text, f, textRc,
                    sel ? Accent : TextSecondary,
                    TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.NoPrefix);
                if (sel)
                {
                    using (SolidBrush sb = new SolidBrush(Accent))
                    {
                        int hBar = tabs.LogicalToDeviceUnits(2);
                        int side = tabs.LogicalToDeviceUnits(10);
                        e.Graphics.FillRectangle(sb, tr.Left + side, tr.Bottom - hBar - 2, Math.Max(4, tr.Width - side * 2), hBar);
                    }
                }
                if (sel) f.Dispose();
            };
        }

        // ======================= 现代列表（无外框 + 浅灰表头 + 行高 28 + 选中浅蓝） =======================

        /// <summary>
        /// 给 DataGridView 套用现代列表外观：无外框、白底、表头浅灰加粗、无竖向网格线、行高 28、
        /// 选中行浅蓝底；保留业务列与编辑行为（CheckBox 列仍可勾选）。
        /// </summary>
        public static void SkinGrid(DataGridView g)
        {
            if (g == null) return;
            g.BorderStyle = BorderStyle.None;
            g.BackgroundColor = CardBack;
            g.GridColor = Color.FromArgb(0xEE, 0xEE, 0xEE);
            g.CellBorderStyle = DataGridViewCellBorderStyle.SingleHorizontal;
            g.RowTemplate.Height = g.LogicalToDeviceUnits(28);
            g.ColumnHeadersHeight = g.LogicalToDeviceUnits(32);
            g.ColumnHeadersBorderStyle = DataGridViewHeaderBorderStyle.None;
            g.EnableHeadersVisualStyles = false;
            g.ColumnHeadersDefaultCellStyle.BackColor = Color.FromArgb(0xF7, 0xF7, 0xF7);
            g.ColumnHeadersDefaultCellStyle.ForeColor = TextPrimary;
            g.ColumnHeadersDefaultCellStyle.SelectionBackColor = Color.FromArgb(0xF7, 0xF7, 0xF7);
            g.ColumnHeadersDefaultCellStyle.SelectionForeColor = TextPrimary;
            g.ColumnHeadersDefaultCellStyle.Font = new Font(g.Font, FontStyle.Bold);
            g.ColumnHeadersDefaultCellStyle.Padding = new Padding(g.LogicalToDeviceUnits(8), 0, 0, 0);
            g.DefaultCellStyle.BackColor = CardBack;
            g.DefaultCellStyle.ForeColor = TextPrimary;
            g.DefaultCellStyle.SelectionBackColor = AccentSoft;
            g.DefaultCellStyle.SelectionForeColor = TextPrimary;
            g.DefaultCellStyle.Padding = new Padding(g.LogicalToDeviceUnits(8), 0, 0, 0);
            g.AlternatingRowsDefaultCellStyle.BackColor = Color.FromArgb(0xFA, 0xFA, 0xFA);
            g.RowHeadersVisible = false;
            // v1.1.1：表头列间灰色细分隔线（上下留白、末列不画），让各列标题有明确区分
            g.CellPainting += delegate(object s, DataGridViewCellPaintingEventArgs e)
            {
                if (e.RowIndex >= 0 || e.ColumnIndex < 0 || e.ColumnIndex >= g.Columns.Count - 1) return;
                e.Paint(e.ClipBounds, e.PaintParts);
                int inset = g.LogicalToDeviceUnits(7);
                using (Pen pen = new Pen(Color.FromArgb(0xD8, 0xD9, 0xDC)))
                    e.Graphics.DrawLine(pen, e.CellBounds.Right - 1, e.CellBounds.Top + inset,
                        e.CellBounds.Right - 1, e.CellBounds.Bottom - inset);
                e.Handled = true;
            };
            // 保留自定义表头行高：后续 LayoutTableHeaders 会按实测重设 ColumnHeadersHeight，此处只给默认值
        }

        // ======================= DWM：圆角 + Mica =======================

        private const int DWMWA_WINDOW_CORNER_PREFERENCE = 33;   // 2 = DWMWCP_ROUND
        private const int DWMWA_SYSTEMBACKDROP_TYPE = 38;        // 2 = DWMSBT_MAINWINDOW (Mica)
        private const int DWMWCP_ROUND = 2;
        private const int DWMSBT_MAINWINDOW = 2;
        private const int WM_ERASEBKGND = 0x0014;

        [DllImport("dwmapi.dll")]
        private static extern int DwmSetWindowAttribute(IntPtr hwnd, int attr, ref int val, int size);

        /// <summary>拦截窗体 WM_ERASEBKGND：Mica 生效时不再用不透明底色擦除客户区，让系统背景透出。</summary>
        private sealed class MicaWindow : NativeWindow
        {
            protected override void WndProc(ref Message m)
            {
                if (m.Msg == WM_ERASEBKGND) { m.Result = (IntPtr)1; return; }
                base.WndProc(ref m);
            }
        }

        private static readonly Dictionary<IntPtr, MicaWindow> MicaWindows = new Dictionary<IntPtr, MicaWindow>();

        private static void ApplyDwm(Form form)
        {
            if (form.IsHandleCreated) TryDwm(form);
            else form.HandleCreated += delegate { TryDwm(form); };
            form.HandleDestroyed += delegate { BackdropActive = false; };
        }

        private static void TryDwm(Form form)
        {
            if (form == null || form.IsDisposed || !form.IsHandleCreated) return;
            try
            {
                int round = DWMWCP_ROUND;
                DwmSetWindowAttribute(form.Handle, DWMWA_WINDOW_CORNER_PREFERENCE, ref round, 4);
                // 不以 Environment.OSVersion 判断版本（未声明 manifest 兼容性时会被报告为 6.2）：
                // Windows 11 22H2+ 支持系统背景属性返回 0；Windows 10 或更旧系统返回失败码，自动回退纯色。
                int mica = DWMSBT_MAINWINDOW;
                int hr = DwmSetWindowAttribute(form.Handle, DWMWA_SYSTEMBACKDROP_TYPE, ref mica, 4);
                bool active = hr == 0;
                BackdropActive = active;
                if (active && !MicaWindows.ContainsKey(form.Handle))
                {
                    var mw = new MicaWindow();
                    mw.AssignHandle(form.Handle);
                    MicaWindows[form.Handle] = mw;
                }
            }
            catch { BackdropActive = false; }
        }
    }
}
