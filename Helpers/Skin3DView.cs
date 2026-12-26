// Copyright (C) 2026 Raytolfas
// This file is part of Raytolfas Launcher.

using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Media;
using Avalonia.Media.Imaging;
using Avalonia.Platform;
using Avalonia.Threading;
using SkiaSharp;

namespace RaytolfasLauncher
{
    public class Skin3DView : Control
    {
        private struct Vec3
        {
            public float X;
            public float Y;
            public float Z;

            public Vec3(float x, float y, float z)
            {
                X = x;
                Y = y;
                Z = z;
            }
        }

        private struct QuadItem
        {
            public SKPoint P0;
            public SKPoint P1;
            public SKPoint P2;
            public SKPoint P3;
            public float Depth;
            public SKColor Color;
        }

        private SKBitmap? _skin;
        private bool _isLegacy64x32;
        private bool _isSlim;
        private WriteableBitmap? _frame;
        private SKBitmap? _skBuffer;
        private readonly DispatcherTimer _timer;
        private readonly List<QuadItem> _quads = new(1024);

        private double _animTime;
        private bool _isPeeking;
        private DateTime _lastTick;

        private const double SlideInEnd = 0.55;
        private const double WaveStart = 0.40;
        private const double WaveEnd = 2.60;
        private const double SlideOutStart = 2.45;
        private const double TotalDuration = 3.10;

        public Skin3DView()
        {
            ClipToBounds = false;
            IsHitTestVisible = false;
            _skin = CreateDefaultSteveSkin();
            _timer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(16) };
            _timer.Tick += OnTick;
        }

        public void SetSkinBytes(byte[]? bytes)
        {
            SKBitmap? decoded = null;
            if (bytes != null && bytes.Length > 0)
            {
                try
                {
                    decoded = SKBitmap.Decode(bytes);
                }
                catch
                {
                    decoded = null;
                }
            }

            if (decoded != null && decoded.Width >= 64 && decoded.Height >= 32)
            {
                _skin?.Dispose();
                _skin = decoded;
                _isLegacy64x32 = decoded.Height < 64;
                _isSlim = !_isLegacy64x32 && decoded.GetPixel(54, 20).Alpha == 0;
            }
            else
            {
                decoded?.Dispose();
                _skin?.Dispose();
                _skin = CreateDefaultSteveSkin();
                _isLegacy64x32 = false;
                _isSlim = false;
            }

            InvalidateVisual();
        }

        public void StartPeekAndWave()
        {
            _isPeeking = true;
            _animTime = 0;
            _lastTick = DateTime.UtcNow;
            if (!_timer.IsEnabled)
                _timer.Start();
            IsVisible = true;
            InvalidateVisual();
        }

        private void OnTick(object? sender, EventArgs e)
        {
            var now = DateTime.UtcNow;
            double dt = Math.Clamp((now - _lastTick).TotalSeconds, 0.001, 0.05);
            _lastTick = now;
            _animTime += dt;

            if (_animTime >= TotalDuration)
            {
                _isPeeking = false;
                _timer.Stop();
                IsVisible = false;
                InvalidateVisual();
                return;
            }

            InvalidateVisual();
        }

        protected override void OnDetachedFromVisualTree(VisualTreeAttachmentEventArgs e)
        {
            _timer.Stop();
            _frame?.Dispose();
            _frame = null;
            _skBuffer?.Dispose();
            _skBuffer = null;
            _skin?.Dispose();
            _skin = null;
            base.OnDetachedFromVisualTree(e);
        }

