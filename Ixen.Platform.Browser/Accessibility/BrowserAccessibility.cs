using Ixen.Core;
using Ixen.Core.Accessibility;
using System.Collections.Generic;
using System.Text;

namespace Ixen.Platform.Browser.Accessibility
{
    internal sealed class BrowserAccessibility
    {
        private readonly IxenSurface _surface;
        private readonly AccessibilityIds _ids = new AccessibilityIds();
        private readonly List<int> _dropped = new List<int>();
        private readonly Dictionary<int, BrowserAccessibleNode> _pushed = new Dictionary<int, BrowserAccessibleNode>();
        private readonly StringBuilder _updates = new StringBuilder();
        private readonly StringBuilder _removed = new StringBuilder();
        private readonly StringBuilder _order = new StringBuilder();

        private AccessibilitySnapshot _snapshot = AccessibilitySnapshot.Empty;
        private string _lastOrder = string.Empty;
        private int _focused = AccessibilitySnapshot.NONE;

        internal BrowserAccessibility(IxenSurface surface)
        {
            _surface = surface;
        }

        internal string FocusedName => _snapshot.NodeOf(_focused)?.Name;

        internal void Sync()
        {
            AccessibleNode root = _surface.BuildAccessibilityTree();

            if (root == null)
            {
                return;
            }

            _dropped.Clear();

            AccessibilitySnapshot snapshot = AccessibilitySnapshot.Take(root, _ids, _dropped);

            _snapshot = snapshot;

            _updates.Clear().Append('[');
            _removed.Clear().Append('[');
            _order.Clear().Append('[');

            bool any = false;

            for (int index = 0; index < _dropped.Count; index++)
            {
                if (_pushed.Remove(_dropped[index]))
                {
                    if (_removed.Length > 1)
                    {
                        _removed.Append(',');
                    }

                    BrowserAccessibleNode.Number(_removed, _dropped[index]);
                }
            }

            IReadOnlyList<int> order = snapshot.Order;

            for (int index = 0; index < order.Count; index++)
            {
                int id = order[index];
                int parent = snapshot.ParentOf(id);
                AccessibleNode node = snapshot.NodeOf(id);
                AccessibleNode parentNode = snapshot.NodeOf(parent);
                var pushed = new BrowserAccessibleNode(id, parent, node, parentNode, RoleOf(snapshot, id, node, parentNode));

                if (index > 0)
                {
                    _order.Append(',');
                }

                BrowserAccessibleNode.Number(_order, id).Append(',');
                BrowserAccessibleNode.Number(_order, parent);

                if (_pushed.TryGetValue(id, out BrowserAccessibleNode was) && was.SameAs(pushed))
                {
                    continue;
                }

                _pushed[id] = pushed;

                if (any)
                {
                    _updates.Append(',');
                }

                pushed.Write(_updates);
                any = true;
            }

            _updates.Append(']');
            _removed.Append(']');
            _order.Append(']');

            string orderText = _order.ToString();
            bool moved = orderText != _lastOrder;
            int focused = snapshot.FocusedId();

            if (!any && !moved && _removed.Length == 2 && focused == _focused)
            {
                return;
            }

            _lastOrder = orderText;
            _focused = focused;

            BrowserInterop.SyncAccessibility(any ? _updates.ToString() : "[]", _removed.ToString(),
                moved ? orderText : null, snapshot.RootId, focused);
        }

        private static string RoleOf(AccessibilitySnapshot snapshot, int id, AccessibleNode node, AccessibleNode parentNode)
        {
            bool choosing = false;

            if (node.Role == AccessibleRole.List)
            {
                foreach (int child in snapshot.ChildrenOf(id))
                {
                    if (AriaRoles.Selectable(snapshot.NodeOf(child)))
                    {
                        choosing = true;
                        break;
                    }
                }
            }

            bool inChoice = node.Role == AccessibleRole.ListItem && parentNode != null
                && parentNode.Role == AccessibleRole.List && AriaRoles.Selectable(node);

            return AriaRoles.Of(node, choosing, inChoice);
        }

        internal void Act(int id, int kind)
        {
            AccessibleNode node = _snapshot.NodeOf(id);

            if (node == null)
            {
                return;
            }

            AccessibleActions action = kind == 1 ? AccessibleActions.Focus : DefaultAction(node);

            if (action == AccessibleActions.None || !node.Supports(action))
            {
                return;
            }

            if (action == AccessibleActions.Focus && id == _focused)
            {
                return;
            }

            _surface.Post(() =>
            {
                AccessibleNode current = _snapshot.NodeOf(id);

                if (current != null)
                {
                    _surface.Perform(current, action, null);
                }
            });
        }

        private static AccessibleActions DefaultAction(AccessibleNode node)
        {
            if (node.Supports(AccessibleActions.Invoke))
            {
                return AccessibleActions.Invoke;
            }

            if (node.Supports(AccessibleActions.Select))
            {
                return AccessibleActions.Select;
            }

            if (node.Supports(AccessibleActions.Expand))
            {
                return AccessibleActions.Expand;
            }

            if (node.Supports(AccessibleActions.Collapse))
            {
                return AccessibleActions.Collapse;
            }

            return node.Supports(AccessibleActions.Focus) ? AccessibleActions.Focus : AccessibleActions.None;
        }
    }
}
