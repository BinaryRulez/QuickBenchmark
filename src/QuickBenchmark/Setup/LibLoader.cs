using System;
using System.IO;
using System.Reflection;

namespace QuickBenchmark.Setup
{
    /// <summary>Loads the embedded managed libraries (SharpDX) from memory, so the exe stays a single file.</summary>
    internal static class LibLoader
    {
        public static void Register() => AppDomain.CurrentDomain.AssemblyResolve += (s, e) => Load(new AssemblyName(e.Name).Name);

        private static Assembly Load(string name)
        {
            using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("lib." + name + ".dll"))
            {
                if (stream == null) return null;
                using (var copy = new MemoryStream())
                {
                    stream.CopyTo(copy);
                    return Assembly.Load(copy.ToArray());
                }
            }
        }
    }
}
