using Ixen.Core.Language.Base;
using System;
using System.Collections.Generic;
using System.Text;

namespace Ixen.Core.Language.Xnl
{
    internal class XnlTokenizer : BaseTokenizer<XnlToken, XnlTokenType, XnlTokenErrorType>
    {
        private const char CODE_MARKER = '@';
        private const string ELSE_KEYWORD = "else";

        private bool _expectElementName = false;

        private bool _expectElementTypeName = false;
        private bool _expectElementTypeBegin = false;
        private bool _expectElementTypeEnd = false;

        private bool _expectChildrenBegin = false;
        private bool _expectChildrenEnd = false;

        private bool _expectCodeRegionBegin = false;
        private bool _expectCodeRegionEnd = false;
        private bool _expectElseClause = false;

        private bool _expectPropertiesBegin = false;
        private bool _expectPropertiesEnd = false;

        private bool _expectPropertyName = false;
        private bool _expectPropertyEqual = false;
        private bool _expectPropertyValueBegin = false;
        private bool _expectPropertyValueEnd = false;
        private bool _expectPropertyValue = false;
        private bool _expectBareValue = false;

        private int _contentLevel;
        private int _regionLevel;

        public XnlTokenizer(string source)
            : base(source)
        { }

        public XnlTokenizer(SourceContent source)
            : base(source)
        { }

        public override List<XnlToken> Tokenize()
        {
            _tokens = new(EstimatedTokenCount());
            _diagnostics.Clear();

            ResetPosition();
            SetStatesFlags(XnlTokenType.None);

            try
            {
                ReadTokens();
            }
            catch (Exception ex)
            {
                AddError(LanguageErrorCode.SYNTAX, $"Tokenizer failure: {ex.Message}", _index, 0);
            }

            if (_contentLevel != 0 || _regionLevel != 0)
            {
                ReportUnclosedBlock();
            }

            return _tokens;
        }

        protected override XnlTokenType GetCommentType() => XnlTokenType.Comment;

        private void ReadTokens()
        {

            while (PeekChar() != '\0')
            {
                if (_expectElseClause && ReadElseClause())
                {
                    SetStatesFlags(XnlTokenType.CodeRegionBegin);
                    continue;
                }

                if (_expectElementName && ReadElementName())
                {
                    SetStatesFlags(XnlTokenType.ElementName);
                    continue;
                }

                if (_expectElementTypeBegin && ReadElementTypeBegin())
                {
                    SetStatesFlags(XnlTokenType.ElementTypeBegin);
                    continue;
                }

                if (_expectElementTypeEnd && ReadElementTypeEnd())
                {
                    SetStatesFlags(XnlTokenType.ElementTypeEnd);
                    continue;
                }

                if (_expectElementTypeName && ReadElementTypeName())
                {
                    SetStatesFlags(XnlTokenType.ElementTypeName);
                    continue;
                }

                if (_expectChildrenBegin && ReadChildrenBegin())
                {
                    SetStatesFlags(XnlTokenType.ChildrenBegin);
                    continue;
                }

                if (_expectChildrenEnd && ReadChildrenEnd())
                {
                    SetStatesFlags(XnlTokenType.ChildrenEnd);
                    continue;
                }

                if (_expectCodeRegionEnd && ReadCodeRegionEnd())
                {
                    SetStatesFlags(XnlTokenType.CodeRegionEnd);
                    continue;
                }

                if (_expectCodeRegionBegin && ReadCode())
                {
                    SetStatesFlags(_tokens[_tokens.Count - 1].Type);
                    continue;
                }

                if (_expectPropertiesBegin && ReadPropertiesBegin())
                {
                    SetStatesFlags(XnlTokenType.PropertiesBegin);
                    continue;
                }

                if (_expectPropertiesEnd && ReadPropertiesEnd())
                {
                    SetStatesFlags(XnlTokenType.PropertiesEnd);
                    continue;
                }

                if (_expectPropertyName && ReadPropertyName())
                {
                    SetStatesFlags(XnlTokenType.PropertyName);
                    continue;
                }

                if (_expectPropertyEqual && ReadPropertyEqual())
                {
                    SetStatesFlags(XnlTokenType.PropertyEqual);
                    continue;
                }

                if (_expectPropertyValueBegin && ReadPropertyValueBegin())
                {
                    SetStatesFlags(XnlTokenType.PropertyValueBegin);
                    continue;
                }

                if (_expectPropertyValueEnd && ReadPropertyValueEnd())
                {
                    SetStatesFlags(XnlTokenType.PropertyValueEnd);
                    continue;
                }

                if (_expectPropertyValue && ReadPropertyValue())
                {
                    SetStatesFlags(XnlTokenType.PropertyValue);
                    continue;
                }

                if (_expectBareValue && ReadBareValue())
                {
                    SetStatesFlags(XnlTokenType.PropertyValueEnd);
                    continue;
                }

                if (ReadComment())
                {
                    continue;
                }

                if (_expectBareValue && XnlExpressions.Opens(PeekNonSpaceChar()))
                {
                    AddError(LanguageErrorCode.SYNTAX, "This binding is not closed on its line.", _peekIndex, 1);
                    break;
                }

                ReportUnexpectedCharacter();
                break;
            }
        }

