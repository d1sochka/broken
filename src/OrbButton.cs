using System;
using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Broken
{
    /// <summary>
    /// AI-style 3D particle-mesh orb button matching the uploaded reference:
    /// a dense spherical lattice of glowing dots with smooth organic 3D wave morphing.
    /// Gray & static when OFF; logo-colored (#2DCDFF / #AEEDFF / #006989) with fluid AI animation when ON.
    /// </summary>
    public sealed class OrbButton : FrameworkElement
    {
        private const int TexSize = 300;
        private const int LatSteps = 44;
        private const int LonSteps = 56;

        private readonly Stopwatch _clock = new Stopwatch();
        private readonly WriteableBitmap _bitmap;
        private readonly Int32Rect _dirtyRect = new Int32Rect(0, 0, TexSize, TexSize);
        private readonly int[] _pixels = new int[TexSize * TexSize];
        private readonly double[] _baseX;
        private readonly double[] _baseY;
        private readonly double[] _baseZ;
        private readonly int _pointCount;

        private bool _isActive;
        private bool _isBusy;
        private bool _isHovered;
        private bool _isPressed;
        private double _activeBlend; // 0.0 (OFF/gray) -> 1.0 (ON/cyan)
        private double _scale = 1.0;
        private bool _loopAttached;

        public event RoutedEventHandler Click;

        public bool IsActive
        {
            get { return _isActive; }
            set
            {
                if (_isActive != value)
                {
                    _isActive = value;
                    EnsureAnimationLoop();
                }
            }
        }

        public bool IsBusy
        {
            get { return _isBusy; }
            set
            {
                if (_isBusy != value)
                {
                    _isBusy = value;
                    EnsureAnimationLoop();
                }
            }
        }

        public OrbButton()
        {
            Width = 240;
            Height = 240;
            Cursor = Cursors.Hand;

            _bitmap = new WriteableBitmap(TexSize, TexSize, 96, 96, PixelFormats.Pbgra32, null);

            // Precompute spherical lattice unit coordinates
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
            double targetBlend = (_isActive || _isBusy) ? 1.0 : 0.0;
            _activeBlend += (targetBlend - _activeBlend) * 0.10;
            if (Math.Abs(targetBlend - _activeBlend) < 0.002)
                _activeBlend = targetBlend;

            double targetScale = _isPressed ? 0.95 : (_isHovered ? 1.03 : 1.0);
            _scale += (targetScale - _scale) * 0.20;
            if (Math.Abs(targetScale - _scale) < 0.001)
                _scale = targetScale;

            InvalidateVisual();

            if (!_isActive && !_isBusy && _activeBlend == 0.0 && _scale == targetScale)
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
                var handler = Click;
                if (handler != null)
                    handler(this, new RoutedEventArgs());
            }
        }

        protected override void OnRender(DrawingContext dc)
        {
            base.OnRender(dc);

            double w = ActualWidth > 0 ? ActualWidth : Width;
            double h = ActualHeight > 0 ? ActualHeight : Height;
            var center = new Point(w / 2.0, h / 2.0);

            RenderParticleSphere();

            dc.PushTransform(new ScaleTransform(_scale, _scale, center.X, center.Y));
            RenderOptions.SetBitmapScalingMode(_bitmap, BitmapScalingMode.Linear);
            dc.DrawImage(_bitmap, new Rect(0, 0, w, h));
            dc.Pop();
        }

        private void RenderParticleSphere()
        {
            Array.Clear(_pixels, 0, _pixels.Length);

            double t = _clock.Elapsed.TotalSeconds;
            double animT = (_isActive || _isBusy) ? t * (_isBusy ? 1.55 : 0.95) : 0.0;
            double morphAmp = 0.14 + 0.11 * _activeBlend; // subtle organic shape even at rest, fuller morph when ON

            // Slow, hypnotic 3D rotation
            double rotY = 0.35 + animT * 0.28;
            double rotX = 0.22 + Math.Sin(animT * 0.35) * 0.18;
            double cosY = Math.Cos(rotY), sinY = Math.Sin(rotY);
            double cosX = Math.Cos(rotX), sinX = Math.Sin(rotX);

            double half = TexSize * 0.5;
            double radius = TexSize * 0.34;

            // Palette: Gray when OFF -> Logo colors (#006989 -> #2DCDFF -> #AEEDFF) when ON
            Color cDeep = LerpColor(Color.FromRgb(48, 53, 62), Color.FromRgb(0, 105, 137), _activeBlend);
            Color cMid = LerpColor(Color.FromRgb(95, 102, 114), Color.FromRgb(45, 205, 255), _activeBlend);
            Color cBright = LerpColor(Color.FromRgb(145, 152, 165), Color.FromRgb(174, 237, 255), _activeBlend);

            for (int i = 0; i < _pointCount; i++)
            {
                double bx = _baseX[i];
                double by = _baseY[i];
                double bz = _baseZ[i];

                // Organic AI-like multi-frequency 3D surface wave displacement
                double wave1 = Math.Sin(bx * 3.1 + animT * 1.15) * Math.Cos(by * 2.8 - animT * 0.85);
                double wave2 = Math.Sin(bz * 3.6 + by * 2.1 + animT * 1.40);
                double wave3 = Math.Cos(bx * 4.5 - bz * 3.9 + animT * 0.95);
                double disp = 1.0 + morphAmp * (0.52 * wave1 + 0.32 * wave2 + 0.16 * wave3);

                double x = bx * disp;
                double y = by * disp;
                double z = bz * disp;

                // Rotate around Y then X
                double x1 = x * cosY + z * sinY;
                double z1 = -x * sinY + z * cosY;
                double y1 = y;

                double y2 = y1 * cosX - z1 * sinX;
                double z2 = y1 * sinX + z1 * cosX;
                double x2 = x1;

                // Subtle perspective
                double persp = 3.2 / (3.2 - z2 * 0.65);
                double sx = half + x2 * radius * persp;
                double sy = half + y2 * radius * persp;

                // Depth shading: back-facing dots dimmer & deeper teal, front folds bright ice-cyan
                double depth = (z2 + 1.25) / 2.50;
                if (depth < 0.05) depth = 0.05;
                if (depth > 1.0) depth = 1.0;

                Color c = depth < 0.55
                    ? LerpColor(cDeep, cMid, depth / 0.55)
                    : LerpColor(cMid, cBright, (depth - 0.55) / 0.45);

                double dotRadius = 0.95 + depth * (0.75 + 0.35 * _activeBlend);
                double dotAlpha = (0.16 + 0.82 * Math.Pow(depth, 1.35)) * (0.65 + 0.35 * _activeBlend);

                DrawSoftDot(sx, sy, dotRadius, c.R, c.G, c.B, dotAlpha);
            }

            _bitmap.WritePixels(_dirtyRect, _pixels, TexSize * 4, 0);
        }

        private void DrawSoftDot(double cx, double cy, double r, byte cr, byte cg, byte cb, double alpha)
        {
            int minX = (int)Math.Floor(cx - r - 1);
            int maxX = (int)Math.Ceiling(cx + r + 1);
            int minY = (int)Math.Floor(cy - r - 1);
            int maxY = (int)Math.Ceiling(cy + r + 1);

            if (minX < 0) minX = 0;
            if (minY < 0) minY = 0;
            if (maxX >= TexSize) maxX = TexSize - 1;
            if (maxY >= TexSize) maxY = TexSize - 1;

            double rLimit = r + 0.8;
            double rLimitSq = rLimit * rLimit;

            for (int py = minY; py <= maxY; py++)
            {
                double dy = py - cy;
                double dySq = dy * dy;
                int rowOffset = py * TexSize;

                for (int px = minX; px <= maxX; px++)
                {
                    double dx = px - cx;
                    double distSq = dx * dx + dySq;
                    if (distSq >= rLimitSq)
                        continue;

                    double dist = Math.Sqrt(distSq);
                    double cov = 1.0 - (dist / rLimit);
                    if (cov <= 0.0)
                        continue;

                    // Smooth falloff
                    double a = alpha * cov * cov;
                    if (a > 1.0) a = 1.0;

                    int idx = rowOffset + px;
                    int dst = _pixels[idx];

                    int da = (dst >> 24) & 0xFF;
                    int dr = (dst >> 16) & 0xFF;
                    int dg = (dst >> 8) & 0xFF;
                    int db = dst & 0xFF;

                    // Luminous additive-assisted blend for glowing overlapping folds
                    int sa = (int)(a * 255);
                    int sr = (int)(cr * a);
                    int sg = (int)(cg * a);
                    int sb = (int)(cb * a);

                    int outA = da + ((sa * (255 - da)) >> 8);
                    int outR = dr + ((sr * (255 - (dr >> 1))) >> 8);
                    int outG = dg + ((sg * (255 - (dg >> 1))) >> 8);
                    int outB = db + ((sb * (255 - (db >> 1))) >> 8);

                    if (outA > 255) outA = 255;
                    if (outR > 255) outR = 255;
                    if (outG > 255) outG = 255;
                    if (outB > 255) outB = 255;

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
