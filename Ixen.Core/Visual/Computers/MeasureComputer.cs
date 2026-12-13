using Ixen.Core.Visual.Shapes;
using Ixen.Core.Visual.Styles;
using Ixen.Core.Visual.Styles.Descriptors;
using Ixen.Core.Visual.Styles.Parsers;
using System;
using System.Collections.Generic;

namespace Ixen.Core.Visual.Computers
{
    internal class MeasureComputer
    {
        private const string ELLIPSIS = "\u2026";

        private static readonly SizeStyleDescriptor _fillTrack = new SizeStyleDescriptor { Unit = SizeUnit.Weight, Value = 1 };
        private static readonly SizeStyleDescriptor _contentTrack = new SizeStyleDescriptor { Unit = SizeUnit.Content, Value = 1 };

        private readonly ITextMeasurer _textMeasurer;
        private readonly IImageMeasurer _imageMeasurer;

        internal int Measured;

        internal float FontScale = 1;
        internal bool LinearText;
        internal bool ReducedMotion;

        private float _viewportWidth;
        private float _viewportHeight;

        internal MeasureComputer(ITextMeasurer textMeasurer, IImageMeasurer imageMeasurer = null)
        {
            _textMeasurer = textMeasurer;
            _imageMeasurer = imageMeasurer;
        }

        internal void Measure(VisualElement element, float availableWidth, float availableHeight, bool widthIsDefinite, bool heightIsDefinite)
        {
            if (element.Parent == null)
            {
                _viewportWidth = availableWidth;
                _viewportHeight = availableHeight;
            }

            if (!element.IsLayoutDirty
                && element.MeasuredWith(availableWidth, availableHeight, widthIsDefinite, heightIsDefinite))
            {
                return;
            }

            element.RecordMeasure(availableWidth, availableHeight, widthIsDefinite, heightIsDefinite);

            Measured++;

            ResolveBorders(element);

            availableWidth = Bounded(element, availableWidth, true);
            availableHeight = Bounded(element, availableHeight, false);

            AspectRatioStyleDescriptor ratio = element.StylesHandlers.AspectRatio.Descriptor;

            if (ratio.IsDeclared && widthIsDefinite != heightIsDefinite)
            {
                if (widthIsDefinite)
                {
                    availableHeight = Bounded(element, availableWidth / ratio.Ratio, false);
                    heightIsDefinite = true;
                }
                else
                {
                    availableWidth = Bounded(element, availableHeight * ratio.Ratio, true);
                    widthIsDefinite = true;
                }
            }

            bool scrollable = element.Scrollable;

            if (scrollable)
            {
                element.ScrollbarGutterWidth = 0;
                element.ScrollbarGutterHeight = 0;
            }

            LayoutType type = LayoutTypeOf(element);

            float contentWidth = ContentSize(element, availableWidth, true);
            float contentHeight = ContentSize(element, availableHeight, false);

            MeasureContent(element, type, contentWidth, contentHeight, widthIsDefinite, heightIsDefinite,
                out float intrinsicWidth, out float intrinsicHeight);

            float aggregateWidth = widthIsDefinite && !scrollable ? 0 : AggregateWidth(element, type);
            float aggregateHeight = heightIsDefinite && !scrollable ? 0 : AggregateHeight(element, type);

            if (scrollable && ReserveGutters(element, aggregateWidth, aggregateHeight,
                intrinsicWidth, intrinsicHeight, contentWidth, contentHeight))
            {
                contentWidth = ContentSize(element, availableWidth, true);
                contentHeight = ContentSize(element, availableHeight, false);

                MeasureContent(element, type, contentWidth, contentHeight, widthIsDefinite, heightIsDefinite,
                    out intrinsicWidth, out intrinsicHeight);

                aggregateWidth = AggregateWidth(element, type);
                aggregateHeight = AggregateHeight(element, type);
            }

            element.Width = widthIsDefinite
                ? availableWidth
                : Bounded(element, Math.Max(aggregateWidth, intrinsicWidth)
                    + element.HorizontalPadding + element.HorizontalBorderInside, true);

            element.Height = heightIsDefinite
                ? availableHeight
                : Bounded(element, Math.Max(aggregateHeight, intrinsicHeight)
                    + element.VerticalPadding + element.VerticalBorderInside, false);

            if (scrollable)
            {
                element.ScrollExtentWidth = Math.Max(aggregateWidth, intrinsicWidth);
                element.ScrollExtentHeight = Math.Max(aggregateHeight, intrinsicHeight);
            }
            else
            {
                element.ScrollExtentWidth = 0;
                element.ScrollExtentHeight = 0;
            }

            if (!widthIsDefinite || !heightIsDefinite)
            {
                Stretch(element, type, widthIsDefinite, heightIsDefinite);
            }

            element.ApplyRestoringScroll();
            element.ClampScroll();

            if (element is TextField field)
            {
                ClampFieldOffset(field, intrinsicWidth);
            }

            if (element.HasChrome)
            {
                MeasureScrollbars(element, scrollable);
                MeasureChrome(element);
            }
        }

        private float Bounded(VisualElement element, float size, bool horizontal)
        {
            VisualElementStylesHandlers handlers = element.StylesHandlers;

            if (handlers == null)
            {
                return size;
            }

            BoundStyleDescriptor max = horizontal
                ? (BoundStyleDescriptor)handlers.MaxWidth.Descriptor
                : handlers.MaxHeight.Descriptor;

            if (max.IsDeclared && size > max.Length(FontScale))
            {
                size = max.Length(FontScale);
            }

            BoundStyleDescriptor min = horizontal
                ? (BoundStyleDescriptor)handlers.MinWidth.Descriptor
                : handlers.MinHeight.Descriptor;

            return min.IsDeclared && size < min.Length(FontScale) ? min.Length(FontScale) : size;
        }

        private float ContentSize(VisualElement element, float available, bool horizontal)
        {
            float taken = horizontal
                ? element.HorizontalPadding + element.HorizontalBorderInside + element.ScrollbarGutterWidth
                : element.VerticalPadding + element.VerticalBorderInside + element.ScrollbarGutterHeight;

            return Math.Max(0, available - taken);
        }

        private void MeasureContent(VisualElement element, LayoutType type, float contentWidth, float contentHeight,
            bool widthIsDefinite, bool heightIsDefinite, out float intrinsicWidth, out float intrinsicHeight)
        {
            LayoutText(element, contentWidth, heightIsDefinite ? contentHeight : 0,
                out intrinsicWidth, out intrinsicHeight);

            ResolveTextSlot(element, type, intrinsicWidth, intrinsicHeight);

            switch (type)
            {
                case LayoutType.Grid:
                    MeasureGrid(element, contentWidth, contentHeight);
                    break;

                case LayoutType.Absolute:
                    MeasureAnchored(element, contentWidth, contentHeight);
                    break;

                case LayoutType.Fixed:
                    MeasureAnchored(element, _viewportWidth, _viewportHeight);
                    break;

                case LayoutType.Dock:
                    MeasureDock(element, contentWidth, contentHeight);
                    break;

                default:
                    MeasureChildren(element, contentWidth, contentHeight,
                        widthIsDefinite, heightIsDefinite);
                    break;
            }

            if (element is Image image)
            {
                MeasureImage(image, contentWidth, contentHeight, widthIsDefinite, heightIsDefinite,
                    ref intrinsicWidth, ref intrinsicHeight);
            }
            else if (element is Path path)
            {
                MeasurePath(path, contentWidth, contentHeight, widthIsDefinite, heightIsDefinite,
                    ref intrinsicWidth, ref intrinsicHeight);
            }
        }