        private void ResetStatesFlags()
        {
            _expectElementName = false;
            _expectElementTypeName = false;
            _expectElementTypeBegin = false;
            _expectElementTypeEnd = false;
            _expectChildrenBegin = false;
            _expectChildrenEnd = false;
            _expectCodeRegionBegin = false;
            _expectCodeRegionEnd = false;
            _expectElseClause = false;
            _expectPropertiesBegin = false;
            _expectPropertiesEnd = false;
            _expectPropertyName = false;
            _expectPropertyEqual = false;
            _expectPropertyValueBegin = false;
            _expectPropertyValueEnd = false;
            _expectPropertyValue = false;
            _expectBareValue = false;
        }

        private void SetStatesFlags(XnlTokenType lastType)
        {
            ResetStatesFlags();

            switch (lastType)
            {
                case XnlTokenType.None:
                    _expectElementName = true;
                    _expectElementTypeBegin = true;
                    _expectPropertiesBegin = true;
                    _expectCodeRegionBegin = true;
                    break;

                case XnlTokenType.ElementName:
                    _expectElementTypeBegin = true;
                    _expectPropertiesBegin = true;
                    break;

                case XnlTokenType.ElementTypeBegin:
                    _expectElementTypeName = true;
                    break;

                case XnlTokenType.ElementTypeName:
                    _expectElementTypeEnd = true;
                    break;

                case XnlTokenType.ElementTypeEnd:
                    _expectPropertiesBegin = true;
                    break;

                case XnlTokenType.PropertiesBegin:
                    _expectPropertyName = true;
                    _expectPropertiesEnd = true;
                    break;

                case XnlTokenType.PropertiesEnd:
                    _expectElementName = true;
                    _expectElementTypeBegin = true;
                    _expectPropertiesBegin = true;
                    _expectChildrenBegin = true;
                    _expectChildrenEnd = true;
                    _expectCodeRegionBegin = true;
                    _expectCodeRegionEnd = true;
                    break;

                case XnlTokenType.PropertyName:
                    _expectPropertyEqual = true;
                    break;

                case XnlTokenType.PropertyEqual:
                    _expectPropertyValueBegin = true;
                    _expectBareValue = true;
                    break;

                case XnlTokenType.PropertyValueBegin:
                    _expectPropertyValue = true;
                    break;

                case XnlTokenType.PropertyValue:
                    _expectPropertyValueEnd = true;
                    break;

                case XnlTokenType.PropertyValueEnd:
                    _expectPropertyName = true;
                    _expectPropertiesEnd = true;
                    break;

                case XnlTokenType.ChildrenBegin:
                    _expectElementName = true;
                    _expectElementTypeBegin = true;
                    _expectPropertiesBegin = true;
                    _expectChildrenEnd = true;
                    _expectCodeRegionBegin = true;
                    _contentLevel++;
                    break;

                case XnlTokenType.ChildrenEnd:
                    _contentLevel--;
                    _expectElementName = true;
                    _expectElementTypeBegin = true;
                    _expectPropertiesBegin = true;
                    _expectChildrenEnd = true;
                    _expectCodeRegionBegin = true;
                    _expectCodeRegionEnd = true;
                    break;

                case XnlTokenType.CodeRegionBegin:
                    _regionLevel++;
                    _expectElementName = true;
                    _expectElementTypeBegin = true;
                    _expectPropertiesBegin = true;
                    _expectCodeRegionBegin = true;
                    _expectCodeRegionEnd = true;
                    break;

                case XnlTokenType.CodeRegionEnd:
                    _regionLevel--;
                    _expectElementName = true;
                    _expectElementTypeBegin = true;
                    _expectPropertiesBegin = true;
                    _expectChildrenEnd = true;
                    _expectCodeRegionBegin = true;
                    _expectCodeRegionEnd = true;
                    _expectElseClause = true;
                    break;

                case XnlTokenType.CodeStatement:
                    _expectElementName = true;
                    _expectElementTypeBegin = true;
                    _expectPropertiesBegin = true;
                    _expectChildrenEnd = true;
                    _expectCodeRegionBegin = true;
                    _expectCodeRegionEnd = true;
                    break;
            }
        }

