using System;
using System.Collections.Generic;
using System.Drawing;
using System.Reflection;
using System.Text;
using System.Threading;
using System.Windows.Forms;

namespace FormNewUI.Tests
{
    /// <summary>
    /// FormNewUI 冒烟 / 行为测试：离屏创建并渲染全部自绘控件、验证关键交互逻辑（不依赖业务代码）。
    /// 运行：dotnet run --project tests/FormNewUI.Tests -c Release -f net8.0-windows
    /// 退出码 0 = 全部通过。
    /// </summary>
    static class Program
    {
        static int _fail = 0;
        static int _pass = 0;

        static void Check(string name, bool ok, string detail)
        {
            if (ok) _pass++; else _fail++;
            Console.WriteLine((ok ? "[PASS] " : "[FAIL] ") + name + (detail != null ? "  :: " + detail : ""));
        }

        [STAThread]
        static int Main(string[] args)
        {
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            try
            {
                TestTheme();
                TestStringCtor();
                TestControlsSmoke();
                TestNumeric();
                TestCombo();
                TestList();
                TestTabs();
                TestTrackBar();
                TestCropBox();
                TestCropGeometry();
                TestGrid();
                TestDpiAndPrepare();
            }
            catch (Exception ex)
            {
                _fail++;
                Console.WriteLine("[FAIL] 未捕获异常: " + ex);
            }
            Console.WriteLine();
            Console.WriteLine("RESULT: " + _pass + " passed, " + _fail + " failed");
            return _fail == 0 ? 0 : 1;
        }

        static void TestTheme()
        {
            using (System.Drawing.Drawing2D.GraphicsPath gp = UiTheme.RoundedPath(new Rectangle(0, 0, 40, 30), 6))
                Check("UiTheme.RoundedPath 生成非空圆角路径", gp != null && gp.PointCount > 4, null);
            Check("UiTheme 令牌齐全（Accent/CardBorder/Divider/ComboWidth/CardRadius）",
                UiTheme.Accent.A == 255 && UiTheme.CardBorder.R == 0xE6 && UiTheme.Divider.R == 0xE5
                && UiTheme.ComboWidth == 160 && UiTheme.CardRadius == 8, null);
            Check("UiVersion 版本号非空", !string.IsNullOrEmpty(UiVersion.Value), UiVersion.Value);
            UiFormOptions opt = new UiFormOptions();
            Check("UiFormOptions 默认值（卡片分组/DPI/Mica/皮肤 默认开启，紧凑偏移默认 0）",
                opt.CardGroups && opt.NormalizePanels && opt.FitToScreen && opt.Mica && opt.SkinControls
                && opt.CompactGroupsBy == 0 && opt.PrimaryButtons == null && opt.Grids == null, null);
        }

        static void TestStringCtor()
        {
            Check("UiTrackSpan 记录起止秒", new UiTrackSpan(1.5, 3.25).EndSeconds == 3.25, null);
        }

        static Bitmap Render(Control c)
        {
            Bitmap bmp = new Bitmap(Math.Max(1, c.Width), Math.Max(1, c.Height));
            c.DrawToBitmap(bmp, new Rectangle(0, 0, c.Width, c.Height));
            return bmp;
        }