        private static void ResolveTextSlot(VisualElement element, LayoutType type,
            float textWidth, float textHeight)
        {
            element.TextInFlow = (type == LayoutType.Row || type == LayoutType.Column)
                && element.Children.Count > 0
                && element.TextLines != null
                && element.TextLines.Count > 0;

            element.TextExtent = element.TextInFlow
                ? (type == LayoutType.Row ? textWidth : textHeight)
                : 0;
        }

        private static void MeasurePath(Path path, float contentWidth, float contentHeight,
            bool widthIsDefinite, bool heightIsDefinite, ref float intrinsicWidth, ref float intrinsicHeight)
        {
            float natural = path.ViewWidth;
            float naturalHeight = path.ViewHeight;

            if (natural <= 0 || naturalHeight <= 0)
            {
                return;
            }

            float width = natural;
            float height = naturalHeight;

            if (widthIsDefinite && !heightIsDefinite)
            {
                width = contentWidth;
                height = naturalHeight * (contentWidth / natural);
            }
            else if (heightIsDefinite && !widthIsDefinite)
            {
                height = contentHeight;
                width = natural * (contentHeight / naturalHeight);
            }

            intrinsicWidth = Math.Max(intrinsicWidth, width);
            intrinsicHeight = Math.Max(intrinsicHeight, height);
        }

        private void MeasureImage(Image image, float contentWidth, float contentHeight,
            bool widthIsDefinite, bool heightIsDefinite, ref float intrinsicWidth, ref float intrinsicHeight)
        {
            image.NaturalWidth = 0;
            image.NaturalHeight = 0;

            if (_imageMeasurer == null
                || !_imageMeasurer.TryMeasure(image.Source, out float natural, out float naturalHeight)
                || natural <= 0 || naturalHeight <= 0)
            {
                return;
            }

            image.NaturalWidth = natural;
            image.NaturalHeight = naturalHeight;

            float width = natural;
            float height = naturalHeight;

            if (widthIsDefinite && !heightIsDefinite)
            {
                width = contentWidth;
                height = naturalHeight * (contentWidth / natural);
            }
            else if (heightIsDefinite && !widthIsDefinite)
            {
                height = contentHeight;
                width = natural * (contentHeight / naturalHeight);
            }

            intrinsicWidth = Math.Max(intrinsicWidth, width);
            intrinsicHeight = Math.Max(intrinsicHeight, height);
        }

        private bool ReserveGutters(VisualElement element, float aggregateWidth, float aggregateHeight,
            float intrinsicWidth, float intrinsicHeight, float contentWidth, float contentHeight)
        {
            float vertical = VisualElement.Overflows(Math.Max(aggregateHeight, intrinsicHeight), contentHeight)
                ? Scrollbar.THICKNESS : 0;
            float horizontal = VisualElement.Overflows(Math.Max(aggregateWidth, intrinsicWidth), contentWidth)
                ? Scrollbar.THICKNESS : 0;

            if (element.ScrollbarGutterWidth == vertical && element.ScrollbarGutterHeight == horizontal)
            {
                return false;
            }

            element.ScrollbarGutterWidth = vertical;
            element.ScrollbarGutterHeight = horizontal;

            return true;
        }

        internal void MeasureScrollbars(VisualElement element, bool scrollable)
        {
            bool vertical = scrollable && element.MaxScrollY > 0;
            bool horizontal = scrollable && element.MaxScrollX > 0;

            float thickness = Scrollbar.THICKNESS;
            float width = element.ActualWidth - (vertical ? thickness : 0);
            float height = element.ActualHeight - (horizontal ? thickness : 0);

            foreach (VisualElement chrome in element.Chrome)
            {
                if (!(chrome is Scrollbar bar))
                {
                    continue;
                }

                if (bar.IsVertical ? !vertical : !horizontal)
                {
                    bar.Hide();
                }
                else if (bar.IsVertical)
                {
                    bar.Layout(element, element.ActualWidth - thickness, 0, Math.Max(0, height), thickness);
                }
                else
                {
                    bar.Layout(element, 0, element.ActualHeight - thickness, Math.Max(0, width), thickness);
                }

                Measure(bar, bar.Styles.Width.Value, bar.Styles.Height.Value, true, true);
            }
        }

        private void LayoutText(VisualElement element, float availableWidth, float availableHeight,
            out float width, out float height)
        {
            width = 0;
            height = 0;

            if (element is TextField field)
            {
                LayoutField(field, availableWidth, out width, out height);
                return;
            }

            if (_textMeasurer == null || string.IsNullOrEmpty(element.Text))
            {
                element.TextLines?.Clear();
                element.TextLayout?.Reset();
                return;
            }

            FontSpec fontSpec = FontSpec.From(element.StylesHandlers, FontScale, LinearText);
            TextOverflowStyleDescriptor overflow = element.StylesHandlers.TextOverflow.Descriptor;
            bool marquee = overflow.Value == TextOverflow.Marquee;
            TextWrap wrap = marquee ? TextWrap.NoWrap : element.StylesHandlers.TextWrap.Descriptor.Value;
            bool wraps = wrap != TextWrap.NoWrap;
            bool breakWord = wrap == TextWrap.BreakWord;
            bool ellipsis = overflow.Value == TextOverflow.Ellipsis || (marquee && ReducedMotion);
            int maxLines = marquee ? 1 : overflow.MaxLines;

            float limit = ellipsis ? availableHeight : 0;

            TextLayoutCache cache = element.EnsureTextLayout();

            if (cache.Matches(_textMeasurer, element.Text, fontSpec, wrap, ellipsis, maxLines, availableWidth, limit))
            {
                width = cache.Width;
                height = cache.Height;
                return;
            }

            List<string> lines = element.EnsureTextLines();

            width = BuildLines(element.Text, fontSpec, availableWidth, wraps, breakWord, ellipsis, lines,
                element.EnsureParagraphEnds());

            float lineHeight = _textMeasurer.GetLineHeight(fontSpec);

            if (Truncate(lines, fontSpec, availableWidth, lineHeight, limit, maxLines, ellipsis))
            {
                width = Widest(lines, fontSpec);
            }

            height = lineHeight * lines.Count;

            cache.Set(_textMeasurer, element.Text, fontSpec, wrap, ellipsis, maxLines, availableWidth, limit,
                width, height);
        }

        private void LayoutField(TextField field, float availableWidth, out float width, out float height)
        {
            List<string> lines = field.EnsureTextLines();

            if (_textMeasurer == null)
            {
                width = 0;
                height = 0;
                return;
            }

            string value = field.DisplayText;
            FontSpec fontSpec = FontSpec.From(field.StylesHandlers, FontScale, LinearText);

            bool breaks = field.Multiline;
            bool wraps = breaks
                && field.StylesHandlers.TextWrap.Descriptor.Value != TextWrap.NoWrap
                && availableWidth > 0;

            float[] offsets = EnsureCaretOffsets(field, value.Length + 1);
            int[] starts = EnsureLineStarts(field, value, wraps);
            float[] advances = EnsureAdvances(value.Length);

            _textMeasurer.MeasureCharacters(value, fontSpec, advances);

            offsets[0] = 0;
            starts[0] = 0;

            int line = 0;
            int lineStart = 0;
            int lastSpace = -1;
            float prefix = 0;

            width = 0;

            for (int i = 0; i < value.Length; i++)
            {
                if (breaks && value[i] == '\n')
                {
                    lines.Add(value.Substring(lineStart, i - lineStart));
                    width = Math.Max(width, offsets[i]);

                    line++;
                    starts[line] = i + 1;
                    lineStart = i + 1;
                    offsets[i + 1] = 0;
                    prefix = 0;
                    continue;
                }

                prefix += advances[i];
                offsets[i + 1] = prefix;

                bool blank = value[i] == ' ' || value[i] == '\t';

                if (wraps && !blank && prefix > availableWidth && lastSpace > lineStart)
                {
                    int next = lastSpace + 1;

                    lines.Add(value.Substring(lineStart, next - lineStart));
                    width = Math.Max(width, offsets[next]);

                    line++;
                    starts[line] = next;
                    lineStart = next;
                    offsets[next] = 0;
                    prefix = 0;
                    i = next - 1;
                    continue;
                }

                if (blank)
                {
                    lastSpace = i;
                }
            }

            lines.Add(value.Substring(lineStart));
            width = Math.Max(width, offsets[value.Length]);

            field.CaretOffsetCount = value.Length + 1;
            field.LineCount = line + 1;
            field.LineHeight = _textMeasurer.GetLineHeight(fontSpec);

            height = field.LineHeight * field.LineCount;

            if (!field.ShowsPlaceholder)
            {
                return;
            }

            _textMeasurer.MeasureText(field.Placeholder, fontSpec, out float placeholder, out _);
            width = Math.Max(width, placeholder);
        }

