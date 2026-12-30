using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Shapes;
using Ixen.Core.Visual.Styles;
using Ixen.Core.Visual.Styles.Descriptors;
using SkiaSharp;
using System;
using System.Collections.Generic;

namespace Ixen.Core.Rendering
{
    public sealed class RendererContext
    {
        private readonly SKRoundRect _roundRect = new();
        private readonly SKPathBuilder _insetBuilder = new();
        private readonly SKPoint[] _quad = new SKPoint[4];
        private readonly SKPaint _quadPaint = new SKPaint { IsStroke = false, IsAntialias = true };
        private readonly SKPaint _sidePaint = new SKPaint { IsStroke = true, IsAntialias = true };

        private BorderStyle _sideStyle = BorderStyle.Solid;
        private float _sideWidth = -1f;
        private readonly SKPoint[] _radii = new SKPoint[4];

        private int _clipDepth;
        private readonly List<int> _transformDepths = new List<int>();
        private bool _filtered;

        internal SKCanvas SKCanvas { get; private set; }

        internal DrawingContext Drawing { get; } = new DrawingContext();

        private readonly SKPaint _imagePaint = new SKPaint { IsAntialias = true };

        private readonly SKPaint _bandPaint = new SKPaint { IsStroke = false, IsAntialias = false };
        private readonly SKPaint _shadowPaint = new SKPaint { IsStroke = false, IsAntialias = true };
        private float _shadowBlur = -1;
        private readonly SKPaint _textShadowPaint = new SKPaint { IsStroke = false, IsAntialias = true };
        private float _textShadowBlur = -1;
        private readonly SKPaint _gradientPaint = new SKPaint { IsStroke = false, IsAntialias = true };
        private readonly SKPaint _pathPaint = new SKPaint { IsStroke = false, IsAntialias = true };

        private readonly SKPaint _pathStrokePaint = new SKPaint
        {
            IsStroke = true,
            IsAntialias = true,
            StrokeCap = SKStrokeCap.Round,
            StrokeJoin = SKStrokeJoin.Round
        };

        private readonly SKPaint _layerPaint = new SKPaint { Color = SKColors.Black };

        private readonly SKRoundRect _outerEdge = new();
        private readonly SKRoundRect _innerEdge = new();
        private readonly SKPaint _ringPaint = new SKPaint { IsStroke = false, IsAntialias = true };

        private readonly SKSamplingOptions _sampling =
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.None);

