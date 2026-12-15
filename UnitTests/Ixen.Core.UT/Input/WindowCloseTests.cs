using Ixen.Core.Visual;
using Ixen.Core.Visual.Classes;
using Ixen.Platform;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using System;
using System.Collections.Generic;

namespace Ixen.Core.UT.Input
{
    [TestClass]
    public class WindowCloseTests
    {
        private const int VIEWPORT = 100;

        private int _repaints;
        private VisualElement _box;
        private IxenHost _host;
        private List<IxenErrorEventArgs> _seen;

        [TestInitialize]
        public void Setup()
        {
            _repaints = 0;
            _seen = new List<IxenErrorEventArgs>();

            var root = new VisualElement { Name = "root" };
            _box = new VisualElement { Name = "box" };
            root.AddChild(_box);

            _host = new IxenHost(new IxenSurface { Styles = new StyleRegistry() }, () => _repaints++,
                new FakeScheduler());
            _host.Root = root;

            using (var bitmap = new SKBitmap(VIEWPORT, VIEWPORT))
            using (var canvas = new SKCanvas(bitmap))
            {
                _host.Paint(canvas, VIEWPORT, VIEWPORT);
            }

            _repaints = 0;
        }

        [TestMethod]
        public void ARequestNobodyAnswersCloses()
        {
            Assert.IsTrue(_host.AllowsClose(null));
            Assert.IsTrue(_host.AllowsClose(() => true));
        }

        [TestMethod]
        public void AnAnswerOfNoKeepsTheWindow()
        {
            Assert.IsFalse(_host.AllowsClose(() => false));
        }

        [TestMethod]
        public void AHandlerThatThrowsDoesNotTrapTheUser()
        {
            _host.UnhandledError += (sender, args) =>
            {
                _seen.Add(args);
                args.Handled = true;
            };

            Assert.IsTrue(_host.AllowsClose(() => throw new InvalidOperationException("boom")),
                "a bug in the handler must not leave a window that can never be closed");
            Assert.AreEqual(1, _seen.Count);
            Assert.AreEqual(IxenErrorPhase.Window, _seen[0].Phase);
        }

        [TestMethod]
        public void WhatTheHandlerChangesIsPainted()
        {
            _host.AllowsClose(() =>
            {
                _box.Classes.Add("asking");
                _box.Invalidate();

                return false;
            });

            Assert.AreEqual(1, _repaints,
                "a handler that cancels usually shows something (a question, a hidden window), and "
                + "the native close message is not followed by any other input to repaint it");
        }

        [TestMethod]
        public void TheArgumentsStartUncancelled()
        {
            Assert.IsFalse(new WindowCloseEventArgs().Cancel);
        }
    }
}