        public override void Render(DrawingContext context)
        {
            base.Render(context);
            if (!_isPeeking || _skin == null)
                return;

            int w = Math.Max(1, (int)Math.Ceiling(Bounds.Width));
            int h = Math.Max(1, (int)Math.Ceiling(Bounds.Height));
            if (w <= 2 || h <= 2)
                return;

            EnsureBuffers(w, h);
            if (_skBuffer == null || _frame == null)
                return;

            using (var canvas = new SKCanvas(_skBuffer))
            {
                canvas.Clear(SKColors.Transparent);
                RenderCharacter(canvas, w, h);
            }

            using (var fb = _frame.Lock())
            {
                var ptr = _skBuffer.GetPixels();
                int bytes = _skBuffer.ByteCount;
                byte[] managed = new byte[bytes];
                Marshal.Copy(ptr, managed, 0, bytes);
                Marshal.Copy(managed, 0, fb.Address, bytes);
            }

            context.DrawImage(_frame, new Rect(0, 0, w, h));
        }

        private void EnsureBuffers(int w, int h)
        {
            if (_skBuffer != null && _skBuffer.Width == w && _skBuffer.Height == h && _frame != null)
                return;

            _skBuffer?.Dispose();
            _frame?.Dispose();

            _skBuffer = new SKBitmap(new SKImageInfo(w, h, SKColorType.Bgra8888, SKAlphaType.Premul));
            _frame = new WriteableBitmap(
                new PixelSize(w, h),
                new Vector(96, 96),
                PixelFormat.Bgra8888,
                AlphaFormat.Premul);
        }

