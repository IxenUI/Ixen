using Ixen.Core.Accessibility;

namespace Ixen.Platform.Browser.Accessibility
{
    internal static class AriaRoles
    {
        internal const string TEXT = "#text";

        private const AccessibleActions SELECTING = AccessibleActions.Select
            | AccessibleActions.AddToSelection
            | AccessibleActions.RemoveFromSelection;

        internal static bool Selectable(AccessibleNode node)
            => node != null && ((node.Actions & SELECTING) != 0 || node.HasState(AccessibleStates.Selected));

        internal static string Of(AccessibleNode node, bool choosing, bool inChoice)
        {
            switch (node.Role)
            {
                case AccessibleRole.Group:
                    return "group";
                case AccessibleRole.Text:
                    return TEXT;
                case AccessibleRole.Heading:
                    return "heading";
                case AccessibleRole.Image:
                    return "img";
                case AccessibleRole.Button:
                    return "button";
                case AccessibleRole.Link:
                    return "link";
                case AccessibleRole.CheckBox:
                    return "checkbox";
                case AccessibleRole.RadioButton:
                    return "radio";
                case AccessibleRole.Switch:
                    return "switch";
                case AccessibleRole.TextField:
                    return "textbox";
                case AccessibleRole.Slider:
                    return "slider";
                case AccessibleRole.ProgressBar:
                    return "progressbar";
                case AccessibleRole.List:
                    return choosing ? "listbox" : "list";
                case AccessibleRole.ListItem:
                    return inChoice ? "option" : "listitem";
                case AccessibleRole.Tree:
                    return "tree";
                case AccessibleRole.TreeItem:
                    return "treeitem";
                case AccessibleRole.Table:
                    return "grid";
                case AccessibleRole.TableRow:
                    return "row";
                case AccessibleRole.TableCell:
                    return "gridcell";
                case AccessibleRole.ColumnHeader:
                    return "columnheader";
                case AccessibleRole.Tab:
                    return "tab";
                case AccessibleRole.TabList:
                    return "tablist";
                case AccessibleRole.Menu:
                    return "menu";
                case AccessibleRole.MenuItem:
                    return "menuitem";
                case AccessibleRole.ComboBox:
                    return "combobox";
                case AccessibleRole.Dialog:
                    return "dialog";
                case AccessibleRole.ScrollBar:
                    return "scrollbar";
                case AccessibleRole.Presentation:
                    return "none";
                default:
                    return string.IsNullOrEmpty(node.Name) ? string.Empty : TEXT;
            }
        }

        internal static string Shortcut(string shortcut)
        {
            if (string.IsNullOrEmpty(shortcut))
            {
                return null;
            }

            return shortcut.Replace("Ctrl", "Control").Replace("Cmd", "Meta");
        }
    }
}
