// LLVM Compiler for the Puma programming language
//   as defined in the document "The Puma Programming Language Specification"
//   available at https://github.com/ThePumaProgrammingLanguage
//
// Copyright © 2024-2026 by Darryl Anthony Burchfield
//
//   Licensed under the Apache License, Version 2.0 (the "License") WITH LLVM-exception;
//   you may not use this file except in compliance with the License.
//   You may obtain a copy of the License at
//       http://www.apache.org/licenses/LICENSE-2.0
//
//   Unless required by applicable law or agreed to in writing, software
//   distributed under the License is distributed on an "AS IS" BASIS,
//   WITHOUT WARRANTIES OR CONDITIONS OF ANY KIND, either express or implied.
//   See the License for the specific language governing permissions and
//   limitations under the License.

using System.Diagnostics;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using Puma;

namespace test
{
    [TestClass]
    public class TypeMethodsRuntimeTest
    {
        private const string ValueCounterSource =
            """
            type
                ValueCounter is value

            properties
                count = 0 int

            functions
                SetCount(value int) int
                    count = value
                    return count

                Next() int
                    count = count + 1
                    return count
            """;

        private const string ObjectCounterSource =
            """
            type
                ObjectCounter is object

            properties
                count = 0 int

            functions
                SetCount(value int) int
                    count = value
                    return count

                Next() int
                    count = count + 1
                    return count
            """;

        private const string GameDamageableSource =
            """
            trait
                GameDamageable

            properties
                health = 100 int

            functions
                TakeDamage(amount int) int
                    health = health - amount
                    if health < 0
                        health = 0
                    return health

                Heal(amount int) int
                    health = health + amount
                    return health

                IsAlive() bool
                    return health > 0
            """;

        private const string GameEnemySource =
            """
            use
                GameDamageable.puma

            type
                GameEnemy is object has GameDamageable

            properties
                attack = 15 int

            functions
                Attack() int
                    return attack

                HealthValue() int
                    return health
            """;

        [TestMethod]
        public void ValueAndObjectCounters_GenerateCompileAndRunWithSetCountAndNext()
        {
            const string mainSource =
                """
                use
                    PumaConsole
                    ValueCounter.puma
                    ObjectCounter.puma

                start
                    valueCounter = ValueCounter()
                    valueCounter.SetCount(7)
                    valueResult = valueCounter.Next()

                    objectCounter = ObjectCounter()
                    objectCounter.SetCount(7)
                    objectResult = objectCounter.Next()

                    WriteLn("ValueCounter result={valueResult}")
                    WriteLn("ObjectCounter result={objectResult}")
                """;

            var output = GenerateCompileAndRun(
                ("ValueCounter.puma", ValueCounterSource),
                ("ObjectCounter.puma", ObjectCounterSource),
                ("TypeMethods.puma", mainSource));

            Assert.AreEqual("ValueCounter result=8\nObjectCounter result=8", output);
        }

        [TestMethod]
        public void GameEnemy_InheritsDamageableTrait_PropertyAndFunctionBehavior()
        {
            const string mainSource =
                """
                use
                    PumaConsole
                    GameEnemy.puma

                start
                    enemy = GameEnemy()
                    WriteLn("Attack={enemy.Attack()}")
                    WriteLn("Damage={enemy.TakeDamage(15)}")
                    WriteLn("Health={enemy.HealthValue()}")
                    WriteLn("Heal={enemy.Heal(10)}")
                    if enemy.IsAlive()
                        WriteLn("Status=alive")
                    enemy.TakeDamage(200)
                    if enemy.IsAlive()
                        WriteLn("Status=alive")
                    else
                        WriteLn("Status=defeated")
                """;

            var output = GenerateCompileAndRun(
                ("GameDamageable.puma", GameDamageableSource),
                ("GameEnemy.puma", GameEnemySource),
                ("GameDamageableExample.puma", mainSource));

            Assert.AreEqual(
                "Attack=15\nDamage=85\nHealth=85\nHeal=95\nStatus=alive\nStatus=defeated",
                output);
        }

