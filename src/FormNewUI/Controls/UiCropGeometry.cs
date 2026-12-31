using System;
using System.Drawing;

namespace FormNewUI
{
    /// <summary>
    /// 图片裁切框的纯几何助手（源像素坐标 ↔ 控件坐标、比例约束、偶数化与越界钳制）。
    /// UiCropBox 内部使用；也可供宿主自己的裁切逻辑复用。
    /// </summary>
    public static class UiCropGeometry
    {
        public static int MakeEven(int v)
                {
                    if (v < 2) return 2;
                    return v - (v % 2);
                }

        public static void NormalizeCrop(int srcW, int srcH, int x, int y, int w, int h,
                    out int ox, out int oy, out int ow, out int oh)
                {
                    ow = MakeEven(w);
                    oh = MakeEven(h);
                    if (srcW > 0 && ow > srcW) ow = MakeEven(srcW);
                    if (srcH > 0 && oh > srcH) oh = MakeEven(srcH);
                    if (ow < 2) ow = 2;
                    if (oh < 2) oh = 2;
                    ox = x < 0 ? 0 : x;
                    oy = y < 0 ? 0 : y;
                    if (srcW > 0 && ox + ow > srcW) ox = srcW - ow;
                    if (srcH > 0 && oy + oh > srcH) oy = srcH - oh;
                    if (ox < 0) ox = 0;
                    if (oy < 0) oy = 0;
                }

        public static void ResizeWithAspect(int srcW, int srcH, double aspect,
                    int startX, int startY, int startW, int startH,
                    int corner, int mx, int my,
                    out int ox, out int oy, out int ow, out int oh)
                {
                    ox = startX; oy = startY; ow = startW; oh = startH;
                    if (aspect <= 0 || srcW <= 0 || srcH <= 0) return;
                    int ax = (corner & 1) != 0 ? startX : startX + startW; // 对角锚点 x
                    int ay = (corner & 2) != 0 ? startY : startY + startH; // 对角锚点 y
                    double dx = Math.Abs(mx - ax);
                    double dy = Math.Abs(my - ay);
                    double w = dx, h = dy;
                    if (w / aspect > h) h = w / aspect;
                    else w = h * aspect;
                    int nw = (int)Math.Round(w);
                    int nh = (int)Math.Round(h);
                    int nx = (corner & 1) != 0 ? ax : ax - nw;
                    int ny = (corner & 2) != 0 ? ay : ay - nh;
                    NormalizeCrop(srcW, srcH, nx, ny, nw, nh, out ox, out oy, out ow, out oh);
                }

        public static void ResizeEdgeWithAspect(int srcW, int srcH, double aspect,
                    int startX, int startY, int startW, int startH, int edge, int mx, int my,
                    out int ox, out int oy, out int ow, out int oh)
                {
                    ox = startX; oy = startY; ow = startW; oh = startH;
                    if (aspect <= 0 || srcW <= 0 || srcH <= 0) return;
                    int left = startX, top = startY, right = startX + startW, bottom = startY + startH;
                    int cx = left + startW / 2;
                    int cy = top + startH / 2;
                    int nw, nh, nx, ny;

                    if (edge == 1 || edge == 3)
                    {
                        int h = edge == 1 ? (bottom - my) : (my - top);
                        int maxH = edge == 1 ? bottom : (srcH - top);
                        int maxW = 2 * Math.Min(cx, srcW - cx);
                        if (h < 2) h = 2;
                        if (maxW > 0 && (int)Math.Round(h * aspect) > maxW)
                        {
                            int hLimit = MakeEven((int)Math.Round(MakeEven(maxW) / aspect));
                            if (h > hLimit) h = hLimit;
                        }
                        if (h > maxH) h = maxH;
                        nh = MakeEven(h);
                        if (nh < 2) nh = 2;
                        nw = MakeEven((int)Math.Round(nh * aspect));
                        if (nw < 2) nw = 2;
                        if (maxW > 0 && nw > maxW)
                        {
                            nw = MakeEven(maxW);
                            nh = MakeEven((int)Math.Round(nw / aspect));
                            if (nh < 2) nh = 2;
                        }
                        nx = (int)Math.Round(cx - nw / 2.0);
                        ny = edge == 1 ? bottom - nh : top;
                    }
                    else
                    {
                        int w = edge == 4 ? (right - mx) : (mx - left);
                        int maxW = edge == 4 ? right : (srcW - left);
                        int maxH = 2 * Math.Min(cy, srcH - cy);
                        if (w < 2) w = 2;
                        if (maxH > 0 && (int)Math.Round(w / aspect) > maxH)
                        {
                            int wLimit = MakeEven((int)Math.Round(MakeEven(maxH) * aspect));
                            if (w > wLimit) w = wLimit;
                        }
                        if (w > maxW) w = maxW;
                        nw = MakeEven(w);
                        if (nw < 2) nw = 2;
                        nh = MakeEven((int)Math.Round(nw / aspect));
                        if (nh < 2) nh = 2;
                        if (maxH > 0 && nh > maxH)
                        {
                            nh = MakeEven(maxH);
                            nw = MakeEven((int)Math.Round(nh * aspect));
                            if (nw < 2) nw = 2;
                        }
                        ny = (int)Math.Round(cy - nh / 2.0);
                        nx = edge == 4 ? right - nw : left;
                    }
                    NormalizeCrop(srcW, srcH, nx, ny, nw, nh, out ox, out oy, out ow, out oh);
                }

