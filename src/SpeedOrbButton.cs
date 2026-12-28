using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Broken
{
    /// <summary>
    /// Symmetric polar dotted-sphere button matching Pinterest pin 852517404440403481.
    /// Smoothly rotates when speed test is running.
    /// </summary>
    public sealed class SpeedOrbButton : FrameworkElement
    {
        private const int TexSize = 220;
        private const int LatSteps = 22;
        private const int LonSteps = 32;

        private readonly Stopwatch _clock = new Stopwatch();
        private readonly WriteableBitmap _bitmap;
        private readonly Int32Rect _dirtyRect = new Int32Rect(0, 0, TexSize, TexSize);
        private readonly int[] _pixels = new int[TexSize * TexSize];
        private readonly double[] _baseX;
        private readonly double[] _baseY;
        private readonly double[] _baseZ;
        private readonly int _pointCount;

        private bool _isRunning;
        private bool _isHovered;
        private bool _isPressed;
        private double _activeBlend;
        private double _scale = 1.0;
        private bool _loopAttached;

        public event RoutedEventHandler Click;

        public bool IsRunning
        {
            get { return _isRunning; }
            set
            {
                if (_isRunning != value)
                {
                    _isRunning = value;
                    EnsureAnimationLoop();
                }
            }
        }

        public SpeedOrbButton()
        {
            Width = 148;
            Height = 148;
            Cursor = Cursors.Hand;

            _bitmap = new WriteableBitmap(TexSize, TexSize, 96, 96, PixelFormats.Pbgra32, null);

            _pointCount = (LatSteps - 1) * LonSteps;
            _baseX = new double[_pointCount];
            _baseY = new double[_pointCount];
            _baseZ = new double[_pointCount];

            int idx = 0;
            for (int i = 1; i < LatSteps; i++)
            {
                double phi = (i / (double)LatSteps) * Math.PI;
                double sinPhi = Math.Sin(phi);
                double cosPhi = Math.Cos(phi);

                for (int j = 0; j < LonSteps; j++)
                {
                    double theta = (j / (double)LonSteps) * Math.PI * 2.0;
                    _baseX[idx] = sinPhi * Math.Cos(theta);
                    _baseY[idx] = cosPhi;
                    _baseZ[idx] = sinPhi * Math.Sin(theta);
                    idx++;
                }
            }

            _clock.Start();
            Loaded += (s, e) => EnsureAnimationLoop();
            Unloaded += (s, e) => StopAnimationLoop();
        }

        private void EnsureAnimationLoop()
        {
            if (!_loopAttached && IsLoaded)
            {
                _loopAttached = true;
                CompositionTarget.Rendering += OnRendering;
            }
            InvalidateVisual();
        }

        private void StopAnimationLoop()
        {
            if (_loopAttached)
            {
                _loopAttached = false;
                CompositionTarget.Rendering -= OnRendering;
            }
        }

        private void OnRendering(object sender, EventArgs e)
        {
            double targetBlend = _isRunning ? 1.0 : 0.0;
            _activeBlend += (targetBlend - _activeBlend) * 0.12;
            if (Math.Abs(targetBlend - _activeBlend) < 0.002)
                _activeBlend = targetBlend;

            double targetScale = _isPressed ? 0.94 : (_isHovered ? 1.04 : 1.0);
            _scale += (targetScale - _scale) * 0.22;
            if (Math.Abs(targetScale - _scale) < 0.001)
                _scale = targetScale;

            InvalidateVisual();

            if (!_isRunning && _activeBlend == 0.0 && _scale == targetScale)
            {
                StopAnimationLoop();
            }
        }

        protected override void OnMouseEnter(MouseEventArgs e)
        {
            base.OnMouseEnter(e);
            _isHovered = true;
            EnsureAnimationLoop();
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            base.OnMouseLeave(e);
            _isHovered = false;
            _isPressed = false;
            EnsureAnimationLoop();
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonDown(e);
            _isPressed = true;
            CaptureMouse();
            EnsureAnimationLoop();
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            base.OnMouseLeftButtonUp(e);
            bool wasPressed = _isPressed;
            _isPressed = false;
            if (IsMouseCaptured)
                ReleaseMouseCapture();
            EnsureAnimationLoop();

            if (wasPressed && IsMouseOver)
            {
                var h = Click;
                if (h != null) h(this, new RoutedEventArgs());
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double w = ActualWidth > 0 ? ActualWidth : Width;
            double h = ActualHeight > 0 ? ActualHeight : Height;
            var center = new Point(w / 2.0, h / 2.0);

            RenderSphere();

            dc.PushTransform(new ScaleTransform(_scale, _scale, center.X, center.Y));
            RenderOptions.SetBitmapScalingMode(_bitmap, BitmapScalingMode.Linear);
            dc.DrawImage(_bitmap, new Rect(0, 0, w, h));
            dc.Pop();
        }

        private void RenderSphere()
        {
            Array.Clear(_pixels, 0, _pixels.Length);

            double t = _clock.Elapsed.TotalSeconds;
            double animT = _isRunning ? t * 1.15 : 0.0;

            // Slight tilt so both top and bottom polar dot rings are visible like pin2.jpg
            double tiltX = 0.24 + (_isRunning ? Math.Sin(animT * 0.6) * 0.06 : 0.0);
            double rotY = animT * 0.85;
            double cosX = Math.Cos(tiltX), sinX = Math.Sin(tiltX);
            double cosY = Math.Cos(rotY), sinY = Math.Sin(rotY);

            double half = TexSize * 0.5;
            double radius = TexSize * 0.42 * (1.0 + (_isRunning ? 0.025 * Math.Sin(t * 3.0) : 0.0));

            Color cDim = LerpColor(Color.FromRgb(75, 82, 94), Color.FromRgb(0, 105, 137), _activeBlend);
            Color cBright = LerpColor(Color.FromRgb(138, 146, 160), Color.FromRgb(45, 205, 255), _activeBlend);
            Color cPole = LerpColor(Color.FromRgb(165, 174, 188), Color.FromRgb(174, 237, 255), _activeBlend);

            for (int i = 0; i < _pointCount; i++)
            {
                double x = _baseX[i];
                double y = _baseY[i];
                double z = _baseZ[i];

                // Rotate around Y then tilt X
                double x1 = x * cosY + z * sinY;
                double z1 = -x * sinY + z * cosY;
                double y1 = y;

                double y2 = y1 * cosX - z1 * sinX;
                double z2 = y1 * sinX + z1 * cosX;
                double x2 = x1;

                double persp = 3.6 / (3.6 - z2 * 0.5);
                double sx = half + x2 * radius * persp;
                double sy = half + y2 * radius * persp;

                double depth = (z2 + 1.0) * 0.5;
                if (depth < 0.08) depth = 0.08;
                if (depth > 1.0) depth = 1.0;

                // Poles glow slightly brighter just like the reference image
                double poleFactor = Math.Abs(y) > 0.85 ? 1.0 : 0.0;
                Color c = poleFactor > 0.5 ? LerpColor(cBright, cPole, 0.7) : LerpColor(cDim, cBright, depth);

                double dotR = 1.0 + depth * 0.55;
                double alpha = (0.25 + 0.75 * depth) * (0.72 + 0.28 * _activeBlend);
                DrawDot(sx, sy, dotR, c.R, c.G, c.B, alpha);
            }

            _bitmap.WritePixels(_dirtyRect, _pixels, TexSize * 4, 0);
        }

        private void DrawDot(double cx, double cy, double r, byte cr, byte cg, byte cb, double alpha)
        {
            int minX = Math.Max(0, (int)Math.Floor(cx - r - 1));
            int maxX = Math.Min(TexSize - 1, (int)Math.Ceiling(cx + r + 1));
            int minY = Math.Max(0, (int)Math.Floor(cy - r - 1));
            int maxY = Math.Min(TexSize - 1, (int)Math.Ceiling(cy + r + 1));

            double rLimit = r + 0.65;
            double rLimitSq = rLimit * rLimit;

            for (int py = minY; py <= maxY; py++)
            {
                double dy = py - cy;
                double dySq = dy * dy;
                int row = py * TexSize;
                for (int px = minX; px <= maxX; px++)
                {
                    double dx = px - cx;
                    double dSq = dx * dx + dySq;
                    if (dSq >= rLimitSq) continue;

                    double cov = 1.0 - Math.Sqrt(dSq) / rLimit;
                    double a = alpha * cov * cov;
                    if (a > 1.0) a = 1.0;

                    int idx = row + px;
                    int dst = _pixels[idx];
                    int da = (dst >> 24) & 0xFF;
                    int dr = (dst >> 16) & 0xFF;
                    int dg = (dst >> 8) & 0xFF;
                    int db = dst & 0xFF;

                    int sa = (int)(a * 255);
                    int outA = Math.Min(255, da + ((sa * (255 - da)) >> 8));
                    int outR = Math.Min(255, dr + (((int)(cr * a) * (255 - (dr >> 1))) >> 8));
                    int outG = Math.Min(255, dg + (((int)(cg * a) * (255 - (dg >> 1))) >> 8));
                    int outB = Math.Min(255, db + (((int)(cb * a) * (255 - (db >> 1))) >> 8));

                    _pixels[idx] = (outA << 24) | (outR << 16) | (outG << 8) | outB;
                }
            }
        }

        private static Color LerpColor(Color a, Color b, double t)
        {
            return Color.FromRgb(
                (byte)(a.R + (b.R - a.R) * t),
                (byte)(a.G + (b.G - a.G) * t),
                (byte)(a.B + (b.B - a.B) * t));
        }
    }
}
