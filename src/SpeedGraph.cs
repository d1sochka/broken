using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Media;

namespace Broken
{
    /// <summary>
    /// Minimalist real-time line/area chart for Download & Upload speed (Mbps).
    /// </summary>
    public sealed class SpeedGraph : FrameworkElement
    {
        private readonly List<double> _downloadPoints = new List<double>();
        private readonly List<double> _uploadPoints = new List<double>();

        public Color DownloadColor { get; set; }
        public Color UploadColor { get; set; }
        public Color GridColor { get; set; }
        public Color LabelColor { get; set; }

        public SpeedGraph()
        {
            Height = 112;
            DownloadColor = (Color)ColorConverter.ConvertFromString("#2DCDFF");
            UploadColor = (Color)ColorConverter.ConvertFromString("#2DFF54");
            GridColor = (Color)ColorConverter.ConvertFromString("#222730");
            LabelColor = (Color)ColorConverter.ConvertFromString("#8B94A3");
        }

        public void Reset()
        {
            _downloadPoints.Clear();
            _uploadPoints.Clear();
            InvalidateVisual();
        }

        public void AddDownloadSample(double mbps)
        {
            _downloadPoints.Add(Math.Max(0, mbps));
            InvalidateVisual();
        }

        public void AddUploadSample(double mbps)
        {
            _uploadPoints.Add(Math.Max(0, mbps));
            InvalidateVisual();
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double w = ActualWidth > 0 ? ActualWidth : 340;
            double h = ActualHeight > 0 ? ActualHeight : Height;
            double padTop = 10;
            double padBottom = 14;
            double plotH = Math.Max(20, h - padTop - padBottom);

            double maxVal = 10.0;
            foreach (var v in _downloadPoints) if (v > maxVal) maxVal = v;
            foreach (var v in _uploadPoints) if (v > maxVal) maxVal = v;
            maxVal = Math.Ceiling(maxVal / 10.0) * 10.0;
            if (maxVal < 10.0) maxVal = 10.0;

            // Subtle horizontal grid lines
            var gridPen = new Pen(new SolidColorBrush(GridColor), 1.0) { DashStyle = DashStyles.Dot };
            for (int i = 0; i <= 2; i++)
            {
                double y = padTop + (plotH * i) / 2.0;
                dc.DrawLine(gridPen, new Point(0, y), new Point(w, y));
            }

            DrawSeries(dc, _downloadPoints, maxVal, w, padTop, plotH, DownloadColor);
            DrawSeries(dc, _uploadPoints, maxVal, w, padTop, plotH, UploadColor);
        }

        private static void DrawSeries(DrawingContext dc, List<double> pts, double maxVal, double w, double padTop, double plotH, Color color)
        {
            if (pts.Count < 2)
                return;

            int maxSlots = Math.Max(pts.Count, 24);
            double stepX = w / (maxSlots - 1);

            var lineGeom = new StreamGeometry();
            var areaGeom = new StreamGeometry();
            double bottomY = padTop + plotH;

            using (var lctx = lineGeom.Open())
            using (var actx = areaGeom.Open())
            {
                for (int i = 0; i < pts.Count; i++)
                {
                    double x = i * stepX;
                    double ratio = Math.Min(1.0, pts[i] / maxVal);
                    double y = padTop + plotH * (1.0 - ratio);
                    var p = new Point(x, y);

                    if (i == 0)
                    {
                        lctx.BeginFigure(p, false, false);
                        actx.BeginFigure(new Point(x, bottomY), true, true);
                        actx.LineTo(p, true, false);
                    }
                    else
                    {
                        lctx.LineTo(p, true, true);
                        actx.LineTo(p, true, true);
                    }

                    if (i == pts.Count - 1)
                    {
                        actx.LineTo(new Point(x, bottomY), true, false);
                    }
                }
            }
            lineGeom.Freeze();
            areaGeom.Freeze();

            var fillBrush = new SolidColorBrush(Color.FromArgb(38, color.R, color.G, color.B));
            dc.DrawGeometry(fillBrush, null, areaGeom);

            var linePen = new Pen(new SolidColorBrush(color), 2.0)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            dc.DrawGeometry(null, linePen, lineGeom);
        }
    }
}
