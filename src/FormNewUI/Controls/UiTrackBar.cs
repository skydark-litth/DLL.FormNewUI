using System;
using System.Collections.Generic;
using System.Drawing;
using System.Windows.Forms;

namespace FormNewUI
{
    /// <summary>时间轴轨道上的区间色带（秒）。</summary>
    public struct UiTrackSpan
    {
        public double StartSeconds;
        public double EndSeconds;
        public UiTrackSpan(double startSeconds, double endSeconds)
        {
            StartSeconds = startSeconds;
            EndSeconds = endSeconds;
        }
    }

    /// <summary>自绘进度条：轨道 + 已添加区间色带 + 当前开始/结束标记 + 滑块；拖动时回调 ValueChanged，松手回调 DragEnded。</summary>
    public class UiTrackBar : Control
    {
        private int _value;
        private int _min;
        private int _max = 1000;
        private bool _dragging;
        private IList<UiTrackSpan> _ranges;
        private double _total;
        private double _markerStart = -1;
        private double _markerEnd = -1;
        private int Pad { get { return UiDpi.S(this, 9); } }

        public event EventHandler ValueChanged;
        public event EventHandler DragEnded;

        public UiTrackBar()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.UserPaint
                | ControlStyles.OptimizedDoubleBuffer | ControlStyles.ResizeRedraw, true);
            TabStop = false;
        }

        public int Minimum
        {
            get { return _min; }
            set { _min = value; Invalidate(); }
        }

        public int Maximum
        {
            get { return _max; }
            set { _max = value < _min ? _min : value; Invalidate(); }
        }

        public int Value
        {
            get { return _value; }
            set
            {
                int v = value < _min ? _min : (value > _max ? _max : value);
                if (v == _value) return;
                _value = v;
                Invalidate();
                if (ValueChanged != null) ValueChanged(this, EventArgs.Empty);
            }
        }

        public void SetOverlay(IList<UiTrackSpan> ranges, double total, double markerStart, double markerEnd)
        {
            _ranges = ranges;
            _total = total;
            _markerStart = markerStart;
            _markerEnd = markerEnd;
            Invalidate();
        }

        private int Usable { get { return Math.Max(1, Width - Pad * 2); } }

        private int XForValue(int v)
        {
            if (_max <= _min) return Pad;
            double f = (double)(v - _min) / (_max - _min);
            return Pad + (int)Math.Round(f * Usable);
        }

        private int XForTime(double t)
        {
            if (_total <= 0) return Pad;
            double f = t / _total;
            if (f < 0) f = 0;
            if (f > 1) f = 1;
            return Pad + (int)Math.Round(f * Usable);
        }

        private void SetFromX(int x)
        {
            double f = (double)(x - Pad) / Usable;
            if (f < 0) f = 0;
            if (f > 1) f = 1;
            Value = _min + (int)Math.Round(f * (_max - _min));
        }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            _dragging = true;
            Capture = true;
            SetFromX(e.X);
        }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            if (_dragging) SetFromX(e.X);
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            if (!_dragging) return;
            _dragging = false;
            Capture = false;
            SetFromX(e.X);
            if (DragEnded != null) DragEnded(this, EventArgs.Empty);
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            Graphics g = e.Graphics;
            g.Clear(BackColor);
            int midY = Height / 2;
            int trackH = UiDpi.S(this, 6);
            int bandHalf = UiDpi.S(this, 7);
            int markHalf = UiDpi.S(this, 10);
            int thumbHalf = UiDpi.S(this, 7);
            int left = Pad, right = Width - Pad;
            using (var trackBrush = new SolidBrush(Color.FromArgb(0xD8, 0xD8, 0xD8)))
                g.FillRectangle(trackBrush, left, midY - trackH / 2, right - left, trackH);

            // 已添加区间色带（半透明蓝）
            if (_ranges != null && _total > 0)
            {
                using (var band = new SolidBrush(Color.FromArgb(110, 70, 140, 220)))
                {
                    for (int i = 0; i < _ranges.Count; i++)
                    {
                        UiTrackSpan r = _ranges[i];
                        int x1 = XForTime(r.StartSeconds);
                        int x2 = XForTime(r.EndSeconds);
                        if (x2 <= x1) x2 = x1 + 1;
                        g.FillRectangle(band, x1, midY - bandHalf, x2 - x1, bandHalf * 2);
                    }
                }
            }

            // 当前开始（绿）/结束（红）标记
            if (_total > 0)
            {
                if (_markerStart >= 0)
                {
                    int xs = XForTime(_markerStart);
                    using (var pen = new Pen(Color.FromArgb(0x1F, 0x8F, 0x4F), UiDpi.Sf(this, 2.0)))
                        g.DrawLine(pen, xs, midY - markHalf, xs, midY + markHalf);
                }
                if (_markerEnd >= 0)
                {
                    int xe = XForTime(_markerEnd);
                    using (var pen = new Pen(Color.FromArgb(0xD0, 0x40, 0x40), UiDpi.Sf(this, 2.0)))
                        g.DrawLine(pen, xe, midY - markHalf, xe, midY + markHalf);
                }
            }

            // 滑块
            int xv = XForValue(_value);
            using (var thumb = new SolidBrush(Color.FromArgb(0x1F, 0x6E, 0x9E)))
            using (var border = new Pen(Color.White, UiDpi.Sf(this, 1.5)))
            {
                g.FillEllipse(thumb, xv - thumbHalf, midY - thumbHalf, thumbHalf * 2, thumbHalf * 2);
                g.DrawEllipse(border, xv - thumbHalf, midY - thumbHalf, thumbHalf * 2, thumbHalf * 2);
            }
        }
    }
}
