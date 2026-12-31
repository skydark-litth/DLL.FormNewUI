using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FormNewUI.Demo
{
    /// <summary>
    /// FormNewUI 演示窗体：卡片分组 + 自绘输入框 / 下拉框 / 数值框 / 页签 / 列表 / 进度条 / 时间轴 /
    /// 图片框选控件 / 表格皮肤 / 主按钮 / 功能卡片按钮，统一由 UiForm.Prepare 一键装配。
    /// </summary>
    internal class DemoForm : Form
    {
        private UiText _txtName;
        private UiCombo _cmbType;
        private UiNumeric _numCount;
        private CheckBox _chkEnable;
        private RadioButton _rbA, _rbB;
        private Button _btnNormal, _btnPrimary, _btnDisabled, _btnTile;
        private UiProgressBar _barTop, _barSide;
        private UiTabs _tabs;
        private UiList _list;
        private UiTrackBar _track;
        private DataGridView _grid;
        private UiCropBox _cropBox;
        private Bitmap _cropFrame;

        public DemoForm()
        {
            Text = "FormNewUI 演示（v" + UiVersion.Value + "）";
            ClientSize = new Size(900, 620);
            StartPosition = FormStartPosition.CenterScreen;

            BuildBasicGroup();
            BuildTabsGroup();
            BuildGridGroup();

            // 一键装配：卡片分组 → DPI 缩放 → 窗体外观/Mica → 主按钮 → 面板底色 → 表格皮肤 → 控件皮肤 → 收尾
            UiForm.Prepare(this, new UiFormOptions
            {
                CardGroups = true,
                NormalizePanels = true,
                CompactGroupsBy = 0,
                FitToScreen = true,
                Mica = true,
                SkinControls = true,
                PrimaryButtons = new Control[] { _btnPrimary },
                Grids = new DataGridView[] { _grid },
                AfterSkinned = delegate { FinishDemoLayout(); }
            });
        }

        // ---------------- 卡片 1：基本控件 ----------------
        private void BuildBasicGroup()
        {
            GroupBox g = new GroupBox();
            g.Text = "";
            g.Location = new Point(16, 16);
            g.Size = new Size(868, 206);
            Controls.Add(g);

            Label l1 = MakeLabel("名称：", 16, 24, 56, 26, g);
            _txtName = new UiText();
            _txtName.Location = new Point(76, 24);
            _txtName.Size = new Size(220, 26);
            _txtName.Text = "FormNewUI 示例";
            g.Controls.Add(_txtName);

            MakeLabel("类型：", 320, 24, 48, 26, g);
            _cmbType = new UiCombo();
            _cmbType.DropDownStyle = ComboBoxStyle.DropDownList;
            _cmbType.Location = new Point(372, 24);
            _cmbType.Size = new Size(160, 26);
            _cmbType.Items.Add("文本");
            _cmbType.Items.Add("数字");
            _cmbType.Items.Add("列表");
            _cmbType.SelectedIndex = 0;
            g.Controls.Add(_cmbType);

            MakeLabel("数量：", 552, 24, 48, 26, g);
            _numCount = new UiNumeric();
            _numCount.Location = new Point(604, 24);
            _numCount.Size = new Size(96, 26);
            _numCount.Minimum = 0;
            _numCount.Maximum = 999;
            _numCount.Value = 12;
            g.Controls.Add(_numCount);

            _chkEnable = new CheckBox();
            _chkEnable.Text = "启用选项";
            _chkEnable.Location = new Point(16, 74);
            _chkEnable.Size = new Size(120, 24);
            _chkEnable.Checked = true;
            g.Controls.Add(_chkEnable);

            _rbA = new RadioButton();
            _rbA.Text = "方式一";
            _rbA.Location = new Point(160, 74);
            _rbA.Size = new Size(90, 24);
            _rbA.Checked = true;
            g.Controls.Add(_rbA);

            _rbB = new RadioButton();
            _rbB.Text = "方式二";
            _rbB.Location = new Point(258, 74);
            _rbB.Size = new Size(90, 24);
            g.Controls.Add(_rbB);

            _btnNormal = new Button();
            _btnNormal.Text = "普通按钮";
            _btnNormal.Location = new Point(400, 70);
            _btnNormal.Size = new Size(110, 32);
            _btnNormal.Click += delegate { MessageBox.Show(this, "普通按钮被点击。", "FormNewUI 演示"); };
            g.Controls.Add(_btnNormal);

            _btnPrimary = new Button();
            _btnPrimary.Text = "主按钮";
            _btnPrimary.Location = new Point(522, 70);
            _btnPrimary.Size = new Size(110, 32);
            g.Controls.Add(_btnPrimary);

            _btnDisabled = new Button();
            _btnDisabled.Text = "禁用按钮";
            _btnDisabled.Location = new Point(644, 70);
            _btnDisabled.Size = new Size(110, 32);
            _btnDisabled.Enabled = false;
            g.Controls.Add(_btnDisabled);

            MakeLabel("进度：", 16, 124, 56, 26, g);
            _barTop = new UiProgressBar();
            _barTop.Location = new Point(76, 122);
            _barTop.Size = new Size(420, 26);
            _barTop.Minimum = 0;
            _barTop.Maximum = 100;
            _barTop.Value = 40;
            _barTop.SetText("总进度：40%", null);
            g.Controls.Add(_barTop);

            Label note = MakeLabel("卡片分组 / 自绘输入框 / 下拉框 / 数值框 / 进度条 / 按钮（含主按钮、禁用态、功能卡片按钮）", 16, 166, 736, 24, g);
            note.ForeColor = Color.FromArgb(0x5C, 0x5C, 0x5C);

            // 功能卡片按钮：图标由使用方委托绘制（24×24 逻辑网格），选中态由 SetSelected 控制
            _btnTile = new Button();
            _btnTile.Text = "卡片按钮";
            _btnTile.Location = new Point(770, 112);
            _btnTile.Size = new Size(84, 70);
            g.Controls.Add(_btnTile);
            UiTheme.MakeTile(_btnTile, delegate(Graphics gr, Rectangle r, Color c)
            {
                using (Pen p = new Pen(c, (float)(gr.DpiX / 96.0 * 1.8)))
                {
                    p.StartCap = System.Drawing.Drawing2D.LineCap.Round;
                    p.EndCap = System.Drawing.Drawing2D.LineCap.Round;
                    gr.DrawEllipse(p, r.X + 3, r.Y + 3, r.Width - 6, r.Height - 6);
                    gr.DrawLine(p, r.X + r.Width / 2, r.Y + 6, r.X + r.Width / 2, r.Bottom - 6);
                }
            });
            UiTheme.SetSelected(_btnTile, true);
        }

        // ---------------- 卡片 2：页签 + 列表 + 轨道条 ----------------
        private void BuildTabsGroup()
        {
            GroupBox g = new GroupBox();
            g.Text = "";
            g.Location = new Point(16, 238);
            g.Size = new Size(428, 366);
            Controls.Add(g);

            _tabs = new UiTabs();
            _tabs.Location = new Point(10, 10);
            _tabs.Size = new Size(408, 344);
            g.Controls.Add(_tabs);

            Panel page1 = _tabs.AddPage("列表");
            _list = new UiList();
            _list.Location = new Point(8, 10);
            _list.Size = new Size(388, 290);
            _list.ShowFrame = true;
            _list.Columns.Add("名称", 140);
            _list.Columns.Add("数量", 80);
            _list.Columns.Add("状态", 140, true);
            _list.AddRow(new string[] { "示例 A", "3", "就绪" }, "示例 A 的悬停提示");
            _list.AddRow(new string[] { "示例 B", "12", "运行中" }, "示例 B 的悬停提示");
            _list.AddRow(new string[] { "示例 C", "7", "已完成" }, "示例 C 的悬停提示");
            _list.AddRow(new string[] { "示例 D", "1", "已停止" }, "示例 D 的悬停提示");
            _list.SetSelected(1, true);
            page1.Controls.Add(_list);

            Panel page2 = _tabs.AddPage("轨道条");
            MakeLabel("时间轴轨道条（UiTrackBar：区间色带 + 起止标记 + 可拖动滑块）：", 12, 12, 380, 24, page2);
            _track = new UiTrackBar();
            _track.Location = new Point(12, 48);
            _track.Size = new Size(380, 34);
            _track.Minimum = 0;
            _track.Maximum = 1000;
            _track.Value = 300;
            List<UiTrackSpan> spans = new List<UiTrackSpan>();
            spans.Add(new UiTrackSpan(10, 30));
            spans.Add(new UiTrackSpan(45, 70));
            _track.SetOverlay(spans, 100, 10, 50);
            page2.Controls.Add(_track);

            Label tnote = MakeLabel("拖动滑块可改变 Value（0~1000），松手触发 DragEnded；绿线 = 起点，红线 = 终点，蓝带 = 区间。",
                12, 96, 380, 46, page2);
            tnote.ForeColor = Color.FromArgb(0x5C, 0x5C, 0x5C);
        }

        // ---------------- 卡片 3：表格 + 图片框选 + 进度 ----------------
        private void BuildGridGroup()
        {
            GroupBox g = new GroupBox();
            g.Text = "";
            g.Location = new Point(460, 238);
            g.Size = new Size(424, 366);
            Controls.Add(g);

            _grid = new DataGridView();
            _grid.Location = new Point(12, 12);
            _grid.Size = new Size(396, 170);
            _grid.AllowUserToAddRows = false;
            _grid.AllowUserToDeleteRows = false;
            _grid.ReadOnly = true;
            _grid.RowHeadersVisible = false;
            _grid.SelectionMode = DataGridViewSelectionMode.FullRowSelect;
            _grid.MultiSelect = false;
            _grid.Columns.Add("名称", "名称");
            _grid.Columns.Add("状态", "状态");
            _grid.Columns.Add("备注", "备注");
            _grid.Rows.Add(new object[] { "任务一", "完成", "100%" });
            _grid.Rows.Add(new object[] { "任务二", "编码中", "42%" });
            _grid.Rows.Add(new object[] { "任务三", "等待", "-" });
            g.Controls.Add(_grid);

            MakeLabel("图片框选控件（UiCropBox：16:9 锁定，可拖动/缩放选框）：", 12, 190, 396, 24, g);
            _cropBox = new UiCropBox();
            _cropBox.Location = new Point(12, 218);
            _cropBox.Size = new Size(200, 112);
            g.Controls.Add(_cropBox);
            _cropFrame = MakeSampleBitmap(320, 180);
            _cropBox.Frame = _cropFrame;
            _cropBox.SetSourceSize(320, 180);
            _cropBox.Aspect = 16.0 / 9.0;
            _cropBox.SetSelection(40, 22, 240, 135);

            _barSide = new UiProgressBar();
            _barSide.Location = new Point(224, 218);
            _barSide.Size = new Size(188, 26);
            _barSide.Minimum = 0;
            _barSide.Maximum = 100;
            _barSide.Value = 75;
            _barSide.SetText("第二进度：75%", null);
            g.Controls.Add(_barSide);

            Label gnote = MakeLabel("UiTheme.SkinGrid + UiGrid.EnableLastColumnFit：表头统一浅灰加粗样式，末列自动填满且不出现横向滚动条。",
                224, 256, 188, 74, g);
            gnote.ForeColor = Color.FromArgb(0x5C, 0x5C, 0x5C);
        }

        /// <summary>Prepare 之后（已按 DPI 缩放）收尾：表头/列宽按当前 DPI 设定并让末列自适应。</summary>
        private void FinishDemoLayout()
        {
            // 表格皮肤 SkinGrid 统一了表头样式；列宽此时按当前 DPI 换算后让末列填满
            _grid.Columns[0].Width = _grid.LogicalToDeviceUnits(120);
            _grid.Columns[1].Width = _grid.LogicalToDeviceUnits(110);
            UiGrid.MarkLastColumn(_grid);
            UiGrid.FitLastColumn(_grid, 80);
            UiGrid.EnableLastColumnFit(_grid, 80);
        }

        private static Label MakeLabel(string text, int x, int y, int w, int h, Control parent)
        {
            Label l = new Label();
            l.Text = text;
            l.Location = new Point(x, y);
            l.Size = new Size(w, h);
            l.TextAlign = ContentAlignment.MiddleLeft;
            l.UseMnemonic = false;
            parent.Controls.Add(l);
            return l;
        }

        private static Bitmap MakeSampleBitmap(int w, int h)
        {
            Bitmap bmp = new Bitmap(w, h);
            using (Graphics g = Graphics.FromImage(bmp))
            {
                using (System.Drawing.Drawing2D.LinearGradientBrush br = new System.Drawing.Drawing2D.LinearGradientBrush(
                    new Rectangle(0, 0, w, h), Color.FromArgb(0x2B, 0x5C, 0x8A), Color.FromArgb(0x8F, 0xC4, 0xD8), 35f))
                    g.FillRectangle(br, 0, 0, w, h);
                using (SolidBrush b = new SolidBrush(Color.FromArgb(230, 255, 255, 255)))
                using (Font f = new Font("Microsoft YaHei UI", 14f, FontStyle.Bold))
                    g.DrawString("示例源帧 320 × 180", f, b, 56, 70);
            }
            return bmp;
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing && _cropFrame != null) { try { _cropFrame.Dispose(); } catch { } _cropFrame = null; }
            base.Dispose(disposing);
        }
    }
}
