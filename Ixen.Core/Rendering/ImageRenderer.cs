using Ixen.Core.Visual;
using Ixen.Core.Visual.Styles.Descriptors;
using Ixen.Core.Visual.Styles;
using Ixen.Core.Visual.Styles.Handlers;
using SkiaSharp;
using System;

namespace Ixen.Core.Rendering
{
    internal class ImageRenderer
    {
        private const float EPSILON = 0.01f;

        private readonly ImageStore _images;

        internal ImageRenderer(ImageStore images)
        {
            _images = images;
        }

        internal void Render(VisualElement element, RendererContext context)
        {
            if (_images == null)
            {
                return;
            }

            RenderBackground(element, context);
            RenderContent(element, context);
        }

        private void RenderBackground(VisualElement element, RendererContext context)
        {
            BackgroundStyleHandler handler = element.StylesHandlers.Background;
            BackgroundStyleDescriptor background = handler?.Descriptor;

            if (background == null || !background.HasLayers)
            {
                return;
            }

            float width = element.ActualWidth;
            float height = element.ActualHeight;

            if (width <= 0 || height <= 0)
            {
                return;
            }

            CornerRadiusStyleDescriptor radius = element.StylesHandlers.CornerRadius.Descriptor;
            bool animated = element.AnimatedBrush(StyleIdentifier.BACKGROUND) != null;

            for (int index = background.Layers.Count - 1; index >= 0; index--)
            {
                BackgroundLayer layer = background.Layers[index];

                if (layer.Gradient != null)
                {
                    if (!animated)
                    {
                        context.FillGradient(element.X, element.Y, width, height, radius,
                            handler.GradientFor(index));
                    }

                    continue;
                }

                RenderLayer(element, context, layer, radius, width, height);
            }
        }

        private void RenderLayer(VisualElement element, RendererContext context,
            BackgroundLayer layer, CornerRadiusStyleDescriptor radius, float width, float height)
        {
            if (string.IsNullOrEmpty(layer.ImageUrl))
            {
                return;
            }

            if (!_images.TryNatural(layer.ImageUrl, out int naturalWidth, out int naturalHeight))
            {
                return;
            }

            bool rounded = radius.HasRadius;

            if (rounded)
            {
                context.PushClip(element.X, element.Y, width, height, radius);
            }

            if (layer.RepeatX || layer.RepeatY)
            {
                float bandWidth = layer.RepeatX ? width : Math.Min(width, naturalWidth);
                float bandHeight = layer.RepeatY ? height : Math.Min(height, naturalHeight);

                float bandX = element.X + (width - bandWidth) * layer.AnchorX + (layer.RepeatX ? 0 : layer.OffsetX);
                float bandY = element.Y + (height - bandHeight) * layer.AnchorY + (layer.RepeatY ? 0 : layer.OffsetY);
                float phaseX = layer.RepeatX ? layer.OffsetX : 0;
                float phaseY = layer.RepeatY ? layer.OffsetY : 0;

                if (!context.IsOnlyScaled
                    || !context.TileImage(_images.GetScaledTile(layer.ImageUrl, context.Scale),
                        bandX, bandY, bandWidth, bandHeight, phaseX, phaseY))
                {
                    context.TileImage(_images.GetTile(layer.ImageUrl),
                        bandX, bandY, bandWidth, bandHeight, phaseX, phaseY);
                }

                if (rounded)
                {
                    context.PopClip();
                }

                return;
            }

            float drawWidth = naturalWidth;
            float drawHeight = naturalHeight;

            if (layer.IsScaled)
            {
                Resolve(layer.Fit, naturalWidth, naturalHeight, width, height,
                    out drawWidth, out drawHeight);
            }

            SKBitmap bitmap = _images.Get(layer.ImageUrl,
                drawWidth * context.Scale, drawHeight * context.Scale);

            if (bitmap == null || bitmap.Width <= 0 || bitmap.Height <= 0)
            {
                if (rounded)
                {
                    context.PopClip();
                }

                return;
            }

            bool overflows = drawWidth > width + EPSILON || drawHeight > height + EPSILON
                || layer.OffsetX != 0 || layer.OffsetY != 0;

            if (overflows)
            {
                context.PushClip(element.X, element.Y, width, height, null);
            }

            context.DrawImage(bitmap,
                element.X + (width - drawWidth) * layer.AnchorX + layer.OffsetX,
                element.Y + (height - drawHeight) * layer.AnchorY + layer.OffsetY,
                drawWidth,
                drawHeight);

            if (overflows)
            {
                context.PopClip();
            }

            if (rounded)
            {
                context.PopClip();
            }
        }

