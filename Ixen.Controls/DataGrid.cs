using Ixen.Core.Accessibility;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Styles.Descriptors;
using System;
using System.Collections;
using System.Collections.Generic;

namespace Ixen.Controls
{
    public class DataGrid : VisualElement, IAccessibleSelection, IAccessibleTable, IAccessibleInvoker
    {
        public const string HEADER = "DataGridHeader";
        public const string BODY = "DataGridBody";
        public const string EDITOR = "DataGridEditor";
        public const string CHOICE_FILTER = "DataGridChoiceFilter";
        public const string FROZEN = "frozen";

        private const float EDGE_GRIP = 6;

        public event EventHandler<EventArgs> SelectionChanged;
        public event EventHandler<ReorderEventArgs> Reordered;
        public event EventHandler<ListDropEventArgs> ItemDropped;
        public event EventHandler<ReorderEventArgs> ColumnMoved;
        public event EventHandler<ItemInvokedEventArgs> ItemInvoked;

        private bool Invoke(object item)
        {
            if (ItemInvoked == null || item == null || !IsEnabled)
            {
                return false;
            }

            ItemInvoked(this, new ItemInvokedEventArgs(item, IndexOf(item)));

            return true;
        }

        bool IAccessibleInvoker.CanInvoke(VisualElement item)
            => ItemInvoked != null && item is DataGridRow row && row.Item != null;

        bool IAccessibleInvoker.Invoke(VisualElement item)
            => item is DataGridRow row && Invoke(row.Item);

        private readonly VisualElement _header;
        private readonly VirtualList _body;
        private readonly List<DataColumn> _columns = new();
        private readonly List<DataGridHeaderCell> _headerCells = new();
        private readonly List<object> _view = new();

        private IList _items;
        private int _sorted = -1;
        private bool _descending;
        private readonly ItemSelection _selection;
        private int _resizing = -1;
        private float _resizeFrom;
        private bool _resized;
        private int _movingColumn = -1;
        private int _frozenColumns;
        private readonly FrozenCells _headerFrozen;
        private DataGridHeaderCell _armedHeader;

        private TextField _editor;
        private Menu _choices;
        private TextField _choiceFilter;
        private readonly List<MenuItem> _choiceEntries = new List<MenuItem>();
        private bool _choiceWidthKept;
        private object _choiceItem;
        private int _choiceColumn = -1;
        private object _editItem;
        private int _editColumn = -1;
        private bool _focusEditor;
        private bool _reorderable;

        public DataGrid()
        {
            TypeName = nameof(DataGrid);
            Focusable = true;
            Role = AccessibleRole.Table;

            Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _header = new VisualElement
            {
                TypeName = HEADER,
                Role = AccessibleRole.TableRow
            };

            _header.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Row };
            _headerFrozen = new FrozenCells(_header);

            _body = new VirtualList { TypeName = BODY, Role = AccessibleRole.None, AnnouncesMoves = false };
            _selection = new ItemSelection(() => _view.Count, index => _view[index], OnSelectionMoved);

            AddChild(_header);
            AddChild(_body);

            _body.Reordered += OnBodyReordered;
            _body.ItemDropped += OnBodyDropped;
            _body.ReorderGroup = GroupOf;
            KeyDown += OnKeyDown;
            TextInput += OnTypeAhead;
        }

        public VisualElement Header => _header;

        public VirtualList Body => _body;

        public float RowHeight
        {
            get => _body.ItemHeight;
            set => _body.ItemHeight = value;
        }

        public int Count => _view.Count;

        public IReadOnlyList<DataColumn> Columns => _columns;

        public int SortedColumn => _sorted;

        public bool IsDescending => _descending;

        public int SelectedIndex => _selection.Current;

        public object SelectedItem => _selection.CurrentItem;

        public object ItemAt(int index)
            => index >= 0 && index < _view.Count ? _view[index] : null;

        public void SetSource(IList items, params DataColumn[] columns)
        {
            _items = items;
            _columns.Clear();

            if (columns != null)
            {
                _columns.AddRange(columns);
            }

            _sorted = -1;
            _descending = false;

            BuildHeader();

            _body.SetItems(_view, CreateRow, BindRow);
            FitWidth();

            Rebuild();
        }

        public float ColumnsWidth
        {
            get
            {
                float width = 0;

                foreach (DataColumn column in _columns)
                {
                    if (!column.Hidden)
                    {
                        width += column.Width > 0 ? column.Width : column.MinWidth;
                    }
                }

                return width;
            }
        }

        private float _headerShift = float.NaN;

        private void FitWidth()
        {
            _body.RowWidth = ColumnsWidth;
        }

        protected override void OnPrepass(float viewportWidth, float viewportHeight)
        {
            base.OnPrepass(viewportWidth, viewportHeight);

            float gutter = _header.ActualWidth - _header.ContentWidth;
            float headerWidth = ColumnsWidth + (gutter > 0 ? gutter : 0);

            if (_header.Styles.MinWidth == null || _header.Styles.MinWidth.Value != headerWidth)
            {
                _header.Styles.MinWidth = new MinWidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = headerWidth };
                _header.Invalidate();
            }

            float shift = -_body.ScrollX;

            if (shift == _headerShift)
            {
                return;
            }

            _headerShift = shift;