        private void RenderCharacter(SKCanvas canvas, int w, int h)
        {
            _quads.Clear();

            double peekProgress;
            if (_animTime < SlideInEnd)
            {
                double t = _animTime / SlideInEnd;
                peekProgress = 1.0 - Math.Pow(1.0 - t, 3.0);
            }
            else if (_animTime < SlideOutStart)
            {
                peekProgress = 1.0;
            }
            else
            {
                double t = Math.Clamp((_animTime - SlideOutStart) / (TotalDuration - SlideOutStart), 0.0, 1.0);
                peekProgress = 1.0 - t * t * t;
            }

            float slideOffset = (float)((1.0 - peekProgress) * (w * 0.75f));
            float baseX = w * 0.96f + slideOffset;
            float baseY = h * 0.68f;
            float scale = Math.Min(w / 28f, h / 42f);

            float bodyYaw = -0.42f;
            float bodyTiltZ = -0.26f;
            float headPitch = -0.04f;
            float headYaw = -0.14f;

            float waveRaise = 0f;
            float waveSwing = 0f;
            if (_animTime > WaveStart && _animTime < WaveEnd)
            {
                double wt = _animTime - WaveStart;
                double wLen = WaveEnd - WaveStart;
                if (wt < 0.30)
                    waveRaise = (float)(1.0 - Math.Pow(1.0 - wt / 0.30, 3.0));
                else if (wt > wLen - 0.35)
                    waveRaise = (float)Math.Max(0.0, (wLen - wt) / 0.35);
                else
                    waveRaise = 1.0f;

                waveSwing = (float)Math.Sin(wt * 11.0) * 0.38f * waveRaise;
            }

            float armWidth = _isSlim ? 3f : 4f;
            int armTexW = _isSlim ? 3 : 4;

            Func<Vec3, Vec3> bodyXform = p =>
            {
                var r = RotateZ(p, bodyTiltZ);
                r = RotateY(r, bodyYaw);
                return r;
            };

            Func<Vec3, Vec3> headXform = p =>
            {
                var local = new Vec3(p.X, p.Y + 12f, p.Z);
                local = RotateX(local, headPitch);
                local = RotateY(local, headYaw);
                local.Y -= 12f;
                return bodyXform(local);
            };

            float armPivotX = 4f + armWidth * 0.5f;
            float armPivotY = -10.5f;
            float waveArmAngleZ = waveRaise * 2.45f + waveSwing;
            float waveArmAngleX = -waveRaise * 0.22f;

            Func<Vec3, Vec3> leftArmXform = p =>
            {
                var local = RotateZ(p, -0.08f);
                local.X += armPivotX;
                local.Y += armPivotY;
                return bodyXform(local);
            };

            Func<Vec3, Vec3> rightArmXform = p =>
            {
                var local = RotateX(p, waveArmAngleX);
                local = RotateZ(local, waveArmAngleZ);
                local.X -= armPivotX;
                local.Y += armPivotY;
                return bodyXform(local);
            };

            AddBox(new Vec3(-4, -12, -2), 8, 12, 4, 16, 16, 8, 12, 4, false, bodyXform, baseX, baseY, scale);
            if (!_isLegacy64x32)
                AddBox(new Vec3(-4.25f, -12.25f, -2.25f), 8.5f, 12.5f, 4.5f, 16, 32, 8, 12, 4, true, bodyXform, baseX, baseY, scale);

            AddBox(new Vec3(-4, -20, -4), 8, 8, 8, 0, 0, 8, 8, 8, false, headXform, baseX, baseY, scale);
            AddBox(new Vec3(-4.5f, -20.5f, -4.5f), 9, 9, 9, 32, 0, 8, 8, 8, true, headXform, baseX, baseY, scale);

            if (!_isLegacy64x32)
            {
                AddBox(new Vec3(-armWidth * 0.5f, -1.5f, -2), armWidth, 12, 4, 32, 48, armTexW, 12, 4, false, leftArmXform, baseX, baseY, scale);
                AddBox(new Vec3(-armWidth * 0.5f - 0.25f, -1.75f, -2.25f), armWidth + 0.5f, 12.5f, 4.5f, 48, 48, armTexW, 12, 4, true, leftArmXform, baseX, baseY, scale);
            }
            else
            {
                AddBox(new Vec3(-armWidth * 0.5f, -1.5f, -2), armWidth, 12, 4, 40, 16, armTexW, 12, 4, false, leftArmXform, baseX, baseY, scale);
            }

            AddBox(new Vec3(-armWidth * 0.5f, -1.5f, -2), armWidth, 12, 4, 40, 16, armTexW, 12, 4, false, rightArmXform, baseX, baseY, scale);
            if (!_isLegacy64x32)
                AddBox(new Vec3(-armWidth * 0.5f - 0.25f, -1.75f, -2.25f), armWidth + 0.5f, 12.5f, 4.5f, 40, 32, armTexW, 12, 4, true, rightArmXform, baseX, baseY, scale);

            AddBox(new Vec3(0, 0, -2), 4, 12, 4, _isLegacy64x32 ? 0 : 16, _isLegacy64x32 ? 16 : 48, 4, 12, 4, false, bodyXform, baseX, baseY, scale);
            if (!_isLegacy64x32)
                AddBox(new Vec3(-0.25f, -0.25f, -2.25f), 4.5f, 12.5f, 4.5f, 0, 48, 4, 12, 4, true, bodyXform, baseX, baseY, scale);

            AddBox(new Vec3(-4, 0, -2), 4, 12, 4, 0, 16, 4, 12, 4, false, bodyXform, baseX, baseY, scale);
            if (!_isLegacy64x32)
                AddBox(new Vec3(-4.25f, -0.25f, -2.25f), 4.5f, 12.5f, 4.5f, 0, 32, 4, 12, 4, true, bodyXform, baseX, baseY, scale);

            _quads.Sort((a, b) => a.Depth.CompareTo(b.Depth));

            using var paint = new SKPaint
            {
                Style = SKPaintStyle.Fill,
                IsAntialias = false
            };
            using var path = new SKPath();

            foreach (var q in _quads)
            {
                paint.Color = q.Color;
                path.Reset();
                path.MoveTo(q.P0);
                path.LineTo(q.P1);
                path.LineTo(q.P2);
                path.LineTo(q.P3);
                path.Close();
                canvas.DrawPath(path, paint);
            }
        }

