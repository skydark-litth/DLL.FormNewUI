using System;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>原画面选区控件：Zoom 显示源帧、半透明遮罩、裁切框与 8 手柄；鼠标拖拽框选/移动/缩放。</summary>
    public class UiCropBox : Control
    {
        private Bitmap _frame;
        private int _srcW, _srcH;
        private int _sx, _sy, _sw, _sh;
        private double _aspect;
        private bool _dragging;
        private int _dragMode;   // 0=新框 1=移动 2=缩放
        private int _dragCorner; // bit0=1 锚点在左, bit1=1 锚点在上（ResizeWithAspect 用）
        private int _dragEdge;   // 0=角 1=上 2=右 3=下 4=左
        private int _downX, _downY;
        private int _startX, _startY, _startW, _startH;

        public event Action SelectionChanged;

        public UiCropBox()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
        }

        public Bitmap Frame
        {
            get { return _frame; }
            set { _frame = value; Invalidate(); }
        }

        public double Aspect { get { return _aspect; } set { _aspect = value; Invalidate(); } }
        public int SelX { get { return _sx; } }
        public int SelY { get { return _sy; } }
        public int SelW { get { return _sw; } }
        public int SelH { get { return _sh; } }

        public void SetSourceSize(int w, int h) { _srcW = w; _srcH = h; Invalidate(); }

        public void SetSelection(int x, int y, int w, int h)
        {
            _sx = x; _sy = y; _sw = w; _sh = h;
            Invalidate();
        }

        private Rectangle Disp
        {
            get
            {
                int iw = _frame != null ? _frame.Width : _srcW;
                int ih = _frame != null ? _frame.Height : _srcH;
                return UiCropGeometry.ImageDisplayRect(iw, ih, Width, Height);
            }
        }

        private int[] HandlePoints(Rectangle sel)
        {
            int[] p = new int[16];
            int x1 = sel.X, y1 = sel.Y, x2 = sel.Right, y2 = sel.Bottom;
            int mx = (x1 + x2) / 2, my = (y1 + y2) / 2;
            p[0] = x1; p[1] = y1; p[2] = mx; p[3] = y1;
            p[4] = x2; p[5] = y1; p[6] = x2; p[7] = my;
            p[8] = x2; p[9] = y2; p[10] = mx; p[11] = y2;
            p[12] = x1; p[13] = y2; p[14] = x1; p[15] = my;
            return p;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            Rectangle d = Disp;
            if (_frame != null) g.DrawImage(_frame, d);
            if (d.Width <= 0 || d.Height <= 0) return;
            int iw = _frame != null ? _frame.Width : _srcW;
            int ih = _frame != null ? _frame.Height : _srcH;
            int cx, cy, cx2, cy2;
            UiCropGeometry.ImageToControl(_sx, _sy, d, iw, ih, out cx, out cy);
            UiCropGeometry.ImageToControl(_sx + _sw, _sy + _sh, d, iw, ih, out cx2, out cy2);
            Rectangle sel = new Rectangle(cx, cy, Math.Max(1, cx2 - cx), Math.Max(1, cy2 - cy));
            using (var mask = new SolidBrush(Color.FromArgb(140, 0, 0, 0)))
            {
                g.FillRectangle(mask, d.X, d.Y, d.Width, Math.Max(0, sel.Top - d.Top));
                g.FillRectangle(mask, d.X, sel.Bottom, d.Width, Math.Max(0, d.Bottom - sel.Bottom));
                g.FillRectangle(mask, d.X, sel.Top, Math.Max(0, sel.Left - d.Left), sel.Height);
                g.FillRectangle(mask, sel.Right, sel.Top, Math.Max(0, d.Right - sel.Right), sel.Height);
            }
            using (var pen = new Pen(Color.FromArgb(0x40, 0xC0, 0xFF), UiDpi.Sf(this, 2.0)))
                g.DrawRectangle(pen, sel);
            int[] hp = HandlePoints(sel);
            int hs = UiDpi.S(this, 6);
            int hoff = hs / 2;
            for (int i = 0; i < hp.Length; i += 2)
            {
                using (var fill = new SolidBrush(Color.White))
                using (var border = new Pen(Color.FromArgb(0x1F, 0x6E, 0x9E)))
                {
                    g.FillRectangle(fill, hp[i] - hoff, hp[i + 1] - hoff, hs, hs);
                    g.DrawRectangle(border, hp[i] - hoff, hp[i + 1] - hoff, hs, hs);
                }
            }
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left || _srcW <= 0 || _srcH <= 0) return;
            Rectangle d = Disp;
            if (d.Width <= 0 || d.Height <= 0) return;
            int iw = _frame != null ? _frame.Width : _srcW;
            int ih = _frame != null ? _frame.Height : _srcH;
            int cx, cy, cx2, cy2;
            UiCropGeometry.ImageToControl(_sx, _sy, d, iw, ih, out cx, out cy);
            UiCropGeometry.ImageToControl(_sx + _sw, _sy + _sh, d, iw, ih, out cx2, out cy2);
            Rectangle sel = new Rectangle(cx, cy, Math.Max(1, cx2 - cx), Math.Max(1, cy2 - cy));
            int[] hp = HandlePoints(sel);
            int hit = -1;
            for (int i = 0; i < hp.Length; i += 2)
            {
                if (Math.Abs(e.X - hp[i]) <= UiDpi.S(this, 7)
                    && Math.Abs(e.Y - hp[i + 1]) <= UiDpi.S(this, 7)) { hit = i / 2; break; }
            }
            _downX = e.X; _downY = e.Y;
            _startX = _sx; _startY = _sy; _startW = _sw; _startH = _sh;
            _dragEdge = 0;
            if (hit >= 0)
            {
                _dragMode = 2;
                // 角命中 0/2/4/6 对应锚点 0/1/3/2；边中点命中 1/3/5/7 按相邻角锚点处理
                if (hit == 0) _dragCorner = 0;
                else if (hit == 1) { _dragCorner = 1; _dragEdge = 1; }
                else if (hit == 2) _dragCorner = 1;
                else if (hit == 3) { _dragCorner = 1; _dragEdge = 2; }
                else if (hit == 4) _dragCorner = 3;
                else if (hit == 5) { _dragCorner = 2; _dragEdge = 3; }
                else if (hit == 6) _dragCorner = 2;
                else if (hit == 7) { _dragCorner = 2; _dragEdge = 4; }
            }
            else if (sel.Contains(e.X, e.Y)) _dragMode = 1;
            else
            {
                _dragMode = 0;
                int ix, iy;
                UiCropGeometry.ControlToImage(e.X, e.Y, d, iw, ih, out ix, out iy);
                _startX = ix; _startY = iy; _startW = 0; _startH = 0;
                if (_aspect > 0)
                {
                    int sx2, sy2, sw2, sh2;
                    UiCropGeometry.ConstrainAspect(_srcW, _srcH, _aspect, ix, iy, 2, 2, false,
                        out sx2, out sy2, out sw2, out sh2);
                    SetSelection(sx2, sy2, sw2, sh2);
                }
                else SetSelection(ix, iy, 2, 2);
            }
            _dragging = true;
            Capture = true;
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (!_dragging || _srcW <= 0 || _srcH <= 0) return;
            Rectangle d = Disp;
            int iw = _frame != null ? _frame.Width : _srcW;
            int ih = _frame != null ? _frame.Height : _srcH;
            int mx, my;
            UiCropGeometry.ControlToImage(e.X, e.Y, d, iw, ih, out mx, out my);
            int ox, oy, ow, oh;
            if (_dragMode == 1)
            {
                int dx, dy;
                UiCropGeometry.ControlToImage(_downX, _downY, d, iw, ih, out dx, out dy);
                ox = _startX + (mx - dx); oy = _startY + (my - dy);
                if (ox < 0) ox = 0; if (oy < 0) oy = 0;
                if (ox + _startW > _srcW) ox = _srcW - _startW;
                if (oy + _startH > _srcH) oy = _srcH - _startH;
                UiCropGeometry.NormalizeCrop(_srcW, _srcH, ox, oy, _startW, _startH, out ox, out oy, out ow, out oh);
            }
            else if (_aspect > 0 && _dragMode == 2 && _dragEdge > 0)
            {
                // 锁定比例下拖单条边界：对边固定、另一维以中线对称等比伸缩
                UiCropGeometry.ResizeEdgeWithAspect(_srcW, _srcH, _aspect,
                    _startX, _startY, _startW, _startH, _dragEdge, mx, my, out ox, out oy, out ow, out oh);
            }
            else if (_aspect > 0 && _dragMode == 2)
            {
                UiCropGeometry.ResizeWithAspect(_srcW, _srcH, _aspect,
                    _startX, _startY, _startW, _startH, _dragCorner, mx, my, out ox, out oy, out ow, out oh);
            }
            else if (_aspect > 0 && _dragMode == 0)
            {
                int corner = (mx >= _startX ? 1 : 0) | (my >= _startY ? 2 : 0);
                UiCropGeometry.ResizeWithAspect(_srcW, _srcH, _aspect,
                    _startX, _startY, 0, 0, corner, mx, my, out ox, out oy, out ow, out oh);
            }
            else if (_dragMode == 0 || _dragMode == 2)
            {
                if (_dragMode == 2 && _dragEdge > 0)
                {
                    int x = _startX, y = _startY, w = _startW, h = _startH;
                    if (_dragEdge == 1) { y = Math.Min(my, _startY + _startH - 2); h = _startY + _startH - y; }
                    else if (_dragEdge == 2) { w = Math.Max(2, mx - _startX); }
                    else if (_dragEdge == 3) { h = Math.Max(2, my - _startY); }
                    else if (_dragEdge == 4) { x = Math.Min(mx, _startX + _startW - 2); w = _startX + _startW - x; }
                    UiCropGeometry.NormalizeCrop(_srcW, _srcH, x, y, w, h, out ox, out oy, out ow, out oh);
                }
                else
                {
                    int ax = _dragMode == 0 ? _startX : ((_dragCorner & 1) != 0 ? _startX : _startX + _startW);
                    int ay = _dragMode == 0 ? _startY : ((_dragCorner & 2) != 0 ? _startY : _startY + _startH);
                    int x = Math.Min(ax, mx), y = Math.Min(ay, my);
                    int w = Math.Abs(mx - ax), h = Math.Abs(my - ay);
                    UiCropGeometry.NormalizeCrop(_srcW, _srcH, x, y, w, h, out ox, out oy, out ow, out oh);
                }
            }
            else return;
            SetSelection(ox, oy, ow, oh);
            if (SelectionChanged != null) SelectionChanged();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (_dragging) { _dragging = false; Capture = false; }
        }
    }
}