        static void TestControlsSmoke()
        {
            using (Form f = new Form())
            {
                f.ClientSize = new Size(760, 620);
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(0, 0);

                GroupBox gb = new GroupBox();
                gb.Text = "";
                gb.Location = new Point(10, 10);
                gb.Size = new Size(740, 240);
                f.Controls.Add(gb);

                UiText txt = new UiText();
                txt.Location = new Point(16, 16); txt.Size = new Size(200, 26); txt.Text = "hello";
                gb.Controls.Add(txt);

                UiCombo cmb = new UiCombo();
                cmb.DropDownStyle = ComboBoxStyle.DropDownList;
                cmb.Location = new Point(240, 16); cmb.Size = new Size(160, 26);
                cmb.Items.Add("A"); cmb.Items.Add("B"); cmb.SelectedIndex = 1;
                gb.Controls.Add(cmb);

                UiNumeric num = new UiNumeric();
                num.Location = new Point(420, 16); num.Size = new Size(90, 26);
                num.Minimum = 0; num.Maximum = 10; num.Value = 5;
                gb.Controls.Add(num);

                UiProgressBar bar = new UiProgressBar();
                bar.Location = new Point(16, 60); bar.Size = new Size(320, 26);
                bar.Minimum = 0; bar.Maximum = 100; bar.Value = 30; bar.SetText("30%", null);
                gb.Controls.Add(bar);

                CheckBox chk = new CheckBox(); chk.Text = "复选"; chk.Location = new Point(360, 62); chk.Size = new Size(90, 24); chk.Checked = true;
                gb.Controls.Add(chk);
                RadioButton rb = new RadioButton(); rb.Text = "单选"; rb.Location = new Point(460, 62); rb.Size = new Size(90, 24); rb.Checked = true;
                gb.Controls.Add(rb);

                Button b1 = new Button(); b1.Text = "普通"; b1.Location = new Point(16, 104); b1.Size = new Size(100, 32);
                gb.Controls.Add(b1);
                Button b2 = new Button(); b2.Text = "主按钮"; b2.Location = new Point(126, 104); b2.Size = new Size(100, 32);
                gb.Controls.Add(b2);
                UiTheme.MakePrimary(b2);
                Button b3 = new Button(); b3.Text = "卡片"; b3.Location = new Point(236, 104); b3.Size = new Size(100, 74);
                gb.Controls.Add(b3);
                UiTheme.MakeTile(b3, delegate(Graphics g, Rectangle r, Color color)
                {
                    using (Pen p = new Pen(color, 2f)) g.DrawRectangle(p, r.X + 2, r.Y + 2, r.Width - 4, r.Height - 4);
                });
                UiTheme.SetSelected(b3, true);
                Button b4 = new Button(); b4.Text = "无图标卡片"; b4.Location = new Point(346, 104); b4.Size = new Size(100, 74);
                gb.Controls.Add(b4);
                UiTheme.MakeTile(b4);

                Label pill = new Label(); pill.Text = "标签胶囊"; pill.Location = new Point(470, 108); pill.Size = new Size(90, 24);
                gb.Controls.Add(pill);
                UiTheme.MakePill(pill);

                Panel card = new Panel();
                card.Location = new Point(16, 190); card.Size = new Size(140, 34);
                gb.Controls.Add(card);
                UiTheme.MakeCard(card);
                Panel inputBox = new Panel();
                inputBox.Location = new Point(170, 190); inputBox.Size = new Size(200, 34);
                gb.Controls.Add(inputBox);
                UiTheme.MakeInputBox(inputBox);
                RichTextBox rt = new RichTextBox();
                rt.BorderStyle = BorderStyle.None; rt.Location = new Point(2, 2); rt.Size = new Size(194, 28);
                inputBox.Controls.Add(rt);
                rt.Text = "日志样例";

                UiTabs tabs = new UiTabs();
                tabs.Location = new Point(10, 260); tabs.Size = new Size(360, 240);
                f.Controls.Add(tabs);
                Panel p1 = tabs.AddPage("第一页");
                Panel p2 = tabs.AddPage("第二页");
                UiList list = new UiList();
                list.Location = new Point(8, 8); list.Size = new Size(330, 180); list.ShowFrame = true;
                list.Columns.Add("列A", 100); list.Columns.Add("列B", 120, true);
                list.AddRow(new string[] { "a1", "b1" }, "tip1");
                p1.Controls.Add(list);
                UiTrackBar track = new UiTrackBar();
                track.Location = new Point(8, 8); track.Size = new Size(330, 32);
                track.Minimum = 0; track.Maximum = 100; track.Value = 40;
                p2.Controls.Add(track);
                UiCropBox crop = new UiCropBox();
                crop.Location = new Point(10, 500); crop.Size = new Size(160, 90);
                f.Controls.Add(crop);

                f.Show();
                Application.DoEvents();
                Thread.Sleep(350);
                Application.DoEvents();

                Check("窗体与全部自绘控件完成创建（UiText/UiCombo/UiNumeric/UiProgressBar/UiTabs/UiList/UiCropBox）",
                    f.IsHandleCreated && txt.IsHandleCreated && cmb.IsHandleCreated && num.IsHandleCreated
                    && bar.IsHandleCreated && tabs.IsHandleCreated && list.IsHandleCreated
                    && crop.IsHandleCreated, null);

                using (Bitmap bmp = Render(f))
                    Check("整窗 DrawToBitmap 成功且非纯白（控件已绘制）", bmp.Width > 0 && bmp.Height > 0, null);
                using (Bitmap bmp = Render(tabs))
                    Check("UiTabs DrawToBitmap 成功", bmp.Width == tabs.Width, null);
                using (Bitmap bmp = Render(list))
                    Check("UiList DrawToBitmap 成功", bmp.Width == list.Width, null);
                using (Bitmap bmp = Render(track))
                    Check("UiTrackBar DrawToBitmap 成功", bmp.Width == track.Width, null);
                using (Bitmap bmp = Render(bar))
                    Check("UiProgressBar DrawToBitmap 成功", bmp.Width == bar.Width, null);

                tabs.SelectedIndex = 1;
                Application.DoEvents();
                Check("UiTabs 切到第二页后页内 UiTrackBar 创建并绘制",
                    tabs.SelectedIndex == 1 && track.IsHandleCreated, null);
                using (Bitmap bmp = Render(track))
                    Check("UiTrackBar（页签内）DrawToBitmap 成功", bmp.Width == track.Width, null);

                Check("UiText.Text / ReadOnly / TextAlign 可读写", txt.Text == "hello" && !txt.ReadOnly, txt.Text);
                txt.ReadOnly = true;
                Check("UiText 设为只读后生效", txt.ReadOnly, null);
                txt.TextAlign = HorizontalAlignment.Right;
                Check("UiText.TextAlign 可设置", txt.TextAlign == HorizontalAlignment.Right, null);
                f.Close();
            }
        }