            if (_frozenColumns > 0)
            {
                Freeze();
            }
            _header.Styles.Transform = shift == 0
                ? new TransformStyleDescriptor()
                : new TransformStyleDescriptor
                {
                    Operations = new List<TransformOperation>
                    {
                        new TransformOperation { Kind = TransformKind.Translate, X = shift, Y = 0 }
                    }
                };
            _header.Invalidate();
        }

        private const float SCROLL_STEP = 40;

        public void ScrollColumns(float delta)
        {
            float most = ColumnsWidth - _body.ContentWidth;
            float next = _body.ScrollX + delta;

            if (next > most)
            {
                next = most;
            }

            if (next < 0)
            {
                next = 0;
            }

            _body.ScrollX = next;
        }

        public void SortBy(int column)
        {
            if (column < 0 || column >= _columns.Count || !_columns[column].IsSortable)
            {
                return;
            }

            if (_sorted == column)
            {
                _descending = !_descending;
            }
            else
            {
                _sorted = column;
                _descending = false;
            }

            Rebuild();
        }

        public void ClearSort()
        {
            if (_sorted < 0)
            {
                return;
            }

            _sorted = -1;
            _descending = false;

            Rebuild();
        }

        public bool Reorderable
        {
            get => _reorderable;
            set
            {
                _reorderable = value;
                _body.Reorderable = CanReorder;
            }
        }

        public bool CanReorder => _reorderable && _sorted < 0 && _items != null
            && !_items.IsReadOnly && !_items.IsFixedSize;

        public bool ColumnsReorderable { get; set; }

        public int FrozenColumns
        {
            get => _frozenColumns;
            set
            {
                int frozen = value < 0 ? 0 : value;

                if (frozen == _frozenColumns)
                {
                    return;
                }

                _frozenColumns = frozen;

                BuildHeader();
                Rebuild();
            }
        }

        public bool IsFrozen(int column) => _headerFrozen.IsPinned(column);

        private void Freeze()
        {
            float scroll = _body.ScrollX;

            _headerFrozen.Sync(_headerCells, _columns, _frozenColumns, scroll);

            foreach (VisualElement row in _body.RealisedRows)
            {
                (row as DataGridRow)?.Freeze(_columns, _frozenColumns, scroll);
            }
        }

        public bool SetColumnHidden(int column, bool hidden)
        {
            if (column < 0 || column >= _columns.Count || _columns[column].Hidden == hidden)
            {
                return false;
            }

            if (hidden && VisibleIndexOf(_columns.Count) <= 1)
            {
                return false;
            }

            if (IsEditing && _editColumn == column)
            {
                CommitEdit(false);
            }

            if (IsChoosing && _choiceColumn == column)
            {
                _choices.Close();
            }

            bool focused = Host?.FocusedElement == _headerCells[column];

            _columns[column].Hidden = hidden;

            BuildHeader();
            FitWidth();

            if (focused)
            {
                Focus();
            }

            Rebuild();

            return true;
        }

        private int NextShown(int from, int direction)
        {
            for (int i = from + direction; i >= 0 && i < _columns.Count; i += direction)
            {
                if (!_columns[i].Hidden)
                {
                    return i;
                }
            }

            return -1;
        }

        public bool IsMovingColumn => _movingColumn >= 0;

        public bool MoveColumn(int from, int to)
        {
            if (from < 0 || from >= _columns.Count || to < 0 || to >= _columns.Count || from == to)
            {
                return false;
            }

            if (IsEditing)
            {
                CommitEdit(false);
            }

            if (IsChoosing)
            {
                _choices.Close();
            }

            DataColumn sorted = _sorted >= 0 && _sorted < _columns.Count ? _columns[_sorted] : null;
            bool focused = Host?.FocusedElement is DataGridHeaderCell;
            DataColumn column = _columns[from];

            _columns.RemoveAt(from);
            _columns.Insert(to, column);

            _sorted = sorted == null ? -1 : _columns.IndexOf(sorted);

            BuildHeader();

            if (focused)
            {
                Rove(to);
                Host.Focus(_headerCells[to]);
            }

            Rebuild();

            ColumnMoved?.Invoke(this, new ReorderEventArgs(from, to));

            return true;
        }

        public bool MoveItem(int from, int to) => MoveItems(new[] { from }, to);

        public bool MoveItems(IReadOnlyList<int> indices, int to)
        {
            if (!CanReorder || indices == null || indices.Count == 0)
            {
                return false;
            }

            var args = new ReorderEventArgs(indices, to);

            for (int i = 0; i < args.Count; i++)
            {
                if (args.Indices[i] < 0 || args.Indices[i] >= _view.Count || (i > 0 && args.Indices[i] == args.Indices[i - 1]))
                {
                    return false;
                }
            }

            if (to < 0 || to + args.Count > _view.Count || !ReorderEventArgs.Changes(args.Indices, to))
            {
                return false;
            }

            Reordered?.Invoke(this, args);
            Rebuild();

            _body.Announce(args, _view.Count, MoveAnnouncement);

            return true;
        }

        public Func<ReorderEventArgs, int, string> MoveAnnouncement { get; set; } = (move, total) => move.Describe(total);

        private void OnBodyReordered(object sender, ReorderEventArgs args) => MoveItems(args.Indices, args.To);

        private IReadOnlyList<int> SelectedIndices()
        {
            var indices = new List<int>();

            for (int i = 0; i < _view.Count; i++)
            {
                if (_selection.Contains(_view[i]))
                {
                    indices.Add(i);
                }
            }

            return indices;
        }

        private IReadOnlyList<int> GroupOf(int index)
        {
            if (index < 0 || index >= _view.Count || !_selection.Contains(_view[index]))
            {
                return new[] { index };
            }

            return SelectedIndices();
        }

        private void MoveSelection(int direction)
        {
            IReadOnlyList<int> group = GroupOf(_selection.Current);

            if (group.Count == 0 || group[0] < 0)
            {
                return;
            }

            int gap = direction > 0 ? group[group.Count - 1] + 2 : group[0] - 1;

            if (gap < 0 || gap > _view.Count)
            {
                return;
            }

            if (MoveItems(group, ReorderEventArgs.Landing(group, gap)))
            {
                _body.ScrollIntoView(_selection.Current);
            }
        }

        public Func<object, bool> Accepts
        {
            get => _body.Accepts;
            set => _body.Accepts = value;
        }

        private Func<IReadOnlyList<object>, object> _dragOffer;

        public Func<IReadOnlyList<object>, object> DragOffer
        {
            get => _dragOffer;
            set
            {
                _dragOffer = value;
                _body.DragOffer = value == null ? null : new Func<int, object>(Offer);
            }
        }

        private object Offer(int index)
        {
            if (_dragOffer == null || index < 0 || index >= _view.Count)
            {
                return null;
            }

            object item = _view[index];

            if (_selection.Contains(item))
            {
                return _dragOffer(new List<object>(_selection.Items));
            }

            return _dragOffer(new[] { item });
        }

        private void OnBodyDropped(object sender, ListDropEventArgs args)
        {
            ItemDropped?.Invoke(this, args);
            Rebuild();
        }

        public void Select(int index) => _selection.Select(index);

        public bool MultiSelect
        {
            get => _selection.Multiple;
            set => _selection.Multiple = value;
        }

        public IReadOnlyList<object> SelectedItems => _selection.Items;

        public bool IsSelected(object item) => _selection.Contains(item);

        public void ToggleSelection(int index) => _selection.Toggle(index);

        public void SelectRange(int index) => _selection.Range(index);

        public void SelectAll() => _selection.All();

        private void OnSelectionMoved(int index)
        {
            _body.Refresh();

            if (index >= 0)
            {
                _body.ScrollIntoView(index);
            }

            SelectionChanged?.Invoke(this, EventArgs.Empty);
        }

        bool IAccessibleSelection.CanSelectMultiple => _selection.Multiple;

        bool IAccessibleSelection.IsSelectable(VisualElement item) => item is DataGridRow;

        bool IAccessibleSelection.AddToSelection(VisualElement item)
            => _selection.Add(IndexOf((item as DataGridRow)?.Item));

        bool IAccessibleSelection.RemoveFromSelection(VisualElement item)
            => _selection.Remove(IndexOf((item as DataGridRow)?.Item));

        int IAccessibleTable.RowCount => _view.Count + 1;

        int IAccessibleTable.ColumnCount => VisibleIndexOf(_columns.Count);

        private int VisibleIndexOf(int column)
        {
            if (column < 0 || (column < _columns.Count && _columns[column].Hidden))
            {
                return -1;
            }

            int shown = 0;

            for (int i = 0; i < column && i < _columns.Count; i++)
            {
                if (!_columns[i].Hidden)
                {
                    shown++;
                }
            }

            return shown;
        }

        int IAccessibleTable.RowIndexOf(VisualElement row)
        {
            if (row == _header)
            {
                return 0;
            }

            int index = IndexOf((row as DataGridRow)?.Item);

            return index < 0 ? -1 : index + 1;
        }

        int IAccessibleTable.ColumnIndexOf(VisualElement cell)
        {
            if (cell is DataGridHeaderCell header)
            {
                return VisibleIndexOf(_headerCells.IndexOf(header));
            }

            if (cell?.Parent is DataGridRow row)
            {
                for (int i = 0; i < row.Cells.Count; i++)
                {
                    if (row.Cells[i] == cell)
                    {
                        return VisibleIndexOf(i);
                    }
                }
            }

            return -1;
        }

        public void Refresh() => Rebuild();

        public bool IsEditing => _editItem != null;

        public int EditingColumn => _editItem == null ? -1 : _editColumn;

        public object EditingItem => _editItem;

        public TextField Editor => _editor;

        public void BeginEdit(int index, int column)
        {
            if (index < 0 || index >= _view.Count || column < 0 || column >= _columns.Count
                || !_columns[column].IsEditable || !IsEnabled)
            {
                return;
            }

            if (IsEditing)
            {
                CommitEdit(false);
                index = IndexOf(ItemAt(index));
            }

            Select(index);

            object item = _view[index];
            DataColumn edited = _columns[column];

            IReadOnlyList<string> choices = edited.IsChoice ? edited.ChoicesFor(item) : null;

            if (choices != null)
            {
                if (choices.Count > 0)
                {
                    OpenChoices(index, column, choices);
                }

                return;
            }

            EnsureEditor();

            _editItem = item;
            _editColumn = column;
            _focusEditor = true;

            _editor.Text = edited.Value?.Invoke(item) ?? RealisedCellText(index, column) ?? string.Empty;

            DataGridRow row = RealisedRow(index);

            if (row != null)
            {
                Place(row.CellAt(column));
            }

            _body.Refresh();
        }

        public void CommitEdit() => CommitEdit(true);

        public void CancelEdit()
        {
            if (!IsEditing)
            {
                return;
            }

            EndEdit();
            Rebuild();
            Focus();
        }

        private void CommitEdit(bool refocus)
        {
            if (!IsEditing)
            {
                return;
            }

            object item = _editItem;
            DataColumn column = _columns[_editColumn];
            string text = _editor.Text ?? string.Empty;

            EndEdit();

            column.Commit(item, text);

            Rebuild();

            if (refocus)
            {
                Focus();
            }
        }

        private void EndEdit()
        {
            _editItem = null;
            _focusEditor = false;

            _editor?.Parent?.RemoveChild(_editor);
        }

        private void EnsureEditor()
        {
            if (_editor != null)
            {
                return;
            }

            _editor = new TextField { TypeName = EDITOR };
            _editor.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Weight, Value = 1 };
            _editor.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Weight, Value = 1 };

            _editor.KeyDown += OnEditorKeyDown;
            _editor.LostFocus += OnEditorLostFocus;
            _editor.PointerDoubleClick += (sender, args) => args.Handled = true;
        }

        private void Place(VisualElement cell)
        {
            cell.Text = null;

            if (_editor.Parent != cell)
            {
                Unplace();
                cell.AddChild(_editor);
            }

            if (_contents.TryGetValue(cell, out CellContent content) && content.Element.Parent == cell)
            {
                cell.RemoveChild(content.Element);
            }

            if (_focusEditor && Host != null)
            {
                _focusEditor = false;
                Host.Focus(_editor);
                _editor.SelectAll();
            }
        }

        private void Unplace()
        {
            if (_editor.Parent == null)
            {
                return;
            }

            if (IsEditing && Host != null && Host.FocusedElement == _editor)
            {
                _focusEditor = true;
            }

            _editor.Parent.RemoveChild(_editor);
        }

        protected override VisualElement ContextAnchor => RealisedRow(_selection.Current);

        private DataGridRow RealisedRow(int index)
        {
            object item = ItemAt(index);

            if (item == null)
            {
                return null;
            }

            foreach (VisualElement element in _body.RealisedRows)
            {
                if (element is DataGridRow row && ReferenceEquals(row.Item, item))
                {
                    return row;
                }
            }

            return null;
        }

        private string RealisedCellText(int index, int column)
        {
            DataGridRow row = RealisedRow(index);

            return row == null || column >= row.Cells.Count ? null : row.CellAt(column).Text;
        }

        private int NextEditable(int from, int direction)
        {
            for (int i = from + direction; i >= 0 && i < _columns.Count; i += direction)
            {
                if (_columns[i].IsEditable)
                {
                    return i;
                }
            }

            return -1;
        }

        private void OnEditorKeyDown(object sender, KeyEventArgs args)
        {
            switch (args.Key)
            {
                case Key.Enter:
                    args.Handled = true;
                    CommitEdit(true);
                    break;

                case Key.Escape:
                    args.Handled = true;
                    CancelEdit();
                    break;

                case Key.Tab:
                    args.Handled = true;
                    MoveEdit((args.Modifiers & KeyModifiers.Shift) != 0 ? -1 : 1);
                    break;
            }
        }

        private void MoveEdit(int direction)
        {
            object item = _editItem;
            int next = NextEditable(_editColumn, direction);

            if (next < 0)
            {
                CommitEdit(true);
                return;
            }

            CommitEdit(false);
            BeginEdit(IndexOf(item), next);
        }

        private void OnEditorLostFocus(object sender, EventArgs args)
        {
            Host?.Post(() =>
            {
                if (IsEditing && Host?.FocusedElement != _editor)
                {
                    CommitEdit(false);
                }
            });
        }

        internal static void SizeCell(VisualElement cell, DataColumn column)
        {
            if (column == null || column.Hidden)
            {
                cell.Styles.Visibility = new VisibilityStyleDescriptor
                {
                    Value = Visibility.Hidden
                };

                cell.Styles.Width = new WidthStyleDescriptor
                {
                    Unit = SizeUnit.Pixels,
                    Value = 0
                };

                return;
            }

            cell.Styles.Visibility = new VisibilityStyleDescriptor
            {
                Value = Visibility.Visible
            };

            cell.Styles.Width = column.Width > 0
                ? new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = column.Width }
                : new WidthStyleDescriptor { Unit = SizeUnit.Weight, Value = 1 };
        }

        private void BuildHeader()
        {
            while (_headerCells.Count < _columns.Count)
            {
                var cell = new DataGridHeaderCell();

                cell.PointerDown += OnHeaderDown;
                cell.PointerLongPress += OnHeaderLongPress;
                cell.PointerClick += OnHeaderClick;
                cell.PointerMove += OnHeaderMove;
                cell.PointerLeave += OnHeaderLeave;
                cell.PointerDragStart += OnHeaderDragStart;
                cell.PointerDrag += OnHeaderDrag;
                cell.PointerDragEnd += OnHeaderDragEnd;
                cell.KeyDown += OnHeaderKeyDown;
                cell.GotFocus += OnHeaderFocused;

                _headerCells.Add(cell);
                _header.AddChild(cell);
            }

            for (int i = 0; i < _headerCells.Count; i++)
            {
                DataGridHeaderCell cell = _headerCells[i];
                DataColumn column = i < _columns.Count ? _columns[i] : null;

                SizeCell(cell, column);
                cell.Invalidate();

                cell.SetHeader(column?.Header);
                cell.SetSort(false, false);
                cell.Focusable = column != null && !column.Hidden && (column.IsSortable || column.Resizable);
            }

            _headerFrozen.Sync(_headerCells, _columns, _frozenColumns, _body.ScrollX, true);

            _headerStop = -1;
            Rove(NextHeader(-1, 1));
        }

        private const float KEY_RESIZE = 10;

        private int _headerStop = -1;

        private int NextHeader(int from, int direction)
        {
            for (int i = from + direction; i >= 0 && i < _headerCells.Count; i += direction)
            {
                if (_headerCells[i].Focusable)
                {
                    return i;
                }
            }

            return -1;
        }

        private void Rove(int stop)
        {
            if (stop < 0)
            {
                return;
            }

            _headerStop = stop;

            for (int i = 0; i < _headerCells.Count; i++)
            {
                _headerCells[i].TabIndex = i == stop ? 0 : -1;
            }
        }

        private void OnHeaderFocused(object sender, EventArgs args)
            => Rove(_headerCells.IndexOf(sender as DataGridHeaderCell));

        private void OnHeaderKeyDown(object sender, KeyEventArgs args)
        {
            int index = _headerCells.IndexOf(sender as DataGridHeaderCell);

            if (index < 0 || index >= _columns.Count)
            {
                return;
            }

            DataColumn column = _columns[index];
            bool control = (args.Modifiers & KeyModifiers.Control) != 0;

            switch (args.Key)
            {
                case Key.Enter:
                case Key.Space:
                    if (column.IsSortable)
                    {
                        args.Handled = true;
                        SortBy(index);
                    }

                    break;

                case Key.Left:
                case Key.Right:
                    args.Handled = true;

                    int direction = args.Key == Key.Left ? -1 : 1;

                    if ((args.Modifiers & KeyModifiers.Alt) != 0)
                    {
                        int beside = NextShown(index, direction);

                        if (ColumnsReorderable && beside >= 0)
                        {
                            MoveColumn(index, beside);
                        }

                        break;
                    }

                    if (control)
                    {
                        if (column.Resizable)
                        {
                            float width = column.Width > 0 ? column.Width : _headerCells[index].ActualWidth;

                            ResizeColumn(index, width + (direction * KEY_RESIZE));
                        }

                        break;
                    }

                    int next = NextHeader(index, direction);

                    if (next >= 0)
                    {
                        Rove(next);
                        Host?.Focus(_headerCells[next]);
                    }

                    break;
            }
        }

        private void Rebuild()
        {
            _view.Clear();

            if (_items != null)
            {
                foreach (object item in _items)
                {
                    _view.Add(item);
                }
            }

            if (_sorted >= 0 && _sorted < _columns.Count)
            {
                Comparison<object> compare = _columns[_sorted].Compare;

                _view.Sort(_descending ? (a, b) => compare(b, a) : compare);
            }

            _selection.Rebuilt();
            _body.Reorderable = CanReorder;
            _body.MarksDropGap = _sorted < 0;

            for (int i = 0; i < _headerCells.Count; i++)
            {
                _headerCells[i].SetSort(i == _sorted, i == _sorted && _descending);
            }

            _body.Refresh();
        }

        private int IndexOf(object item)
        {
            if (item == null)
            {
                return -1;
            }

            for (int i = 0; i < _view.Count; i++)
            {
                if (ReferenceEquals(_view[i], item))
                {
                    return i;
                }
            }

            return -1;
        }

        private VisualElement CreateRow()
        {
            var row = new DataGridRow();

            row.PointerClick += OnRowClick;
            row.PointerDoubleClick += OnRowDoubleClick;
            row.ContextRequested += OnRowContext;

            return row;
        }

        private void BindRow(VisualElement element, int index)
        {
            var row = (DataGridRow)element;
            object item = _view[index];

            row.Item = item;
            row.Fit(_columns, _frozenColumns, _body.ScrollX);

            if (IsChoosing && ReferenceEquals(item, _choiceItem) && _choiceColumn < row.Cells.Count)
            {
                _choices.AnchorElement = row.CellAt(_choiceColumn);
            }
            bool selected = _selection.Contains(item);

            row.ToggleState(DataGridRow.SELECTED, selected);

            for (int i = 0; i < row.Cells.Count; i++)
            {
                row.CellAt(i).ToggleState(DataGridRow.SELECTED, selected && row.IsFrozen(i));
            }

            for (int i = 0; i < _columns.Count; i++)
            {
                if (_columns[i].Hidden)
                {
                    continue;
                }

                VisualElement cell = row.CellAt(i);

                FitCheck(cell, _columns[i], item);

                VisualElement content = FitContent(cell, _columns[i]);

                _columns[i].Bind?.Invoke(content ?? cell, item);
            }

            if (_editor == null)
            {
                return;
            }

            if (IsEditing && ReferenceEquals(item, _editItem) && _editColumn < row.Cells.Count)
            {
                Place(row.CellAt(_editColumn));
                return;
            }

            if (_editor.Parent != null && _editor.Parent.Parent == row)
            {
                Unplace();

                Host?.Post(() =>
                {
                    if (IsEditing && _editor.Parent == null)
                    {
                        CommitEdit(false);
                    }
                });
            }
        }

        public bool IsChoosing => _choices != null && _choices.Open;

        public Menu ChoiceMenu => _choices;

        public TextField ChoiceFilter => _choiceFilter;

        public string ChoiceFilterPlaceholder { get; set; } = "Filter";

        private void OpenChoices(int index, int column, IReadOnlyList<string> choices)
        {
            if (_choices == null)
            {
                _choices = new Menu();
                _choices.ItemInvoked += OnChoiceInvoked;
                _choices.Closed += OnChoicesClosed;
                _choices.Panel.KeyDown += OnChoicePanelKeyDown;
                _choices.Panel.TextInput += OnChoicePanelTextInput;
                AddChild(_choices);
            }

            _choices.Close();

            foreach (VisualElement stale in new List<VisualElement>(_choices.Panel.ChildElements))
            {
                _choices.Panel.RemoveChild(stale);
            }

            _choiceEntries.Clear();
            _choiceWidthKept = false;
            _choices.Panel.Styles.MinWidth = null;

            object item = _view[index];
            DataColumn choosing = _columns[column];
            string current = choosing.Value?.Invoke(item) ?? RealisedCellText(index, column);
            MenuItem focused = null;
            bool filtering = choosing.FilterChoices;

            if (filtering)
            {
                PlaceChoiceFilter();
            }

            foreach (string choice in choices)
            {
                var entry = new MenuItem { Text = choice };

                if (choice == current)
                {
                    entry.Selected = true;
                    focused = entry;
                }

                _choiceEntries.Add(entry);
                _choices.AddChild(entry);
                focused = focused ?? entry;
            }

            if (filtering)
            {
                focused = null;
            }

            _choiceItem = item;
            _choiceColumn = column;

            DataGridRow row = RealisedRow(index);

            _choices.AnchorElement = row == null ? (VisualElement)this : row.CellAt(column);
            _choices.Styles.AnchorPlacement = new AnchorPlacementStyleDescriptor
            {
                Side = AnchorSide.Below,
                Align = AnchorAlign.Start
            };
            _choices.Open = true;

            if (filtering)
            {
                _choiceFilter.Focus();
            }
            else
            {
                focused?.Focus();
            }
        }

        private void PlaceChoiceFilter()
        {
            if (_choiceFilter == null)
            {
                _choiceFilter = new TextField { TypeName = CHOICE_FILTER };
                _choiceFilter.TextChanged += OnChoiceFilterChanged;
                _choiceFilter.KeyDown += OnChoiceFilterKeyDown;
            }

            _choiceFilter.Placeholder = ChoiceFilterPlaceholder;
            _choiceFilter.Label = ChoiceFilterPlaceholder;
            _choiceFilter.Text = "";
            _choices.Panel.AddChild(_choiceFilter);
        }

        private bool IsFilteringChoices => _choiceFilter != null && _choiceFilter.Parent == _choices?.Panel;

        private void OnChoiceFilterChanged(object sender, EventArgs args)
        {
            if (!IsFilteringChoices)
            {
                return;
            }

            if (!_choiceWidthKept && _choices.Panel.ActualWidth > 0)
            {
                _choiceWidthKept = true;
                _choices.Panel.Styles.MinWidth = new MinWidthStyleDescriptor
                {
                    Unit = SizeUnit.Pixels,
                    Value = _choices.Panel.ActualWidth
                };
            }

            string wanted = _choiceFilter.Text ?? "";

            foreach (MenuItem entry in _choiceEntries)
            {
                if (entry.Parent != null)
                {
                    _choices.Panel.RemoveChild(entry);
                }
            }

            foreach (MenuItem entry in _choiceEntries)
            {
                if (wanted.Length == 0
                    || entry.Text.IndexOf(wanted, StringComparison.CurrentCultureIgnoreCase) >= 0)
                {
                    _choices.Panel.AddChild(entry);
                }
            }

            _choices.Panel.Invalidate();
        }

        private MenuItem FirstShownChoice()
        {
            foreach (VisualElement child in _choices.Panel.ChildElements)
            {
                if (child is MenuItem entry && entry.IsEnabled)
                {
                    return entry;
                }
            }

            return null;
        }

        private void OnChoiceFilterKeyDown(object sender, KeyEventArgs args)
        {
            if (args.Handled || args.Modifiers != KeyModifiers.None || !IsFilteringChoices)
            {
                return;
            }

            MenuItem first = FirstShownChoice();

            if (args.Key == Key.Down)
            {
                args.Handled = true;
                first?.Focus();
            }
            else if (args.Key == Key.Enter)
            {
                args.Handled = true;
                first?.PerformClick();
            }
        }

        private void OnChoicePanelKeyDown(object sender, KeyEventArgs args)
        {
            if (args.Handled || args.Key != Key.Up || args.Modifiers != KeyModifiers.None || !IsFilteringChoices)
            {
                return;
            }

            MenuItem first = FirstShownChoice();

            if (first != null && Host?.FocusedElement == first)
            {
                args.Handled = true;
                _choiceFilter.Focus();
            }
        }

        private void OnChoicePanelTextInput(object sender, TextInputEventArgs args)
        {
            if (args.Handled || !IsFilteringChoices || Host?.FocusedElement == _choiceFilter)
            {
                return;
            }

            args.Handled = true;
            _choiceFilter.Focus();
            _choiceFilter.Insert(args.Text);
        }

        private void OnChoiceInvoked(object sender, MenuItemEventArgs args)
        {
            object item = _choiceItem;
            int column = _choiceColumn;

            if (item == null || column < 0 || column >= _columns.Count || IndexOf(item) < 0)
            {
                return;
            }

            _columns[column].Commit(item, args.Item.Text);
            Rebuild();
        }

        private void OnChoicesClosed(object sender, EventArgs args)
        {
            _choiceItem = null;
            _choiceColumn = -1;

            VisualElement focused = Host?.FocusedElement;

            for (VisualElement walked = focused; walked != null; walked = walked.Parent)
            {
                if (walked == _choices)
                {
                    Focus();
                    return;
                }
            }
        }

        private static DataGridCheckBox CheckIn(VisualElement cell)
        {
            foreach (VisualElement child in cell.ChildElements)
            {
                if (child is DataGridCheckBox check)
                {
                    return check;
                }
            }

            return null;
        }

        private sealed class CellContent
        {
            internal DataColumn Column;
            internal VisualElement Element;
        }

        private readonly Dictionary<VisualElement, CellContent> _contents = new();

        public VisualElement ContentOf(DataGridRow row, int column)
        {
            if (row == null || column < 0 || column >= row.Cells.Count)
            {
                return null;
            }

            return _contents.TryGetValue(row.CellAt(column), out CellContent content) ? content.Element : null;
        }

        private VisualElement FitContent(VisualElement cell, DataColumn column)
        {
            _contents.TryGetValue(cell, out CellContent fitted);

            if (column.Create == null)
            {
                if (fitted != null)
                {
                    fitted.Element.Parent?.RemoveChild(fitted.Element);
                    _contents.Remove(cell);
                }

                return null;
            }

            if (fitted != null && fitted.Column != column)
            {
                fitted.Element.Parent?.RemoveChild(fitted.Element);
                fitted = null;
            }

            if (fitted == null)
            {
                VisualElement element = column.Create();

                if (element == null)
                {
                    _contents.Remove(cell);

                    return null;
                }

                fitted = new CellContent { Column = column, Element = element };
                _contents[cell] = fitted;
            }

            if (fitted.Element.Parent == null && (_editor == null || _editor.Parent != cell))
            {
                cell.InsertChild(0, fitted.Element);
            }

            return fitted.Element;
        }

        private void FitCheck(VisualElement cell, DataColumn column, object item)
        {
            DataGridCheckBox check = CheckIn(cell);

            if (!column.IsCheck)
            {
                check?.Parent?.RemoveChild(check);
                return;
            }

            if (check == null)
            {
                check = new DataGridCheckBox();
                check.CheckedChanged += OnCheckToggled;
                cell.AddChild(check);
            }

            check.Checked = column.Checked(item);
            check.Enabled = column.IsToggleable;
        }

        private void OnCheckToggled(object sender, EventArgs args)
        {
            var check = (CheckBox)sender;
            VisualElement cell = check.Parent;

            if (!(cell?.Parent is DataGridRow row))
            {
                return;
            }

            int column = -1;

            for (int i = 0; i < row.Cells.Count && i < _columns.Count; i++)
            {
                if (row.Cells[i] == cell)
                {
                    column = i;
                }
            }

            if (column < 0 || !_columns[column].IsToggleable || IndexOf(row.Item) < 0)
            {
                return;
            }

            _columns[column].Toggle(row.Item, check.Checked);
            _body.Refresh();
        }

        private int FirstToggleable()
        {
            for (int i = 0; i < _columns.Count; i++)
            {
                if (_columns[i].IsToggleable)
                {
                    return i;
                }
            }

            return -1;
        }

        public void ToggleSelected(int column)
        {
            if (column < 0 || column >= _columns.Count || !_columns[column].IsToggleable
                || _selection.CurrentItem == null)
            {
                return;
            }

            DataColumn toggled = _columns[column];
            bool target = !toggled.Checked(_selection.CurrentItem);

            foreach (object item in _selection.Items)
            {
                toggled.Toggle(item, target);
            }

            _body.Refresh();
        }

        private void OnRowDoubleClick(object sender, PointerEventArgs args)
        {
            if (!(sender is DataGridRow row))
            {
                return;
            }

            if (Invoke(row.Item))
            {
                args.Handled = true;
                return;
            }

            for (VisualElement cell = args.Source; cell != null; cell = cell.Parent)
            {
                if (cell.Parent != row)
                {
                    continue;
                }

                int column = -1;

                for (int i = 0; i < row.Cells.Count; i++)
                {
                    if (row.Cells[i] == cell)
                    {
                        column = i;
                    }
                }

                if (column >= 0 && column < _columns.Count && _columns[column].IsEditable)
                {
                    args.Handled = true;
                    BeginEdit(IndexOf(row.Item), column);
                }

                return;
            }
        }

        private void OnRowContext(object sender, ContextEventArgs args)
        {
            object item = (sender as DataGridRow)?.Item;
            int index = IndexOf(item);

            if (index < 0)
            {
                return;
            }

            if (!_selection.Contains(item))
            {
                _selection.Click(index, KeyModifiers.None, Host?.AcceleratorModifier ?? KeyModifiers.Control);
            }

            Focus();
        }

        private void OnRowClick(object sender, PointerEventArgs args)
        {
            int index = IndexOf((sender as DataGridRow)?.Item);

            if (index < 0)
            {
                return;
            }

            args.Handled = true;

            _selection.Click(index, args.Modifiers, Host?.AcceleratorModifier ?? KeyModifiers.Control);
            Focus();
        }

        private void OnHeaderClick(object sender, PointerEventArgs args)
        {
            int index = _headerCells.IndexOf(sender as DataGridHeaderCell);

            if (index < 0)
            {
                return;
            }

            args.Handled = true;

            if (_resized)
            {
                _resized = false;

                return;
            }

            SortBy(index);
        }

        public void ResizeColumn(int column, float width)
        {
            if (column < 0 || column >= _columns.Count)
            {
                return;
            }

            DataColumn resized = _columns[column];

            resized.Width = width < resized.MinWidth ? resized.MinWidth : width;

            SizeCell(_headerCells[column], resized);
            _headerCells[column].Invalidate();
            _headerFrozen.Sync(_headerCells, _columns, _frozenColumns, _body.ScrollX, true);

            FitWidth();
            _body.Refresh();
        }

        private bool AtEdge(DataGridHeaderCell cell, float x)
        {
            int index = _headerCells.IndexOf(cell);

            return index >= 0 && index < _columns.Count && _columns[index].Resizable
                && x + _body.ScrollX >= cell.ContentX + cell.ContentWidth - EDGE_GRIP;
        }

        private int ColumnGapAt(float x)
        {
            float laid = x + _body.ScrollX;

            for (int i = 0; i < _columns.Count && i < _headerCells.Count; i++)
            {
                DataGridHeaderCell cell = _headerCells[i];

                if (laid < cell.ContentX + cell.ContentWidth / 2)
                {
                    return i;
                }
            }

            return _columns.Count;
        }

        private void OnHeaderDown(object sender, PointerEventArgs args)
        {
            _resized = false;
            _armedHeader = null;
        }

        private void OnHeaderLongPress(object sender, PointerEventArgs args)
        {
            if (!ColumnsReorderable || args.Kind != PointerKind.Touch || !(sender is DataGridHeaderCell cell))
            {
                return;
            }

            args.Handled = true;
            _armedHeader = cell;
        }

        private void OnHeaderMove(object sender, PointerEventArgs args)
        {
            if (sender is DataGridHeaderCell cell && _resizing < 0 && _movingColumn < 0)
            {
                cell.ToggleState(DataGridHeaderCell.EDGE, AtEdge(cell, args.X));
            }
        }

        private void Carry(DataGridHeaderCell cell, float offset)
        {
            cell.Styles.Transform = offset == 0
                ? new TransformStyleDescriptor()
                : new TransformStyleDescriptor
                {
                    Operations = new List<TransformOperation>
                    {
                        new TransformOperation { Kind = TransformKind.Translate, X = offset, Y = 0 }
                    }
                };

            cell.Invalidate();
        }

        private void OnHeaderLeave(object sender, PointerEventArgs args)
        {
            if (sender is DataGridHeaderCell cell && _resizing < 0)
            {
                cell.ToggleState(DataGridHeaderCell.EDGE, false);
            }
        }

        private void OnHeaderDragStart(object sender, DragEventArgs args)
        {
            if (!(sender is DataGridHeaderCell cell))
            {
                return;
            }

            int index = _headerCells.IndexOf(cell);

            if (!AtEdge(cell, args.X - args.TotalX))
            {
                if (!ColumnsReorderable || index < 0 || index >= _columns.Count || _columns.Count < 2
                    || (args.Kind == PointerKind.Touch && !ReferenceEquals(_armedHeader, cell)))
                {
                    return;
                }

                args.Handled = true;

                _movingColumn = index;
                _resized = true;
                cell.ToggleState(DataGridHeaderCell.DRAGGING, true);
                Carry(cell, args.TotalX);

                return;
            }

            args.Handled = true;

            _resizing = index;
            _resizeFrom = cell.ActualWidth;
            _resized = true;
        }

        private void OnHeaderDrag(object sender, DragEventArgs args)
        {
            if (_movingColumn >= 0)
            {
                args.Handled = true;
                Carry(_headerCells[_movingColumn], args.TotalX);

                return;
            }

            if (_resizing < 0)
            {
                return;
            }

            args.Handled = true;

            ResizeColumn(_resizing, _resizeFrom + args.TotalX);
        }

        private void OnHeaderDragEnd(object sender, DragEventArgs args)
        {
            if (_movingColumn >= 0)
            {
                int from = _movingColumn;
                int gap = ColumnGapAt(args.X);
                DataGridHeaderCell cell = _headerCells[from];

                _movingColumn = -1;
                cell.ToggleState(DataGridHeaderCell.DRAGGING, false);
                Carry(cell, 0);

                MoveColumn(from, gap > from ? gap - 1 : gap);

                return;
            }

            if (_resizing < 0)
            {
                return;
            }

            _headerCells[_resizing].ToggleState(DataGridHeaderCell.EDGE, false);
            _resizing = -1;
        }

        private readonly TypeAhead _typeAhead = new TypeAhead();

        public Func<object, string> SearchText { get; set; }

        private Func<object, string> Searched()
        {
            if (SearchText != null)
            {
                return SearchText;
            }

            foreach (DataColumn column in _columns)
            {
                if (!column.Hidden && column.Value != null)
                {
                    return column.Value;
                }
            }

            return null;
        }

        private void OnTypeAhead(object sender, TextInputEventArgs args)
        {
            Func<object, string> searched = Searched();

            if (args.Handled || searched == null || _view.Count == 0 || IsEditing || IsChoosing)
            {
                return;
            }

            int to = _typeAhead.Next(args.Text, _selection.Current, _view.Count,
                index => searched(_view[index]), Host?.Scheduler);

            if (to < 0)
            {
                return;
            }

            args.Handled = true;
            _selection.Walk(to, KeyModifiers.None);
        }

        private void OnKeyDown(object sender, KeyEventArgs args)
        {
            if (IsEditing || IsChoosing)
            {
                return;
            }

            if (_typeAhead.Continues(args))
            {
                args.Handled = true;
                return;
            }

            if ((args.Key == Key.Up || args.Key == Key.Down) && args.Modifiers == KeyModifiers.Alt && CanReorder)
            {
                args.Handled = true;

                MoveSelection(args.Key == Key.Down ? 1 : -1);

                return;
            }

            if (args.Key == Key.Enter && args.Modifiers == KeyModifiers.None && Invoke(ItemAt(_selection.Current)))
            {
                args.Handled = true;
                return;
            }

            switch (args.Key)
            {
                case Key.F2:
                case Key.Enter:
                    int column = NextEditable(-1, 1);

                    if (_selection.Current >= 0 && column >= 0)
                    {
                        args.Handled = true;
                        BeginEdit(_selection.Current, column);
                    }

                    break;

                case Key.Down:
                    args.Handled = true;
                    _selection.Walk(Math.Min(_selection.Current + 1, _view.Count - 1), args.Modifiers);
                    break;

                case Key.Up:
                    args.Handled = true;
                    _selection.Walk(_selection.Current <= 0 ? 0 : _selection.Current - 1, args.Modifiers);
                    break;

                case Key.Home:
                    args.Handled = true;
                    _selection.Walk(0, args.Modifiers);
                    break;

                case Key.End:
                    args.Handled = true;
                    _selection.Walk(_view.Count - 1, args.Modifiers);
                    break;

                case Key.A:
                    if (_selection.Multiple && (args.Modifiers & (Host?.AcceleratorModifier ?? KeyModifiers.Control)) != 0)
                    {
                        args.Handled = true;
                        SelectAll();
                    }

                    break;

                case Key.Left:
                case Key.Right:
                    if (args.Modifiers == KeyModifiers.None && ColumnsWidth > _body.ContentWidth)
                    {
                        args.Handled = true;
                        ScrollColumns(args.Key == Key.Right ? SCROLL_STEP : -SCROLL_STEP);
                    }

                    break;

                case Key.Space:
                    int toggleable = FirstToggleable();

                    if (toggleable >= 0 && _selection.Current >= 0 && args.Modifiers == KeyModifiers.None)
                    {
                        args.Handled = true;
                        ToggleSelected(toggleable);
                    }

                    break;
            }
        }
    }
}
