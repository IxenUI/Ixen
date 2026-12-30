using Ixen.Core.Visual;
using Ixen.Generators.Xns;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using System.Threading;

namespace Ixen.Controls.UT
{
    [TestClass]
    public class ThemeRegistrationTests
    {
        private const string REGISTRATION = "IxenStyleSheetRegistration.g.cs";

        private sealed class SheetText : AdditionalText
        {
            public override string Path => "AppStyles.xns";

            public override SourceText GetText(CancellationToken cancellationToken = default)
                => SourceText.From("page { width: 10px }");
        }

        private static string Generate(bool withControls, bool withSheet)
        {
            string trusted = (string)AppContext.GetData("TRUSTED_PLATFORM_ASSEMBLIES");
            List<MetadataReference> references = trusted.Split(Path.PathSeparator)
                .Where(path => Path.GetFileName(path).StartsWith("System.") || Path.GetFileName(path) == "netstandard.dll")
                .Select(path => (MetadataReference)MetadataReference.CreateFromFile(path))
                .ToList();

            references.Add(MetadataReference.CreateFromFile(typeof(VisualElement).Assembly.Location));

            if (withControls)
            {
                references.Add(MetadataReference.CreateFromFile(typeof(Button).Assembly.Location));
            }

            var compilation = CSharpCompilation.Create("App", references: references,
                options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

            ImmutableArray<AdditionalText> texts = withSheet
                ? ImmutableArray.Create<AdditionalText>(new SheetText())
                : ImmutableArray<AdditionalText>.Empty;

            GeneratorDriver driver = CSharpGeneratorDriver.Create(
                new[] { new XnsGenerator().AsSourceGenerator() }, texts);

            driver = driver.RunGeneratorsAndUpdateCompilation(compilation, out Compilation updated, out _);

            Diagnostic[] errors = updated.GetDiagnostics()
                .Where(diagnostic => diagnostic.Severity == DiagnosticSeverity.Error)
                .ToArray();

            Assert.AreEqual(0, errors.Length, string.Join(Environment.NewLine, errors.Select(error => error.ToString())));

            return driver.GetRunResult().Results.Single().GeneratedSources
                .Where(source => source.HintName == REGISTRATION)
                .Select(source => source.SourceText.ToString())
                .SingleOrDefault();
        }

        [TestMethod]
        public void AnApplicationRunsTheModuleInitializerOfTheControlLibrary()
        {
            string source = Generate(true, true);

            StringAssert.Contains(source, "RunModuleConstructor(typeof(global::Ixen.Controls.");
            StringAssert.Contains(source, "Register(typeof(AppStyles_StyleSheet)");
        }

        [TestMethod]
        public void AnApplicationWithNoSheetOfItsOwnStillGetsTheTheme()
            => StringAssert.Contains(Generate(true, false), "RunModuleConstructor(typeof(global::Ixen.Controls.");

        [TestMethod]
        public void AnApplicationWithoutTheControlLibraryRunsNothingElse()
        {
            Assert.IsFalse(Generate(false, true).Contains("RunModuleConstructor"));
            Assert.IsNull(Generate(false, false));
        }
    }
}