        private bool ReadElementTypeBegin() => ReadCharToken(XnlTokenType.ElementTypeBegin, '<');
        private bool ReadElementTypeEnd() => ReadCharToken(XnlTokenType.ElementTypeEnd, '>');
        private bool ReadPropertiesBegin() => ReadCharToken(XnlTokenType.PropertiesBegin, '{');
        private bool ReadPropertiesEnd() => ReadCharToken(XnlTokenType.PropertiesEnd, '}');
        private bool ReadChildrenBegin() => ReadCharToken(XnlTokenType.ChildrenBegin, '[');
        private bool ReadChildrenEnd() => ReadCharToken(XnlTokenType.ChildrenEnd, ']');
        private bool ReadPropertyValueBegin() => ReadCharToken(XnlTokenType.PropertyValueBegin, '"');
        private bool ReadPropertyValueEnd() => ReadCharToken(XnlTokenType.PropertyValueEnd, '"');
        private bool ReadPropertyEqual() => ReadCharToken(XnlTokenType.PropertyEqual, ':');

        private bool ReadCodeRegionEnd()
        {
            int index = _index;

            if (PeekNonSpaceChar() != CODE_MARKER)
            {
                _index = index;
                return false;
            }

            int tokenIndex = _peekIndex;
            MoveCursor();

            if (PeekChar() != '}')
            {
                _index = index;
                return false;
            }

            MoveCursor();
            AddToken(tokenIndex, XnlTokenType.CodeRegionEnd, "@}", _index - tokenIndex + 1);
            return true;
        }

        private bool ReadCode()
        {
            int index = _index;

            if (PeekNonSpaceChar() != CODE_MARKER)
            {
                _index = index;
                return false;
            }

            int tokenIndex = _peekIndex;
            MoveCursor();

            if (!ScanCodeHeader(out char terminator))
            {
                _index = index;
                return false;
            }

            AddToken(tokenIndex,
                terminator == '{' ? XnlTokenType.CodeRegionBegin : XnlTokenType.CodeStatement,
                Trimmed(tokenIndex + 1, _index - 1),
                _index - tokenIndex + 1);

            return true;
        }

        private bool ReadElseClause()
        {
            int index = _index;
            char c = PeekNonSpaceChar();

            if (!char.IsLetter(c))
            {
                _index = index;
                return false;
            }

            int tokenIndex = _peekIndex;

            MoveCursor();

            while (char.IsLetter(PeekChar()))
            {
                MoveCursor();
            }

            if (!Matches(tokenIndex, _index, ELSE_KEYWORD)
                || !ScanCodeHeader(out char terminator)
                || terminator != '{')
            {
                _index = index;
                return false;
            }

            AddToken(tokenIndex, XnlTokenType.CodeRegionBegin, Trimmed(tokenIndex, _index - 1),
                _index - tokenIndex + 1);

            return true;
        }

        private bool ScanCodeHeader(out char terminator)
        {
            int depth = 0;

            terminator = '\0';

            while (true)
            {
                char c = PeekChar();

                if (c == '\0')
                {
                    return false;
                }

                if (c == '"' || c == '\'')
                {
                    ReadCodeLiteral(c);
                    continue;
                }

                if (depth == 0 && (c == '{' || c == ';'))
                {
                    MoveCursor();
                    terminator = c;

                    return true;
                }

                if (c == '(')
                {
                    depth++;
                }
                else if (c == ')')
                {
                    depth--;
                }

                MoveCursor();
            }
        }

        private void ReadCodeLiteral(char quote)
        {
            MoveCursor();

            while (true)
            {
                char c = PeekChar();

                if (c == '\0')
                {
                    return;
                }

                MoveCursor();

                if (c == '\\')
                {
                    char escaped = PeekChar();

                    if (escaped != '\0')
                    {
                        MoveCursor();
                    }

                    continue;
                }

                if (c == quote)
                {
                    return;
                }
            }
        }

        private bool ReadElementName()
        {
            int index = _index;
            char c = PeekNonSpaceChar();

            if (char.IsLetter(c) || c == '_')
            {
                int tokenIndex = _peekIndex;

                MoveCursor();

                while (true)
                {
                    c = PeekChar();
                    if (char.IsLetterOrDigit(c) || c == '_')
                    {
                        MoveCursor();
                        continue;
                    }

                    break;
                }

                int nameEnd = _index;

                c = PeekNonSpaceChar();

                if (c == '{' || c == '<')
                {
                    AddToken(tokenIndex, XnlTokenType.ElementName, Slice(tokenIndex, nameEnd));
                    return true;
                }
            }

            _index = index;
            return false;
        }

