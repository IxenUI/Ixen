using Ixen.Platform.Linux;
using Microsoft.VisualStudio.TestTools.UnitTesting;

namespace Ixen.Core.UT.Native
{
    [TestClass]
    public class LinuxLibraryTests
    {
        [TestMethod]
        public void ADesktopSessionLoadsTheDesktopLibraryFirst()
        {
            CollectionAssert.AreEqual(new[] { LinuxLibrary.DESKTOP, LinuxLibrary.SCREEN }, LinuxLibrary.Order(null, "wayland-0", null));
            CollectionAssert.AreEqual(new[] { LinuxLibrary.DESKTOP, LinuxLibrary.SCREEN }, LinuxLibrary.Order(null, null, ":0"));
        }

        [TestMethod]
        public void AConsoleWithNoDisplayLoadsTheScreenLibraryFirst()
        {
            CollectionAssert.AreEqual(new[] { LinuxLibrary.SCREEN, LinuxLibrary.DESKTOP }, LinuxLibrary.Order(null, null, null));
            CollectionAssert.AreEqual(new[] { LinuxLibrary.SCREEN, LinuxLibrary.DESKTOP }, LinuxLibrary.Order("", "", ""));
        }

        [TestMethod]
        public void TheBackendVariableWinsOverTheSession()
        {
            CollectionAssert.AreEqual(new[] { LinuxLibrary.SCREEN, LinuxLibrary.DESKTOP }, LinuxLibrary.Order("drm", "wayland-0", ":0"));
            CollectionAssert.AreEqual(new[] { LinuxLibrary.DESKTOP, LinuxLibrary.SCREEN }, LinuxLibrary.Order("x11", null, null));
        }
    }
}