        private readonly SKSamplingOptions _shrinking =
            new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);

        private const float MIPMAP_RATIO = 2;

        internal SKSamplingOptions Sampling => _sampling;

        internal float Scale { get; private set; } = 1;

        internal float FontScale { get; private set; } = 1;

        private StyleTokens _tokens;

        internal Color ColorOf(string value)
            => new Color(StyleColors.Resolve(_tokens, value));

        internal void BeginFrame(SKCanvas canvas, float scale, StyleTokens tokens = null, float fontScale = 1)
        {
            SKCanvas = canvas;
            _tokens = tokens;
            Scale = scale <= 0 ? 1 : scale;
            FontScale = fontScale <= 0 ? 1 : fontScale;
            _clipDepth = 0;
            _transformDepths.Clear();
            _filtered = false;

            if (scale <= 0 || scale == 1)
            {
                return;
            }

            SKCanvas.Save();
            _clipDepth++;
            SKCanvas.Scale(scale);
        }

        internal void EndFrame()
        {
            while (_clipDepth > 0)
            {
                SKCanvas.Restore();
                _clipDepth--;
            }

            if (!_filtered)
            {
                return;
            }

            _filtered = false;
            SKGraphics.PurgeResourceCache();
        }

        public void Clear(Color color)
        {
            SKCanvas.Clear(color.SKColor);
        }

        private readonly SKRegion _damageRegion = new SKRegion();

        internal void PushDamageClip(Visual.DamageRegion damage, float pad)
        {
            SKCanvas.Save();
            _clipDepth++;

            if (damage.Count == 1)
            {
                damage.RectAt(0, out float left, out float top, out float right, out float bottom);
                SKCanvas.ClipRect(Outward(left, top, right, bottom, pad), SKClipOperation.Intersect, false);

                return;
            }

            _damageRegion.SetEmpty();

            SKMatrix toDevice = SKCanvas.TotalMatrix;

            for (int index = 0; index < damage.Count; index++)
            {
                damage.RectAt(index, out float left, out float top, out float right, out float bottom);

                SKRect rect = toDevice.MapRect(Outward(left, top, right, bottom, pad));

                _damageRegion.Op(new SKRectI(
                    (int)Math.Floor(rect.Left), (int)Math.Floor(rect.Top),
                    (int)Math.Ceiling(rect.Right), (int)Math.Ceiling(rect.Bottom)),
                    SKRegionOperation.Union);
            }

            SKCanvas.ClipRegion(_damageRegion, SKClipOperation.Intersect);
        }

        private static SKRect Outward(float left, float top, float right, float bottom, float pad)
            => new SKRect((float)Math.Floor(left - pad), (float)Math.Floor(top - pad),
                (float)Math.Ceiling(right + pad), (float)Math.Ceiling(bottom + pad));

        internal void PushClip(float x, float y, float width, float height, CornerRadiusStyleDescriptor radius)
        {
            SKCanvas.Save();
            _clipDepth++;

            if (radius != null && radius.HasRadius)
            {
                SKCanvas.ClipRoundRect(BuildRoundRect(x, y, width, height, radius), SKClipOperation.Intersect, true);
                return;
            }

            SKCanvas.ClipRect(new SKRect(x, y, x + width, y + height), SKClipOperation.Intersect, false);
        }

        internal void PushClip(float x, float y, float width, float height, CornerRadiusStyleDescriptor radius,
            Edges inside)
        {
            if (inside.IsZero)
            {
                PushClip(x, y, width, height, radius);
                return;
            }

            SKCanvas.Save();
            _clipDepth++;

            if (!BuildEdge(_innerEdge, x, y, width, height, radius, inside.Negated))
            {
                SKCanvas.ClipRect(SKRect.Empty, SKClipOperation.Intersect, false);
                return;
            }

            if (radius != null && radius.HasRadius)
            {
                SKCanvas.ClipRoundRect(_innerEdge, SKClipOperation.Intersect, true);
                return;
            }

            SKCanvas.ClipRect(_innerEdge.Rect, SKClipOperation.Intersect, false);
        }

        internal void PushRing(float x, float y, float width, float height, CornerRadiusStyleDescriptor radius,
            Edges outside, Edges inside)
        {
            SKCanvas.Save();
            _clipDepth++;

            if (!BuildEdge(_outerEdge, x, y, width, height, radius, outside))
            {
                SKCanvas.ClipRect(SKRect.Empty, SKClipOperation.Intersect, false);
                return;
            }

            SKCanvas.ClipRoundRect(_outerEdge, SKClipOperation.Intersect, true);

            if (BuildEdge(_innerEdge, x, y, width, height, radius, inside.Negated))
            {
                SKCanvas.ClipRoundRect(_innerEdge, SKClipOperation.Difference, true);
            }
        }

        internal void FillRing(float x, float y, float width, float height, CornerRadiusStyleDescriptor radius,
            Edges outside, Edges inside, Color color)
        {
            if (!BuildEdge(_outerEdge, x, y, width, height, radius, outside))
            {
                return;
            }

            _ringPaint.Color = color.SKColor;

            if (!BuildEdge(_innerEdge, x, y, width, height, radius, inside.Negated))
            {
                SKCanvas.DrawRoundRect(_outerEdge, _ringPaint);
                return;
            }

            SKCanvas.Save();
            SKCanvas.ClipRoundRect(_innerEdge, SKClipOperation.Difference, true);
            SKCanvas.DrawRoundRect(_outerEdge, _ringPaint);
            SKCanvas.Restore();
        }

        private bool BuildEdge(SKRoundRect target, float x, float y, float width, float height,
            CornerRadiusStyleDescriptor radius, Edges grow)
        {
            var rect = new SKRect(x - grow.Left, y - grow.Top, x + width + grow.Right, y + height + grow.Bottom);

            if (rect.Width <= 0 || rect.Height <= 0)
            {
                return false;
            }

            if (radius == null || !radius.HasRadius)
            {
                target.SetRect(rect);
                return true;
            }

            float scale = radius.ScaleFor(width, height);

            _radii[0] = Corner(radius.TopLeft * scale, grow.Left, grow.Top);
            _radii[1] = Corner(radius.TopRight * scale, grow.Right, grow.Top);
            _radii[2] = Corner(radius.BottomRight * scale, grow.Right, grow.Bottom);
            _radii[3] = Corner(radius.BottomLeft * scale, grow.Left, grow.Bottom);

            target.SetRectRadii(rect, _radii);
            return true;
        }

        private static SKPoint Corner(float radius, float growX, float growY)
            => radius <= 0
                ? SKPoint.Empty
                : new SKPoint(Math.Max(0, radius + growX), Math.Max(0, radius + growY));

        internal bool Transformed => _transformDepths.Count > 0;

        internal void PushTransform(Matrix2D matrix)
        {
            SKCanvas.Save();
            _clipDepth++;
            _transformDepths.Add(_clipDepth);

            var skia = new SKMatrix(matrix.ScaleX, matrix.SkewX, matrix.TransX,
                matrix.SkewY, matrix.ScaleY, matrix.TransY, 0, 0, 1);

            SKCanvas.Concat(in skia);
        }

        internal void PushFilter(FilterChain chain, float x, float y, float width, float height)
        {
            SKCanvas.SaveLayer(new SKRect(x, y, x + width, y + height), chain.Paint);
            _clipDepth++;
            _filtered = true;
        }

        internal void PushBackdrop(FilterChain chain, float x, float y, float width, float height,
            CornerRadiusStyleDescriptor radius)
        {
            PushClip(x, y, width, height, radius);

            var rect = new SKRect(x, y, x + width, y + height);
            var rec = new SKCanvasSaveLayerRec
            {
                Bounds = rect,
                Backdrop = chain.Paint?.ImageFilter
            };

            SKCanvas.SaveLayer(in rec);
            _clipDepth++;
            _filtered = true;
        }

        internal void PushOpacity(float opacity)
        {
            _layerPaint.Color = _layerPaint.Color.WithAlpha((byte)(opacity * 255));

            SKCanvas.SaveLayer(_layerPaint);
            _clipDepth++;
        }

        internal void PopClip()
        {
            if (_clipDepth == 0)
            {
                return;
            }

            int last = _transformDepths.Count - 1;

            if (last >= 0 && _transformDepths[last] == _clipDepth)
            {
                _transformDepths.RemoveAt(last);
            }

            SKCanvas.Restore();
            _clipDepth--;
        }

        public void DrawInnerRectangle(float x, float y, float width, float height, Pen pen)
        {
            pen.Antialisasing = false;

            SKCanvas.DrawRect
            (
                x + pen.Width / 2,
                y + pen.Width / 2,
                width - pen.Width,
                height - pen.Width,
                pen.SKPaint
            );
        }

        public void DrawOuterRectangle(float x, float y, float width, float height, Pen pen)
        {
            pen.Antialisasing = false;

            SKCanvas.DrawRect
            (
                x - pen.Width / 2,
                y - pen.Width / 2,
                width + pen.Width,
                height + pen.Width,
                pen.SKPaint
            );
        }

        public void DrawRectangle(float x, float y, float width, float height, Pen pen)
        {
            pen.Antialisasing = false;
            SKCanvas.DrawRect(x, y, width, height, pen.SKPaint);
        }

        internal void DrawImage(SKBitmap bitmap, float x, float y, float width, float height)
        {
            if (bitmap == null || width <= 0 || height <= 0)
            {
                return;
            }

            bool shrinking = bitmap.Width > width * Scale * MIPMAP_RATIO || bitmap.Height > height * Scale * MIPMAP_RATIO;

            SKCanvas.DrawBitmap(bitmap, new SKRect(x, y, x + width, y + height), shrinking ? _shrinking : _sampling, _imagePaint);
        }

        internal bool IsOnlyScaled
        {
            get
            {
                SKMatrix matrix = SKCanvas.TotalMatrix;

                return matrix.SkewX == 0 && matrix.SkewY == 0 && matrix.Persp0 == 0 && matrix.Persp1 == 0
                    && matrix.ScaleX == Scale && matrix.ScaleY == Scale;
            }
        }

        internal bool TileImage(ScaledTile tile, float x, float y, float width, float height,
            float phaseX = 0, float phaseY = 0)
        {
            if (tile == null)
            {
                return false;
            }

            if (width <= 0 || height <= 0)
            {
                return true;
            }

            SKMatrix matrix = SKCanvas.TotalMatrix;

            SKCanvas.Save();
            SKCanvas.ClipRect(new SKRect(x, y, x + width, y + height), SKClipOperation.Intersect, false);

            SKRectI seen = SKCanvas.DeviceClipBounds;
            float originX = matrix.TransX + (x + phaseX) * Scale;
            float originY = matrix.TransY + (y + phaseY) * Scale;
            int firstColumn = (int)Math.Floor((seen.Left - originX) / tile.StepX);
            int firstRow = (int)Math.Floor((seen.Top - originY) / tile.StepY);

            SKCanvas.ResetMatrix();

            for (int row = firstRow; Snap(originY, row, tile.StepY) < seen.Bottom; row++)
            {
                float top = Snap(originY, row, tile.StepY);
                float bottom = Snap(originY, row + 1, tile.StepY);

                for (int column = firstColumn; Snap(originX, column, tile.StepX) < seen.Right; column++)
                {
                    float left = Snap(originX, column, tile.StepX);
                    float right = Snap(originX, column + 1, tile.StepX);

                    SKCanvas.DrawImage(tile.Image, new SKRect(0, 0, right - left, bottom - top),
                        new SKRect(left, top, right, bottom), SKSamplingOptions.Default);
                }
            }

            SKCanvas.Restore();

            return true;
        }

        private static float Snap(float origin, int index, float step)
            => (float)Math.Floor(origin + index * step + 0.5f);

        internal void TileImage(SKPaint tile, float x, float y, float width, float height,
            float phaseX = 0, float phaseY = 0)
        {
            if (tile == null || width <= 0 || height <= 0)
            {
                return;
            }

            SKCanvas.Save();
            SKCanvas.Translate(x + phaseX, y + phaseY);
            SKCanvas.DrawRect(new SKRect(-phaseX, -phaseY, width - phaseX, height - phaseY), tile);
            SKCanvas.Restore();
        }

        internal void DrawPath(PathGeometry geometry, float x, float y,
            float scaleX, float scaleY, float viewLeft, float viewTop,
            float strokeWidth, Color color)
        {
            if (geometry == null || geometry.IsEmpty || scaleX <= 0 || scaleY <= 0)
            {
                return;
            }

            SKPath path = NativePath(geometry);

            if (path == null)
            {
                return;
            }

            SKPaint paint;

            if (strokeWidth > 0)
            {
                _pathStrokePaint.StrokeWidth = strokeWidth;
                paint = _pathStrokePaint;
            }
            else
            {
                paint = _pathPaint;
            }

            paint.Color = color.SKColor;

            SKCanvas.Save();
            SKCanvas.Translate(x, y);
            SKCanvas.Scale(scaleX, scaleY);
            SKCanvas.Translate(-viewLeft, -viewTop);
            SKCanvas.DrawPath(path, paint);
            SKCanvas.Restore();
        }

        internal static SKPath NativePath(PathGeometry geometry)
        {
            if (geometry.Native is SKPath cached)
            {
                return cached;
            }

            var builder = new SKPathBuilder
            {
                FillType = geometry.EvenOdd ? SKPathFillType.EvenOdd : SKPathFillType.Winding
            };

            float[] points = geometry.Points;
            int offset = 0;

            for (int index = 0; index < geometry.Verbs.Length; index++)
            {
                switch (geometry.Verbs[index])
                {
                    case PathVerb.Move:
                        builder.MoveTo(points[offset], points[offset + 1]);
                        offset += 2;
                        break;

                    case PathVerb.Line:
                        builder.LineTo(points[offset], points[offset + 1]);
                        offset += 2;
                        break;

                    case PathVerb.Quad:
                        builder.QuadTo(points[offset], points[offset + 1],
                            points[offset + 2], points[offset + 3]);
                        offset += 4;
                        break;

                    case PathVerb.Cubic:
                        builder.CubicTo(points[offset], points[offset + 1],
                            points[offset + 2], points[offset + 3],
                            points[offset + 4], points[offset + 5]);
                        offset += 6;
                        break;

                    default:
                        builder.Close();
                        break;
                }
            }

            SKPath native = builder.Detach();

            geometry.Native = native;

            return native;
        }

        internal float GetLineHeight(FontSpec fontSpec)
            => fontSpec.LineHeight > 0 ? fontSpec.LineHeight : FontCache.Get(fontSpec).Spacing;

        private static float Baseline(float top, FontSpec fontSpec, SKFont font)
        {
            float leading = fontSpec.LineHeight > 0 ? (fontSpec.LineHeight - font.Spacing) / 2 : 0;

            return top + leading - font.Metrics.Ascent;
        }

        internal float MeasureTextWidth(string text, FontSpec fontSpec)
            => FontCache.Width(fontSpec, text, false, _runs) + fontSpec.Advance(text);

        private readonly System.Collections.Generic.List<FontRun> _runs = new System.Collections.Generic.List<FontRun>();

        private static float Gap(string text, int index, float spacing, float words)
            => words != 0 && index < text.Length && text[index] == ' ' ? spacing + words : spacing;

        private SKTextBlob Mixed(string text, FontSpec fontSpec, float spacing, float words)
        {
            using (var builder = new SKTextBlobBuilder())
            {
                float x = 0;

                foreach (FontRun run in _runs)
                {
                    ReadOnlySpan<char> span = text.AsSpan(run.Start, run.Length);
                    ushort[] glyphs = run.Font.GetGlyphs(span);

                    if (glyphs.Length == 0)
                    {
                        continue;
                    }

                    if (spacing == 0 && words == 0)
                    {
                        builder.AddRun(glyphs, run.Font, new SKPoint(x, 0));
                        x += run.Font.MeasureText(span);

                        continue;
                    }

                    var widths = new float[glyphs.Length];
                    var positions = new SKPoint[glyphs.Length];

                    run.Font.GetGlyphWidths(glyphs, widths, Span<SKRect>.Empty);

                    for (int index = 0; index < glyphs.Length; index++)
                    {
                        positions[index] = new SKPoint(x, 0);
                        x += widths[index] + Gap(text, run.Start + index, spacing, words);
                    }

                    builder.AddPositionedRun(glyphs, run.Font, positions);
                }

                return builder.Build();
            }
        }

        private static float LastGap(FontSpec fontSpec) => fontSpec.LetterSpacing;

        private float[] _spacedAdvances = new float[64];
        private SKPoint[] _spacedPositions = new SKPoint[64];

        private readonly TextBlobCache _blobs = new TextBlobCache();

        internal TextBlobCache Blobs => _blobs;

        private void DrawRun(string text, float x, float baseline, FontSpec fontSpec,
            SKFont font, SKPaint paint)
        {
            float spacing = fontSpec.LetterSpacing;
            float words = fontSpec.WordSpacing;

            if (!string.IsNullOrEmpty(text) && _blobs.TryGet(text, font, spacing, words, out SKTextBlob known))
            {
                SKCanvas.DrawText(known, x, baseline, paint);
                return;
            }

            if (FontCache.Split(fontSpec, text, Transformed, _runs))
            {
                SKTextBlob mixed = Mixed(text, fontSpec, spacing, words);

                _blobs.Add(text, font, spacing, words, mixed);

                if (mixed != null)
                {
                    SKCanvas.DrawText(mixed, x, baseline, paint);
                }

                return;
            }

            bool spaced = spacing != 0 || words != 0;
            bool wanted = spaced || Transformed;
            bool mapped = wanted && !string.IsNullOrEmpty(text) && font.CountGlyphs(text) == text.Length;

            if (spaced && !mapped && !string.IsNullOrEmpty(text))
            {
                DrawSpacedOneByOne(text, x, baseline, fontSpec, font, paint);
                return;
            }

            if (!_blobs.TryGet(text, font, spacing, words, out SKTextBlob blob))
            {
                blob = string.IsNullOrEmpty(text) ? null
                    : wanted && mapped ? Positioned(text, font, Metrics(fontSpec, text, font), spacing, words)
                    : SKTextBlob.Create(text, font, SKPoint.Empty);

                _blobs.Add(text, font, spacing, words, blob);
            }

            if (blob == null)
            {
                SKCanvas.DrawText(text, x, baseline, SKTextAlign.Left, font, paint);
                return;
            }

            SKCanvas.DrawText(blob, x, baseline, paint);
        }

        private SKFont Metrics(FontSpec fontSpec, string text, SKFont font)
        {
            return Transformed ? FontCache.Get(fontSpec, text, false) : font;
        }

        private SKTextBlob Positioned(string text, SKFont font, SKFont metrics, float spacing, float words)
        {
            if (_spacedAdvances.Length < text.Length)
            {
                _spacedAdvances = new float[text.Length];
                _spacedPositions = new SKPoint[text.Length];
            }

            metrics.GetGlyphWidths(text, new Span<float>(_spacedAdvances, 0, text.Length),
                Span<SKRect>.Empty, null);

            float offset = 0;

            for (int index = 0; index < text.Length; index++)
            {
                _spacedPositions[index] = new SKPoint(offset, 0);
                offset += _spacedAdvances[index] + Gap(text, index, spacing, words);
            }

            return SKTextBlob.CreatePositioned(text, font,
                new ReadOnlySpan<SKPoint>(_spacedPositions, 0, text.Length));
        }

        private void DrawSpacedOneByOne(string text, float x, float baseline, FontSpec fontSpec,
            SKFont font, SKPaint paint)
        {
            for (int index = 0; index < text.Length; index++)
            {
                string glyph = text[index].ToString();

                SKCanvas.DrawText(glyph, x, baseline, SKTextAlign.Left, font, paint);
                x += font.MeasureText(glyph) + Gap(text, index, fontSpec.LetterSpacing, fontSpec.WordSpacing);
            }
        }

        internal void DrawText(string text, float x, float top, FontSpec fontSpec, Brush brush)
        {
            SKFont font = FontCache.Get(fontSpec, text, Transformed);

            brush.Antialisasing = true;

            DrawRun(text, x, Baseline(top, fontSpec, font), fontSpec, font, brush.SKPaint);
        }

        internal void DrawTextShadow(string text, float x, float top, FontSpec fontSpec,
            ShadowStyleDescriptor shadow)
        {
            if (shadow == null || !shadow.IsDeclared)
            {
                return;
            }

            SKFont font = FontCache.Get(fontSpec, text, Transformed);
            System.Collections.Generic.List<Shadow> shadows = shadow.Shadows;

            for (int index = shadows.Count - 1; index >= 0; index--)
            {
                DrawOneTextShadow(text, x, top, fontSpec, font, shadows[index]);
            }
        }

        private void DrawOneTextShadow(string text, float x, float top, FontSpec fontSpec,
            SKFont font, Shadow shadow)
        {
            if (shadow.Blur != _textShadowBlur)
            {
                _textShadowPaint.MaskFilter = shadow.Blur > 0
                    ? SKMaskFilter.CreateBlur(SKBlurStyle.Normal, shadow.Blur / 2)
                    : null;

                _textShadowBlur = shadow.Blur;
            }

            _textShadowPaint.Color = ColorOf(shadow.Color).SKColor;

            float shadowBaseline = Baseline(top + shadow.OffsetY, fontSpec, font);

            DrawRun(text, x + shadow.OffsetX, shadowBaseline, fontSpec, font, _textShadowPaint);
        }

        internal void DrawTextDecoration(string text, float x, float top, FontSpec fontSpec,
            TextDecorationStyleDescriptor decoration, Brush brush)
        {
            if (decoration == null || decoration.Value == TextDecorations.None
                || string.IsNullOrEmpty(text))
            {
                return;
            }

            SKFont font = FontCache.Get(fontSpec, text, Transformed);
            SKFontMetrics metrics = font.Metrics;
            float width = MeasureTextWidth(text, fontSpec) - LastGap(fontSpec);

            if (width <= 0)
            {
                return;
            }

            float baseline = Baseline(top, fontSpec, font);
            float thickness = metrics.UnderlineThickness ?? font.Size / 14f;

            if (thickness < 1)
            {
                thickness = 1;
            }

            if (decoration.Has(TextDecorations.Underline))
            {
                float offset = metrics.UnderlinePosition ?? font.Size / 9f;
                Line(x, baseline + offset, width, thickness, brush);
            }

            if (decoration.Has(TextDecorations.LineThrough))
            {
                float offset = metrics.StrikeoutPosition ?? metrics.Ascent / 2.6f;
                Line(x, baseline + offset, width, thickness, brush);
            }

            if (decoration.Has(TextDecorations.Overline))
            {
                Line(x, baseline + metrics.Ascent, width, thickness, brush);
            }
        }

        private void Line(float x, float y, float width, float thickness, Brush brush)
        {
            _bandPaint.Color = brush.Color.SKColor;
            SKCanvas.DrawRect(x, y, width, thickness, _bandPaint);
        }

        internal void FillRoundRectangle(float x, float y, float width, float height,
            CornerRadiusStyleDescriptor radius, Brush brush)
        {
            brush.Antialisasing = true;
            SKCanvas.DrawRoundRect(BuildRoundRect(x, y, width, height, radius), brush.SKPaint);
        }

        internal void DrawRoundRectangle(float x, float y, float width, float height,
            CornerRadiusStyleDescriptor radius, Pen pen, BorderType type)
        {
            float offset = 0;

            if (type == BorderType.Inner)
            {
                offset = pen.Width / 2;
            }
            else if (type == BorderType.Outer)
            {
                offset = -pen.Width / 2;
            }

            if (!BuildEdge(_roundRect, x, y, width, height, radius, Edges.All(-offset)))
            {
                return;
            }

            pen.Antialisasing = true;
            SKCanvas.DrawRoundRect(_roundRect, pen.SKPaint);
        }

        internal void FillGradient(float x, float y, float width, float height,
            CornerRadiusStyleDescriptor radius, GradientShader gradient)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            _gradientPaint.Shader = gradient.For(width, height);

            SKCanvas.Save();
            SKCanvas.Translate(x, y);

            if (radius != null && radius.HasRadius)
            {
                SKCanvas.DrawRoundRect(BuildRoundRect(0, 0, width, height, radius), _gradientPaint);
            }
            else
            {
                SKCanvas.DrawRect(0, 0, width, height, _gradientPaint);
            }

            SKCanvas.Restore();
            _gradientPaint.Shader = null;
        }

        internal void DrawShadow(float x, float y, float width, float height,
            float boxX, float boxY, float boxWidth, float boxHeight,
            CornerRadiusStyleDescriptor radius, float blur, Color color)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            SetShadowBlur(blur);

            _shadowPaint.Color = color.SKColor;

            bool rounded = radius != null && radius.HasRadius;

            SKCanvas.Save();

            if (boxWidth > 0 && boxHeight > 0)
            {
                if (rounded)
                {
                    SKCanvas.ClipRoundRect(BuildRoundRect(boxX, boxY, boxWidth, boxHeight, radius), SKClipOperation.Difference, true);
                }
                else
                {
                    SKCanvas.ClipRect(new SKRect(boxX, boxY, boxX + boxWidth, boxY + boxHeight), SKClipOperation.Difference, true);
                }
            }

            if (rounded)
            {
                SKCanvas.DrawRoundRect(BuildRoundRect(x, y, width, height, radius), _shadowPaint);
            }
            else
            {
                SKCanvas.DrawRect(x, y, width, height, _shadowPaint);
            }

            SKCanvas.Restore();
        }

        internal void FillQuad(float x1, float y1, float x2, float y2, float x3, float y3,
            float x4, float y4, Color color)
        {
            _quadPaint.Color = color.SKColor;

            _quad[0] = new SKPoint(x1, y1);
            _quad[1] = new SKPoint(x2, y2);
            _quad[2] = new SKPoint(x3, y3);
            _quad[3] = new SKPoint(x4, y4);

            _insetBuilder.Reset();
            _insetBuilder.FillType = SKPathFillType.Winding;
            _insetBuilder.AddPoly(_quad, true);

            using (SKPath path = _insetBuilder.Detach())
            {
                SKCanvas.DrawPath(path, _quadPaint);
            }
        }

        internal void DrawSide(float x1, float y1, float x2, float y2, float thickness,
            Color color, BorderStyle style)
        {
            if (thickness <= 0)
            {
                return;
            }

            if (style != _sideStyle || thickness != _sideWidth)
            {
                _sidePaint.PathEffect = Dashes.Effect(style, thickness);
                _sidePaint.StrokeCap = Dashes.Cap(style);
                _sideStyle = style;
                _sideWidth = thickness;
            }

            _sidePaint.StrokeWidth = thickness;
            _sidePaint.Color = color.SKColor;

            SKCanvas.DrawLine(x1, y1, x2, y2, _sidePaint);
        }

        private void SetShadowBlur(float blur)
        {
            if (blur == _shadowBlur)
            {
                return;
            }

            _shadowPaint.MaskFilter = blur > 0
                ? SKMaskFilter.CreateBlur(SKBlurStyle.Normal, blur / 2)
                : null;

            _shadowBlur = blur;
        }

        internal void DrawInsetShadow(float x, float y, float width, float height,
            CornerRadiusStyleDescriptor radius, float offsetX, float offsetY, float blur,
            float spread, Color color)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            SetShadowBlur(blur);

            _shadowPaint.Color = color.SKColor;

            PushClip(x, y, width, height, radius);

            float reach = blur * 2 + spread + Math.Abs(offsetX) + Math.Abs(offsetY) + 1;

            _insetBuilder.Reset();
            _insetBuilder.FillType = SKPathFillType.EvenOdd;
            _insetBuilder.AddRect(new SKRect(x - reach, y - reach,
                x + width + reach, y + height + reach));

            float innerX = x + offsetX + spread;
            float innerY = y + offsetY + spread;
            float innerWidth = width - spread * 2;
            float innerHeight = height - spread * 2;

            if (innerWidth > 0 && innerHeight > 0)
            {
                if (radius != null && radius.HasRadius)
                {
                    _insetBuilder.AddRoundRect(
                        BuildRoundRect(innerX, innerY, innerWidth, innerHeight, radius));
                }
                else
                {
                    _insetBuilder.AddRect(new SKRect(innerX, innerY,
                        innerX + innerWidth, innerY + innerHeight));
                }
            }

            using (SKPath path = _insetBuilder.Detach())
            {
                SKCanvas.DrawPath(path, _shadowPaint);
            }

            PopClip();
        }

        private SKRoundRect BuildRoundRect(float x, float y, float width, float height,
            CornerRadiusStyleDescriptor radius)
        {
            _radii[0] = new SKPoint(radius.TopLeft, radius.TopLeft);
            _radii[1] = new SKPoint(radius.TopRight, radius.TopRight);
            _radii[2] = new SKPoint(radius.BottomRight, radius.BottomRight);
            _radii[3] = new SKPoint(radius.BottomLeft, radius.BottomLeft);

            _roundRect.SetRectRadii(new SKRect(x, y, x + width, y + height), _radii);

            return _roundRect;
        }

        public void FillRectangle(float x, float y, float width, float height, Brush brush)
        {
            brush.Antialisasing = false;
            SKCanvas.DrawRect(x, y, width, height, brush.SKPaint);
        }

        internal void FillRectangle(float x, float y, float width, float height, Color color)
        {
            if (width <= 0 || height <= 0)
            {
                return;
            }

            _bandPaint.Color = color.SKColor;
            SKCanvas.DrawRect(x, y, width, height, _bandPaint);
        }
    }
}