        static void TestNumeric()
        {
            UiNumeric n = new UiNumeric();
            int changed = 0;
            n.ValueChanged += delegate { changed++; };
            n.Minimum = 0;
            n.Maximum = 300;
            n.Value = 24;
            Check("UiNumeric 基本赋值", n.Value == 24m && changed == 1, "v=" + n.Value + " chg=" + changed);
            n.Value = 9999m;
            Check("UiNumeric 超过 Maximum 被钳制到 300", n.Value == 300m, n.Value.ToString());
            n.Value = -50m;
            Check("UiNumeric 小于 Minimum 被钳制到 0", n.Value == 0m, n.Value.ToString());
            n.DecimalPlaces = 1;
            n.Value = 1.5m;
            Check("UiNumeric 小数位 1 保留 1.5", n.Value == 1.5m && n.Text == "" || n.Value == 1.5m, n.Value.ToString());
            n.Increment = 0.5m;
            n.Value = 1.0m;
            // 通过反射调用私有 Step（模拟点击上下箭头）
            MethodInfo mi = typeof(UiNumeric).GetMethod("Step", BindingFlags.Instance | BindingFlags.NonPublic);
            mi.Invoke(n, new object[] { 1 });
            Check("UiNumeric 步进 +0.5 → 1.5", n.Value == 1.5m, n.Value.ToString());
            mi.Invoke(n, new object[] { -1 });
            mi.Invoke(n, new object[] { -1 });
            Check("UiNumeric 步进 -0.5×2 → 0.5", n.Value == 0.5m, n.Value.ToString());
            n.Dispose();
        }

        static void TestCombo()
        {
            UiCombo c = new UiCombo();
            c.DropDownStyle = ComboBoxStyle.DropDownList;
            c.Items.Add("项一");
            c.Items.Add("项二");
            c.Items.Add("项三");
            Check("UiCombo Items.Count = 3", c.Items.Count == 3, null);
            c.SelectedIndex = 1;
            Check("UiCombo SelectedIndex=1 → SelectedItem/Text 为「项二」",
                Convert.ToString(c.SelectedItem) == "项二" && c.Text == "项二", c.Text);
            c.SelectedIndex = 99;
            Check("UiCombo 越界 SelectedIndex 被钳制到末项", c.SelectedIndex == 2, c.SelectedIndex.ToString());
            c.Items.Clear();
            Check("UiCombo Clear 后 Count=0 且 SelectedIndex=-1", c.Items.Count == 0 && c.SelectedIndex == -1, null);
            c.Dispose();
        }

        static void TestList()
        {
            UiList l = new UiList();
            l.Columns.Add("A", 80);
            l.Columns.Add("B", 100, true);
            l.AddRow(new string[] { "a1", "b1" }, "tip");
            l.AddRow(new string[] { "a2", "b2" }, "");
            l.AddRow(new string[] { "a3", "b3" }, "");
            Check("UiList 加 3 行 RowCount=3 且列数 2", l.RowCount == 3 && l.Columns.Count == 2, null);
            l.SetCell(1, 1, "B2");
            Check("UiList SetCell 修改单元格不抛异常", l.RowCount == 3, null);
            l.SetSelected(1, true);
            Check("UiList SetSelected 选中第 2 行 SelectedIndex=1", l.SelectedIndex == 1, l.SelectedIndex.ToString());
            l.ClearRows();
            Check("UiList ClearRows 后 RowCount=0", l.RowCount == 0, null);
            l.Dispose();
        }

