using Ixen.Core.Accessibility;
using System;
using System.Globalization;
using System.Text;

namespace Ixen.Platform.Browser.Accessibility
{
    internal sealed class BrowserAccessibleNode
    {
        internal BrowserAccessibleNode(int id, int parent, AccessibleNode node, AccessibleNode parentNode, string role)
        {
            Id = id;
            Parent = parent;
            Role = role;
            Name = node.Name;
            Description = node.Description;
            Value = node.Value;
            Shortcut = AriaRoles.Shortcut(node.Shortcut);
            States = (int)node.States;
            Actions = (int)node.Actions;
            Live = (int)node.Live;
            X = Round(node.X - (parentNode == null ? 0 : parentNode.X));
            Y = Round(node.Y - (parentNode == null ? 0 : parentNode.Y));
            Width = Round(node.Width);
            Height = Round(node.Height);
            HasRange = node.HasRange;
            RangeMinimum = node.RangeMinimum;
            RangeMaximum = node.RangeMaximum;
            RangeValue = node.RangeValue;
            RowCount = node.RowCount;
            ColumnCount = node.ColumnCount;
            RowIndex = node.RowIndex;
            ColumnIndex = node.ColumnIndex;
        }

        internal int Id { get; }
        internal int Parent { get; }
        internal string Role { get; }
        internal string Name { get; }
        internal string Description { get; }
        internal string Value { get; }
        internal string Shortcut { get; }
        internal int States { get; }
        internal int Actions { get; }
        internal int Live { get; }
        internal float X { get; }
        internal float Y { get; }
        internal float Width { get; }
        internal float Height { get; }
        internal bool HasRange { get; }
        internal float RangeMinimum { get; }
        internal float RangeMaximum { get; }
        internal float RangeValue { get; }
        internal int RowCount { get; }
        internal int ColumnCount { get; }
        internal int RowIndex { get; }
        internal int ColumnIndex { get; }

        private static float Round(float value) => (float)Math.Round(value, 2);

        internal bool SameAs(BrowserAccessibleNode other)
            => other != null
                && Parent == other.Parent
                && Role == other.Role
                && Name == other.Name
                && Description == other.Description
                && Value == other.Value
                && Shortcut == other.Shortcut
                && States == other.States
                && Actions == other.Actions
                && Live == other.Live
                && X == other.X
                && Y == other.Y
                && Width == other.Width
                && Height == other.Height
                && HasRange == other.HasRange
                && RangeMinimum == other.RangeMinimum
                && RangeMaximum == other.RangeMaximum
                && RangeValue == other.RangeValue
                && RowCount == other.RowCount
                && ColumnCount == other.ColumnCount
                && RowIndex == other.RowIndex
                && ColumnIndex == other.ColumnIndex;

        internal void Write(StringBuilder json)
        {
            json.Append('[');
            Number(json, Id).Append(',');
            Number(json, Parent).Append(',');
            Text(json, Role).Append(',');
            Text(json, Name).Append(',');
            Text(json, Description).Append(',');
            Text(json, Value).Append(',');
            Text(json, Shortcut).Append(',');
            Number(json, States).Append(',');
            Number(json, Actions).Append(',');
            Number(json, Live).Append(',');
            Number(json, X).Append(',');
            Number(json, Y).Append(',');
            Number(json, Width).Append(',');
            Number(json, Height).Append(',');
            json.Append(HasRange ? "1" : "0").Append(',');
            Number(json, RangeMinimum).Append(',');
            Number(json, RangeMaximum).Append(',');
            Number(json, RangeValue).Append(',');
            Number(json, RowCount).Append(',');
            Number(json, ColumnCount).Append(',');
            Number(json, RowIndex).Append(',');
            Number(json, ColumnIndex);
            json.Append(']');
        }

        internal static StringBuilder Number(StringBuilder json, int value)
            => json.Append(value.ToString(CultureInfo.InvariantCulture));

        private static StringBuilder Number(StringBuilder json, float value)
        {
            if (float.IsNaN(value) || float.IsInfinity(value))
            {
                return json.Append('0');
            }

            return json.Append(value.ToString("R", CultureInfo.InvariantCulture));
        }

        internal static StringBuilder Text(StringBuilder json, string value)
        {
            if (value == null)
            {
                return json.Append("null");
            }

            json.Append('"');

            foreach (char c in value)
            {
                switch (c)
                {
                    case '"':
                        json.Append("\\\"");
                        break;
                    case '\\':
                        json.Append("\\\\");
                        break;
                    case '\n':
                        json.Append("\\n");
                        break;
                    case '\r':
                        json.Append("\\r");
                        break;
                    case '\t':
                        json.Append("\\t");
                        break;
                    default:
                        if (c < ' ' || c == (char)0x2028 || c == (char)0x2029)
                        {
                            json.Append("\\u").Append(((int)c).ToString("x4", CultureInfo.InvariantCulture));
                        }
                        else
                        {
                            json.Append(c);
                        }

                        break;
                }
            }

            return json.Append('"');
        }
    }
}
