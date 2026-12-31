using System;
using System.Drawing;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>
    /// DataGridView 列宽拖动增强：原生实现下最后一列只能拖到网格右边界、无法继续加宽（内容较长时看不全）。
    /// 这里把最后一列交给自绘拖动：在列标题右边界按下并左右拖动即可任意加宽/收窄，超过网格宽度时自动出现横向滚动条。
    /// 其余列仍走 DataGridView 原生拖动。
    /// </summary>
    public static class UiGrid
    {
        private sealed class State
        {
            public DataGridView Grid;
            public int Col = -1;
            public int StartX;
            public int StartW;
            public int TargetW;
            public bool Dragging;
            public bool Hover;
        }

        public static void EnableLastColumnDrag(DataGridView g)
        {
            if (g == null) return;
            var st = new State();
            st.Grid = g;
            g.MouseDown += delegate(object s, MouseEventArgs e) { OnDown(st, e); };
            g.MouseMove += delegate(object s, MouseEventArgs e) { OnMove(st, e); };
            g.MouseUp += delegate(object s, MouseEventArgs e) { OnUp(st, e); };
            g.MouseLeave += delegate { if (!st.Dragging && st.Hover) { st.Hover = false; try { st.Grid.Cursor = Cursors.Default; } catch { } } };
        }

        /// <summary>当前最后一个可见列的序号；无可见列返回 -1。</summary>
        private static int LastVisibleColumn(DataGridView g)
        {
            for (int i = g.Columns.Count - 1; i >= 0; i--)
                if (g.Columns[i].Visible) return i;
            return -1;
        }

        /// <summary>
        /// 把最后一列宽度调整到填满网格可用宽度（自动扣除竖向滚动条宽度），
        /// 用于固定列宽表格：空表时表头铺满到右边框，有数据滚动条出现时最后一列自动收窄，不产生横向滚动条。
        /// </summary>
        public static void FitLastColumn(DataGridView g, int minLogicalWidth)
        {
            if (g == null || g.IsDisposed || g.Columns.Count == 0) return;
            int last = -1;
            for (int i = g.Columns.Count - 1; i >= 0; i--)
                if (g.Columns[i].Visible) { last = i; break; }
            if (last < 0) return;
            int vw = 0;
            for (int i = 0; i < g.Controls.Count; i++)
            {
                VScrollBar vs = g.Controls[i] as VScrollBar;
                if (vs != null && vs.Visible) { vw = vs.Width; break; }
            }
            int avail = g.ClientSize.Width - vw;
            int used = 0;
            for (int i = 0; i < last; i++)
                if (g.Columns[i].Visible) used += g.Columns[i].Width;
            int w = avail - used;
            int min = g.LogicalToDeviceUnits(minLogicalWidth);
            if (w < min) w = min;
            if (g.Columns[last].Width != w)
            {
                try { g.Columns[last].Width = w; } catch { }
            }
        }

        /// <summary>挂接行数/尺寸/句柄变化自动调用 FitLastColumn（消息空闲时延后一次，等滚动条状态稳定）。</summary>
        public static void EnableLastColumnFit(DataGridView g, int minLogicalWidth)
        {
            if (g == null) return;
            g.RowsAdded += delegate { ScheduleFit(g, minLogicalWidth); };
            g.RowsRemoved += delegate { ScheduleFit(g, minLogicalWidth); };
            g.SizeChanged += delegate { ScheduleFit(g, minLogicalWidth); };
            g.VisibleChanged += delegate { ScheduleFit(g, minLogicalWidth); };
            g.HandleCreated += delegate { ScheduleFit(g, minLogicalWidth); };
        }

        private static void ScheduleFit(DataGridView g, int minLogicalWidth)
        {
            if (g == null || g.IsDisposed || g.Disposing) return;
            try
            {
                if (g.IsHandleCreated)
                    g.BeginInvoke((MethodInvoker)delegate { FitLastColumn(g, minLogicalWidth); });
                else FitLastColumn(g, minLogicalWidth);
            }
            catch { FitLastColumn(g, minLogicalWidth); }
        }

        /// <summary>标记最后一列为自绘拖动（不再用原生 Resizable，避免两者抢占）。</summary>
        public static void MarkLastColumn(DataGridView g)
        {
            if (g == null) return;
            int last = LastVisibleColumn(g);
            if (last >= 0) g.Columns[last].Resizable = DataGridViewTriState.False;
        }

        private static Rectangle HeaderRect(DataGridView g, int col)
        {
            Rectangle body = g.GetColumnDisplayRectangle(col, true);
            int top = 1;
            return new Rectangle(body.X, top, body.Width, g.ColumnHeadersHeight);
        }

        private static bool NearRightEdge(DataGridView g, int col, MouseEventArgs e, out Rectangle hr)
        {
            hr = HeaderRect(g, col);
            int tol = g.LogicalToDeviceUnits(5);
            return e.Y >= hr.Top && e.Y <= hr.Bottom && Math.Abs(e.X - hr.Right) <= tol;
        }

        /// <summary>
        /// 最后一列加宽超出网格宽度时，DataGridView 会在内部布局中把它压回最小宽度（并出现横向滚动条）。
        /// 因此在设置宽度后延迟再写一次（消息空闲时），保证最终宽度为用户拖到的目标值。
        /// </summary>
        private static void ApplyLastWidth(DataGridView g, int col, int w)
        {
            if (g == null || col < 0 || col >= g.Columns.Count) return;
            try { if (g.Columns[col].Width != w) g.Columns[col].Width = w; } catch { }
            // 原生列宽拖动状态机在鼠标消息处理末尾会把最后一列压回最小宽度，故在消息空闲时再设一次
            try
            {
                g.BeginInvoke((MethodInvoker)delegate
                {
                    if (g.IsDisposed || g.Disposing) return;
                    if (col >= g.Columns.Count) return;
                    try { if (g.Columns[col].Width != w) g.Columns[col].Width = w; } catch { }
                });
            }
            catch { }
        }

        private static void OnDown(State st, MouseEventArgs e)
        {
            if (e.Button != MouseButtons.Left) return;
            DataGridView g = st.Grid;
            int last = LastVisibleColumn(g);
            if (last < 0) return;
            Rectangle hr;
            if (!NearRightEdge(g, last, e, out hr)) return;
            st.Col = last;
            st.StartX = e.X;
            st.StartW = g.Columns[last].Width;
            st.TargetW = st.StartW;
            st.Dragging = true;
            try { g.Capture = true; } catch { }
        }

        private static void OnMove(State st, MouseEventArgs e)
        {
            DataGridView g = st.Grid;
            if (st.Dragging && st.Col >= 0)
            {
                int min = g.LogicalToDeviceUnits(30);
                int w = st.StartW + (e.X - st.StartX);
                if (w < min) w = min;
                st.TargetW = w;
                // 每次移动都排队重设一次（即使当前宽度已等于目标，原生处理仍可能把它压回）
                try { g.Columns[st.Col].Width = w; } catch { }
                try
                {
                    g.BeginInvoke((MethodInvoker)delegate
                    {
                        if (g.IsDisposed || g.Disposing) return;
                        if (st.Col < 0 || st.Col >= g.Columns.Count) return;
                        try { if (g.Columns[st.Col].Width != w) g.Columns[st.Col].Width = w; } catch { }
                    });
                }
                catch { }
                return;
            }
            int last = LastVisibleColumn(g);
            bool hover = false;
            if (last >= 0 && g.Enabled)
            {
                Rectangle hr;
                hover = NearRightEdge(g, last, e, out hr);
            }
            if (hover != st.Hover)
            {
                st.Hover = hover;
                try { g.Cursor = hover ? Cursors.VSplit : Cursors.Default; } catch { }
            }
        }

        private static void OnUp(State st, MouseEventArgs e)
        {
            if (!st.Dragging) return;
            int col = st.Col;
            int target = st.TargetW;
            st.Dragging = false;
            st.Col = -1;
            try { st.Grid.Capture = false; } catch { }
            if (col >= 0 && col < st.Grid.Columns.Count && target > 0) ApplyLastWidth(st.Grid, col, target);
        }
    }
}
