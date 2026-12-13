using Ixen.Core.Rendering;
using Ixen.Core.Visual;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using SkiaSharp;
using System;
using System.IO;

namespace Ixen.Core.UT.Rendering
{
    [TestClass]
    public class RegisteredFontTests
    {
        private const string TEXT = "Hello wonderful world";

        private sealed class Witness
        {
            public byte[] Regular;
            public byte[] Bold;
            public byte[] Italic;
            public float RegularWidth;
        }

        private static Witness _witness;

        private static string Alias() => "IxenTestFace-" + Guid.NewGuid().ToString("N");

        private static float Width(SKTypeface face)
        {
            using (var font = new SKFont(face, 20))
            {
                return font.MeasureText(TEXT);
            }
        }

        private static float WidthOf(string family, int weight = 400)
            => FontCache.Get(new FontSpec(family, 20, weight, false)).MeasureText(TEXT);

        private static byte[] BytesOf(SKTypeface face, int weight, SKFontStyleSlant slant)
        {
            if (face == null || face.FontWeight != weight || face.FontSlant != slant)
            {
                return null;
            }

            using (SKStreamAsset stream = face.OpenStream(out int index))
            {
                if (stream == null || index != 0 || !stream.HasLength)
                {
                    return null;
                }

                byte[] bytes = new byte[stream.Length];
                stream.Read(bytes, bytes.Length);

                using (SKData data = SKData.CreateCopy(bytes))
                using (SKTypeface back = SKTypeface.FromData(data))
                {
                    return back != null && back.FontWeight == weight && back.FontSlant == slant ? bytes : null;
                }
            }
        }

        private static Witness Find()
        {
            if (_witness != null)
            {
                return _witness;
            }

            float plain = WidthOf(null);

            foreach (string family in SKFontManager.Default.GetFontFamilies())
            {
                using (SKTypeface regular = SKFontManager.Default.MatchFamily(family, SKFontStyle.Normal))
                using (SKTypeface bold = SKFontManager.Default.MatchFamily(family, SKFontStyle.Bold))
                {
                    byte[] regularBytes = BytesOf(regular, 400, SKFontStyleSlant.Upright);
                    byte[] boldBytes = BytesOf(bold, 700, SKFontStyleSlant.Upright);

                    if (regularBytes == null || boldBytes == null)
                    {
                        continue;
                    }

                    float width = Width(regular);

                    if (Math.Abs(width - plain) < 1 || Math.Abs(width - Width(bold)) < 1)
                    {
                        continue;
                    }

                    using (SKTypeface italic = SKFontManager.Default.MatchFamily(family, SKFontStyle.Italic))
                    {
                        _witness = new Witness
                        {
                            Regular = regularBytes,
                            Bold = boldBytes,
                            Italic = BytesOf(italic, 400, SKFontStyleSlant.Italic),
                            RegularWidth = width
                        };
                    }

                    return _witness;
                }
            }

            Assert.Inconclusive("no installed family has a regular and a bold face, each alone in its file, "
                + "whose widths differ from the default face's");

            return null;
        }

        [TestMethod]
        public void ARegisteredFamilyIsFoundByItsName()
        {
            Witness witness = Find();
            string alias = Alias();

            string name = Fonts.Register(witness.Regular, alias);

            Assert.AreEqual(alias, name);
            Assert.IsTrue(Fonts.IsRegistered(alias.ToUpperInvariant()));
            Assert.AreEqual(witness.RegularWidth, WidthOf(alias), 0.01f);
            Assert.AreNotEqual(WidthOf(null), WidthOf(alias), 1f);
        }

        [TestMethod]
        public void TheMeasurerSeesTheRegisteredFace()
        {
            Witness witness = Find();
            string alias = Alias();
            Fonts.Register(new MemoryStream(witness.Regular), alias);

            new SkiaTextMeasurer().MeasureText(TEXT, new FontSpec(alias, 20, 400, false), out float width, out float _);

            Assert.AreEqual(witness.RegularWidth, width, 0.01f);
        }

        [TestMethod]
        public void AFontAlreadyResolvedIsForgottenWhenItsFamilyArrives()
        {
            Witness witness = Find();
            string alias = Alias();
            float before = WidthOf(alias);

            Fonts.Register(witness.Regular, alias);

            Assert.AreNotEqual(before, WidthOf(alias), 1f);
            Assert.AreEqual(witness.RegularWidth, WidthOf(alias), 0.01f);
        }

        [TestMethod]
        public void WeightsPickTheNearestFaceAsCssDoes()
        {
            Witness witness = Find();
            string alias = Alias();
            Fonts.Register(witness.Bold, alias);
            Fonts.Register(witness.Regular, alias);

            Assert.AreEqual(400, FontCache.Get(new FontSpec(alias, 20, 400, false)).Typeface.FontWeight);
            Assert.AreEqual(700, FontCache.Get(new FontSpec(alias, 20, 700, false)).Typeface.FontWeight);
            Assert.AreEqual(700, FontCache.Get(new FontSpec(alias, 20, 600, false)).Typeface.FontWeight);
            Assert.AreEqual(400, FontCache.Get(new FontSpec(alias, 20, 500, false)).Typeface.FontWeight);
            Assert.AreEqual(400, FontCache.Get(new FontSpec(alias, 20, 300, false)).Typeface.FontWeight);
            Assert.AreEqual(700, FontCache.Get(new FontSpec(alias, 20, 900, false)).Typeface.FontWeight);
        }

        [TestMethod]
        public void AnItalicRequestPrefersAnItalicFace()
        {
            Witness witness = Find();

            if (witness.Italic == null)
            {
                Assert.Inconclusive("the witness family has no italic face alone in its file");
            }

            string alias = Alias();
            Fonts.Register(witness.Italic, alias);
            Fonts.Register(witness.Regular, alias);

            Assert.AreEqual(SKFontStyleSlant.Upright, FontCache.Get(new FontSpec(alias, 20, 400, false)).Typeface.FontSlant);
            Assert.AreNotEqual(SKFontStyleSlant.Upright, FontCache.Get(new FontSpec(alias, 20, 400, true)).Typeface.FontSlant);
            Assert.AreNotEqual(SKFontStyleSlant.Upright, FontCache.Get(new FontSpec(alias, 20, 700, true)).Typeface.FontSlant);
        }

        [TestMethod]
        public void TheChosenDefaultReplacesAFamilyNobodyHasAndAnUnstatedOne()
        {
            Witness witness = Find();
            string alias = Alias();
            Fonts.Register(witness.Regular, alias);
            string installed = SKTypeface.Default.FamilyName;
            float installedWidth = WidthOf(installed);

            try
            {
                Fonts.DefaultFamily = alias;

                Assert.AreEqual(witness.RegularWidth, WidthOf("IxenTestFace-nobody-has-this"), 0.01f);
                Assert.AreEqual(witness.RegularWidth, WidthOf(null), 0.01f);
                Assert.AreEqual(installedWidth, WidthOf(installed), 0.01f);
            }
            finally
            {
                Fonts.DefaultFamily = null;
            }

            Assert.AreEqual(installedWidth, WidthOf("IxenTestFace-nobody-has-this"), 0.01f);
        }

        [TestMethod]
        public void BytesThatAreNoFontAreRefused()
        {
            Assert.Throws<ArgumentException>(() => Fonts.Register(new byte[] { 1, 2, 3, 4 }, Alias()));
            Assert.IsFalse(Fonts.IsRegistered("IxenTestFace-never"));
        }
    }
}
