using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.IO;

namespace Ixen.Core.UT.Input
{
    [TestClass]
    public class LocalFilesTests
    {
        private string _root;

        [TestInitialize]
        public void Create()
        {
            _root = Path.Combine(Path.GetTempPath(), "ixen-files-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(_root);
        }

        [TestCleanup]
        public void Remove()
        {
            Directory.Delete(_root, true);
        }

        [TestMethod]
        public void WhatIsWrittenThroughALocationReadsBackWhole()
        {
            string location = Path.Combine(_root, "Zoé.m3u");

            using (Stream write = LocalFiles.OpenWrite(location))
            {
                write.Write(new byte[] { 1, 2, 3, 4 }, 0, 4);
            }

            using (Stream write = LocalFiles.OpenWrite(location))
            {
                write.Write(new byte[] { 9 }, 0, 1);
            }

            using (Stream read = LocalFiles.OpenRead(location))
            {
                Assert.AreEqual(1, read.Length, "writing again replaces the file, as Android's \"wt\" truncates it");
                Assert.AreEqual(9, read.ReadByte());
            }
        }

        [TestMethod]
        public void AFolderListsItsFoldersFirstThenItsFilesByName()
        {
            Directory.CreateDirectory(Path.Combine(_root, "b side"));
            Directory.CreateDirectory(Path.Combine(_root, "A side"));
            File.WriteAllBytes(Path.Combine(_root, "track 2.flac"), new byte[7]);
            File.WriteAllBytes(Path.Combine(_root, "Track 1.mp3"), new byte[3]);

            IReadOnlyList<FileEntry> entries = LocalFiles.List(_root);

            CollectionAssert.AreEqual(new[] { "A side", "b side", "Track 1.mp3", "track 2.flac" },
                new List<FileEntry>(entries).ConvertAll(e => e.Name), "case does not decide the order");
            Assert.IsTrue(entries[0].IsFolder && entries[1].IsFolder && !entries[2].IsFolder);
            Assert.AreEqual(3, entries[2].Length);
            Assert.AreEqual(Path.Combine(_root, "Track 1.mp3"), entries[2].Location, "a location can be opened again");
        }

        [TestMethod]
        public void TheNameOfALocationIsItsLastPart()
        {
            Assert.AreEqual("Zoé — live.flac", LocalFiles.NameOf(Path.Combine(_root, "Zoé — live.flac")));
            Assert.AreEqual("Music", LocalFiles.NameOf(Path.Combine(_root, "Music") + Path.DirectorySeparatorChar),
                "a folder picked with its trailing separator is still named");
        }
    }
}
