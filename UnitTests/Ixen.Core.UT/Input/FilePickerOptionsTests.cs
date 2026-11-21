using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ixen.Core.UT.Input
{
    [TestClass]
    public class FilePickerOptionsTests
    {
        [TestMethod]
        public void FiltersBecomeTheLinesTheNativeDialogReads()
        {
            var options = new FilePickerOptions();

            options.Filters.Add(new FileFilter("Music", "mp3", ".flac", "*.m4a", " "));
            options.Filters.Add(new FileFilter("Every file"));
            options.Filters.Add(new FileFilter(null, "m3u"));

            Assert.AreEqual("Music|*.mp3;*.flac;*.m4a\nEvery file|*.*\n*.m3u|*.m3u", options.FilterText(),
                "an extension is written however the caller writes it - bare, dotted or starred - "
                + "and a filter with none is every file, a filter with no name is named by its pattern");
        }

        [TestMethod]
        public void APickerThatOffersNoChoiceOfFilterGetsTheUnionOfEveryFilter()
        {
            var options = new FilePickerOptions();

            options.Filters.Add(new FileFilter("Music", "MP3", ".flac"));
            options.Filters.Add(new FileFilter("Playlists", "*.m3u", "mp3"));

            CollectionAssert.AreEqual(new[] { "mp3", "flac", "m3u" }, (System.Collections.ICollection)options.AllowedExtensions(),
                "Android's picker takes one set of types: what any filter allows, once each, in lower case");
        }

        [TestMethod]
        public void AFilterOfEveryFileOrNoFilterAllowsEverything()
        {
            var options = new FilePickerOptions();

            Assert.IsNull(options.AllowedExtensions(), "no filter at all");

            options.Filters.Add(new FileFilter("Music", "mp3"));
            options.Filters.Add(new FileFilter("Every file"));

            Assert.IsNull(options.AllowedExtensions(),
                "the user could pick any file through the second filter on Windows, so Android must not hide one");
        }

        [TestMethod]
        public void ANameCannotBreakTheLineFormat()
        {
            var options = new FilePickerOptions();

            options.Filters.Add(new FileFilter("A|B\nC", "txt"));

            Assert.AreEqual("A B C|*.txt", options.FilterText(),
                "the native side splits on | and on new lines, so neither may survive in a name");
        }
    }
}