        private static int[] EnsureLineStarts(TextField field, string value, bool wraps)
        {
            int capacity = 1;

            if (field.Multiline)
            {
                foreach (char c in value)
                {
                    if (c == '\n' || (wraps && (c == ' ' || c == '\t')))
                    {
                        capacity++;
                    }
                }
            }

            return field.EnsureLineStarts(capacity);
        }

        private float[] _advances = new float[0];

        private float[] EnsureAdvances(int count)
        {
            if (_advances.Length < count)
            {
                _advances = new float[count];
            }

            return _advances;
        }

        private static float[] EnsureCaretOffsets(TextField field, int count)
        {
            if (field.CaretOffsets == null || field.CaretOffsets.Length < count)
            {
                field.CaretOffsets = new float[count];
            }

            return field.CaretOffsets;
        }

        private static void ClampFieldOffset(TextField field, float textWidth)
        {
            float contentWidth = field.ContentWidth;
            float caret = field.OffsetAt(field.DisplayCaret);
            float offset = field.ContentOffset;

            if (caret - offset > contentWidth)
            {
                offset = caret - contentWidth;
            }

            if (caret - offset < 0)
            {
                offset = caret;
            }

            float max = Math.Max(0, textWidth - contentWidth);

            field.ContentOffset = Math.Max(0, Math.Min(offset, max));

            ScrollCaretIntoView(field);
        }

        private static void ScrollCaretIntoView(TextField field)
        {
            if (!field.Multiline || !field.CaretMoved || field.LineHeight <= 0)
            {
                return;
            }

            field.CaretMoved = false;

            float top = field.LineAt(field.DisplayCaret) * field.LineHeight;
            float bottom = top + field.LineHeight;

            if (bottom - field.ScrollY > field.ContentHeight)
            {
                field.ScrollY = bottom - field.ContentHeight;
            }
            else if (top - field.ScrollY < 0)
            {
                field.ScrollY = top;
            }
        }

        private float BuildLines(string text, FontSpec fontSpec, float maxWidth, bool wrap, bool breakWord,
            bool ellipsis, List<string> lines, List<int> paragraphEnds)
        {
            float widest = 0;

            if (text.IndexOf('\n') < 0)
            {
                AppendLine(text, fontSpec, maxWidth, wrap, breakWord, ellipsis, lines, ref widest);
                paragraphEnds.Add(lines.Count - 1);

                return widest;
            }

            foreach (string hardLine in text.Split('\n'))
            {
                AppendLine(hardLine.TrimEnd('\r'), fontSpec, maxWidth, wrap, breakWord, ellipsis, lines,
                    ref widest);
                paragraphEnds.Add(lines.Count - 1);
            }

            return widest;
        }

        private void AppendLine(string line, FontSpec fontSpec, float maxWidth,
            bool wrap, bool breakWord, bool ellipsis, List<string> lines, ref float widest)
        {
            float[] advances = EnsureAdvances(line.Length);

            _textMeasurer.MeasureCharacters(line, fontSpec, advances);

            if (!wrap)
            {
                AddLine(lines, line, 0, line.Length, advances, fontSpec, maxWidth, ellipsis, ref widest);
                return;
            }

            int lineStart = 0;
            int lastSpace = -1;
            int index = 0;
            float prefix = 0;

            while (index <= line.Length)
            {
                bool atEnd = index == line.Length;

                if (!atEnd && line[index] != ' ' && line[index] != '\t')
                {
                    prefix += advances[index];
                    index++;

                    if (breakWord && prefix > maxWidth && lastSpace <= lineStart
                        && index - lineStart > 1)
                    {
                        AddLine(lines, line, lineStart, index - 1 - lineStart,
                            advances, fontSpec, maxWidth, ellipsis, ref widest);

                        lineStart = index - 1;
                        lastSpace = -1;
                        prefix = advances[lineStart];
                    }

                    continue;
                }

                if (prefix > maxWidth && lastSpace > lineStart)
                {
                    AddLine(lines, line, lineStart, TrimmedLength(line, lineStart, lastSpace),
                        advances, fontSpec, maxWidth, ellipsis, ref widest);

                    lineStart = lastSpace + 1;
                    lastSpace = -1;

                    if (breakWord)
                    {
                        index = lineStart;
                        prefix = 0;
                    }
                    else
                    {
                        prefix = Width(advances, lineStart, index);
                    }

                    continue;
                }

                if (atEnd)
                {
                    break;
                }

                lastSpace = index;
                prefix += advances[index];
                index++;
            }

            AddLine(lines, line, lineStart, line.Length - lineStart,
                advances, fontSpec, maxWidth, ellipsis, ref widest);
        }

        private static int TrimmedLength(string line, int start, int end)
        {
            while (end > start && char.IsWhiteSpace(line[end - 1]))
            {
                end--;
            }

            return end - start;
        }

        private static float Width(float[] advances, int start, int end)
        {
            float width = 0;

            for (int index = start; index < end; index++)
            {
                width += advances[index];
            }

            return width;
        }

        private void AddLine(List<string> lines, string source, int start, int length, float[] advances,
            FontSpec fontSpec, float maxWidth, bool ellipsis, ref float widest)
        {
            float width = Width(advances, start, start + length);
            string line;

            if (ellipsis && width > maxWidth)
            {
                line = Ellipsize(source, start, length, advances, fontSpec, maxWidth);

                _textMeasurer.MeasureText(line, fontSpec, out width, out _);
            }
            else if (start == 0 && length == source.Length)
            {
                line = source;
            }
            else
            {
                line = source.Substring(start, length);
            }

            lines.Add(line);

            if (width > widest)
            {
                widest = width;
            }
        }

        private bool Truncate(List<string> lines, FontSpec fontSpec, float maxWidth,
            float lineHeight, float limit, int maxLines, bool ellipsis)
        {
            if ((limit <= 0 && maxLines <= 0) || lineHeight <= 0 || lines.Count < 2)
            {
                return false;
            }

            float fits = limit > 0 ? limit / lineHeight : float.MaxValue;
            int keep = fits >= int.MaxValue ? int.MaxValue : (int)fits;

            if (maxLines > 0 && maxLines < keep)
            {
                keep = maxLines;
            }

            if (keep < 1)
            {
                keep = 1;
            }

            if (keep >= lines.Count)
            {
                return false;
            }

            lines.RemoveRange(keep, lines.Count - keep);

            if (!ellipsis)
            {
                return true;
            }

            string last = lines[keep - 1];
            float[] advances = EnsureAdvances(last.Length);

            _textMeasurer.MeasureCharacters(last, fontSpec, advances);

            lines[keep - 1] = Ellipsize(last, 0, last.Length, advances, fontSpec, maxWidth);

            return true;
        }

