using Ixen.Core.Visual;
using Ixen.Core.Visual.Styles.Descriptors;
using System.Collections.Generic;

namespace Ixen.Core.Rendering
{
    internal class TextRenderer
    {
        private const float UNDERLINE = 1f;

        private const byte SELECTION_ALPHA = 0x40;
        private const byte PLACEHOLDER_ALPHA = 0x80;

        private Brush _selectionBrush;
        private Color _selectionSource;

        private Brush _dimmedBrush;
        private Color _dimmedSource;

        private Brush SelectionBrush(Color source)
        {
            if (_selectionBrush != null && _selectionSource.Equals(source))
            {
                return _selectionBrush;
            }

            _selectionSource = source;
            _selectionBrush = new Brush(source.WithAlpha(SELECTION_ALPHA));

            return _selectionBrush;
        }

        private Brush DimmedBrush(Color source)
        {
            if (_dimmedBrush != null && _dimmedSource.Equals(source))
            {
                return _dimmedBrush;
            }

            _dimmedSource = source;
            _dimmedBrush = new Brush(source.WithAlpha(PLACEHOLDER_ALPHA));

            return _dimmedBrush;
        }

        internal void Render(VisualElement element, RendererContext context)
        {
            List<string> lines = element.TextLines;

            if (lines == null || lines.Count == 0)
            {
                return;
            }

            VisualElementStylesHandlers handlers = element.StylesHandlers;
            FontSpec fontSpec = FontSpec.From(handlers, context.FontScale, FontSpec.LinearAt(context.Scale));

            if (fontSpec.Size <= 0)
            {
                return;
            }

            if (element is TextField field)
            {
                RenderField(field, lines, context, handlers, fontSpec);
                return;
            }

            TextAlign align = handlers.TextAlign.Descriptor.Horizontal;
            TextVAlign valign = handlers.TextAlign.Descriptor.Vertical;

            float lineHeight = context.GetLineHeight(fontSpec);
            float contentLeft = element.TextSlotX;
            float contentWidth = element.TextSlotWidth;
            float top = element.TextSlotY;

            if (valign != TextVAlign.Top)
            {
                float verticalSlack = element.TextSlotHeight - lineHeight * lines.Count;

                if (verticalSlack > 0)
                {
                    top += valign == TextVAlign.Middle ? verticalSlack / 2 : verticalSlack;
                }
            }

            if (element.MarqueeWanted && Marquee.Overflows(element))
            {
                RenderMarquee(element, lines[0], context, handlers, fontSpec, top);
                return;
            }

            List<int> paragraphEnds = element.ParagraphEnds;

            for (int index = 0; index < lines.Count; index++)
            {
                string line = lines[index];
                float x = contentLeft;
                FontSpec spec = fontSpec;

                if (align == TextAlign.Justify)
                {
                    spec = Justified(line, index, lines.Count, paragraphEnds, contentWidth, fontSpec, context);
                }
                else if (align != TextAlign.Left)
                {
                    float slack = contentWidth - context.MeasureTextWidth(line, fontSpec);
                    x += align == TextAlign.Center ? slack / 2 : slack;
                }

                context.DrawTextShadow(line, x, top, spec, handlers.TextShadow.Descriptor);
                context.DrawText(line, x, top, spec, handlers.Color.Brush);
                context.DrawTextDecoration(line, x, top, spec,
                    handlers.TextDecoration.Descriptor, handlers.Color.Brush);

                top += lineHeight;
            }
        }

        private static FontSpec Justified(string line, int index, int count, List<int> paragraphEnds,
            float width, FontSpec fontSpec, RendererContext context)
        {
            if (index == count - 1 || (paragraphEnds != null && paragraphEnds.Contains(index)))
            {
                return fontSpec;
            }

            int spaces = FontSpec.Spaces(line);

            if (spaces == 0)
            {
                return fontSpec;
            }

            float slack = width - context.MeasureTextWidth(line, fontSpec);

            return slack > 0 ? fontSpec.WithWordSpacing(slack / spaces) : fontSpec;
        }

        private static void RenderMarquee(VisualElement element, string line, RendererContext context,
            VisualElementStylesHandlers handlers, FontSpec fontSpec, float top)
        {
            float left = element.TextSlotX;
            float x = left - element.MarqueeOffset;

            context.PushClip(left, element.TextSlotY, element.TextSlotWidth, element.TextSlotHeight, null);

            DrawLine(line, x, top, context, handlers, fontSpec);

            if (element.MarqueeOffset > 0)
            {
                DrawLine(line, x + element.TextLayout.Width + Marquee.GAP, top, context, handlers, fontSpec);
            }

            context.PopClip();
        }