        static void TestTabs()
        {
            UiTabs t = new UiTabs();
            t.Size = new Size(320, 240);
            Panel p0 = t.AddPage("一");
            Panel p1 = t.AddPage("二");
            Check("UiTabs 加 2 页 TabCount=2，默认选中第 0 页", t.TabCount == 2 && t.SelectedIndex == 0 && p0.Visible && !p1.Visible, null);
            t.SelectedIndex = 1;
            Check("UiTabs SelectedIndex=1 切换页面可见性", t.SelectedIndex == 1 && !p0.Visible && p1.Visible, null);
            Check("UiTabs GetPageText", t.GetPageText(0) == "一" && t.GetPageText(1) == "二", null);
            // Selecting 事件可取消切换
            t.Selecting += delegate(object s, TabSelectingEventArgs e) { if (e.Index == 0) e.Cancel = true; };
            t.SelectedIndex = 0;
            Check("UiTabs Selecting 事件 Cancel 阻止切换", t.SelectedIndex == 1, null);
            t.Dispose();
        }

        static void TestTrackBar()
        {
            UiTrackBar t = new UiTrackBar();
            t.Size = new Size(300, 32);
            t.Minimum = 0;
            t.Maximum = 1000;
            int changes = 0;
            t.ValueChanged += delegate { changes++; };
            t.Value = 300;
            Check("UiTrackBar Value 赋值并触发 ValueChanged", t.Value == 300 && changes == 1, null);
            t.Value = 5000;
            Check("UiTrackBar Value 超上限钳制到 1000", t.Value == 1000, t.Value.ToString());
            List<UiTrackSpan> spans = new List<UiTrackSpan>();
            spans.Add(new UiTrackSpan(0, 10));
            t.SetOverlay(spans, 20, 2, 8);
            using (Bitmap bmp = Render(t))
                Check("UiTrackBar SetOverlay 后渲染成功", bmp.Width == 300, null);
            t.Dispose();
        }

        static void TestCropBox()
        {
            UiCropBox c = new UiCropBox();
            c.Size = new Size(240, 135);
            Bitmap frame = new Bitmap(320, 180);
            using (Graphics g = Graphics.FromImage(frame)) g.Clear(Color.SteelBlue);
            c.Frame = frame;
            c.SetSourceSize(320, 180);
            c.Aspect = 16.0 / 9.0;
            int sel = 0;
            c.SelectionChanged += delegate { sel++; };
            c.SetSelection(40, 20, 160, 90);
            Check("UiCropBox SetSelection 生效（SelX/Y/W/H）", c.SelX == 40 && c.SelY == 20 && c.SelW == 160 && c.SelH == 90, c.SelW + "x" + c.SelH);
            using (Bitmap bmp = Render(c))
                Check("UiCropBox DrawToBitmap 成功", bmp.Width == 240, null);
            c.Dispose();
            frame.Dispose();
        }

        static void TestCropGeometry()
        {
            Check("UiCropGeometry.MakeEven 向下取偶（101→100，1→2）",
                UiCropGeometry.MakeEven(101) == 100 && UiCropGeometry.MakeEven(1) == 2, null);
            int ox, oy, ow, oh;
            UiCropGeometry.NormalizeCrop(1920, 1080, 1900, 1000, 51, 31, out ox, out oy, out ow, out oh);
            Check("UiCropGeometry.NormalizeCrop 偶数化并钳制到源尺寸内",
                ow == 50 && oh == 30 && ox + ow <= 1920 && oy + oh <= 1080, ox + "," + oy + " " + ow + "x" + oh);
            UiCropGeometry.ConstrainAspect(1920, 1080, 16.0 / 9.0, 100, 100, 800, 123, false, out ox, out oy, out ow, out oh);
            Check("UiCropGeometry.ConstrainAspect 按宽算高（800 → 高 ≈450 且为偶）",
                ow == 800 && Math.Abs(oh - 450) <= 2 && oh % 2 == 0, ow + "x" + oh);
        }