        [TestMethod]
        public void ValueCounter_CopiesByValue_ObjectCounter_SharesReference()
        {
            const string mainSource =
                """
                use
                    PumaConsole
                    ValueCounter.puma
                    ObjectCounter.puma

                start
                    valueCounter = ValueCounter()
                    valueCounter.SetCount(10)
                    valueCopy = valueCounter
                    valueCopy.Next()
                    valueOriginalNext = valueCounter.Next()

                    objectCounter = ObjectCounter()
                    objectCounter.SetCount(10)
                    objectAlias = objectCounter
                    objectAlias.Next()
                    objectOriginalNext = objectCounter.Next()

                    WriteLn("value={valueOriginalNext}")
                    WriteLn("object={objectOriginalNext}")
                """;

            var output = GenerateCompileAndRun(
                ("ValueCounter.puma", ValueCounterSource),
                ("ObjectCounter.puma", ObjectCounterSource),
                ("TypeMethods.puma", mainSource));

            Assert.AreEqual("value=11\nobject=12", output);
        }

        private static string GenerateCompileAndRun(params (string FileName, string Source)[] files)
        {
            var runtime = Program.FindInstalledPumaRuntime();
            Assert.IsNotNull(runtime, "Set PUMA_STDLIB_ROOT to the installed standard-library root.");
            var compilerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LLVM", "bin", "clang++.exe");
            Assert.IsTrue(File.Exists(compilerPath), $"clang++ was not found at '{compilerPath}'.");

            var directory = Path.Combine(Path.GetTempPath(), $"PumaTypeMethodsTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            try
            {
                var cppFiles = new List<string>();
                var requiredLibraries = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

                foreach (var (fileName, source) in files)
                {
                    var pumaPath = Path.Combine(directory, fileName);
                    File.WriteAllText(pumaPath, source);
                }

                foreach (var (fileName, source) in files)
                {
                    var pumaPath = Path.Combine(directory, fileName);
                    var headerPath = Path.ChangeExtension(pumaPath, ".hpp");
                    var sourcePath = Path.ChangeExtension(pumaPath, ".cpp");

                    var ast = new Parser().Parse(new Lexer().Tokenize(source));
                    var externalSymbols = new PumaImportResolver().Resolve(ast, pumaPath);
                    var generated = new Codegen().GenerateResult(ast, externalSymbols,
                        headerFileName: Path.GetFileName(headerPath),
                        pumaSourcePath: pumaPath);

                    File.WriteAllText(headerPath, generated.HeaderCode);
                    File.WriteAllText(sourcePath, generated.SourceCode);
                    cppFiles.Add(sourcePath);
                    requiredLibraries.UnionWith(generated.RequiredRuntimeLibraries);
                }

                var executablePath = Path.Combine(directory, "TypeMethods.exe");
                var startInfo = new ProcessStartInfo
                {
                    FileName = compilerPath,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    ArgumentList =
                    {
                        "-std=c++20",
                        "--target=x86_64-pc-windows-msvc",
                        "-fms-runtime-lib=dll",
                        "-I", runtime.IncludeDirectory,
                        "-I", directory
                    }
                };
                foreach (var cppFile in cppFiles) startInfo.ArgumentList.Add(cppFile);
                foreach (var lib in requiredLibraries)
                {
                    startInfo.ArgumentList.Add(Path.Combine(runtime.LibraryDirectory, $"{lib}.lib"));
                }
                startInfo.ArgumentList.Add("-o");
                startInfo.ArgumentList.Add(executablePath);

                var libraryPaths = (Environment.GetEnvironmentVariable("LIB") ?? string.Empty)
                    .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                    .Select(path => path.Replace("\\x86", "\\x64", StringComparison.OrdinalIgnoreCase))
                    .Where(Directory.Exists).Distinct(StringComparer.OrdinalIgnoreCase).ToArray();
                if (libraryPaths.Length > 0) startInfo.Environment["LIB"] = string.Join(Path.PathSeparator, libraryPaths);

                using var process = Process.Start(startInfo);
                Assert.IsNotNull(process);
                var standardError = process.StandardError.ReadToEnd();
                Assert.IsTrue(process.WaitForExit(30000), "C++ compilation timed out.");
                Assert.AreEqual(0, process.ExitCode, standardError);

                using var executable = Process.Start(new ProcessStartInfo
                {
                    FileName = executablePath,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true,
                    UseShellExecute = false
                });
                Assert.IsNotNull(executable);
                var standardOutput = executable.StandardOutput.ReadToEnd();
                var runError = executable.StandardError.ReadToEnd();
                Assert.IsTrue(executable.WaitForExit(10000), "Generated program timed out.");
                Assert.AreEqual(0, executable.ExitCode, runError);
                return standardOutput.Replace("\r\n", "\n").TrimEnd('\n');
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}