        private static void DrawLine(string line, float x, float top, RendererContext context,
            VisualElementStylesHandlers handlers, FontSpec fontSpec)
        {
            context.DrawTextShadow(line, x, top, fontSpec, handlers.TextShadow.Descriptor);
            context.DrawText(line, x, top, fontSpec, handlers.Color.Brush);
            context.DrawTextDecoration(line, x, top, fontSpec, handlers.TextDecoration.Descriptor, handlers.Color.Brush);
        }

        private void RenderField(TextField field, List<string> lines, RendererContext context,
            VisualElementStylesHandlers handlers, FontSpec fontSpec)
        {
            float contentLeft = field.X + field.PaddingLeft + field.BorderInsideLeft;
            float contentTop = field.Y + field.PaddingTop + field.BorderInsideTop;
            float lineHeight = context.GetLineHeight(fontSpec);
            float top = contentTop - field.ScrollY;

            if (!field.Multiline && handlers.TextAlign.Descriptor.Vertical != TextVAlign.Top)
            {
                float slack = field.ContentHeight - lineHeight;

                if (slack > 0)
                {
                    top += handlers.TextAlign.Descriptor.Vertical == TextVAlign.Middle ? slack / 2 : slack;
                }
            }

            context.PushClip(contentLeft, contentTop, field.ContentWidth, field.ContentHeight, null);

            float x = contentLeft - field.ContentOffset;
            int selectionStart = field.SelectionStart;
            int selectionEnd = selectionStart + field.SelectionLength;

            for (int line = 0; line < lines.Count; line++)
            {
                float lineTop = top + line * lineHeight;

                if (field.SelectionLength > 0)
                {
                    RenderSelection(field, line, selectionStart, selectionEnd, x, lineTop, lineHeight,
                        context, handlers);
                }

                if (field.ShowsPlaceholder)
                {
                    context.DrawText(field.Placeholder, x, lineTop, fontSpec,
                        DimmedBrush(handlers.Color.Brush.Color));
                }
                else
                {
                    context.DrawTextShadow(lines[line], x, lineTop, fontSpec, handlers.TextShadow.Descriptor);
                    context.DrawText(lines[line], x, lineTop, fontSpec, handlers.Color.Brush);
                }
            }

            if (field.IsComposing)
            {
                RenderComposition(field, x, top, lineHeight, context, handlers);
            }

            if (field.CaretVisible && field.IsFocused)
            {
                context.FillRectangle(
                    x + field.OffsetAt(field.DisplayCaret),
                    top + field.LineAt(field.DisplayCaret) * lineHeight,
                    1, lineHeight, handlers.Color.Brush);
            }

            context.PopClip();
        }

        private void RenderComposition(TextField field, float x, float top, float lineHeight,
            RendererContext context, VisualElementStylesHandlers handlers)
        {
            int start = field.CompositionStart;
            int end = start + field.CompositionLength;

            int line = field.LineAt(start);

            if (line != field.LineAt(end))
            {
                end = field.LineEnd(line);
            }

            float left = x + field.OffsetAt(start);
            float right = x + field.OffsetAt(end);

            context.FillRectangle(left, top + (line + 1) * lineHeight - UNDERLINE,
                right - left, UNDERLINE, handlers.Color.Brush);
        }

        private void RenderSelection(TextField field, int line, int selectionStart, int selectionEnd,
            float x, float top, float lineHeight, RendererContext context, VisualElementStylesHandlers handlers)
        {
            int lineStart = field.LineStart(line);
            int lineEnd = field.LineEnd(line);

            int from = System.Math.Max(selectionStart, lineStart);
            int to = System.Math.Min(selectionEnd, lineEnd);

            if (to < from)
            {
                return;
            }

            float left = field.OffsetAt(from);
            float right = field.OffsetAt(to);

            if (selectionEnd > lineEnd && line + 1 < field.LineCount)
            {
                right += lineHeight / 3;
            }

            if (right <= left)
            {
                return;
            }

            context.FillRectangle(x + left, top, right - left, lineHeight,
                SelectionBrush(handlers.Color.Brush.Color));
        }
    }
}
