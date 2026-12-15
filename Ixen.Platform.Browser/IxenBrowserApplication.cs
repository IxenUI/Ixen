using Ixen.Core;
using Ixen.Core.Components;
using Ixen.Core.Input;
using System;
using System.Runtime.InteropServices.JavaScript;
using System.Threading.Tasks;

namespace Ixen.Platform.Browser
{
    public static class IxenBrowserApplication
    {
        private const string SCRIPT = "_content/Ixen.Platform.Browser/ixen.js";

        public static async Task<IxenHost> Run(IxenSurface surface, string canvasId = "ixen")
        {
            if (surface == null)
            {
                throw new ArgumentNullException(nameof(surface));
            }

            if (BrowserWindow.Current != null)
            {
                throw new InvalidOperationException("An Ixen surface is already running in this page.");
            }

            var baseAddress = new Uri(JSHost.GlobalThis.GetPropertyAsJSObject("document").GetPropertyAsString("baseURI"));

            await JSHost.ImportAsync(BrowserInterop.MODULE, new Uri(baseAddress, SCRIPT).ToString());

            BrowserModules.Initialize(surface);
            BrowserFonts.RegisterDefault();

            var window = new BrowserWindow(surface, baseAddress);

            BrowserWindow.Current = window;

            if (await BrowserInterop.Attach(canvasId))
            {
                surface.AcceleratorModifier = KeyModifiers.Meta;
            }

            return window.Host;
        }

        public static void FollowHistory(Navigator navigator)
        {
            if (BrowserWindow.Current == null)
            {
                throw new InvalidOperationException("Run the surface before following the browser history.");
            }

            BrowserHistory.Follow(navigator);
        }
    }
}
