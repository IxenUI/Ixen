using Ixen.Core;
using Ixen.Core.Language.Xns;
using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Core.Visual.Styles.Descriptors;
using Ixen.StyleSheets;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System.Collections.Generic;
using System.Text.RegularExpressions;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class DefaultThemeTests
    {
        private const int VIEWPORT = 300;

        private VisualElement _root;
        private Button _button;
        private StyleRegistry _registry;
        private IxenSurface _surface;

        [TestInitialize]
        public void Setup()
        {
            _root = new VisualElement { Name = "root" };
            _root.Styles.Layout = new LayoutStyleDescriptor { Type = LayoutType.Column };

            _button = new Button { Name = "save", Text = "Save" };

            _root.AddChild(_button);

            _registry = new StyleRegistry();
            _registry.AddDefaults(new DefaultTheme_StyleSheet());

            _surface = new IxenSurface(_root) { Styles = _registry };
        }

        private void Layout()
        {
            _root.Invalidate();
            _surface.ComputeLayout(VIEWPORT, VIEWPORT);
        }

        private string Background() => _button.StylesHandlers.Background.Color.ToRGBHexColor();

        private void App(string source)
        {
            var xns = new XnsSource(source);
            ClassesSet set = xns.Compile();

            Assert.IsFalse(xns.HasErrors, source);

            _registry.Add(set);
        }

        [TestMethod]
        public void AButtonLooksLikeSomethingWithNoStylesheetAtAll()
        {
            Layout();

            Assert.IsNotNull(Background(),
                "an element with no rule is invisible in Ixen - a control library that shipped "
                + "no theme would hand people an empty rectangle");
            Assert.IsTrue(_button.ActualHeight > 0, "and it sizes itself from its padding and text");
        }

        [TestMethod]
        public void TheTypeNameIsWhatMakesTheThemeMatch()
        {
            Assert.AreEqual("Button", _button.TypeName,
                "TypeName is set by XNL or by a component, so a control built from C# has to set "
                + "its own or #Button matches nothing at all");
        }

        [TestMethod]
        public void AnApplicationRuleOfTheSameKindWins()
        {
            App("#Button { background: #FF0000 }");

            Layout();

            Assert.AreEqual("#FF0000", Background(),
                "the default is applied just before the application's rule of the same kind, so "
                + "the application wins whatever order the assemblies happened to load in");
        }

        [TestMethod]
        public void TheThemeLosesEvenWhenItIsRegisteredLast()
        {
            var registry = new StyleRegistry();
            var xns = new XnsSource("#Button { background: #FF0000 }");

            registry.Add(xns.Compile());
            registry.AddDefaults(new DefaultTheme_StyleSheet());

            _surface.Styles = registry;

            Layout();

            Assert.AreEqual("#FF0000", Background(),
                "THIS is the case the layer exists for. CreateFromLoadedAssemblies walks the "
                + "loaded assemblies in whatever order they happen to be in, so a theme can "
                + "perfectly well be registered after the application's own rule - and "
                + "last-wins would then hand the theme the win at random.");
        }
        [TestMethod]
        public void AndSoDoesAClassRule()
        {
            _button.AddClass("primary");

            App(".primary { background: #00FF00 }");

            Layout();

            Assert.AreEqual("#00FF00", Background(),
                "a class already beats a type selector, so this needs no layer of its own");
        }

        [TestMethod]
        public void ChangingOnlyTheBaseKeepsTheThemesHover()
        {
            App("#Button { background: #FF0000 }");

            _button.AddState("hover");
            Layout();

            Assert.AreEqual("#E8EAF0", Background(),
                "the interleaving is per state, not per whole layer: an application that sets a "
                + "colour and says nothing about hover keeps the theme's hover rather than "
                + "silently losing it");
        }

        [TestMethod]
        public void AnApplicationHoverStillWins()
        {
            App("#Button:hover { background: #0000FF }");

            _button.AddState("hover");
            Layout();

            Assert.AreEqual("#0000FF", Background());
        }

        [TestMethod]
        public void TheThemeCoversTheFourStates()
        {
            Layout();
            string idle = Background();

            foreach (string state in new[] { "hover", "pressed", "disabled" })
            {
                _button.AddState(state);
                Layout();

                Assert.AreNotEqual(idle, Background(), $"the theme says something about :{state}");

                _button.RemoveState(state);
            }

            _button.AddState("focus");
            Layout();

            Assert.AreNotEqual("#4C6EF5", _button.StylesHandlers.Border.Color.ToRGBHexColor(),
                "focus alone - a button clicked with the mouse - draws no ring");

            _button.AddState("focus-visible");
            Layout();

            Assert.AreEqual("#4C6EF5", _button.StylesHandlers.Border.Color.ToRGBHexColor(),
                "focus reached from the keyboard moves the border rather than the fill, so it reads "
                + "on any background");
        }

        [TestMethod]
        public void AnEmptyRegistryStillHasNoDefaults()
        {
            var bare = new StyleRegistry();

            Assert.IsFalse(bare.HasDefaultClasses,
                "the whole path is gated, so an application that never loads a control library "
                + "pays one bool test");
        }

        private T Add<T>(string name) where T : VisualElement, new()
        {
            var control = new T { Name = name };

            _root.AddChild(control);

            return control;
        }

        [TestMethod]
        public void ASwitchMovesItsKnobWhenItIsChecked()
        {
            Switch toggle = Add<Switch>("notify");

            Layout();
            float off = toggle.Mark.X;

            toggle.Checked = true;
            Layout();

            Assert.IsTrue(toggle.Mark.X > off,
                "the knob slides because #Switch:checked flips content-align. A SECOND "
                + "#Switch:checked block for the background replaced that one outright - the "
                + "registry is keyed on the selector and last-wins takes the whole list, so "
                + "two rules for one selector do NOT merge.");

            Assert.AreEqual("#4C6EF5", toggle.StylesHandlers.Background.Color.ToRGBHexColor(),
                "and the block that replaced it still does its own job");
        }

        [TestMethod]
        public void AToggleShowsAndHidesItsMark()
        {
            CheckBox box = Add<CheckBox>("agree");

            Layout();

            Assert.IsTrue(box.Mark.StylesHandlers.Visibility.Descriptor.IsDeclared,
                "hidden until checked - and this rule is written UNSCOPED, because the defaults "
                + "layer drops a rule nested inside another and says nothing about it");

            box.Checked = true;
            Layout();

            Assert.IsFalse(box.Mark.StylesHandlers.Visibility.Descriptor.IsDeclared,
                "#CheckBoxMark:checked makes it visible, which is why the control marks its own "
                + "part rather than relying on its parent's state");
        }

        [TestMethod]
        public void AMarkIsSizedByTheThemeRatherThanFillingItsBox()
        {
            RadioButton radio = Add<RadioButton>("small");
            radio.Checked = true;

            Layout();

            Assert.AreEqual(8f, radio.Mark.ActualWidth,
                "a part with no rule of its own is Unset, which means FILL - the radio dot "
                + "swelled to the whole button when its nested rule was being dropped");
            Assert.AreEqual(8f, radio.Mark.ActualHeight);
        }

        [TestMethod]
        public void ASliderKeepsItsThumbInsideAtBothEnds()
        {
            Slider slider = Add<Slider>("volume");
            slider.Value = slider.Maximum;

            Layout();

            VisualElement thumb = null;

            foreach (VisualElement part in slider.ChildElements)
            {
                if (part.TypeName == Slider.THUMB)
                {
                    thumb = part;
                }
            }

            Assert.IsNotNull(thumb);

            float half = thumb.ActualWidth / 2;

            Assert.IsTrue(thumb.X + half <= slider.X + slider.ActualWidth,
                "the thumb is drawn centred on its own X by translateX(-50%), so what has to "
                + "stay inside is the painted half, and the theme reserves half a thumb a side");

            slider.Value = slider.Minimum;

            Layout();

            Assert.IsTrue(thumb.X - half >= slider.X,
                "and the other end too, which the one-sided gutter could not do");
        }

        [TestMethod]
        public void EveryMenuItemSpansThePanelWhileThePanelHugsItsWidest()
        {
            var menu = new Menu { Name = "menu" };
            var wide = new MenuItem { Name = "wide", Text = "Comfortable" };
            var narrow = new MenuItem { Name = "narrow", Text = "Cosy" };

            menu.AddChildren(wide, narrow);
            _root.AddChild(menu);

            menu.Open = true;
            Layout();

            Assert.AreEqual(wide.ActualWidth, narrow.ActualWidth,
                "a hover or a selection paints the ITEM, so every row has to span the panel or "
                + "a short entry gets a short bar");
            Assert.AreEqual(menu.Panel.ContentWidth, narrow.ActualWidth);

            Assert.IsTrue(menu.Panel.ContentWidth < 200,
                "and the panel still hugs its widest item rather than swelling to the whole "
                + "viewport, which is what filling children used to do to a ? container");
        }

        [TestMethod]
        public void ABarItemStillHugsItsOwnLabel()
        {
            var bar = new MenuBar { Name = "bar" };
            var file = new MenuItem { Name = "file", Text = "File" };
            var help = new MenuItem { Name = "help", Text = "A much longer label" };

            bar.AddChildren(file, help);
            _root.AddChild(bar);

            Layout();

            Assert.IsTrue(help.ActualWidth > file.ActualWidth + 20,
                "in a BAR the width is the main axis, so an item with no width takes a share of "
                + "the row and every menu comes out the same size - the fill that a panel wants "
                + "is exactly wrong here");
        }

        [TestMethod]
        public void TheThemeDoesNotSquatTheApplicationsPaletteNames()
        {
            var sheet = new DefaultTheme_StyleSheet();

            Assert.AreNotEqual(0, sheet.Tokens.Count, "the theme is what this is about");

            foreach (string name in sheet.Tokens.Keys)
            {
                Assert.IsTrue(name.StartsWith("control_"),
                    $"'${name}' is a global palette name. A token table is one namespace for the "
                    + "whole application, so a control library prefixes what it declares - "
                    + "$surface here and $surface in an application are the same token, and "
                    + "whichever assembly loaded last would silently decide its colour.");
            }
        }

        [TestMethod]
        public void AnApplicationCanRecolourTheThemeThroughItsOwnNames()
        {
            _registry.Tokens.Set("control_surface", "#2E3138");

            Layout();

            Assert.AreEqual("#2E3138", Background(),
                "a theme's palette is overridable like any other, under the names it declares");
        }

        private static readonly string[] DARK = [
            "control_surface",      "#2E3138",
            "control_surface_over", "#363A43",
            "control_surface_down", "#3A3F4A",
            "control_surface_off",  "#26282E",
            "control_field",        "#22242A",
            "control_panel",        "#2E3138",
            "control_line",         "#3C424E",
            "control_line_off",     "#2C3038",
            "control_text",         "#E8ECF5",
            "control_text_off",     "#5A6273",
            "control_inverse",      "#E8ECF5",
            "control_inverse_text", "#1F2430",
            "control_focus",        "#4C6EF5",
            "control_focus_soft",   "#232A44"
        ];

        private void Dark()
        {
            for (int index = 0; index < DARK.Length; index += 2)
            {
                _registry.Tokens.Set(DARK[index], DARK[index + 1]);
            }
        }

        private static void AssertGround(VisualElement element, string expected, string because)
        {
            Assert.AreEqual(expected, element.StylesHandlers.Background.Color.ToRGBHexColor(), because);
        }

        [TestMethod]
        public void TheWholeThemeGoesDarkThroughSetTokenAlone()
        {
            CheckBox box = Add<CheckBox>("agree");
            ComboBox combo = Add<ComboBox>("theme");

            var menu = new Menu { Name = "menu" };

            menu.AddChild(new MenuItem { Name = "one", Text = "One" });
            _root.AddChild(menu);

            menu.Open = true;

            Dark();
            Layout();

            AssertGround(_button, "#2E3138",
                "a button has always taken $control_surface");
            AssertGround(box, "#22242A",
                "a check box used to carry a #FFFFFF literal, so it stayed white on a dark "
                + "screen whatever the application set");
            AssertGround(combo, "#22242A", "and so did a combo box");
            AssertGround(menu.Panel, "#2E3138", "and a menu panel");

            Assert.AreEqual("#E8ECF5", _button.StylesHandlers.Color.Brush.Color.ToRGBHexColor(),
                "the text follows too, which is what makes the pair legible rather than each "
                + "half of it right on its own");

            box.Checked = true;
            Layout();

            AssertGround(box, "#232A44",
                "a checked box is a faint tint of the accent - #EEF1FE, which is an interaction "
                + "shade rather than a colour any variable named");
        }

        [TestMethod]
        public void TheOnlyLiteralColoursLeftAreTheOnesThatReadOnEitherGround()
        {
            var allowed = new HashSet<string>
            {
                "SwitchKnob #FFFFFF",
                "SliderThumb #FFFFFF",
                "TreeRow:selected #FFFFFF",
                "DataGridRow:selected #FFFFFF",
                "DatePickerDay:selected #FFFFFF",
                "DatePickerPick:selected #FFFFFF",
                "DragGhostBadge #FFFFFF",
                "MenuPanel #30000000",
                "PopupPanel #38000000",
                "DragGhost #30000000",
                "Toast #30000000",
                "Toast:success #2F9E44",
                "Toast:warning #F59F00",
                "Toast:warning #1F2430",
                "Toast:error #E03131",
                "SearchSuggestions #30000000",
                "TooltipPanel #40000000",
                "DialogSheet #50000000",
                "DialogScrim #99101216"
            };

            var sheet = new DefaultTheme_StyleSheet();
            var seen = new HashSet<string>();
            int examined = 0;

            foreach (StyleClass rule in sheet.Classes)
            {
                Collect(rule.Name, rule.Styles, allowed, seen, ref examined);
            }

            foreach (KeyframesSet set in sheet.Keyframes)
            {
                foreach (Keyframe frame in set.Frames)
                {
                    Collect(set.Name, frame.Styles, allowed, seen, ref examined);
                }
            }

            Assert.IsTrue(examined > 100,
                $"the walk only read {examined} declarations, so it is finding nothing rather "
                + "than finding nothing wrong - a scan over compiled source is brittle by "
                + "nature and has to fail loudly when its shape changes");

            foreach (string exemption in allowed)
            {
                Assert.IsTrue(seen.Contains(exemption),
                    $"{exemption} is exempted and no longer appears, so the exemption is stale - "
                    + "an allow-list nobody uses is how a literal creeps back in unnoticed");
            }
        }

        private static void Collect(string rule, List<StyleDescriptor> styles, HashSet<string> allowed,
            HashSet<string> seen, ref int examined)
        {
            foreach (StyleDescriptor style in styles)
            {
                if (!style.CanGenerateSource)
                {
                    continue;
                }

                examined++;

                foreach (Match match in Regex.Matches(style.ToSource(), "#[0-9A-Fa-f]{6,8}"))
                {
                    seen.Add($"{rule} {match.Value}");

                    Assert.IsTrue(allowed.Contains($"{rule} {match.Value}"),
                        $"'{rule}' paints {match.Value} outright, so an application cannot reach "
                        + "it through SetToken. A literal is exempted PER RULE, and only when it reads on "
                        + "either ground - a translucent shadow, the scrim, or a white knob on a "
                        + "ground that is itself a token.");
                }
            }
        }
    }
}