        private void AddBox(
            Vec3 origin,
            float bw,
            float bh,
            float bd,
            int u,
            int v,
            int tw,
            int th,
            int td,
            bool isOverlay,
            Func<Vec3, Vec3> xform,
            float cx,
            float cy,
            float scale)
        {
            float x0 = origin.X;
            float x1 = origin.X + bw;
            float y0 = origin.Y;
            float y1 = origin.Y + bh;
            float z0 = origin.Z;
            float z1 = origin.Z + bd;

            float depthBias = isOverlay ? 0.08f : 0f;

            AddFace(new Vec3(x0, y0, z1), new Vec3(x1, y0, z1), new Vec3(x0, y1, z1), u + td, v + td, tw, th, 1.00f, depthBias, xform, cx, cy, scale);
            AddFace(new Vec3(x1, y0, z0), new Vec3(x0, y0, z0), new Vec3(x1, y1, z0), u + td + tw + td, v + td, tw, th, 0.72f, depthBias, xform, cx, cy, scale);
            AddFace(new Vec3(x1, y0, z1), new Vec3(x1, y0, z0), new Vec3(x1, y1, z1), u + td + tw, v + td, td, th, 0.86f, depthBias, xform, cx, cy, scale);
            AddFace(new Vec3(x0, y0, z0), new Vec3(x0, y0, z1), new Vec3(x0, y1, z0), u, v + td, td, th, 0.80f, depthBias, xform, cx, cy, scale);
            AddFace(new Vec3(x0, y0, z0), new Vec3(x1, y0, z0), new Vec3(x0, y0, z1), u + td, v, tw, td, 1.05f, depthBias, xform, cx, cy, scale);
            AddFace(new Vec3(x0, y1, z1), new Vec3(x1, y1, z1), new Vec3(x0, y1, z0), u + td + tw, v, tw, td, 0.65f, depthBias, xform, cx, cy, scale);
        }

        private void AddFace(
            Vec3 tl,
            Vec3 tr,
            Vec3 bl,
            int texU,
            int texV,
            int texW,
            int texH,
            float shade,
            float depthBias,
            Func<Vec3, Vec3> xform,
            float cx,
            float cy,
            float scale)
        {
            if (_skin == null)
                return;

            var br = new Vec3(tr.X + bl.X - tl.X, tr.Y + bl.Y - tl.Y, tr.Z + bl.Z - tl.Z);
            var stl = Project(xform(tl), cx, cy, scale);
            var str = Project(xform(tr), cx, cy, scale);
            var sbl = Project(xform(bl), cx, cy, scale);

            float cross = (str.X - stl.X) * (sbl.Y - stl.Y) - (str.Y - stl.Y) * (sbl.X - stl.X);
            if (cross <= 0)
                return;

            float duX = (tr.X - tl.X) / texW;
            float duY = (tr.Y - tl.Y) / texW;
            float duZ = (tr.Z - tl.Z) / texW;
            float dvX = (bl.X - tl.X) / texH;
            float dvY = (bl.Y - tl.Y) / texH;
            float dvZ = (bl.Z - tl.Z) / texH;

            for (int py = 0; py < texH; py++)
            {
                int sy = texV + py;
                if (sy < 0 || sy >= _skin.Height)
                    continue;

                for (int px = 0; px < texW; px++)
                {
                    int sx = texU + px;
                    if (sx < 0 || sx >= _skin.Width)
                        continue;

                    SKColor col = _skin.GetPixel(sx, sy);
                    if (col.Alpha < 10)
                        continue;

                    var shaded = new SKColor(
                        (byte)Math.Clamp(col.Red * shade, 0, 255),
                        (byte)Math.Clamp(col.Green * shade, 0, 255),
                        (byte)Math.Clamp(col.Blue * shade, 0, 255),
                        col.Alpha);

                    var v0 = xform(new Vec3(
                        tl.X + duX * px + dvX * py,
                        tl.Y + duY * px + dvY * py,
                        tl.Z + duZ * px + dvZ * py));
                    var v1 = xform(new Vec3(
                        tl.X + duX * (px + 1) + dvX * py,
                        tl.Y + duY * (px + 1) + dvY * py,
                        tl.Z + duZ * (px + 1) + dvZ * py));
                    var v2 = xform(new Vec3(
                        tl.X + duX * (px + 1) + dvX * (py + 1),
                        tl.Y + duY * (px + 1) + dvY * (py + 1),
                        tl.Z + duZ * (px + 1) + dvZ * (py + 1)));
                    var v3 = xform(new Vec3(
                        tl.X + duX * px + dvX * (py + 1),
                        tl.Y + duY * px + dvY * (py + 1),
                        tl.Z + duZ * px + dvZ * (py + 1)));

                    float avgZ = (v0.Z + v1.Z + v2.Z + v3.Z) * 0.25f + depthBias;

                    _quads.Add(new QuadItem
                    {
                        P0 = Project(v0, cx, cy, scale),
                        P1 = Project(v1, cx, cy, scale),
                        P2 = Project(v2, cx, cy, scale),
                        P3 = Project(v3, cx, cy, scale),
                        Depth = avgZ,
                        Color = shaded
                    });
                }
            }
        }

