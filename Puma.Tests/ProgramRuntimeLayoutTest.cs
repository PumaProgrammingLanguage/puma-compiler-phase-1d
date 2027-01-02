using Microsoft.VisualStudio.TestTools.UnitTesting;
using Puma;

namespace test
{
    [TestClass]
    public class ProgramRuntimeLayoutTest
    {
        [TestMethod]
        public void FindInstalledRuntime_UsesSelectedArchitectureAndLibraryFormat()
        {
            var previousRoot = Environment.GetEnvironmentVariable("PUMA_STDLIB_ROOT");
            var previousArchitecture = Environment.GetEnvironmentVariable("PUMA_TARGET_ARCH");
            var root = Path.Combine(Path.GetTempPath(), $"PumaRuntimeLayout-{Guid.NewGuid():N}");
            var operatingSystem = OperatingSystem.IsWindows() ? "win"
                : OperatingSystem.IsMacOS() ? "osx"
                : "linux";
            var libraryDirectory = Path.Combine(root, "lib", $"{operatingSystem}-arm64", "Release");
            var includeDirectory = Path.Combine(root, "include");
            var libraryFileName = OperatingSystem.IsWindows() ? "PumaType.lib" : "libPumaType.a";
            var libraryPath = Path.Combine(libraryDirectory, libraryFileName);

            try
            {
                foreach (var headerDirectory in new[] { "PumaType", "PumaConsole", "PumaFile" })
                {
                    Directory.CreateDirectory(Path.Combine(includeDirectory, headerDirectory));
                }
                Directory.CreateDirectory(libraryDirectory);
                File.WriteAllText(libraryPath, string.Empty);
                Environment.SetEnvironmentVariable("PUMA_STDLIB_ROOT", root);
                Environment.SetEnvironmentVariable("PUMA_TARGET_ARCH", "arm64");

                var runtime = Program.FindInstalledPumaRuntime();

                Assert.IsNotNull(runtime);
                Assert.AreEqual(includeDirectory, runtime.IncludeDirectory);
                Assert.AreEqual(libraryDirectory, runtime.LibraryDirectory);
                CollectionAssert.AreEqual(new[] { libraryPath }, Program.GetRuntimeLibraryPaths(runtime, new[] { "PumaType" }).ToArray());
            }
            finally
            {
                Environment.SetEnvironmentVariable("PUMA_STDLIB_ROOT", previousRoot);
                Environment.SetEnvironmentVariable("PUMA_TARGET_ARCH", previousArchitecture);
                if (Directory.Exists(root))
                {
                    Directory.Delete(root, recursive: true);
                }
            }
        }
    }
}