        private float Widest(List<string> lines, FontSpec fontSpec)
        {
            float widest = 0;

            for (int index = 0; index < lines.Count; index++)
            {
                _textMeasurer.MeasureText(lines[index], fontSpec, out float width, out _);

                if (width > widest)
                {
                    widest = width;
                }
            }

            return widest;
        }

        private string Ellipsize(string source, int start, int length, float[] advances,
            FontSpec fontSpec, float maxWidth)
        {
            _textMeasurer.MeasureText(ELLIPSIS, fontSpec, out float ellipsisWidth, out _);

            if (ellipsisWidth > maxWidth)
            {
                return ELLIPSIS;
            }

            int low = 0;
            int high = length;

            while (low < high)
            {
                int mid = (low + high + 1) / 2;

                if (Width(advances, start, start + mid) + ellipsisWidth <= maxWidth)
                {
                    low = mid;
                }
                else
                {
                    high = mid - 1;
                }
            }

            return source.Substring(start, low).TrimEnd() + ELLIPSIS;
        }

        private void MeasureChildren(VisualElement element, float contentWidth, float contentHeight,
            bool widthIsDefinite, bool heightIsDefinite)
        {
            if (element.Children.Count == 0)
            {
                return;
            }

            bool isRow = IsRow(element);

            bool crossIsDefinite = isRow ? heightIsDefinite : widthIsDefinite;
            bool mainIsDefinite = isRow ? widthIsDefinite : heightIsDefinite;

            foreach (VisualElement child in element.Children)
            {
                ResolveBorders(child);
                ResolveHorizontalSpacing(child, contentWidth);
                ResolveVerticalSpacing(child, contentHeight);
            }

            float pool = (isRow ? contentWidth : contentHeight) - TotalGap(element, isRow) - element.TextExtent;
            float totalWeight = 0;

            foreach (VisualElement child in element.Children)
            {
                SizeStyleDescriptor mainStyle = GetSizeStyleDescriptor(child, isRow
                    ? SizeStyleDescriptorType.Width
                    : SizeStyleDescriptorType.Height);

                if (IsFilling(mainStyle) && mainIsDefinite)
                {
                    totalWeight += mainStyle.Value;
                    pool -= isRow
                        ? child.HorizontalMargin + child.HorizontalBorderOutside
                        : child.VerticalMargin + child.VerticalBorderOutside;
                    continue;
                }

                MeasureChild(child, contentWidth, contentHeight, isRow, 0, false, crossIsDefinite, mainIsDefinite);
                pool -= isRow ? child.BoxWidth : child.BoxHeight;
            }

            if (totalWeight <= 0)
            {
                return;
            }

            pool = Math.Max(0, pool);

            foreach (VisualElement child in element.Children)
            {
                SizeStyleDescriptor mainStyle = GetSizeStyleDescriptor(child, isRow
                    ? SizeStyleDescriptorType.Width
                    : SizeStyleDescriptorType.Height);

                if (!IsFilling(mainStyle))
                {
                    continue;
                }

                float share = (pool / totalWeight) * mainStyle.Value;
                MeasureChild(child, contentWidth, contentHeight, isRow, share, true, crossIsDefinite);
            }
        }

        private void Stretch(VisualElement element, LayoutType type, bool widthIsDefinite, bool heightIsDefinite)
        {
            if (type != LayoutType.Row && type != LayoutType.Column)
            {
                return;
            }

            bool isRow = IsRow(element);

            if (isRow ? heightIsDefinite : widthIsDefinite)
            {
                return;
            }

            float contentWidth = element.ContentWidth;
            float contentHeight = element.ContentHeight;

            foreach (VisualElement child in element.Children)
            {
                SizeStyleDescriptor crossStyle = GetSizeStyleDescriptor(child, isRow
                    ? SizeStyleDescriptorType.Height
                    : SizeStyleDescriptorType.Width);

                if (!IsFilling(crossStyle))
                {
                    continue;
                }

                float margin = isRow
                    ? child.VerticalMargin + child.VerticalBorderOutside
                    : child.HorizontalMargin + child.HorizontalBorderOutside;

                float target = Math.Max(0, (isRow ? contentHeight : contentWidth) - margin)
                    * crossStyle.Value;

                if (Math.Abs((isRow ? child.Height : child.Width) - target) < 0.01f)
                {
                    continue;
                }

                if (isRow)
                {
                    Measure(child, child.Width, target, true, true);
                }
                else
                {
                    Measure(child, target, child.Height, true, true);
                }
            }
        }

        internal static float GapOf(VisualElement element, bool isRow, float fontScale)
        {
            if (element.StylesHandlers == null)
            {
                return 0;
            }

            GapStyleDescriptor gap = element.StylesHandlers.Gap.Descriptor;

            return isRow ? gap.ColumnAt(fontScale) : gap.RowAt(fontScale);
        }

        private float GapOf(VisualElement element, bool isRow) => GapOf(element, isRow, FontScale);

        private float TrackGap(VisualElement element, bool horizontal)
        {
            float[] tracks = horizontal ? element.GridColumns : element.GridRows;

            return tracks == null || tracks.Length < 2
                ? 0
                : GapOf(element, horizontal) * (tracks.Length - 1);
        }

        private float TotalGap(VisualElement element, bool isRow)
        {
            int count = element.Children.Count + (element.TextInFlow ? 1 : 0);

            return count < 2 ? 0 : GapOf(element, isRow) * (count - 1);
        }

        private void MeasureChild(VisualElement child, float contentWidth, float contentHeight, bool isRow,
            float mainShare, bool useMainShare, bool crossIsDefinite, bool mainIsDefinite = true)
        {
            SizeStyleDescriptor widthStyle = GetSizeStyleDescriptor(child, SizeStyleDescriptorType.Width);
            SizeStyleDescriptor heightStyle = GetSizeStyleDescriptor(child, SizeStyleDescriptorType.Height);

            ResolveAxis(widthStyle, contentWidth, child.HorizontalMargin + child.HorizontalBorderOutside,
                useMainShare && isRow, mainShare, isRow ? !mainIsDefinite : !crossIsDefinite,
                out float availableWidth, out bool widthIsDefinite);

            ResolveAxis(heightStyle, contentHeight, child.VerticalMargin + child.VerticalBorderOutside,
                useMainShare && !isRow, mainShare, isRow ? !crossIsDefinite : !mainIsDefinite,
                out float availableHeight, out bool heightIsDefinite);

            Measure(child, availableWidth, availableHeight, widthIsDefinite, heightIsDefinite);
        }

        private void ResolveAxis(SizeStyleDescriptor style, float contentAvailable, float margin, bool useShare, float share,
            out float available, out bool isDefinite)
            => ResolveAxis(style, contentAvailable, margin, useShare, share, false, out available, out isDefinite);

        private void ResolveAxis(SizeStyleDescriptor style, float contentAvailable, float margin, bool useShare, float share,
            bool fillAsContent, out float available, out bool isDefinite)
        {
            if (useShare)
            {
                available = share;
                isDefinite = true;
                return;
            }

            if (fillAsContent && IsFilling(style))
            {
                available = Math.Max(0, contentAvailable - margin);
                isDefinite = false;
                return;
            }

            switch (style.Unit)
            {
                case SizeUnit.Pixels:
                    available = style.Length(FontScale);
                    isDefinite = true;
                    return;

                case SizeUnit.Percents:
                    available = style.Of(contentAvailable);
                    isDefinite = true;
                    return;

                case SizeUnit.Content:
                    available = Math.Max(0, contentAvailable - margin);
                    isDefinite = false;
                    return;

                default:
                    available = Math.Max(0, contentAvailable - margin) * style.Value;
                    isDefinite = true;
                    return;
            }
        }

