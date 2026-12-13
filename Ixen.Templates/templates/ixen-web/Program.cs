using Ixen.Core;
using Ixen.Platform.Browser;
using System.Threading.Tasks;

namespace IxenApp
{
    public static class Program
    {
        public static async Task Main()
        {
            var options = new IxenSurfaceInitOptions
            {
                Title = "Ixen App"
            };

            await IxenBrowserApplication.Run(new IxenSurface(new MainComponent(), options));
        }
    }
}
