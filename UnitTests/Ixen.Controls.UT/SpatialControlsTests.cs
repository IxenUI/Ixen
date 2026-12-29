using Ixen.Core;
using Ixen.Core.Input;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class SpatialControlsTests
    {
        private const int VIEWPORT = 400;

        private VisualElement _root;
        private VisualElement _below;
        private IxenSurface _surface;

        private static T Sized<T>(T element, float width, float height) where T : VisualElement
        {
            element.Styles.Width = new WidthStyleDescriptor { Unit = SizeUnit.Pixels, Value = width };
            element.Styles.Height = new HeightStyleDescriptor { Unit = SizeUnit.Pixels, Value = height };
            return element;
        }

        private void Build(params VisualElement[] above)
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };
            _root.AddChildren(above);
            _below = Sized(new Button { Name = "below", Text = "below" }, 100, 30);
            _root.AddChild(_below);
            _surface = new IxenSurface(_root) { Styles = new StyleRegistry(), SpatialNavigation = true };
            Layout();
        }

        private void Layout() => _surface.ComputeLayout(VIEWPORT, VIEWPORT);

        private void Press(Key key)
        {
            _surface.KeyDown(key, KeyModifiers.None);
            Layout();
        }

        [TestMethod]
        public void AHorizontalSliderKeepsLeftAndRightAndLetsDownLeave()
        {
            Slider slider = Sized(new Slider { Name = "seek", Maximum = 10 }, 200, 20);
            Build(slider);
            _surface.Focus(slider);

            Press(Key.Right);
            Assert.AreEqual(1f, slider.Value);
            Assert.AreEqual(slider, _surface.FocusedElement);

            Press(Key.Down);
            Assert.AreEqual(1f, slider.Value, "Down is the remote's way out of a seek bar, not a step back");
            Assert.AreEqual(_below, _surface.FocusedElement);
        }

        [TestMethod]
        public void OffTheSameSliderStillStepsOnDown()
        {
            Slider slider = Sized(new Slider { Name = "seek", Maximum = 10, Value = 5 }, 200, 20);
            Build(slider);
            _surface.SpatialNavigation = false;
            _surface.Focus(slider);

            Press(Key.Down);

            Assert.AreEqual(4f, slider.Value);
        }

        [TestMethod]
        public void RadioButtonsAreWalkedOneByOneWithoutBeingChecked()
        {
            RadioButton first = Sized(new RadioButton { Name = "first", Group = "size", Checked = true }, 100, 24);
            RadioButton second = Sized(new RadioButton { Name = "second", Group = "size" }, 100, 24);
            Build(first, second);
            _surface.Focus(first);

            Press(Key.Down);

            Assert.AreEqual(second, _surface.FocusedElement);
            Assert.IsTrue(first.Checked, "on a remote the centre key checks, the arrows only move");
            Assert.IsFalse(second.Checked);
        }

        [TestMethod]
        public void AFocusedSliderShowsItUnderTheTheme()
        {
            Slider slider = new Slider { Name = "seek", Maximum = 10 };
            Build(slider);
            var styles = new StyleRegistry();
            styles.AddLoadedDefaults();
            _surface.Styles = styles;
            Layout();

            SKColor before;

            using (SKBitmap frame = _surface.RenderToBitmap())
            {
                before = frame.GetPixel((int)(slider.X + slider.ActualWidth - 3), (int)(slider.Y + 2));
            }

            _surface.Focus(slider);
            Press(Key.Right);

            using (SKBitmap frame = _surface.RenderToBitmap())
            {
                Assert.AreNotEqual(before, frame.GetPixel((int)(slider.X + slider.ActualWidth - 3), (int)(slider.Y + 2)),
                    "the theme styles focus, so the framework's own ring is off: a slider without a rule of its own "
                    + "showed nothing, and a remote user could not tell where they were");
            }
        }

        [TestMethod]
        public void AClosedComboBoxLetsUpAndDownMoveOn()
        {
            ComboBox combo = Sized(new ComboBox { Name = "combo" }, 160, 30);
            combo.AddChildren(new MenuItem { Text = "One" }, new MenuItem { Text = "Two" });
            Build(combo);
            combo.SelectedIndex = 0;
            Layout();
            _surface.Focus(combo);

            Press(Key.Down);

            Assert.AreEqual(_below, _surface.FocusedElement);
            Assert.AreEqual(0, combo.SelectedIndex);
        }
    }
}