        private void MeasureGrid(VisualElement element, float contentWidth, float contentHeight)
        {
            if (element.Children.Count == 0)
            {
                return;
            }

            foreach (VisualElement child in element.Children)
            {
                ResolveBorders(child);
                ResolveHorizontalSpacing(child, contentWidth);
                ResolveVerticalSpacing(child, contentHeight);
            }

            List<SizeStyleDescriptor> columnTemplate = element.StylesHandlers.RowTemplate.Descriptor.Value;
            List<SizeStyleDescriptor> rowTemplate = element.StylesHandlers.ColumnTemplate.Descriptor.Value;

            float columnGap = GapOf(element, true);
            float rowGap = GapOf(element, false);

            int columnCount = element.StylesHandlers.RowTemplate.Descriptor.AutoFill
                ? AutoFillCount(columnTemplate, contentWidth, columnGap)
                : columnTemplate.Count > 0 ? columnTemplate.Count
                : element.StylesHandlers.AreaTemplate.Descriptor.ColumnCount > 0
                    ? element.StylesHandlers.AreaTemplate.Descriptor.ColumnCount
                    : 1;

            int rowCount = PlaceCells(element, columnCount);

            float[] columns = element.EnsureGridColumns(columnCount);
            float[] rows = element.EnsureGridRows(rowCount);

            ResolveColumnTracks(element, columnTemplate, columns,
                contentWidth - columnGap * (columnCount - 1));

            ResolveRowTracks(element, rowTemplate, columns, rows,
                contentHeight - rowGap * (rowCount - 1));

            foreach (VisualElement child in element.Children)
            {
                MeasureCell(child,
                    Extent(columns, child.GridColumn, child.GridColumnSpan, columnGap),
                    Extent(rows, child.GridRow, child.GridRowSpan, rowGap),
                    true, true);
            }
        }

        internal static float Extent(float[] tracks, int start, int span, float gap)
        {
            float extent = 0;
            int covered = 0;

            for (int i = start; i < start + span && i < tracks.Length; i++)
            {
                extent += tracks[i];
                covered++;
            }

            return covered < 2 ? extent : extent + gap * (covered - 1);
        }

        private static int PlaceCells(VisualElement element, int columnCount)
        {
            AreaTemplateStyleDescriptor areas = element.StylesHandlers.AreaTemplate.Descriptor;

            var taken = new List<bool[]>();
            int rowCount = areas.RowCount;

            foreach (VisualElement child in element.Children)
            {
                if (AreaOf(areas, child, out int areaRow, out int areaColumn,
                    out int areaRowSpan, out int areaColumnSpan))
                {
                    child.GridColumnSpan = Clamp(areaColumnSpan, columnCount);
                    child.GridRowSpan = Math.Max(1, areaRowSpan);

                    continue;
                }

                child.GridColumnSpan = Clamp(child.StylesHandlers.ColumnSpan.Descriptor.Value, columnCount);
                child.GridRowSpan = Math.Max(1, child.StylesHandlers.RowSpan.Descriptor.Value);
            }

            foreach (VisualElement child in element.Children)
            {
                GridIndexStyleDescriptor columnStyle = child.StylesHandlers.ColumnIndex.Descriptor;
                GridIndexStyleDescriptor rowStyle = child.StylesHandlers.RowIndex.Descriptor;

                bool named = AreaOf(areas, child, out int areaRow, out int areaColumn,
                    out int areaRowSpan, out int areaColumnSpan);

                if (!named && columnStyle.IsAuto && rowStyle.IsAuto)
                {
                    continue;
                }

                int column = named
                    ? Math.Min(areaColumn, columnCount - 1)
                    : columnStyle.IsAuto ? 0 : Math.Min(columnStyle.Value, columnCount - 1);

                int row = named
                    ? areaRow
                    : rowStyle.IsAuto ? 0 : rowStyle.Value;

                if (!named && columnStyle.IsAuto)
                {
                    column = FirstFreeColumn(taken, row, columnCount, child.GridColumnSpan);
                }

                Occupy(taken, column, row, child.GridColumnSpan, child.GridRowSpan, columnCount);

                child.GridColumn = column;
                child.GridRow = row;

                rowCount = Math.Max(rowCount, row + child.GridRowSpan);
            }

            int cursor = 0;

            foreach (VisualElement child in element.Children)
            {
                if (!child.StylesHandlers.ColumnIndex.Descriptor.IsAuto
                    || !child.StylesHandlers.RowIndex.Descriptor.IsAuto
                    || AreaOf(areas, child, out _, out _, out _, out _))
                {
                    continue;
                }

                while (!Fits(taken, cursor % columnCount, cursor / columnCount, child.GridColumnSpan, columnCount))
                {
                    cursor++;
                }

                int column = cursor % columnCount;
                int row = cursor / columnCount;

                Occupy(taken, column, row, child.GridColumnSpan, child.GridRowSpan, columnCount);

                child.GridColumn = column;
                child.GridRow = row;

                rowCount = Math.Max(rowCount, row + child.GridRowSpan);
                cursor += child.GridColumnSpan;
            }

            return Math.Max(1, rowCount);
        }

        private static int Clamp(int span, int columnCount)
            => Math.Min(Math.Max(1, span), columnCount);

        private static bool AreaOf(AreaTemplateStyleDescriptor areas, VisualElement child,
            out int row, out int column, out int rowSpan, out int columnSpan)
        {
            row = 0;
            column = 0;
            rowSpan = 0;
            columnSpan = 0;

            GridAreaStyleDescriptor area = child.StylesHandlers.GridArea.Descriptor;

            return areas.IsDeclared
                && area.IsDeclared
                && areas.TryFind(area.Value, out row, out column, out rowSpan, out columnSpan);
        }

        private static bool[] RowOf(List<bool[]> taken, int row, int columnCount)
        {
            while (taken.Count <= row)
            {
                taken.Add(new bool[columnCount]);
            }

            return taken[row];
        }

        private static bool Fits(List<bool[]> taken, int column, int row, int span, int columnCount)
        {
            if (column + span > columnCount)
            {
                return false;
            }

            bool[] cells = RowOf(taken, row, columnCount);

            for (int i = column; i < column + span; i++)
            {
                if (cells[i])
                {
                    return false;
                }
            }

            return true;
        }

        private static int FirstFreeColumn(List<bool[]> taken, int row, int columnCount, int span)
        {
            for (int column = 0; column + span <= columnCount; column++)
            {
                if (Fits(taken, column, row, span, columnCount))
                {
                    return column;
                }
            }

            return 0;
        }

        private static void Occupy(List<bool[]> taken, int column, int row, int columnSpan, int rowSpan,
            int columnCount)
        {
            for (int r = row; r < row + rowSpan; r++)
            {
                bool[] cells = RowOf(taken, r, columnCount);

                for (int c = column; c < column + columnSpan && c < columnCount; c++)
                {
                    cells[c] = true;
                }
            }
        }

        private void ResolveColumnTracks(VisualElement element, List<SizeStyleDescriptor> template, float[] columns, float available)
        {
            float pool = available;
            float totalWeight = 0;

            for (int i = 0; i < columns.Length; i++)
            {
                SizeStyleDescriptor style = TrackStyle(template, i, _fillTrack);

                if (style.TrackMin != null)
                {
                    float extent = MeasureColumnExtent(element, columns.Length, i, available);
                    float low = TrackBound(style.TrackMin, available, extent);

                    if (style.Unit == SizeUnit.Weight || style.Unit == SizeUnit.Unset)
                    {
                        columns[i] = low;
                        pool -= low;
                        totalWeight += style.Value;

                        continue;
                    }

                    columns[i] = Math.Max(low, Math.Min(extent, TrackBound(style, available, extent)));
                    pool -= columns[i];

                    continue;
                }

                switch (style.Unit)
                {
                    case SizeUnit.Pixels:
                        columns[i] = style.Value;
                        break;

                    case SizeUnit.Percents:
                        columns[i] = style.Of(available);
                        break;

                    case SizeUnit.Content:
                        columns[i] = MeasureColumnExtent(element, columns.Length, i, available);
                        break;

                    default:
                        columns[i] = 0;
                        totalWeight += style.Value;
                        continue;
                }

                pool -= columns[i];
            }

            pool -= GrowColumnsForSpans(element, template, columns, available);

            ShareRemainder(template, columns, _fillTrack, pool, totalWeight);
        }

