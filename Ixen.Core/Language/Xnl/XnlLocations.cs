using Ixen.Core.Visual.Classes;
using System;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Ixen.Core.Language.Xnl
{
    internal static class XnlLocations
    {
        private const char KEYFRAMES_MARKER = '@';

        internal static XnlLocation At(string content, int position)
        {
            if (content == null || position < 0 || position > content.Length)
            {
                return XnlLocation.None;
            }

            List<XnlToken> tokens = new XnlSource(content).Tokenize();
            XnlLocation location = Classify(content, position, tokens);

            return location.Kind == XnlLocationKind.None && position > 0
                ? Classify(content, position - 1, tokens)
                : location;
        }

        private static XnlLocation Classify(string content, int position, List<XnlToken> tokens)
        {
            int index = IndexAt(tokens, position);

            if (index < 0)
            {
                return XnlLocation.None;
            }

            XnlToken at = tokens[index];

            switch (at.Type)
            {
                case XnlTokenType.ElementName:
                    return new XnlLocation(XnlLocationKind.ElementName, at.Content, null, at.Index, at.Length, null);

                case XnlTokenType.ElementTypeName:
                    return new XnlLocation(XnlLocationKind.ElementType, at.Content, null, at.Index, at.Length, null);

                case XnlTokenType.PropertyName:
                    string typeName = XnlCompletions.Locate(content, at.Index + at.Length).TypeName;

                    return new XnlLocation(XnlLocationKind.PropertyName, at.Content, typeName, at.Index, at.Length, null);

                case XnlTokenType.PropertyValue:
                    return InValue(content, position, tokens, index);

                case XnlTokenType.CodeRegionBegin:
                case XnlTokenType.CodeStatement:
                    return InHeader(content, position);

                default:
                    return XnlLocation.None;
            }
        }

        internal static int DeclarationOf(string content, string name, int before)
        {
            var declaration = new Regex(@"@[^\r\n]*?[\w>\]\?]\s+(" + Regex.Escape(name) + @")\s*(\bin\b|=|;)");
            int found = -1;

            foreach (Match match in declaration.Matches(content))
            {
                if (match.Groups[1].Index >= before)
                {
                    break;
                }

                found = match.Groups[1].Index;
            }

            return found;
        }

        internal static IReadOnlyList<StyleClass> Rules(ClassesSet classes, XnlLocation location)
        {
            var rules = new List<StyleClass>();

            if (classes?.Classes == null || !TargetOf(location.Kind, out StyleClassTarget target))
            {
                return rules;
            }

            foreach (StyleClass style in classes.Classes)
            {
                if (style.Target == target && string.Equals(Bare(style.Name), location.Name, StringComparison.Ordinal))
                {
                    rules.Add(style);
                }
            }

            return rules;
        }

        internal static IReadOnlyList<string> ClassNames(ClassesSet classes)
        {
            var names = new List<string>();
            var seen = new HashSet<string>(StringComparer.Ordinal);

            if (classes?.Classes == null)
            {
                return names;
            }

            foreach (StyleClass style in classes.Classes)
            {
                string name = Bare(style.Name);

                if (style.Target == StyleClassTarget.ClassName && !string.IsNullOrEmpty(name)
                    && name[0] != KEYFRAMES_MARKER && seen.Add(name))
                {
                    names.Add(name);
                }
            }

            return names;
        }

        private static XnlLocation InValue(string content, int position, List<XnlToken> tokens, int index)
        {
            int start = position;

            while (start > 0 && IsIdentifier(content[start - 1]))
            {
                start--;
            }

            int end = position;

            while (end < content.Length && IsIdentifier(content[end]))
            {
                end++;
            }

            if (end > start)
            {
                XnlCompletionContext located = XnlCompletions.Locate(content, end);

                if (located.Kind == XnlCompletionKind.Binding)
                {
                    return located.SpanStart == start
                        ? new XnlLocation(XnlLocationKind.Binding, content.Substring(start, end - start),
                            located.TypeName, start, end - start, located)
                        : XnlLocation.None;
                }
            }

            if (!string.Equals(PropertyBefore(tokens, index), XnlTypes.CLASS_PROPERTY, StringComparison.Ordinal))
            {
                return XnlLocation.None;
            }

            start = position;

            while (start > 0 && IsClassChar(content[start - 1]))
            {
                start--;
            }

            end = position;

            while (end < content.Length && IsClassChar(content[end]))
            {
                end++;
            }

            return end > start
                ? new XnlLocation(XnlLocationKind.ClassName, content.Substring(start, end - start), null, start, end - start, null)
                : XnlLocation.None;
        }

        private static XnlLocation InHeader(string content, int position)
        {
            XnlCompletionContext located = XnlCompletions.InHeader(content, position);

            return located.Kind == XnlCompletionKind.Binding
                ? new XnlLocation(XnlLocationKind.Binding, content.Substring(located.SpanStart, located.SpanLength),
                    null, located.SpanStart, located.SpanLength, located)
                : XnlLocation.None;
        }

        private static bool TargetOf(XnlLocationKind kind, out StyleClassTarget target)
        {
            switch (kind)
            {
                case XnlLocationKind.ElementName:
                    target = StyleClassTarget.ElementName;
                    return true;

                case XnlLocationKind.ElementType:
                    target = StyleClassTarget.ElementType;
                    return true;

                case XnlLocationKind.ClassName:
                    target = StyleClassTarget.ClassName;
                    return true;

                default:
                    target = StyleClassTarget.ClassName;
                    return false;
            }
        }

        private static string PropertyBefore(List<XnlToken> tokens, int index)
        {
            for (int step = index - 1; step >= 0; step--)
            {
                XnlToken token = tokens[step];

                if (token.Type == XnlTokenType.PropertyName)
                {
                    return token.Content;
                }

                if (token.Type == XnlTokenType.PropertiesBegin || token.Type == XnlTokenType.PropertiesEnd)
                {
                    return null;
                }
            }

            return null;
        }

        private static string Bare(string name)
        {
            if (string.IsNullOrEmpty(name))
            {
                return name;
            }

            int colon = name.IndexOf(':');

            return colon < 0 ? name : name.Substring(0, colon);
        }

        private static int IndexAt(List<XnlToken> tokens, int offset)
        {
            for (int index = 0; index < tokens.Count; index++)
            {
                XnlToken token = tokens[index];

                if (offset >= token.Index && offset < token.Index + token.Length)
                {
                    return index;
                }
            }

            return -1;
        }

        private static bool IsIdentifier(char c) => char.IsLetterOrDigit(c) || c == '_';

        private static bool IsClassChar(char c) => char.IsLetterOrDigit(c) || c == '_' || c == '-';
    }
}