        public static void ConstrainAspect(int srcW, int srcH, double aspect,
                    int x, int y, int w, int h, bool byHeight,
                    out int ox, out int oy, out int ow, out int oh)
                {
                    int nw, nh;
                    if (aspect <= 0)
                    {
                        NormalizeCrop(srcW, srcH, x, y, w, h, out ox, out oy, out ow, out oh);
                        return;
                    }
                    if (byHeight)
                    {
                        nh = MakeEven(h);
                        nw = MakeEven((int)Math.Round(nh * aspect));
                    }
                    else
                    {
                        nw = MakeEven(w);
                        nh = MakeEven((int)Math.Round(nw / aspect));
                    }
                    if (nw < 2) nw = 2;
                    if (nh < 2) nh = 2;
                    if (srcW > 0 && nw > srcW)
                    {
                        nw = MakeEven(srcW);
                        nh = MakeEven((int)Math.Round(nw / aspect));
                    }
                    if (srcH > 0 && nh > srcH)
                    {
                        nh = MakeEven(srcH);
                        nw = MakeEven((int)Math.Round(nh * aspect));
                    }
                    if (nw < 2) nw = 2;
                    if (nh < 2) nh = 2;
                    NormalizeCrop(srcW, srcH, x, y, nw, nh, out ox, out oy, out ow, out oh);
                }

        public static Rectangle ImageDisplayRect(int imgW, int imgH, int boxW, int boxH)
                {
                    if (imgW <= 0 || imgH <= 0 || boxW <= 0 || boxH <= 0) return Rectangle.Empty;
                    double scale = Math.Min((double)boxW / imgW, (double)boxH / imgH);
                    int w = Math.Max(1, (int)Math.Round(imgW * scale));
                    int h = Math.Max(1, (int)Math.Round(imgH * scale));
                    return new Rectangle((boxW - w) / 2, (boxH - h) / 2, w, h);
                }

        public static void ControlToImage(int cx, int cy, Rectangle disp, int imgW, int imgH,
                    out int ix, out int iy)
                {
                    if (disp.Width <= 0 || disp.Height <= 0) { ix = 0; iy = 0; return; }
                    double fx = (double)(cx - disp.X) / disp.Width * imgW;
                    double fy = (double)(cy - disp.Y) / disp.Height * imgH;
                    ix = (int)Math.Round(fx);
                    iy = (int)Math.Round(fy);
                    if (ix < 0) ix = 0; if (ix > imgW) ix = imgW;
                    if (iy < 0) iy = 0; if (iy > imgH) iy = imgH;
                }

        public static void ImageToControl(int ix, int iy, Rectangle disp, int imgW, int imgH,
                    out int cx, out int cy)
                {
                    if (imgW <= 0 || imgH <= 0) { cx = disp.X; cy = disp.Y; return; }
                    cx = disp.X + (int)Math.Round((double)ix / imgW * disp.Width);
                    cy = disp.Y + (int)Math.Round((double)iy / imgH * disp.Height);
                }
    }
}
