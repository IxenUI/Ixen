using Ixen.Core;
using System;
using System.Reflection;
using System.Runtime.CompilerServices;

namespace Ixen.Platform.Browser
{
    internal static class BrowserModules
    {
        internal static void Initialize(IxenSurface surface)
        {
            AppDomain.CurrentDomain.AssemblyLoad += (sender, loaded) => surface.Post(() =>
            {
                int rules = surface.Styles.Count;

                Run(loaded.LoadedAssembly);

                if (surface.Styles.Count != rules)
                {
                    surface.Root?.Invalidate();
                }
            });

            foreach (Assembly assembly in AppDomain.CurrentDomain.GetAssemblies())
            {
                Run(assembly);
            }
        }

        private static void Run(Assembly assembly)
        {
            if (!assembly.IsDynamic)
            {
                RuntimeHelpers.RunModuleConstructor(assembly.ManifestModule.ModuleHandle);
            }
        }
    }
}