        private void ResolveRowTracks(VisualElement element, List<SizeStyleDescriptor> template, float[] columns, float[] rows, float available)
        {
            float pool = available;
            float totalWeight = 0;

            for (int i = 0; i < rows.Length; i++)
            {
                SizeStyleDescriptor style = TrackStyle(template, i, _contentTrack);

                if (style.TrackMin != null)
                {
                    float extent = MeasureRowExtent(element, columns, i, available);
                    float low = TrackBound(style.TrackMin, available, extent);

                    if (style.Unit == SizeUnit.Weight || style.Unit == SizeUnit.Unset)
                    {
                        rows[i] = low;
                        pool -= low;
                        totalWeight += style.Value;

                        continue;
                    }

                    rows[i] = Math.Max(low, Math.Min(extent, TrackBound(style, available, extent)));
                    pool -= rows[i];

                    continue;
                }

                switch (style.Unit)
                {
                    case SizeUnit.Pixels:
                        rows[i] = style.Value;
                        break;

                    case SizeUnit.Percents:
                        rows[i] = style.Of(available);
                        break;

                    case SizeUnit.Content:
                        rows[i] = MeasureRowExtent(element, columns, i, available);
                        break;

                    default:
                        rows[i] = 0;
                        totalWeight += style.Value;
                        continue;
                }

                pool -= rows[i];
            }

            pool -= GrowRowsForSpans(element, template, columns, rows, available);

            ShareRemainder(template, rows, _contentTrack, pool, totalWeight);
        }

        private void ShareRemainder(List<SizeStyleDescriptor> template, float[] tracks, SizeStyleDescriptor fallback,
            float pool, float totalWeight)
        {
            if (totalWeight <= 0)
            {
                return;
            }

            pool = Math.Max(0, pool);

            for (int i = 0; i < tracks.Length; i++)
            {
                SizeStyleDescriptor style = TrackStyle(template, i, fallback);

                if (style.Unit == SizeUnit.Weight || style.Unit == SizeUnit.Unset)
                {
                    tracks[i] += (pool / totalWeight) * style.Value;
                }
            }
        }

        private float GrowColumnsForSpans(VisualElement element, List<SizeStyleDescriptor> template,
            float[] columns, float available)
        {
            float gap = GapOf(element, true);
            float added = 0;

            for (int span = 2; span <= columns.Length; span++)
            {
                foreach (VisualElement child in element.Children)
                {
                    if (child.GridColumnSpan != span)
                    {
                        continue;
                    }

                    MeasureCell(child, available, available, false, false);

                    added += Distribute(template, columns, _fillTrack, child.GridColumn, span,
                        child.BoxWidth, gap);
                }
            }

            return added;
        }

        private float GrowRowsForSpans(VisualElement element, List<SizeStyleDescriptor> template,
            float[] columns, float[] rows, float available)
        {
            float columnGap = GapOf(element, true);
            float gap = GapOf(element, false);
            float added = 0;

            for (int span = 2; span <= rows.Length; span++)
            {
                foreach (VisualElement child in element.Children)
                {
                    if (child.GridRowSpan != span)
                    {
                        continue;
                    }

                    MeasureCell(child, Extent(columns, child.GridColumn, child.GridColumnSpan, columnGap),
                        available, true, false);

                    added += Distribute(template, rows, _contentTrack, child.GridRow, span,
                        child.BoxHeight, gap);
                }
            }

            return added;
        }

        private static float Distribute(List<SizeStyleDescriptor> template, float[] tracks,
            SizeStyleDescriptor fallback, int start, int span, float wanted, float gap)
        {
            int last = Math.Min(start + span, tracks.Length);
            int intrinsic = 0;

            for (int index = start; index < last; index++)
            {
                if (TrackStyle(template, index, fallback).Unit == SizeUnit.Content)
                {
                    intrinsic++;
                }
            }

            if (intrinsic == 0)
            {
                return 0;
            }

            float excess = wanted - Extent(tracks, start, span, gap);

            if (excess <= 0)
            {
                return 0;
            }

            float share = excess / intrinsic;

            for (int index = start; index < last; index++)
            {
                if (TrackStyle(template, index, fallback).Unit == SizeUnit.Content)
                {
                    tracks[index] += share;
                }
            }

            return excess;
        }

        private float MeasureColumnExtent(VisualElement element, int columnCount, int column, float available)
        {
            float extent = 0;

            foreach (VisualElement child in element.Children)
            {
                if (child.GridColumn != column || child.GridColumnSpan > 1)
                {
                    continue;
                }

                MeasureCell(child, available, available, false, false);

                if (child.BoxWidth > extent)
                {
                    extent = child.BoxWidth;
                }
            }

            return extent;
        }

        private float MeasureRowExtent(VisualElement element, float[] columns, int row, float available)
        {
            float extent = 0;

            foreach (VisualElement child in element.Children)
            {
                if (child.GridRow != row || child.GridRowSpan > 1)
                {
                    continue;
                }

                MeasureCell(child, Extent(columns, child.GridColumn, child.GridColumnSpan,
                    GapOf(element, true)), available, true, false);

                if (child.BoxHeight > extent)
                {
                    extent = child.BoxHeight;
                }
            }

            return extent;
        }

        private void MeasureCell(VisualElement child, float cellWidth, float cellHeight,
            bool widthCellIsDefinite, bool heightCellIsDefinite)
        {
            ResolveCellAxis(child.StylesHandlers.Width.Descriptor, cellWidth,
                child.HorizontalMargin + child.HorizontalBorderOutside,
                widthCellIsDefinite, out float availableWidth, out bool widthIsDefinite);

            ResolveCellAxis(child.StylesHandlers.Height.Descriptor, cellHeight,
                child.VerticalMargin + child.VerticalBorderOutside,
                heightCellIsDefinite, out float availableHeight, out bool heightIsDefinite);

            Measure(child, availableWidth, availableHeight, widthIsDefinite, heightIsDefinite);
        }

        private void ResolveCellAxis(SizeStyleDescriptor style, float cell, float margin, bool cellIsDefinite,
            out float available, out bool isDefinite)
        {
            if (!cellIsDefinite && style.Unit != SizeUnit.Pixels)
            {
                available = Math.Max(0, cell - margin);
                isDefinite = false;
                return;
            }

            ResolveAxis(style, cell, margin, false, 0, out available, out isDefinite);
        }

        private static SizeStyleDescriptor TrackStyle(List<SizeStyleDescriptor> template, int index, SizeStyleDescriptor fallback)
            => template.Count > 0 ? template[index % template.Count] : fallback;

        private static float TrackBound(SizeStyleDescriptor bound, float available, float extent)
        {
            switch (bound.Unit)
            {
                case SizeUnit.Pixels:
                    return bound.Value;

                case SizeUnit.Percents:
                    return bound.Of(available);

                default:
                    return extent;
            }
        }

        private static int AutoFillCount(List<SizeStyleDescriptor> group, float available, float gap)
        {
            int count = 0;
            float used = 0;

            while (count < SizeTemplateStyleParser.MAX_TRACKS)
            {
                SizeStyleDescriptor track = group[count % group.Count];
                float floor = TrackBound(track.TrackMin ?? track, available, 0);
                float taken = used + floor + (count > 0 ? gap : 0);

                if (taken > available)
                {
                    break;
                }

                used = taken;
                count++;
            }

            return Math.Max(1, count);
        }