        private static SKPoint Project(Vec3 p, float cx, float cy, float scale)
        {
            float persp = 56f / (56f - p.Z);
            return new SKPoint(cx + p.X * scale * persp, cy + p.Y * scale * persp);
        }

        private static Vec3 RotateX(Vec3 p, float a)
        {
            float c = MathF.Cos(a);
            float s = MathF.Sin(a);
            return new Vec3(p.X, p.Y * c - p.Z * s, p.Y * s + p.Z * c);
        }

        private static Vec3 RotateY(Vec3 p, float a)
        {
            float c = MathF.Cos(a);
            float s = MathF.Sin(a);
            return new Vec3(p.X * c + p.Z * s, p.Y, -p.X * s + p.Z * c);
        }

        private static Vec3 RotateZ(Vec3 p, float a)
        {
            float c = MathF.Cos(a);
            float s = MathF.Sin(a);
            return new Vec3(p.X * c - p.Y * s, p.X * s + p.Y * c, p.Z);
        }

        private static SKBitmap CreateDefaultSteveSkin()
        {
            var bm = new SKBitmap(64, 64);
            using var canvas = new SKCanvas(bm);
            canvas.Clear(SKColors.Transparent);
            using var paint = new SKPaint { Style = SKPaintStyle.Fill };

            var skin = new SKColor(0xD4, 0xA3, 0x83);
            var hair = new SKColor(0x4A, 0x32, 0x1E);
            var shirt = new SKColor(0x00, 0xA8, 0xAA);
            var pants = new SKColor(0x3B, 0x3D, 0x8C);
            var shoes = new SKColor(0x5A, 0x5A, 0x5A);

            paint.Color = skin;
            canvas.DrawRect(0, 0, 32, 16, paint);
            paint.Color = hair;
            canvas.DrawRect(8, 0, 8, 8, paint);
            canvas.DrawRect(0, 8, 8, 4, paint);
            canvas.DrawRect(16, 8, 8, 4, paint);
            canvas.DrawRect(24, 8, 8, 6, paint);
            canvas.DrawRect(8, 8, 8, 2, paint);

            paint.Color = SKColors.White;
            canvas.DrawRect(9, 12, 2, 1, paint);
            canvas.DrawRect(13, 12, 2, 1, paint);
            paint.Color = new SKColor(0x3C, 0x44, 0xAA);
            canvas.DrawRect(10, 12, 1, 1, paint);
            canvas.DrawRect(13, 12, 1, 1, paint);
            paint.Color = new SKColor(0x6A, 0x3B, 0x24);
            canvas.DrawRect(10, 14, 4, 1, paint);

            paint.Color = shirt;
            canvas.DrawRect(16, 16, 24, 16, paint);
            canvas.DrawRect(40, 16, 16, 10, paint);
            canvas.DrawRect(32, 48, 16, 10, paint);

            paint.Color = skin;
            canvas.DrawRect(40, 26, 16, 6, paint);
            canvas.DrawRect(32, 58, 16, 6, paint);

            paint.Color = pants;
            canvas.DrawRect(0, 16, 16, 16, paint);
            canvas.DrawRect(16, 48, 16, 16, paint);

            paint.Color = shoes;
            canvas.DrawRect(0, 30, 16, 2, paint);
            canvas.DrawRect(16, 62, 16, 2, paint);

            return bm;
        }
    }
}