        private bool ReadElementTypeName()
        {
            int index = _index;
            char c = PeekNonSpaceChar();

            if (char.IsLetter(c))
            {
                int tokenIndex = _peekIndex;

                MoveCursor();

                while (true)
                {
                    c = PeekChar();
                    if (char.IsLetterOrDigit(c))
                    {
                        MoveCursor();
                        continue;
                    }

                    break;
                }

                int nameEnd = _index;

                c = PeekNonSpaceChar();

                if (c == '>')
                {
                    AddToken(tokenIndex, XnlTokenType.ElementTypeName, Slice(tokenIndex, nameEnd));
                    return true;
                }
            }

            _index = index;
            return false;
        }

        private bool ReadPropertyName()
        {
            int index = _index;
            char c = PeekNonSpaceChar();

            if (char.IsLetter(c))
            {
                int tokenIndex = _peekIndex;

                MoveCursor();

                while (true)
                {
                    c = PeekChar();
                    if (char.IsLetter(c) || c == '-')
                    {
                        MoveCursor();
                        continue;
                    }

                    break;
                }

                int nameEnd = _index;

                c = PeekNonSpaceChar();

                if (c == ':')
                {
                    AddToken(tokenIndex, XnlTokenType.PropertyName, Slice(tokenIndex, nameEnd));
                    return true;
                }
            }

            _index = index;
            return false;
        }

        internal static bool IsEscaped(char c) => c == 'n' || c == 't' || c == '"' || c == '\\';

        internal static string Unescape(string raw)
        {
            var builder = new StringBuilder(raw.Length);

            for (int index = 0; index < raw.Length; index++)
            {
                char c = raw[index];

                if (c != '\\' || index + 1 >= raw.Length || !IsEscaped(raw[index + 1]))
                {
                    builder.Append(c);
                    continue;
                }

                index++;

                switch (raw[index])
                {
                    case 'n':
                        builder.Append('\n');
                        break;

                    case 't':
                        builder.Append('\t');
                        break;

                    default:
                        builder.Append(raw[index]);
                        break;
                }
            }

            return builder.ToString();
        }

        internal static string Decode(string raw)
        {
            if (raw.IndexOf('\\') < 0)
            {
                return raw;
            }

            var builder = new StringBuilder(raw.Length);
            int literal = 0;
            int index = 0;

            while (index < raw.Length)
            {
                char c = raw[index];

                if (c == XnlExpressions.OPEN && index + 1 < raw.Length && raw[index + 1] == XnlExpressions.OPEN)
                {
                    index += 2;
                    continue;
                }

                if (c == XnlExpressions.OPEN)
                {
                    int close = XnlExpressions.End(raw, index);

                    if (close > 0)
                    {
                        builder.Append(Unescape(raw.Substring(literal, index - literal)));
                        builder.Append(raw, index, close - index + 1);
                        index = close + 1;
                        literal = index;
                        continue;
                    }
                }

                index++;
            }

            builder.Append(Unescape(raw.Substring(literal)));

            return builder.ToString();
        }

        private bool ReadPropertyValue()
        {
            string content = _source.Content;
            int tokenIndex = _index + 1;
            int at = tokenIndex;

            while (true)
            {
                char c = at < content.Length ? content[at] : '\0';

                if (c == '"')
                {
                    break;
                }

                if (c == '\0' || c == '\r' || c == '\n')
                {
                    return false;
                }

                if (c == XnlExpressions.OPEN && at + 1 < content.Length && content[at + 1] == XnlExpressions.OPEN)
                {
                    at += 2;
                    continue;
                }

                if (c == XnlExpressions.OPEN)
                {
                    int close = XnlExpressions.End(content, at);

                    if (close > 0)
                    {
                        at = close + 1;
                        continue;
                    }
                }

                if (c == '\\' && at + 1 < content.Length && IsEscaped(content[at + 1]))
                {
                    at += 2;
                    continue;
                }

                at++;
            }

            string raw = content.Substring(tokenIndex, at - tokenIndex);

            _index = at - 1;
            AddToken(tokenIndex, XnlTokenType.PropertyValue, Decode(raw), raw.Length);

            return true;
        }

        private bool ReadBareValue()
        {
            int index = _index;
            char c = PeekNonSpaceChar();

            if (!XnlExpressions.Opens(c))
            {
                _index = index;
                return false;
            }

            int start = _peekIndex;
            int close = XnlExpressions.End(_source.Content, start);

            if (close < 0)
            {
                _index = index;
                return false;
            }

            _index = close;
            AddToken(start, XnlTokenType.PropertyValue, Slice(start, close));

            return true;
        }
    }
}