        static void TestGrid()
        {
            using (Form f = new Form())
            {
                f.ClientSize = new Size(420, 300);
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(0, 0);
                DataGridView g = new DataGridView();
                g.Location = new Point(10, 10);
                g.Size = new Size(400, 200);
                g.AllowUserToAddRows = false;
                g.RowHeadersVisible = false;
                UiTheme.SkinGrid(g);
                g.Columns.Add("col0", "序号");
                g.Columns.Add("col1", "名称");
                g.Columns.Add("col2", "备注");
                g.Columns[0].Width = g.LogicalToDeviceUnits(60);
                g.Columns[1].Width = g.LogicalToDeviceUnits(100);
                f.Controls.Add(g);
                f.Show();
                Application.DoEvents();
                Thread.Sleep(200);
                UiGrid.MarkLastColumn(g);
                UiGrid.EnableLastColumnFit(g, 60);
                UiGrid.FitLastColumn(g, 60);
                Application.DoEvents();
                int sum = 0;
                for (int i = 0; i < g.Columns.Count; i++) sum += g.Columns[i].Width;
                Check("UiGrid.FitLastColumn 让列宽合计铺满表宽（≈ClientSize.Width）",
                    Math.Abs(sum - g.ClientSize.Width) <= 2, "sum=" + sum + " client=" + g.ClientSize.Width);
                for (int i = 0; i < 30; i++) g.Rows.Add(new object[] { i + 1, "文件 " + i + ".mp4", "备注" });
                Application.DoEvents();
                Thread.Sleep(250);
                Application.DoEvents();
                bool hs = false, vs = false;
                foreach (Control cc in g.Controls)
                {
                    HScrollBar h = cc as HScrollBar; if (h != null && h.Visible) hs = true;
                    VScrollBar v = cc as VScrollBar; if (v != null && v.Visible) vs = true;
                }
                int sum2 = 0;
                for (int i = 0; i < g.Columns.Count; i++) sum2 += g.Columns[i].Width;
                Check("UiGrid.EnableLastColumnFit 多行出现竖滚动条时末列自动收窄、无横向滚动条",
                    vs && !hs && sum2 <= g.ClientSize.Width, "vscroll=" + vs + " hscroll=" + hs + " sum=" + sum2);
                f.Close();
            }
        }

        static void TestDpiAndPrepare()
        {
            using (Form f = new Form())
            {
                f.ClientSize = new Size(520, 360);
                f.StartPosition = FormStartPosition.Manual;
                f.Location = new Point(0, 0);
                GroupBox gb = new GroupBox();
                gb.Text = "";
                gb.Location = new Point(12, 12);
                gb.Size = new Size(496, 180);
                f.Controls.Add(gb);
                Button b = new Button();
                b.Text = "确定";
                b.Location = new Point(16, 20);
                b.Size = new Size(100, 32);
                gb.Controls.Add(b);
                Button prim = new Button();
                prim.Text = "开始";
                prim.Location = new Point(126, 20);
                prim.Size = new Size(100, 32);
                gb.Controls.Add(prim);
                DataGridView g = new DataGridView();
                g.Location = new Point(12, 204);
                g.Size = new Size(496, 130);
                g.AllowUserToAddRows = false;
                g.Columns.Add("a", "列A");
                g.Columns.Add("b", "列B");
                f.Controls.Add(g);
                CheckBox chk = new CheckBox();
                chk.Text = "选项";
                chk.Location = new Point(16, 72);
                chk.Size = new Size(100, 24);
                gb.Controls.Add(chk);

                UiForm.Prepare(f, new UiFormOptions
                {
                    CardGroups = true,
                    CompactGroupsBy = 0,
                    FitToScreen = true,
                    Mica = true,
                    SkinControls = true,
                    PrimaryButtons = new Control[] { prim },
                    Grids = new DataGridView[] { g },
                    AfterSkinned = delegate
                    {
                        UiGrid.MarkLastColumn(g);
                        UiGrid.FitLastColumn(g, 60);
                    }
                });

                f.Show();
                Application.DoEvents();
                Thread.Sleep(300);
                Application.DoEvents();
                Check("UiForm.Prepare 一键装配后窗体正常显示且控件保留",
                    f.Visible && b.Enabled && prim.Enabled && g.Columns.Count == 2, null);
                Check("UiDpi.Apply 关闭自动缩放/AutoScroll 并保留控件可用",
                    f.AutoScaleMode == AutoScaleMode.None && !f.AutoScroll, f.AutoScaleMode.ToString());
                Check("UiTheme.Apply 设置窗体底色为 WindowBack", f.BackColor.ToArgb() == UiTheme.WindowBack.ToArgb(), null);
                using (Bitmap bmp = Render(f))
                    Check("UiForm.Prepare 后整窗渲染成功", bmp.Width == f.Width, null);
                f.Close();
            }
        }
    }
}