        private static float Sum(float[] values)
        {
            float total = 0;

            if (values == null)
            {
                return total;
            }

            foreach (float value in values)
            {
                total += value;
            }

            return total;
        }

        private float AggregateWidth(VisualElement element, LayoutType type)
        {
            if (type == LayoutType.Grid)
            {
                return Sum(element.GridColumns) + TrackGap(element, true);
            }

            if (type == LayoutType.Fixed)
            {
                return 0;
            }

            if (type == LayoutType.Absolute || type == LayoutType.Dock)
            {
                return PlacedExtentWidth(element);
            }

            float total = 0;
            bool isRow = IsRow(element);

            foreach (VisualElement child in element.Children)
            {
                if (isRow)
                {
                    total += child.BoxWidth;
                }
                else if (child.BoxWidth > total)
                {
                    total = child.BoxWidth;
                }
            }

            return isRow ? total + element.TextExtent + TotalGap(element, true) : total;
        }

        private float AggregateHeight(VisualElement element, LayoutType type)
        {
            if (type == LayoutType.Grid)
            {
                return Sum(element.GridRows) + TrackGap(element, false);
            }

            if (type == LayoutType.Fixed)
            {
                return 0;
            }

            if (type == LayoutType.Absolute || type == LayoutType.Dock)
            {
                return PlacedExtentHeight(element);
            }

            float total = 0;
            bool isRow = IsRow(element);

            foreach (VisualElement child in element.Children)
            {
                if (!isRow)
                {
                    total += child.BoxHeight;
                }
                else if (child.BoxHeight > total)
                {
                    total = child.BoxHeight;
                }
            }

            return isRow ? total : total + element.TextExtent + TotalGap(element, false);
        }

        private void MeasureAnchored(VisualElement element, float contentWidth, float contentHeight)
        {
            if (element.Children.Count == 0)
            {
                return;
            }

            foreach (VisualElement child in element.Children)
            {
                ResolveBorders(child);
                ResolveHorizontalSpacing(child, contentWidth);
                ResolveVerticalSpacing(child, contentHeight);
            }

            foreach (VisualElement child in element.Children)
            {
                MeasureAnchoredChild(child, contentWidth, contentHeight);
            }
        }

        private void MeasureChrome(VisualElement element)
        {
            foreach (VisualElement chrome in element.Chrome)
            {
                if (chrome is Scrollbar || chrome.StylesHandlers == null)
                {
                    continue;
                }

                ResolveBorders(chrome);
                ResolveHorizontalSpacing(chrome, element.ActualWidth);
                ResolveVerticalSpacing(chrome, element.ActualHeight);

                MeasureAnchoredChild(chrome, element.ActualWidth, element.ActualHeight);
            }
        }

        private void MeasureAnchoredChild(VisualElement child, float contentWidth, float contentHeight)
        {
            ResolveAnchor(AnimatedOffset(child, StyleIdentifier.LEFT, child.StylesHandlers.Left.Descriptor),
                contentWidth, out float left, out bool hasLeft);

            ResolveAnchor(AnimatedOffset(child, StyleIdentifier.RIGHT, child.StylesHandlers.Right.Descriptor),
                contentWidth, out float right, out bool hasRight);

            ResolveAnchor(AnimatedOffset(child, StyleIdentifier.TOP, child.StylesHandlers.Top.Descriptor),
                contentHeight, out float top, out bool hasTop);

            ResolveAnchor(AnimatedOffset(child, StyleIdentifier.BOTTOM, child.StylesHandlers.Bottom.Descriptor),
                contentHeight, out float bottom, out bool hasBottom);

            float horizontalSpacing = child.HorizontalMargin + child.HorizontalBorderOutside;
            float verticalSpacing = child.VerticalMargin + child.VerticalBorderOutside;

            ResolveAnchoredAxis(GetSizeStyleDescriptor(child, SizeStyleDescriptorType.Width),
                contentWidth, horizontalSpacing, left, right,
                out float availableWidth, out bool widthIsDefinite);

            ResolveAnchoredAxis(GetSizeStyleDescriptor(child, SizeStyleDescriptorType.Height),
                contentHeight, verticalSpacing, top, bottom,
                out float availableHeight, out bool heightIsDefinite);

            Measure(child, availableWidth, availableHeight, widthIsDefinite, heightIsDefinite);

            child.LayoutOffsetX = AnchoredOffset(left, right, hasLeft, hasRight, contentWidth, child.BoxWidth);
            child.LayoutOffsetY = AnchoredOffset(top, bottom, hasTop, hasBottom, contentHeight, child.BoxHeight);
        }

        private void ResolveAnchor(OffsetStyleDescriptor style, float contentAvailable, out float value, out bool isSet)
        {
            if (style == null || style.Unit == SizeUnit.Unset)
            {
                value = 0;
                isSet = false;
                return;
            }

            value = style.Unit == SizeUnit.Percents
                ? style.Of(contentAvailable)
                : style.Length(FontScale);

            isSet = true;
        }

        private void ResolveAnchoredAxis(SizeStyleDescriptor style, float contentAvailable, float spacing,
            float from, float to, out float available, out bool isDefinite)
        {
            switch (style.Unit)
            {
                case SizeUnit.Pixels:
                    available = style.Length(FontScale);
                    isDefinite = true;
                    return;

                case SizeUnit.Percents:
                    available = style.Of(contentAvailable);
                    isDefinite = true;
                    return;

                case SizeUnit.Content:
                    available = Math.Max(0, contentAvailable - from - to - spacing);
                    isDefinite = false;
                    return;

                default:
                    available = Math.Max(0, contentAvailable - from - to - spacing);
                    isDefinite = true;
                    return;
            }
        }

        private float AnchoredOffset(float from, float to, bool hasFrom, bool hasTo, float contentAvailable, float boxSize)
        {
            if (hasFrom)
            {
                return from;
            }

            if (hasTo)
            {
                return contentAvailable - to - boxSize;
            }

            return 0;
        }

        private void MeasureDock(VisualElement element, float contentWidth, float contentHeight)
        {
            if (element.Children.Count == 0)
            {
                return;
            }

            foreach (VisualElement child in element.Children)
            {
                ResolveBorders(child);
                ResolveHorizontalSpacing(child, contentWidth);
                ResolveVerticalSpacing(child, contentHeight);
            }

            float left = 0;
            float top = 0;
            float right = contentWidth;
            float bottom = contentHeight;

            foreach (VisualElement child in element.Children)
            {
                float bandWidth = Math.Max(0, right - left);
                float bandHeight = Math.Max(0, bottom - top);

                ResolveDockAxis(GetSizeStyleDescriptor(child, SizeStyleDescriptorType.Width),
                    contentWidth, bandWidth, child.HorizontalMargin + child.HorizontalBorderOutside,
                    out float availableWidth, out bool widthIsDefinite);

                ResolveDockAxis(GetSizeStyleDescriptor(child, SizeStyleDescriptorType.Height),
                    contentHeight, bandHeight, child.VerticalMargin + child.VerticalBorderOutside,
                    out float availableHeight, out bool heightIsDefinite);

                Measure(child, availableWidth, availableHeight, widthIsDefinite, heightIsDefinite);

                switch (child.StylesHandlers.Dock.Descriptor.Side)
                {
                    case DockSide.Left:
                        child.LayoutOffsetX = left;
                        child.LayoutOffsetY = top;
                        left += child.BoxWidth;
                        break;

                    case DockSide.Right:
                        right -= child.BoxWidth;
                        child.LayoutOffsetX = right;
                        child.LayoutOffsetY = top;
                        break;

                    case DockSide.Top:
                        child.LayoutOffsetX = left;
                        child.LayoutOffsetY = top;
                        top += child.BoxHeight;
                        break;

                    case DockSide.Bottom:
                        bottom -= child.BoxHeight;
                        child.LayoutOffsetX = left;
                        child.LayoutOffsetY = bottom;
                        break;

                    default:
                        child.LayoutOffsetX = left;
                        child.LayoutOffsetY = top;
                        left = right;
                        top = bottom;
                        break;
                }
            }
        }