        private void RenderContent(VisualElement element, RendererContext context)
        {
            if (!(element is Image image) || string.IsNullOrEmpty(image.Source))
            {
                return;
            }

            float boxWidth = element.ContentWidth;
            float boxHeight = element.ContentHeight;

            if (!_images.TryNatural(image.Source, out int naturalWidth, out int naturalHeight))
            {
                _images.Want(image.Source, boxWidth * context.Scale, boxHeight * context.Scale);

                return;
            }

            if (boxWidth <= 0 || boxHeight <= 0)
            {
                return;
            }

            float boxX = element.X + element.PaddingLeft + element.BorderInsideLeft;
            float boxY = element.Y + element.PaddingTop + element.BorderInsideTop;

            Resolve(element.StylesHandlers.ObjectFit.Descriptor.Value, naturalWidth, naturalHeight,
                boxWidth, boxHeight, out float width, out float height);

            SKBitmap bitmap = _images.Get(image.Source,
                width * context.Scale, height * context.Scale);

            if (bitmap == null || bitmap.Width <= 0 || bitmap.Height <= 0)
            {
                return;
            }

            CornerRadiusStyleDescriptor radius = element.StylesHandlers.CornerRadius.Descriptor;
            ObjectPositionStyleDescriptor position = element.StylesHandlers.ObjectPosition.Descriptor;

            bool rounded = radius.HasRadius;
            bool overflows = width > boxWidth + EPSILON || height > boxHeight + EPSILON
                || position.OffsetX != 0 || position.OffsetY != 0;

            if (rounded)
            {
                context.PushClip(element.X, element.Y, element.ActualWidth, element.ActualHeight, radius,
                    element.BorderInside);
            }

            if (overflows)
            {
                context.PushClip(boxX, boxY, boxWidth, boxHeight, null);
            }

            context.DrawImage(bitmap,
                boxX + (boxWidth - width) * position.X + position.OffsetX,
                boxY + (boxHeight - height) * position.Y + position.OffsetY,
                width,
                height);

            if (overflows)
            {
                context.PopClip();
            }

            if (rounded)
            {
                context.PopClip();
            }
        }

        internal static void Resolve(ObjectFit fit, float naturalWidth, float naturalHeight,
            float boxWidth, float boxHeight, out float width, out float height)
        {
            switch (fit)
            {
                case ObjectFit.Contain:
                    Scale(Math.Min(boxWidth / naturalWidth, boxHeight / naturalHeight),
                        naturalWidth, naturalHeight, out width, out height);
                    return;

                case ObjectFit.Cover:
                    Scale(Math.Max(boxWidth / naturalWidth, boxHeight / naturalHeight),
                        naturalWidth, naturalHeight, out width, out height);
                    return;

                case ObjectFit.None:
                    width = naturalWidth;
                    height = naturalHeight;
                    return;

                case ObjectFit.ScaleDown:
                    Scale(Math.Min(1f, Math.Min(boxWidth / naturalWidth, boxHeight / naturalHeight)),
                        naturalWidth, naturalHeight, out width, out height);
                    return;

                default:
                    width = boxWidth;
                    height = boxHeight;
                    return;
            }
        }

        private static void Scale(float factor, float naturalWidth, float naturalHeight,
            out float width, out float height)
        {
            width = naturalWidth * factor;
            height = naturalHeight * factor;
        }
    }
}
