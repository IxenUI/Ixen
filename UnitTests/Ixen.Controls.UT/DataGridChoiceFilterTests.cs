using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Linq;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class DataGridChoiceFilterTests
    {
        private static readonly string[] Genres =
            { "Rock", "Pop", "Jazz", "Blues", "Folk", "Progressive rock", "Hip hop" };

        private VisualElement _root;
        private DataGrid _grid;
        private List<Task> _albums;
        private IxenSurface _surface;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _albums = new List<Task>
            {
                new Task { Title = "Blue Train", Status = "Jazz" },
                new Task { Title = "Pink Moon", Status = "Folk" }
            };

            _grid = new DataGrid { Name = "grid", RowHeight = 28 };
            _grid.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 300 };
            _grid.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 200 };
            _grid.Body.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = 300 };
            _grid.Body.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = 160 };

            _root.AddChild(_grid);

            _grid.SetSource(_albums,
                new DataColumn
                {
                    Header = "Title",
                    Bind = (cell, item) => cell.Text = ((Task)item).Title
                },
                new DataColumn
                {
                    Header = "Genre",
                    Bind = (cell, item) => cell.Text = ((Task)item).Status,
                    Choices = Genres,
                    FilterChoices = true,
                    Commit = (item, genre) => ((Task)item).Status = genre
                },
                new DataColumn
                {
                    Header = "Mood",
                    Bind = (cell, item) => cell.Text = "Calm",
                    Choices = new[] { "Calm", "Loud" },
                    Commit = (item, mood) => { }
                });

            var registry = new StyleRegistry();

            registry.AddDefaults(new Ixen.StyleSheets.DefaultTheme_StyleSheet());

            _surface = new IxenSurface(_root) { Styles = registry };
            Layout();
        }

        private void Layout() => _surface.ComputeLayout(500, 500);

        private void Open()
        {
            _grid.BeginEdit(0, 1);
            Layout();
        }

        private void Key(Key key)
        {
            _surface.KeyDown(key, KeyModifiers.None);
            Layout();
        }

        private void Type(string text)
        {
            foreach (char letter in text)
            {
                _surface.TextInput(letter.ToString());
                Layout();
            }
        }

        private string[] Shown() => _grid.ChoiceMenu.Items.Select(item => item.Text).ToArray();

        [TestMethod]
        public void AFilteredColumnOpensWithTheFilterFocusedAndEveryChoiceShown()
        {
            Open();

            Assert.IsTrue(_grid.IsChoosing);
            Assert.IsNotNull(_grid.ChoiceFilter);
            Assert.AreSame(_grid.ChoiceMenu.Panel, _grid.ChoiceFilter.Parent);
            Assert.AreSame(_grid.ChoiceFilter, _surface.FocusedElement);
            Assert.AreEqual("Filter", _grid.ChoiceFilter.Placeholder);
            CollectionAssert.AreEqual(Genres, Shown());
            Assert.IsTrue(_grid.ChoiceMenu.Items.First(item => item.Text == "Jazz").Selected);
        }

        [TestMethod]
        public void TypingKeepsOnlyTheChoicesThatContainTheText()
        {
            Open();
            Type("RO");

            CollectionAssert.AreEqual(new[] { "Rock", "Progressive rock" }, Shown());
            Assert.AreSame(_grid.ChoiceFilter, _surface.FocusedElement);

            Key(Ixen.Core.Input.Key.Backspace);
            Key(Ixen.Core.Input.Key.Backspace);

            CollectionAssert.AreEqual(Genres, Shown(), "an empty filter shows everything again, in order");
        }

        [TestMethod]
        public void EnterTakesTheFirstChoiceLeft()
        {
            Open();
            Type("hop");
            Key(Ixen.Core.Input.Key.Enter);

            Assert.AreEqual("Hip hop", _albums[0].Status);
            Assert.IsFalse(_grid.IsChoosing);
            Assert.AreSame(_grid, _surface.FocusedElement);
        }

        [TestMethod]
        public void EnterWithNothingLeftChangesNothing()
        {
            Open();
            Type("zzz");
            Key(Ixen.Core.Input.Key.Enter);

            Assert.AreEqual(0, Shown().Length);
            Assert.AreEqual("Jazz", _albums[0].Status);
            Assert.IsTrue(_grid.IsChoosing);
        }

        [TestMethod]
        public void DownGoesToTheChoicesAndUpFromTheFirstComesBack()
        {
            Open();
            Type("o");
            Key(Ixen.Core.Input.Key.Down);

            Assert.AreEqual("Rock", ((MenuItem)_surface.FocusedElement).Text);

            Key(Ixen.Core.Input.Key.Down);

            Assert.AreEqual("Pop", ((MenuItem)_surface.FocusedElement).Text);

            Key(Ixen.Core.Input.Key.Up);
            Key(Ixen.Core.Input.Key.Up);

            Assert.AreSame(_grid.ChoiceFilter, _surface.FocusedElement);
        }

        [TestMethod]
        public void TypingOnAChoiceGoesOnFilteringRatherThanJumping()
        {
            Open();
            Type("o");
            Key(Ixen.Core.Input.Key.Down);
            Type("l");

            Assert.AreEqual("ol", _grid.ChoiceFilter.Text);
            Assert.AreSame(_grid.ChoiceFilter, _surface.FocusedElement);
            CollectionAssert.AreEqual(new[] { "Folk" }, Shown());
        }

        [TestMethod]
        public void TheListKeepsItsWidthWhileItShrinks()
        {
            Open();

            float before = _grid.ChoiceMenu.Panel.ActualWidth;

            Type("pop");

            CollectionAssert.AreEqual(new[] { "Pop" }, Shown());
            Assert.AreEqual(before, _grid.ChoiceMenu.Panel.ActualWidth, 0.5f);
        }

        [TestMethod]
        public void EscapeFromTheFilterClosesAndGivesTheFocusBack()
        {
            Open();
            Type("ja");
            Key(Ixen.Core.Input.Key.Escape);

            Assert.IsFalse(_grid.IsChoosing);
            Assert.AreSame(_grid, _surface.FocusedElement);
            Assert.AreEqual("Jazz", _albums[0].Status);
        }

        [TestMethod]
        public void OpeningAgainStartsWithAnEmptyFilter()
        {
            Open();
            Type("ja");
            Key(Ixen.Core.Input.Key.Escape);
            Open();

            Assert.AreEqual("", _grid.ChoiceFilter.Text);
            CollectionAssert.AreEqual(Genres, Shown());
        }

        [TestMethod]
        public void AColumnThatDoesNotFilterHasNoField()
        {
            Open();
            Key(Ixen.Core.Input.Key.Escape);

            _grid.BeginEdit(0, 2);
            Layout();

            Assert.IsTrue(_grid.IsChoosing);
            Assert.IsNull(_grid.ChoiceFilter.Parent, "the filter of another column is taken out");
            Assert.AreEqual("Calm", ((MenuItem)_surface.FocusedElement).Text);
        }

        [TestMethod]
        public void TheThemeDrawsTheFilterAsAField()
        {
            Open();

            Assert.AreEqual(28, _grid.ChoiceFilter.ActualHeight, 0.5f);
            Assert.IsTrue(_grid.ChoiceFilter.ActualWidth >= _grid.ChoiceMenu.Items.First().ActualWidth - 4.5f,
                "the field spans the list");
        }
    }
}
