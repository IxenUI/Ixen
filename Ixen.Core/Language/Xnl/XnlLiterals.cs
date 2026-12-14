using System;
using System.Collections.Generic;
using System.Globalization;

namespace Ixen.Core.Language.Xnl
{
    internal static class XnlLiterals
    {
        internal static string Problem(XnlLiteralKind kind, string value, IReadOnlyList<string> members, string typeName)
        {
            string trimmed = value?.Trim();

            switch (kind)
            {
                case XnlLiteralKind.Text:
                    return null;

                case XnlLiteralKind.Enumeration:
                    return MemberOf(members, value) != null ? null : $"'{value}' is not a member of enum '{typeName}'.";

                case XnlLiteralKind.Boolean:
                    return bool.TryParse(trimmed, out bool _) ? null : "expected 'true' or 'false'.";

                case XnlLiteralKind.Character:
                    return value != null && value.Length == 1 ? null : "expected exactly one character.";

                case XnlLiteralKind.Integral:
                    return long.TryParse(trimmed, NumberStyles.Integer, CultureInfo.InvariantCulture, out long _)
                        ? null
                        : "expected a whole number.";

                case XnlLiteralKind.Floating:
                    return double.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out double _)
                        ? null
                        : "expected a number.";

                case XnlLiteralKind.Decimal:
                    return decimal.TryParse(trimmed, NumberStyles.Float, CultureInfo.InvariantCulture, out decimal _)
                        ? null
                        : "expected a decimal number.";

                default:
                    return $"XNL cannot convert a value to '{typeName}' yet.";
            }
        }

        internal static string MemberOf(IReadOnlyList<string> members, string value)
        {
            if (members == null)
            {
                return null;
            }

            foreach (string member in members)
            {
                if (string.Equals(member, value, StringComparison.OrdinalIgnoreCase))
                {
                    return member;
                }
            }

            return null;
        }
    }
}