        private void ResolveDockAxis(SizeStyleDescriptor style, float contentAvailable, float band, float spacing,
            out float available, out bool isDefinite)
        {
            switch (style.Unit)
            {
                case SizeUnit.Pixels:
                    available = style.Length(FontScale);
                    isDefinite = true;
                    return;

                case SizeUnit.Percents:
                    available = style.Of(contentAvailable);
                    isDefinite = true;
                    return;

                case SizeUnit.Content:
                    available = Math.Max(0, band - spacing);
                    isDefinite = false;
                    return;

                default:
                    available = Math.Max(0, band - spacing);
                    isDefinite = true;
                    return;
            }
        }

        private float PlacedExtentWidth(VisualElement element)
        {
            float total = 0;

            foreach (VisualElement child in element.Children)
            {
                float edge = child.LayoutOffsetX + child.BoxWidth;

                if (edge > total)
                {
                    total = edge;
                }
            }

            return total;
        }

        private float PlacedExtentHeight(VisualElement element)
        {
            float total = 0;

            foreach (VisualElement child in element.Children)
            {
                float edge = child.LayoutOffsetY + child.BoxHeight;

                if (edge > total)
                {
                    total = edge;
                }
            }

            return total;
        }

        internal static LayoutType LayoutTypeOf(VisualElement element)
        {
            LayoutStyleDescriptor layoutStyle = element.StylesHandlers.Layout.Descriptor;
            return layoutStyle != null ? layoutStyle.Type : LayoutType.Column;
        }

        private static bool IsRow(VisualElement element)
            => LayoutTypeOf(element) == LayoutType.Row;

        private static bool IsGrid(VisualElement element)
            => LayoutTypeOf(element) == LayoutType.Grid;

        private static bool IsFilling(SizeStyleDescriptor style)
            => style.Unit == SizeUnit.Weight || style.Unit == SizeUnit.Unset;

        private static SizeStyleDescriptor Animated(VisualElement element, string identifier,
            SizeStyleDescriptor style)
            => element.AnimatedSize(identifier) ?? style;

        private static OffsetStyleDescriptor AnimatedOffset(VisualElement element, string identifier,
            OffsetStyleDescriptor style)
        {
            if (!element.HasAnimations)
            {
                return style;
            }

            return element.AnimatedSize(identifier) as OffsetStyleDescriptor ?? style;
        }

        private SizeStyleDescriptor GetSizeStyleDescriptor(VisualElement element, SizeStyleDescriptorType sizeType)
        {
            // Direct size style has priority
            SizeStyleDescriptor sizeStyle = (sizeType == SizeStyleDescriptorType.Width)
                ? element.StylesHandlers.Width.Descriptor
                : element.StylesHandlers.Height.Descriptor;

            if (element.HasAnimations)
            {
                sizeStyle = Animated(element, sizeType == SizeStyleDescriptorType.Width
                    ? StyleIdentifier.WIDTH
                    : StyleIdentifier.HEIGHT, sizeStyle);
            }

            // Get the templated size if any
            if (sizeStyle.Unit == SizeUnit.Unset && element.Parent != null)
            {
                LayoutStyleDescriptor layoutStyle = element.Parent.StylesHandlers.Layout.Descriptor;
                SizeTemplateStyleDescriptor sizeTemplateStyle = (sizeType == SizeStyleDescriptorType.Width)
                    ? element.Parent.StylesHandlers.RowTemplate.Descriptor
                    : element.Parent.StylesHandlers.ColumnTemplate.Descriptor;

                if (sizeTemplateStyle.Value.Count > 0
                    && ((layoutStyle.Type == LayoutType.Column && sizeType == SizeStyleDescriptorType.Height)
                    || (layoutStyle.Type == LayoutType.Row && sizeType == SizeStyleDescriptorType.Width)))
                {
                    int index = element.ChildIndex % sizeTemplateStyle.Value.Count;
                    sizeStyle = sizeTemplateStyle.Value[index];
                }
            }

            return sizeStyle;
        }

        private void ResolveBorders(VisualElement element)
        {
            BorderStyleDescriptor border = element.StylesHandlers.Border.Descriptor;

            if (border == null)
            {
                element.BorderInsideTop = 0;
                element.BorderInsideRight = 0;
                element.BorderInsideBottom = 0;
                element.BorderInsideLeft = 0;

                element.BorderOutsideTop = 0;
                element.BorderOutsideRight = 0;
                element.BorderOutsideBottom = 0;
                element.BorderOutsideLeft = 0;

                return;
            }

            element.BorderInsideTop = Inside(border, border.Top);
            element.BorderInsideRight = Inside(border, border.Right);
            element.BorderInsideBottom = Inside(border, border.Bottom);
            element.BorderInsideLeft = Inside(border, border.Left);

            element.BorderOutsideTop = Outside(border, border.Top);
            element.BorderOutsideRight = Outside(border, border.Right);
            element.BorderOutsideBottom = Outside(border, border.Bottom);
            element.BorderOutsideLeft = Outside(border, border.Left);
        }

        private static float Inside(BorderStyleDescriptor border, float thickness)
        {
            if (thickness <= 0)
            {
                return 0;
            }

            switch (border.Type)
            {
                case BorderType.Inner:
                    return thickness;

                case BorderType.Outer:
                    return 0;

                default:
                    return thickness / 2;
            }
        }

        private static float Outside(BorderStyleDescriptor border, float thickness)
        {
            if (thickness <= 0)
            {
                return 0;
            }

            switch (border.Type)
            {
                case BorderType.Inner:
                    return 0;

                case BorderType.Outer:
                    return thickness;

                default:
                    return thickness / 2;
            }
        }

        private void ResolveHorizontalSpacing(VisualElement element, float contentWidth)
        {
            MarginStyleDescriptor marginStyle = element.StylesHandlers.Margin.Descriptor;
            element.MarginLeft = ResolveSpace(marginStyle.Left, contentWidth);
            element.MarginRight = ResolveSpace(marginStyle.Right, contentWidth);

            MarginStyleDescriptor paddingStyle = element.StylesHandlers.Padding.Descriptor;
            element.PaddingLeft = ResolveSpace(paddingStyle.Left, contentWidth);
            element.PaddingRight = ResolveSpace(paddingStyle.Right, contentWidth);
        }

        private void ResolveVerticalSpacing(VisualElement element, float contentHeight)
        {
            MarginStyleDescriptor marginStyle = element.StylesHandlers.Margin.Descriptor;
            element.MarginTop = ResolveSpace(marginStyle.Top, contentHeight);
            element.MarginBottom = ResolveSpace(marginStyle.Bottom, contentHeight);

            MarginStyleDescriptor paddingStyle = element.StylesHandlers.Padding.Descriptor;
            element.PaddingTop = ResolveSpace(paddingStyle.Top, contentHeight);
            element.PaddingBottom = ResolveSpace(paddingStyle.Bottom, contentHeight);
        }

        private float ResolveSpace(SizeStyleDescriptor style, float contentAvailable)
        {
            switch (style.Unit)
            {
                case SizeUnit.Pixels:
                    return style.Length(FontScale);

                case SizeUnit.Percents:
                    return style.Of(contentAvailable);

                default:
                    return 0;
            }
        }
    }
}
