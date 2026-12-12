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
    public class LexerParserCodeGenTest2
    {
        private static string Normalize(string s) =>
            s.Replace("\r\n", "\n").Replace("\r", "\n");

        private static void ConfigureX64LibraryPath(ProcessStartInfo startInfo)
        {
            var libraryPaths = (Environment.GetEnvironmentVariable("LIB") ?? string.Empty)
                .Split(Path.PathSeparator, StringSplitOptions.RemoveEmptyEntries)
                .Select(path => path.Replace("\\x86", "\\x64", StringComparison.OrdinalIgnoreCase))
                .Where(Directory.Exists)
                .Distinct(StringComparer.OrdinalIgnoreCase)
                .ToArray();

            if (libraryPaths.Length > 0)
            {
                startInfo.Environment["LIB"] = string.Join(Path.PathSeparator, libraryPaths);
            }
        }

        private static ProcessStartInfo CreatePumaProcess(params string[] arguments)
        {
            var startInfo = new ProcessStartInfo
            {
                FileName = Path.Combine(AppContext.BaseDirectory, "Puma.exe"),
                RedirectStandardError = true,
                RedirectStandardOutput = true,
                UseShellExecute = false
            };
            foreach (var argument in arguments)
            {
                startInfo.ArgumentList.Add(argument);
            }
            return startInfo;
        }

        private static List<Puma.Lexer.LexerTokens> GetSignificantTokens(List<Puma.Lexer.LexerTokens> tokens)
        {
            return tokens
                .Where(t => t.Category is not Puma.Lexer.TokenCategory.Whitespace
                    and not Puma.Lexer.TokenCategory.EndOfLine
                    and not Puma.Lexer.TokenCategory.Indent
                    and not Puma.Lexer.TokenCategory.Dedent
                    and not Puma.Lexer.TokenCategory.Comment)
                .ToList();
        }

        [TestMethod]
        public void StartExample_CharacterLiterals_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"start
    first = 'A'
    newline = '\n'
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "start",
                "first", "=", "'A'",
                "newline", "=", "'\\n'"
            }, significant);

            Assert.AreEqual(Puma.Lexer.TokenCategory.CharLiteral, significantTokens[3].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.CharLiteral, significantTokens[6].Category);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            var expected =
@"#include <PumaType/Character.hpp>

// start
int main()
{
    auto first = PumaType::Character(reinterpret_cast<const uint8_t*>(""\x41""));
    auto newline = PumaType::Character(reinterpret_cast<const uint8_t*>(""\x0A""));

    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Codegen_UsesStructuredExpressions_WhenRetainedSourceTextDiffers()
        {
            const string src =
@"properties
    enabled = true

start
    value = 42
";
            const string expected =
@"#include <cstdint>

auto enabled = true;

// start
int main()
{
    auto value = (int64_t)42;
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();
            var ast = parser.Parse(lexer.Tokenize(src));
            var property = (PropertyDeclarationAstNode)ast.Single(node => node.Kind == NodeKind.PropertyDeclaration);
            var assignment = (AssignmentStatementAstNode)ast.Single(node => node.Kind == NodeKind.AssignmentStatement);
            property.PropertyValueExpression = new ExpressionNode { Kind = ExpressionKind.Identifier, Value = "true" };
            assignment.AssignmentLeftExpression = new ExpressionNode { Kind = ExpressionKind.Identifier, Value = "value" };
            assignment.AssignmentRightExpression = new ExpressionNode { Kind = ExpressionKind.Literal, Value = "42" };

            var generated = codegen.Generate(ast);

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void NumericExpression_AstRetainsSuffixTypesAndSourceSpans()
        {
            const string src =
@"start
    value = 1 uint8 + 2 int16
";
            const string expected =
@"#include <cstdint>

// start
int main()
{
    auto value = (uint8_t)1 + (int16_t)2;

    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();
            var ast = parser.Parse(lexer.Tokenize(src));
            var assignment = (AssignmentStatementAstNode)ast.Single(node => node.Kind == NodeKind.AssignmentStatement);
            var expression = assignment.AssignmentRightExpression;

            Assert.IsNotNull(expression);
            Assert.AreEqual(ExpressionKind.Binary, expression.Kind);
            Assert.AreEqual(new SourceSpan(2, 13, 2, 30), expression.SourceSpan);
            Assert.AreEqual("uint8", expression.Left?.DeclaredType);
            Assert.AreEqual(new SourceSpan(2, 13, 2, 20), expression.Left?.SourceSpan);
            Assert.AreEqual("int16", expression.Right?.DeclaredType);
            Assert.AreEqual(new SourceSpan(2, 23, 2, 30), expression.Right?.SourceSpan);
            Assert.AreEqual(Normalize(expected).Trim(), Normalize(codegen.Generate(ast)).Trim());
        }

        [TestMethod]
        public void StringAssignment_CodegenDependencies_AreExplicit()
        {
            const string src =
@"start
    value = ""Hello""
";
            const string expected =
@"#include <PumaType/String.hpp>

// start
int main()
{
    auto value = PumaType::String(""Hello"", (size_t)(sizeof(""Hello"") - 1));
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();
            var result = codegen.GenerateResult(parser.Parse(lexer.Tokenize(src)));

            CollectionAssert.AreEqual(new[] { "PumaType" }, result.RequiredRuntimeLibraries.ToArray());
            Assert.AreEqual(Normalize(expected).Trim(), Normalize(result.SourceCode).Trim());
        }

        [DataTestMethod]
        [DataRow("42", "(int64_t)42;\n")]
        [DataRow("1 uint8 + 2 int16", "(uint8_t)1 + (int16_t)2;\n\n")]
        public void GeneratedRuntimeIndependentCpp_CompilesWithClang(string expression, string expectedInitializer)
        {
            var src = $"start\n    value = {expression}\n";
            var expected = $"#include <cstdint>\n\n// start\nint main()\n{{\n    auto value = {expectedInitializer}    return 0;\n}}";
            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();
            var generated = codegen.Generate(parser.Parse(lexer.Tokenize(src)));
            Assert.AreEqual(expected, Normalize(generated).Trim());
            var compilerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LLVM", "bin", "clang++.exe");
            var directory = Path.Combine(Path.GetTempPath(), $"PumaTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);

            try
            {
                Assert.IsTrue(File.Exists(compilerPath), $"clang++ was not found at '{compilerPath}'.");
                var sourcePath = Path.Combine(directory, "generated.cpp");
                var objectPath = Path.Combine(directory, "generated.obj");
                File.WriteAllText(sourcePath, generated);
                using var process = Process.Start(new ProcessStartInfo
                {
                    FileName = compilerPath,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    UseShellExecute = false,
                    ArgumentList = { "-std=c++20", "-c", sourcePath, "-o", objectPath }
                });
                Assert.IsNotNull(process);
                var standardError = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.AreEqual(0, process.ExitCode, standardError);
                Assert.IsTrue(File.Exists(objectPath));
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public async Task CliCounter_GeneratedHeaderSupportsSeparateCppConsumer()
        {
            const string source = """
                type
                        Counter is value

                functions
                        Next(number int) int
                                return number + 1
                """;
            const string consumer = """
                #include "Counter.hpp"

                int main()
                {
                    Counter counter;
                    return counter.Next(41) == 42 ? 0 : 1;
                }
                """;
            var directory = Directory.CreateTempSubdirectory("PumaCounterConsumer-");
            try
            {
                var sourcePath = Path.Combine(directory.FullName, "Counter.puma");
                File.WriteAllText(sourcePath, source);
                File.WriteAllText(Path.Combine(directory.FullName, "consumer.cpp"), consumer);

                var puma = CreatePumaProcess(sourcePath, "-c", "-o", "Counter.obj");
                puma.WorkingDirectory = directory.FullName;
                await AssertProcessSucceedsAsync(puma);

                var clang = Environment.GetEnvironmentVariable("PUMA_CLANGXX");
                if (string.IsNullOrWhiteSpace(clang))
                {
                    var installedClang = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LLVM", "bin", "clang++.exe");
                    clang = File.Exists(installedClang) ? installedClang : "clang++";
                }

                var compile = CreateProcess(clang, "-std=c++20", "--target=x86_64-pc-windows-msvc", "-fms-runtime-lib=dll",
                    "-c", "consumer.cpp", "-o", "consumer.obj");
                ConfigureX64LibraryPath(compile);
                await AssertProcessSucceedsAsync(compile);

                var link = CreateProcess(clang, "--target=x86_64-pc-windows-msvc", "-fms-runtime-lib=dll",
                    "consumer.obj", "Counter.obj", "-o", "consumer.exe");
                ConfigureX64LibraryPath(link);
                await AssertProcessSucceedsAsync(link);
                await AssertProcessSucceedsAsync(CreateProcess(Path.Combine(directory.FullName, "consumer.exe")));
            }
            finally
            {
                directory.Delete(recursive: true);
            }

            ProcessStartInfo CreateProcess(string fileName, params string[] arguments)
            {
                var startInfo = new ProcessStartInfo
                {
                    FileName = fileName,
                    WorkingDirectory = directory.FullName,
                    RedirectStandardError = true,
                    RedirectStandardOutput = true,
                    UseShellExecute = false
                };
                foreach (var argument in arguments) startInfo.ArgumentList.Add(argument);
                return startInfo;
            }

            static async Task AssertProcessSucceedsAsync(ProcessStartInfo startInfo)
            {
                using var process = Process.Start(startInfo);
                Assert.IsNotNull(process);
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                await process.WaitForExitAsync();
                Assert.AreEqual(0, process.ExitCode,
                    $"{startInfo.FileName} {string.Join(' ', startInfo.ArgumentList)}\n{await output}\n{await error}");
            }
        }

        [DataTestMethod]
        [DataRow(true)]
        [DataRow(false)]
        public void CliRuntimeLibraries_UseConfiguredStandardLibraryRoot(bool validRoot)
        {
            const string source = "start\n    WriteLn(\"Hello\")\n";
            const string expected = "#include \"main.hpp\"\n\n#include <PumaConsole/Console.hpp>\n\n// start\nint main()\n{\n    PumaConsole::WriteLn(\"Hello\");\n    return 0;\n}";
            var runtime = Puma.Program.FindInstalledPumaRuntime();
            Assert.IsNotNull(runtime, "Set PUMA_STDLIB_ROOT to the installed standard-library root.");
            var directory = Path.Combine(Path.GetTempPath(), $"PumaRuntimeCliTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            try
            {
                var sourcePath = Path.Combine(directory, "main.puma");
                var executablePath = Path.Combine(directory, "main.exe");
                File.WriteAllText(sourcePath, source);
                var startInfo = CreatePumaProcess(sourcePath, "-o", executablePath);
                startInfo.Environment["PUMA_STDLIB_ROOT"] = validRoot
                    ? Path.GetDirectoryName(runtime.IncludeDirectory)!
                    : Path.Combine(directory, "missing-runtime");
                startInfo.Environment["PUMA_HOME"] = Path.Combine(directory, "legacy-root");
                using var process = Process.Start(startInfo);
                Assert.IsNotNull(process);
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                output.GetAwaiter().GetResult();
                var standardError = error.GetAwaiter().GetResult();
                Assert.AreEqual(GeneratedCppExpectations.Disclaimer + expected, Normalize(GeneratedCppExpectations.WithoutLineDirectives(File.ReadAllText(Path.ChangeExtension(sourcePath, ".cpp")))).Trim());
                if (validRoot)
                {
                    Assert.AreEqual(0, process.ExitCode, standardError);
                    using var executable = Process.Start(new ProcessStartInfo
                    {
                        FileName = executablePath,
                        RedirectStandardOutput = true,
                        UseShellExecute = false
                    });
                    Assert.IsNotNull(executable);
                    var standardOutput = executable.StandardOutput.ReadToEnd();
                    executable.WaitForExit();
                    Assert.AreEqual(0, executable.ExitCode);
                    Assert.AreEqual("Hello" + Environment.NewLine, standardOutput);
                }
                else
                {
                    Assert.AreEqual(1, process.ExitCode);
                    Assert.AreEqual("Puma build error: Unable to locate the installed Puma runtime. Set PUMA_STDLIB_ROOT to the directory containing include and lib\\x64\\Release, or install them beside the compiler executable.", standardError.Trim());
                    Assert.IsFalse(File.Exists(executablePath));
                }
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public void CliStringVariable_CompilesAndRunsWithDefaultCppStandard()
        {
            const string source = "start\n    z = 5\n    s = \"The value of z is 5\"\n    WriteLn(s)\n";
            const string expected =
@"#include ""main.hpp""

#include <cstdint>
#include <PumaType/String.hpp>
#include <PumaConsole/Console.hpp>

// start
int main()
{
    auto z = (int64_t)5;
    auto s = PumaType::String(""The value of z is 5"", (size_t)(sizeof(""The value of z is 5"") - 1));
    PumaConsole::WriteLn(s);
    return 0;
}";
            var runtime = Puma.Program.FindInstalledPumaRuntime();
            Assert.IsNotNull(runtime, "Set PUMA_STDLIB_ROOT to the installed standard-library root.");
            var directory = Path.Combine(Path.GetTempPath(), $"PumaStringCliTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            try
            {
                var sourcePath = Path.Combine(directory, "main.puma");
                var executablePath = Path.Combine(directory, "main.exe");
                File.WriteAllText(sourcePath, source);
                var startInfo = CreatePumaProcess(sourcePath, "-o", executablePath);
                startInfo.Environment["PUMA_STDLIB_ROOT"] = Path.GetDirectoryName(runtime.IncludeDirectory)!;
                using var process = Process.Start(startInfo);
                Assert.IsNotNull(process);
                var output = process.StandardOutput.ReadToEndAsync();
                var error = process.StandardError.ReadToEndAsync();
                process.WaitForExit();
                output.GetAwaiter().GetResult();
                var standardError = error.GetAwaiter().GetResult();
                Assert.AreEqual(GeneratedCppExpectations.Disclaimer + Normalize(expected).Trim(), Normalize(GeneratedCppExpectations.WithoutLineDirectives(File.ReadAllText(Path.ChangeExtension(sourcePath, ".cpp")))).Trim());
                Assert.AreEqual(0, process.ExitCode, standardError);
                using var executable = Process.Start(new ProcessStartInfo
                {
                    FileName = executablePath,
                    RedirectStandardOutput = true,
                    UseShellExecute = false
                });
                Assert.IsNotNull(executable);
                var standardOutput = executable.StandardOutput.ReadToEnd();
                executable.WaitForExit();
                Assert.AreEqual(0, executable.ExitCode);
                Assert.AreEqual("The value of z is 5" + Environment.NewLine, standardOutput);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public void GeneratedRuntimeBackedCpp_CompilesAndLinksWithClang()
        {
            const string src =
@"start
    WriteLn(""Hello"")
";
            const string expected =
@"#include <PumaConsole/Console.hpp>

// start
int main()
{
    PumaConsole::WriteLn(""Hello"");
    return 0;
}
";
            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();
            var generated = codegen.Generate(parser.Parse(lexer.Tokenize(src)));
            var runtime = Puma.Program.FindInstalledPumaRuntime();
            Assert.IsNotNull(runtime, "Set PUMA_STDLIB_ROOT to the installed standard-library root.");
            var compilerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LLVM", "bin", "clang++.exe");
            var includePath = runtime.IncludeDirectory;
            var consoleLibrary = Path.Combine(runtime.LibraryDirectory, "PumaConsole.lib");
            var typeLibrary = Path.Combine(runtime.LibraryDirectory, "PumaType.lib");
            var directory = Path.Combine(Path.GetTempPath(), $"PumaTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);

            try
            {
                Assert.IsTrue(File.Exists(compilerPath), $"clang++ was not found at '{compilerPath}'.");
                Assert.IsTrue(Directory.Exists(includePath), $"Puma headers were not found at '{includePath}'.");
                Assert.IsTrue(File.Exists(consoleLibrary), $"PumaConsole library was not found at '{consoleLibrary}'.");
                Assert.IsTrue(File.Exists(typeLibrary), $"PumaType library was not found at '{typeLibrary}'.");
                var sourcePath = Path.Combine(directory, "generated.cpp");
                var executablePath = Path.Combine(directory, "generated.exe");
                File.WriteAllText(sourcePath, generated);
                var startInfo = new ProcessStartInfo
                {
                    FileName = compilerPath,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    ArgumentList = { "-std=c++20", "--target=x86_64-pc-windows-msvc", "-fms-runtime-lib=dll", "-I", includePath, sourcePath, consoleLibrary, typeLibrary, "-o", executablePath }
                };
                ConfigureX64LibraryPath(startInfo);
                using var process = Process.Start(startInfo);
                Assert.IsNotNull(process);
                var standardError = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.AreEqual(0, process.ExitCode, standardError);
                Assert.IsTrue(File.Exists(executablePath));
                using var executable = Process.Start(new ProcessStartInfo
                {
                    FileName = executablePath,
                    RedirectStandardOutput = true,
                    UseShellExecute = false
                });
                Assert.IsNotNull(executable);
                var standardOutput = executable.StandardOutput.ReadToEnd();
                executable.WaitForExit();
                Assert.AreEqual(0, executable.ExitCode);
                Assert.AreEqual("Hello" + Environment.NewLine, standardOutput);
                Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public void GeneratedStringRuntimeBackedCpp_CompilesLinksAndRunsWithClang()
        {
            const string src =
@"start
    value = ""Hello""
";
            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();
            var generated = codegen.GenerateResult(parser.Parse(lexer.Tokenize(src)));
            var runtime = Puma.Program.FindInstalledPumaRuntime();
            Assert.IsNotNull(runtime, "Set PUMA_STDLIB_ROOT to the installed standard-library root.");
            var compilerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LLVM", "bin", "clang++.exe");
            var includePath = runtime.IncludeDirectory;
            var typeLibrary = Path.Combine(runtime.LibraryDirectory, "PumaType.lib");
            var directory = Path.Combine(Path.GetTempPath(), $"PumaTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);

            try
            {
                Assert.IsTrue(File.Exists(compilerPath), $"clang++ was not found at '{compilerPath}'.");
                Assert.IsTrue(Directory.Exists(includePath), $"Puma headers were not found at '{includePath}'.");
                Assert.IsTrue(File.Exists(typeLibrary), $"PumaType library was not found at '{typeLibrary}'.");
                CollectionAssert.AreEqual(new[] { "PumaType" }, generated.RequiredRuntimeLibraries.ToArray());
                var sourcePath = Path.Combine(directory, "generated.cpp");
                var executablePath = Path.Combine(directory, "generated.exe");
                File.WriteAllText(sourcePath, generated.SourceCode);
                var startInfo = new ProcessStartInfo
                {
                    FileName = compilerPath,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    ArgumentList = { "-std=c++20", "--target=x86_64-pc-windows-msvc", "-fms-runtime-lib=dll", "-I", includePath, sourcePath, typeLibrary, "-o", executablePath }
                };
                ConfigureX64LibraryPath(startInfo);
                using var process = Process.Start(startInfo);
                Assert.IsNotNull(process);
                var standardError = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.AreEqual(0, process.ExitCode, standardError);
                Assert.IsTrue(File.Exists(executablePath));
                using var executable = Process.Start(new ProcessStartInfo { FileName = executablePath, UseShellExecute = false });
                Assert.IsNotNull(executable);
                executable.WaitForExit();
                Assert.AreEqual(0, executable.ExitCode);
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public void Cli_DuplicateSourceFiles_ReturnsUsageError()
        {
            using var process = Process.Start(CreatePumaProcess("first.puma", "second.puma"));
            Assert.IsNotNull(process);
            var standardError = process.StandardError.ReadToEnd();
            process.WaitForExit();

            Assert.AreEqual(2, process.ExitCode);
            StringAssert.Contains(standardError, "Only one Puma source file may be specified.");
        }

        [TestMethod]
        public void Cli_MissingOutputValue_ReturnsUsageError()
        {
            using var process = Process.Start(CreatePumaProcess("input.puma", "--output"));
            Assert.IsNotNull(process);
            var standardError = process.StandardError.ReadToEnd();
            process.WaitForExit();

            Assert.AreEqual(2, process.ExitCode);
            StringAssert.Contains(standardError, "Expected an output file name after -o or --output.");
        }

        [DataTestMethod]
        [DataRow("sample program", "SAMPLE_PROGRAM")]
        [DataRow("03-sample", "FILE_03_SAMPLE")]
        public void Cli_EmitC_WritesGeneratedSourceAndHeaderWithoutInvokingClang(string fileName, string guardName)
        {
            var directory = Path.Combine(Path.GetTempPath(), $"PumaTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);

            try
            {
                var sourcePath = Path.Combine(directory, $"{fileName}.puma");
                var objectPath = Path.Combine(directory, "output.obj");
                File.WriteAllText(sourcePath, "start\n    value = 42\n");
                var startInfo = CreatePumaProcess("-emit-c", sourcePath, "-c", "-o", objectPath);
                startInfo.Environment["PUMA_CLANGXX"] = Path.Combine(directory, "missing-clang.exe");
                using var process = Process.Start(startInfo);
                Assert.IsNotNull(process);
                var error = process.StandardError.ReadToEndAsync();
                process.WaitForExit();

                Assert.AreEqual(0, process.ExitCode, error.GetAwaiter().GetResult());
                var expected = $"#include \"{fileName}.hpp\"\n\n#include <cstdint>\n\n// start\nint main()\n{{\n    auto value = (int64_t)42;\n    return 0;\n}}";
                var cpp = Normalize(File.ReadAllText(Path.ChangeExtension(sourcePath, ".cpp")));
                Assert.AreEqual(GeneratedCppExpectations.Disclaimer + expected, GeneratedCppExpectations.WithoutLineDirectives(cpp).TrimEnd());
                StringAssert.Contains(cpp, $"#line 1 \"{fileName}.puma\"\nint main()\n{{\n#line 2\n    auto value = (int64_t)42;");
                StringAssert.Matches(Normalize(File.ReadAllText(Path.ChangeExtension(sourcePath, ".hpp"))),
                    new System.Text.RegularExpressions.Regex($@"\A{System.Text.RegularExpressions.Regex.Escape(GeneratedCppExpectations.Disclaimer)}#ifndef ({guardName}_PUMA_[0-9A-F]{{8}})\n#define \1\n\n#endif // \1\n\z"));
                Assert.IsFalse(File.Exists(objectPath));
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        [DataRow("functions\n    Check()\n        Check()\n        MissingFunction()\n", ".cpp", 3, "    Check();", 4, "    MissingFunction();", "MissingFunction")]
        [DataRow("functions\n    Fine()\n\n    Check() UnknownType\n        return 0\n", ".hpp", 2, "void Fine(void);", 4, "UnknownType Check(void);", "UnknownType")]
        public void Cli_ClangDiagnostics_ReportOriginalPumaLocation(string source, string extension, int firstLine,
            string firstCpp, int line, string expectedCpp, string invalidName)
        {
            var directory = Directory.CreateTempSubdirectory("PumaTests-").FullName;
            try
            {
                var sourcePath = Path.Combine(directory, "diagnostic sample.puma");
                var reportedFileName = Path.GetFileName(sourcePath);
                File.WriteAllText(sourcePath, source);
                var startInfo = CreatePumaProcess(sourcePath, "-c", "-o", Path.Combine(directory, "output.obj"));
                ConfigureX64LibraryPath(startInfo);
                using var process = Process.Start(startInfo);
                Assert.IsNotNull(process);
                var error = process.StandardError.ReadToEndAsync();
                process.WaitForExit();

                Assert.AreNotEqual(0, process.ExitCode);
                var stderr = error.GetAwaiter().GetResult().Replace('\\', '/');
                StringAssert.Matches(stderr, new System.Text.RegularExpressions.Regex(
                    $@"{System.Text.RegularExpressions.Regex.Escape(reportedFileName)}:{line}:\d+: error: [^\r\n]*{invalidName}"));
                var generated = Normalize(File.ReadAllText(Path.ChangeExtension(sourcePath, extension)));
                var sourceDirective = $"#line 2 \"{Path.GetFileName(sourcePath)}\"";
                var secondDirective = $"#line {line}";
                var firstDirective = extension == ".cpp" ? $"#line {firstLine}" : sourceDirective;
                var expectedDirectives = extension == ".cpp"
                    ? new[] { sourceDirective, firstDirective, secondDirective }
                    : new[] { firstDirective, secondDirective };
                var directives = generated.Split('\n').Where(text => text.StartsWith("#line ", StringComparison.Ordinal)).ToArray();
                CollectionAssert.AreEqual(expectedDirectives, directives);
                StringAssert.Contains(generated, $"{firstDirective}\n{firstCpp}\n{secondDirective}\n{expectedCpp}\n");
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public void Cli_UnknownFlags_ArePassedToClangWithoutSplittingArguments()
        {
            var directory = Path.Combine(Path.GetTempPath(), $"PumaTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            var originalCompiler = Environment.GetEnvironmentVariable("PUMA_CLANGXX");
            var originalCaptureFile = Environment.GetEnvironmentVariable("PUMA_CLANG_ARGUMENTS_FILE");

            try
            {
                var sourcePath = Path.Combine(directory, "sample.puma");
                var compilerPath = Path.Combine(directory, "capture-clang-arguments.cmd");
                var capturePath = Path.Combine(directory, "clang-arguments.txt");
                File.WriteAllText(sourcePath, "start\n    value = 42\n");
                File.WriteAllText(compilerPath, "@echo off\r\n> \"%PUMA_CLANG_ARGUMENTS_FILE%\" echo %*\r\n");
                Environment.SetEnvironmentVariable("PUMA_CLANGXX", compilerPath);
                Environment.SetEnvironmentVariable("PUMA_CLANG_ARGUMENTS_FILE", capturePath);

                using var process = Process.Start(CreatePumaProcess(sourcePath, "-std=c++17", "-DNAME=Puma Test"));
                Assert.IsNotNull(process);
                process.WaitForExit();

                Assert.AreEqual(0, process.ExitCode);
                var arguments = File.ReadAllText(capturePath);
                Assert.IsTrue(File.Exists(Path.ChangeExtension(sourcePath, ".hpp")));
                StringAssert.Contains(arguments, Path.ChangeExtension(sourcePath, ".cpp"));
                Assert.IsFalse(arguments.Contains(".hpp", StringComparison.OrdinalIgnoreCase), arguments);
                StringAssert.Contains(arguments, "\"-DNAME=Puma Test\"");
                StringAssert.Contains(arguments, "-std=c++20");
                StringAssert.Contains(arguments, "-std=c++17");
                Assert.IsTrue(arguments.IndexOf("-std=c++20", StringComparison.Ordinal)
                    < arguments.IndexOf("-std=c++17", StringComparison.Ordinal));
            }
            finally
            {
                Environment.SetEnvironmentVariable("PUMA_CLANGXX", originalCompiler);
                Environment.SetEnvironmentVariable("PUMA_CLANG_ARGUMENTS_FILE", originalCaptureFile);
                Directory.Delete(directory, recursive: true);
            }
        }

        [TestMethod]
        public void FunctionsExample_CharParameter_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"functions
    DoNothing(c char)
        return
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "DoNothing", "(", "c", "char", ")",
                "return"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <PumaType/Character.hpp>

// functions
void DoNothing(PumaType::Character c)
{
    return;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Lexer_CharacterEscapes_HexAndUnicode_AreTokenizedWithoutUnknown()
        {
            const string src =
@"start
    a = '\x41'
    b = '\u0041'
    c = '\U00000041'
";

            var lexer = new Puma.Lexer();
            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);

            Assert.IsFalse(significantTokens.Any(t => t.Category == Puma.Lexer.TokenCategory.Unknown));
            Assert.IsTrue(significantTokens.Any(t => t.TokenText == "'\\x41'" && t.Category == Puma.Lexer.TokenCategory.CharLiteral));
            Assert.IsTrue(significantTokens.Any(t => t.TokenText == "'\\u0041'" && t.Category == Puma.Lexer.TokenCategory.CharLiteral));
            Assert.IsTrue(significantTokens.Any(t => t.TokenText == "'\\U00000041'" && t.Category == Puma.Lexer.TokenCategory.CharLiteral));
        }

        [TestMethod]
        public void Lexer_CharacterEscape_WithInvalidUnicodeHex_IsUnknown()
        {
            const string src =
@"start
    c = '\u00G1'
";

            AssertLexerHasUnknownToken(src);
        }

        [TestMethod]
        public void LexerTokenPositions_AreOneBased_AndCodegenIsConsistent()
        {
            const string src =
@"start
    value = 42
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// start
int main()
{
    auto value = (int64_t)42;
    return 0;
}
";

            Assert.AreEqual(1, significantTokens[0].StartLine);
            Assert.AreEqual(1, significantTokens[0].StartColumn);
            Assert.AreEqual(2, significantTokens[1].StartLine);
            Assert.AreEqual(5, significantTokens[1].StartColumn);
            Assert.AreEqual(2, significantTokens[3].StartLine);
            Assert.AreEqual(13, significantTokens[3].StartColumn);
            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesExample_CharacterLiterals_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    first = 'A'
    newline = '\n'
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "first", "=", "'A'",
                "newline", "=", "'\\n'"
            }, significant);

            Assert.AreEqual(Puma.Lexer.TokenCategory.CharLiteral, significantTokens[3].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.CharLiteral, significantTokens[6].Category);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <PumaType/Character.hpp>

// properties
auto first = PumaType::Character(reinterpret_cast<const uint8_t*>(""\x41""));
auto newline = PumaType::Character(reinterpret_cast<const uint8_t*>(""\x0A""));
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void InitializeExample_CharacterAssignment_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    current = 'A'

initialize
    current = '\n'
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "current", "=", "'A'",
                "initialize",
                "current", "=", "'\\n'"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <PumaType/Character.hpp>

// properties
auto current = PumaType::Character(reinterpret_cast<const uint8_t*>(""\x41""));

// initialize
void initialize(void)
{
    current = PumaType::Character(reinterpret_cast<const uint8_t*>(""\x0A""));
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Functions_CharacterConditionalAndAssignmentFlow_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"functions
    Pick(a char, b char) char
        result = a if a == b else b
        mirror = result
        return mirror
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "Pick", "(", "a", "char", ",", "b", "char", ")", "char",
                "result", "=", "a", "if", "a", "==", "b", "else", "b",
                "mirror", "=", "result",
                "return", "mirror"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <PumaType/Character.hpp>

// functions
PumaType::Character Pick(PumaType::Character a, PumaType::Character b)
{
    auto result = ((a == b) ? a : b);
    auto mirror = result;
    return mirror;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Functions_ConstCharacterParameterMutation_Parser_ThrowsCompilerError()
        {
            const string src =
@"functions
    Mutate(c char const)
        c = 'Z'
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to constant parameter");
            StringAssert.Contains(ex.Message, "c");
        }

        private static void AssertParserError(string src, string expectedMessagePart)
        {
            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();
            var tokens = lexer.Tokenize(src);
            try
            {
                parser.Parse(tokens);
                Assert.Fail($"Expected parser error containing '{expectedMessagePart}' but no exception was thrown. Source:\n{src}");
            }
            catch (InvalidOperationException ex)
            {
                StringAssert.Contains(ex.Message, expectedMessagePart);
            }
        }

        private static void AssertParserSuccess(string src)
        {
            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();
            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            Assert.IsTrue(ast.Count > 0, $"Expected non-empty AST. Source:\n{src}");

            var generated = codegen.Generate(ast);
            Assert.IsFalse(string.IsNullOrWhiteSpace(generated), $"Expected non-empty generated output. Source:\n{src}");
        }

        private static void AssertLexerHasUnknownToken(string src)
        {
            var lexer = new Puma.Lexer();
            var tokens = lexer.Tokenize(src);
            Assert.IsTrue(tokens.Any(t => t.Category == Puma.Lexer.TokenCategory.Unknown),
                $"Expected at least one Unknown token. Source:\n{src}");
        }

        private static void AssertLexerHasNoUnknownToken(string src)
        {
            var lexer = new Puma.Lexer();
            var tokens = lexer.Tokenize(src);
            Assert.IsFalse(tokens.Any(t => t.Category == Puma.Lexer.TokenCategory.Unknown),
                $"Expected no Unknown tokens. Source:\n{src}");
        }

        [TestMethod]
        public void FunctionsExample_HelloAndAdd_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"functions
    Hello()
        s = ""Hello, World!""
        PrintLn(s)

    Add(a int, b int) int
        return a + b
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "Hello", "(", ")",
                "s", "=", "\"Hello, World!\"",
                "PrintLn", "(", "s", ")",
                "Add", "(", "a", "int", ",", "b", "int", ")", "int",
                "return", "a", "+", "b"
            }, significant);

            var ast = parser.Parse(tokens);
            var functions = ast.Where(n => n.Kind == NodeKind.FunctionDeclaration).ToList();
            Assert.AreEqual(2, functions.Count);
            Assert.AreEqual("Hello", ((FunctionDeclarationAstNode)functions[0]).FunctionDeclarationName);
            Assert.AreEqual("Add", ((FunctionDeclarationAstNode)functions[1]).FunctionDeclarationName);
            Assert.AreEqual("int", ((FunctionDeclarationAstNode)functions[1]).FunctionDeclarationReturnType);

            var helloBody = ((FunctionDeclarationAstNode)functions[0]).FunctionBody;
            Assert.AreEqual(2, helloBody.Count);
            Assert.AreEqual(NodeKind.AssignmentStatement, helloBody[0].Kind);
            Assert.AreEqual(NodeKind.FunctionCall, helloBody[1].Kind);

            var addBody = ((FunctionDeclarationAstNode)functions[1]).FunctionBody;
            Assert.AreEqual(1, addBody.Count);
            Assert.AreEqual(NodeKind.ReturnStatement, addBody[0].Kind);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>
#include <PumaType/String.hpp>

// functions
void Hello(void)
{
    auto s = PumaType::String(""Hello, World!"", (size_t)(sizeof(""Hello, World!"") - 1));
    PrintLn(s);
}

int64_t Add(int64_t a, int64_t b)
{
    return a + b;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Functions_MixedArgumentExpressions_WithTypedParameters_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"functions
    Consume(a int32, b int32, c int32)
    Caller()
        x = 1 int16
        y = 2 int16
        z = 3 int16
        Consume(x + y, x if x > 0 else y, z)
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "Consume", "(", "a", "int32", ",", "b", "int32", ",", "c", "int32", ")",
                "Caller", "(", ")",
                "x", "=", "1", "int16",
                "y", "=", "2", "int16",
                "z", "=", "3", "int16",
                "Consume", "(", "x", "+", "y", ",", "x", "if", "x", ">", "0", "else", "y", ",", "z", ")"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// functions
void Consume(int32_t a, int32_t b, int32_t c)
{
}

void Caller(void)
{
    x = (int16_t)1;
    y = (int16_t)2;
    z = (int16_t)3;
    Consume((x + y), ((x > 0) ? x : y), z);
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesFunctions_ArithmeticLogicalBitwise_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = -20
    b = 20
    c = true
    d = false

functions
    F()
        x = a + b
        x = a - b
        x = a * b
        x = a / b

        y = c and d
        y = c or d
        y = not c

        x = a << b
        x = a >> b

        z = a & b
        z = a | b
        z = a ^ b
        x = a % b
        x = ~a
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "a", "=", "-", "20",
                "b", "=", "20",
                "c", "=", "true",
                "d", "=", "false",
                "functions",
                "F", "(", ")",
                "x", "=", "a", "+", "b",
                "x", "=", "a", "-", "b",
                "x", "=", "a", "*", "b",
                "x", "=", "a", "/", "b",
                "y", "=", "c", "and", "d",
                "y", "=", "c", "or", "d",
                "y", "=", "not", "c",
                "x", "=", "a", "<<", "b",
                "x", "=", "a", ">>", "b",
                "z", "=", "a", "&", "b",
                "z", "=", "a", "|", "b",
                "z", "=", "a", "^", "b",
                "x", "=", "a", "%", "b",
                "x", "=", "~", "a"
            }, significant);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(4, properties.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyName).ToArray());

            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "F");
            Assert.AreEqual(14, function.FunctionBody.Count);
            Assert.IsTrue(function.FunctionBody.All(n => n.Kind == NodeKind.AssignmentStatement));

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>
#include <stdbool>

// properties
auto a = (int64_t)-20;
auto b = (int64_t)20;
auto c = true;
auto d = false;

// functions
void F(void)
{
    x = a + b;
    x = a - b;
    x = a * b;
    x = a / b;
    y = c && d;
    y = c || d;
    y = !c;
    x = a << b;
    x = a >> b;
    z = a & b;
    z = a | b;
    z = a ^ b;
    x = a % b;
    x = ~a;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesFunctions_ForLoops_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = -20
    b = 20
    myList = List()

functions
    F()
        for x in myList
            b = x

    G()
        for i in Range()
            a = i
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "a", "=", "-", "20",
                "b", "=", "20",
                "myList", "=", "List", "(", ")",
                "functions",
                "F", "(", ")",
                "for", "x", "in", "myList",
                "b", "=", "x",
                "G", "(", ")",
                "for", "i", "in", "Range", "(", ")",
                "a", "=", "i"
            }, significant);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(3, properties.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "myList" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyName).ToArray());

            var functions = ast.Where(n => n.Kind == NodeKind.FunctionDeclaration).ToList();
            Assert.AreEqual(2, functions.Count);
            CollectionAssert.AreEqual(new[] { "F", "G" }, functions.Select(f => ((FunctionDeclarationAstNode)f).FunctionDeclarationName).ToArray());
            Assert.AreEqual(NodeKind.ForStatement, ((FunctionDeclarationAstNode)functions[0]).FunctionBody[0].Kind);
            Assert.AreEqual(NodeKind.ForStatement, ((FunctionDeclarationAstNode)functions[1]).FunctionBody[0].Kind);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// properties
auto a = (int64_t)-20;
auto b = (int64_t)20;
auto myList = List();

// functions
void F(void)
{
    for (auto x : myList)
    {
        b = x;
    }
}

void G(void)
{
    for (auto i : Range())
    {
        a = i;
    }
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesFunctions_MatchWhileRepeat_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = 5
    b = 10

functions
    F()
        match a
            when a < b
                a = b
            when a > b
                b = a
            when a == b
                a = b + 1

    G()
        while a < b
            a++

    H()
        repeat
            b--
            if b <= a
                break

    I()
        repeat
            a++
            if a >= b
                break
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "a", "=", "5",
                "b", "=", "10",
                "functions",
                "F", "(", ")",
                "match", "a",
                "when", "a", "<", "b",
                "a", "=", "b",
                "when", "a", ">", "b",
                "b", "=", "a",
                "when", "a", "==", "b",
                "a", "=", "b", "+", "1",
                "G", "(", ")",
                "while", "a", "<", "b",
                "a", "++",
                "H", "(", ")",
                "repeat",
                "b", "--",
                "if", "b", "<=", "a",
                "break",
                "I", "(", ")",
                "repeat",
                "a", "++",
                "if", "a", ">=", "b",
                "break"
            }, significant);

            var ast = parser.Parse(tokens);
            var functions = ast.Where(n => n.Kind == NodeKind.FunctionDeclaration).ToList();
            Assert.AreEqual(4, functions.Count);
            Assert.AreEqual("F", ((FunctionDeclarationAstNode)functions[0]).FunctionDeclarationName);
            Assert.AreEqual("G", ((FunctionDeclarationAstNode)functions[1]).FunctionDeclarationName);
            Assert.AreEqual("H", ((FunctionDeclarationAstNode)functions[2]).FunctionDeclarationName);
            Assert.AreEqual("I", ((FunctionDeclarationAstNode)functions[3]).FunctionDeclarationName);
            Assert.AreEqual(NodeKind.MatchStatement, ((FunctionDeclarationAstNode)functions[0]).FunctionBody[0].Kind);
            Assert.AreEqual(NodeKind.WhileStatement, ((FunctionDeclarationAstNode)functions[1]).FunctionBody[0].Kind);
            Assert.AreEqual(NodeKind.RepeatStatement, ((FunctionDeclarationAstNode)functions[2]).FunctionBody[0].Kind);
            Assert.AreEqual(NodeKind.RepeatStatement, ((FunctionDeclarationAstNode)functions[3]).FunctionBody[0].Kind);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>
#include <stdbool>

// properties
auto a = (int64_t)5;
auto b = (int64_t)10;

// functions
void F(void)
{
    switch (a)
    {
        case (a < b):
            a = b;
            break;
        case (a > b):
            b = a;
            break;
        case (a == b):
            a = b + 1;
            break;
    }
}

void G(void)
{
    while (a < b)
    {
        a++;
    }
}

void H(void)
{
    do
    {
        b--;
        if (b <= a)
        {
            break;
        }
    } while (true);
}

void I(void)
{
    do
    {
        a++;
        if (a >= b)
        {
            break;
        }
    } while (true);
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Functions_MatchWhenErrorCatchYield_Expressions_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = 1
    b = 2

functions
    F()
        match b
            when a + 1
                return b
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "a", "=", "1",
                "b", "=", "2",
                "functions",
                "F", "(", ")",
                "match", "b",
                "when", "a", "+", "1",
                "return", "b",
            }, significant);

            var ast = parser.Parse(tokens);
            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "F");
            Assert.AreEqual(1, function.FunctionBody.Count);
            Assert.AreEqual(NodeKind.MatchStatement, function.FunctionBody[0].Kind);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// properties
auto a = (int64_t)1;
auto b = (int64_t)2;

// functions
void F(void)
{
    switch (b)
    {
        case (a + 1):
            return b;
            break;
    }
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesAndFunctions_IfElseExamples_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = 1
    b = 2
functions
    F()
        if a != b
            a = b

    G()
        if a == b
            a += 1
        else
            a = b

    H()
        if a == b
            a += 1
        else if a < b
            a = b + 1
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "a", "=", "1",
                "b", "=", "2",
                "functions",
                "F", "(", ")",
                "if", "a", "!=", "b",
                "a", "=", "b",
                "G", "(", ")",
                "if", "a", "==", "b",
                "a", "+=", "1",
                "else",
                "a", "=", "b",
                "H", "(", ")",
                "if", "a", "==", "b",
                "a", "+=", "1",
                "else", "if", "a", "<", "b",
                "a", "=", "b", "+", "1"
            }, significant);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(2, properties.Count);
            CollectionAssert.AreEqual(new[] { "a", "b" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyName).ToArray());

            var functions = ast.Where(n => n.Kind == NodeKind.FunctionDeclaration).ToList();
            Assert.AreEqual(3, functions.Count);
            CollectionAssert.AreEqual(new[] { "F", "G", "H" }, functions.Select(f => ((FunctionDeclarationAstNode)f).FunctionDeclarationName).ToArray());
            Assert.AreEqual(NodeKind.IfStatement, ((FunctionDeclarationAstNode)functions[0]).FunctionBody[0].Kind);
            Assert.AreEqual(NodeKind.IfStatement, ((FunctionDeclarationAstNode)functions[1]).FunctionBody[0].Kind);
            Assert.AreEqual(NodeKind.IfStatement, ((FunctionDeclarationAstNode)functions[2]).FunctionBody[0].Kind);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// properties
auto a = (int64_t)1;
auto b = (int64_t)2;

// functions
void F(void)
{
    if (a != b)
    {
        a = b;
    }
}

void G(void)
{
    if (a == b)
    {
        a += 1;
    }
    else
    {
        a = b;
    }
}

void H(void)
{
    if (a == b)
    {
        a += 1;
    }
    else
    {
        a = b + 1;
    }
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void StartIf_StringAssignment_IncludesStringHeader()
        {
            const string src =
@"start
    if 1 == 1
        message = ""Hello""
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <PumaType/String.hpp>

// start
int main()
{
    if (1 == 1)
    {
        message = PumaType::String(""Hello"", (size_t)(sizeof(""Hello"") - 1));
    }
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void FunctionsExample_MissingParameterType_Parser_ThrowsCompilerError()
        {
            const string src =
@"functions
    Add(a, b int) int
        return a + b
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "Add", "(", "a", ",", "b", "int", ")", "int",
                "return", "a", "+", "b"
            }, significant);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "missing the type");
        }

        [TestMethod]
        public void FunctionsExample_MissingParameterName_Parser_ThrowsCompilerError()
        {
            const string src =
@"functions
    F(int, b int) int
        return b
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "F", "(", "int", ",", "b", "int", ")", "int",
                "return", "b"
            }, significant);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "missing the name");
        }

        [TestMethod]
        public void FunctionsExample_MissingParameterNameAndType_Parser_ThrowsCompilerError()
        {
            const string src =
@"functions
    Add(a int, , b int) int
        return a + b
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "Add", "(", "a", "int", ",", ",", "b", "int", ")", "int",
                "return", "a", "+", "b"
            }, significant);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "missing the name and type");
        }

        [TestMethod]
        public void ParserErrorMessages_AreCovered()
        {
            var cases = new (string Source, string MessagePart)[]
            {
                ("start\n    a = 1\ninitialize\n    b = 2\n", "Only one of 'start' or 'initialize'"),
                ("module\n    M\ntype\n    T is object\n", "Only one of 'module', 'type', or 'trait'"),
                ("properties\n    a = 1\nproperties\n    b = 2\n", "Duplicate section 'properties'"),
                ("start\n    a = 1\nproperties\n    b = 2\n", "is out of order after 'start'"),
                ("a = 1\nfunctions\n    F()\n", "Sections are not allowed after implicit start statements"),
                ("type\n    MyType is object\nstart\n    a = 1\n", "start section is only allowed in module files"),
                ("start\n    WriteLn \"x\")\n", "Expected '(' after WriteLn."),
                ("start\n    WriteLn(1)\n", "Expected string literal in WriteLn"),
                ("start\n    WriteLn(\"x\"\n", "Expected ')' after WriteLn argument."),
                ("trait\n    MyTrait is object\n", "Unexpected inheritance in trait declaration"),
                ("type\n    MyType object\n", "must include an 'is' base type"),
                ("type\n    MyType is\n", "Missing base type after 'is'."),
                ("type\n    MyType is object has\n", "Missing trait list after 'has'."),
                ("use\n    a/b.h as\n", "Expected alias identifier after 'as'"),
                ("use\n    a/b.h as alias\n", "File path use statements cannot specify an alias"),
                ("start\n    a = b if c\n", "Conditional expressions require an 'else' branch"),
                ("start\n    a = 1 == 2 == 3\n", "Only one consecutive equality expression is allowed"),
                ("start\n    a = 1 < 2 < 3\n", "Only one consecutive relational expression is allowed"),
                ("start\n    a = 1:2:3\n", "Only one consecutive pair or range expression is allowed"),
                ("start\n    a = !!b\n", "Unary operators cannot be repeated consecutively"),
                ("properties\n    a int\n", "Property declarations must use assignment"),
                ("start\n    = 1\n", "Assignment statements require left and right expressions"),
                ("start\n    has\n", "Has statements require a condition"),
                ("start\n    if\n", "If statements require a condition expression"),
                ("start\n    match\n", "Match statements require an expression"),
                ("start\n    when\n", "When statements require a condition"),
                ("start\n    while\n", "While statements require a condition"),
                ("start\n    for in in xs\n", "For statements require the 'in' keyword and a variable name"),
                ("functions\n    Add a int\n", "Function declarations require a parameter list"),
                ("functions\n    (a int) int\n", "Function declarations require a name"),
                ("functions\n    Add(a, b int) int\n", "missing the type"),
                ("functions\n    Add(int, b int) int\n", "missing the name"),
                ("functions\n    Add(a int, , b int) int\n", "missing the name and type"),
                ("start(\n", "Unterminated parameter list in section header")
            };

            foreach (var (source, messagePart) in cases)
            {
                AssertParserError(source, messagePart);
            }
        }

        [TestMethod]
        public void ParserSectionDiagnostics_DuplicateAndOrderMessages_AreStable()
        {
            var cases = new (string Source, string ExpectedMessage)[]
            {
                (
                    "properties\n    a = 1\nproperties\n    b = 2\n",
                    "Line 3, column 1: Duplicate section 'properties'. Remove the extra 'properties' section."),
                (
                    "start\n    a = 1\nproperties\n    b = 2\n",
                    "Line 3, column 1: Section 'properties' is out of order after 'start'. Fix: move 'properties' to match this order (all optional): use, type/trait/module, enums, records, properties, start/initialize, finalize, functions."),
                (
                    "initialize\n    a = 1\nstart\n    b = 2\n",
                    "Line 3, column 1: Only one of 'start' or 'initialize' sections may appear in a file.")
            };

            foreach (var (source, expectedMessage) in cases)
            {
                var lexer = new Puma.Lexer();
                var parser = new Puma.Parser();
                var tokens = lexer.Tokenize(source);

                var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
                Assert.AreEqual(expectedMessage, ex.Message);
            }
        }

        [TestMethod]
        public void ParserAssignmentAndExpressionDiagnostics_IncludeLocations()
        {
            var cases = new (string Source, string ExpectedMessage)[]
            {
                (
                    "properties\n    value = 1 const\nstart\n    value = 2\n",
                    "Line 4, column 5: Cannot assign to constant property 'value'."),
                (
                    "start\n    value = left if condition\n",
                    "Line 2, column 18: Conditional expressions require an 'else' branch.")
            };

            foreach (var (source, expectedMessage) in cases)
            {
                var lexer = new Puma.Lexer();
                var parser = new Puma.Parser();
                var tokens = lexer.Tokenize(source);

                var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
                Assert.AreEqual(expectedMessage, ex.Message);
            }
        }

        [TestMethod]
        public void ParserTypeUseAndLoopDiagnostics_IncludeLocations()
        {
            var cases = new (string Source, string ExpectedMessage)[]
            {
                (
                    "type\n    MyType object\n",
                    "Line 2, column 5: Type declarations must include an 'is' base type."),
                (
                    "use\n    a/b.h as\n",
                    "Line 2, column 11: Expected alias identifier after 'as' in use statement."),
                (
                    "start\n    while\n",
                    "Line 2, column 5: While statements require a condition.")
            };

            foreach (var (source, expectedMessage) in cases)
            {
                var lexer = new Puma.Lexer();
                var parser = new Puma.Parser();
                var tokens = lexer.Tokenize(source);

                var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
                Assert.AreEqual(expectedMessage, ex.Message);
            }
        }

        [TestMethod]
        public void ParserErrorMessages_AreAvoided_WithValidInputs()
        {
            var validCases = new[]
            {
                "start\n    a = 1\n",
                "module\n    M\n",
                "properties\n    a = 1\nstart\n    b = 2\n",
                "functions\n    F()\n",
                "module\n    M\nstart\n    a = 1\n",
                "start\n    WriteLn(\"x\")\n",
                "trait\n    MyTrait\n",
                "type\n    MyType is object\n",
                "type\n    MyType is object has IPrintable\n",
                "use\n    System.IO as IO\n",
                "use\n    a/b.h\n",
                "start\n    a = b if c else d\n",
                "start\n    a = 1 == 2\n",
                "start\n    a = 1 < 2\n",
                "start\n    a = 1:2\n",
                "start\n    a = !b\n",
                "properties\n    a = 1\n",
                "start\n    a = 1\n",
                "start\n    has x\n",
                "start\n    if x\n        a = 1\n",
                "start\n    match x\n        when 1\n            a = 1\n",
                "start\n    when x\n        a = 1\n",
                "start\n    while x\n        a = 1\n",
                "start\n    for i in xs\n        a = i\n",
                "functions\n    Add(a int) int\n        return a\n",
                "functions\n    Add(a int, b int) int\n        return a + b\n",
                "functions\n    Add(a int, c int) int\n        return a + c\n",
                "start()\n    a = 1\n"
            };

            foreach (var source in validCases)
            {
                AssertParserSuccess(source);
            }
        }

        [TestMethod]
        public void FunctionsExample_EmptyParameterList_Parser_Accepts()
        {
            const string src =
@"functions
    F() int
        return 1
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "F", "(", ")", "int",
                "return", "1"
            }, significant);

            var ast = parser.Parse(tokens);
            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "F");
            Assert.AreEqual(0, function.FunctionParameterList.Count);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// functions
int64_t F(void)
{
    return 1;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void FunctionsExample_MissingParameterListAndReturnType_DefaultToVoid()
        {
            const string src =
@"functions
    F()
        x = 1
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "F", "(", ")",
                "x", "=", "1"
            }, significant);

            var ast = parser.Parse(tokens);
            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "F");
            Assert.AreEqual(0, function.FunctionParameterList.Count);
            Assert.IsTrue(string.IsNullOrWhiteSpace(function.FunctionDeclarationReturnType));

            var generated = codegen.Generate(ast);
            var expected =
@"// functions
void F(void)
{
    x = 1;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Functions_DefaultParameterValues_AndCallSiteDefaults_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"functions
    LogValues(a int, b int = 10, c int = 20)
    Caller()
        LogValues(1)
        LogValues(1, 2)
        LogValues(1, 2, 3)
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "functions",
                "LogValues", "(", "a", "int", ",", "b", "int", "=", "10", ",", "c", "int", "=", "20", ")",
                "Caller", "(", ")",
                "LogValues", "(", "1", ")",
                "LogValues", "(", "1", ",", "2", ")",
                "LogValues", "(", "1", ",", "2", ",", "3", ")"
            }, significant);

            var ast = parser.Parse(tokens);
            var logValues = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "LogValues");
            Assert.AreEqual(3, logValues.FunctionParameterList.Count);
            Assert.AreEqual("10", logValues.FunctionParameterList[1].DefaultExpression?.Value);
            Assert.AreEqual("20", logValues.FunctionParameterList[2].DefaultExpression?.Value);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// functions
void LogValues(int64_t a, int64_t b, int64_t c)
{
}

void Caller(void)
{
    LogValues(1, 10, 20);
    LogValues(1, 2, 20);
    LogValues(1, 2, 3);
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Start_NumericLiteralEdgeCases_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"start
    decNeg = -42
    exp64 = 1.25e+3 flt64
    exp32 = 6.5e-1 flt32
    hex32 = 0x1F uint32
    bin8 = 0b1010 uint8
    oct16 = 0o17 uint16
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            Assert.IsFalse(tokens.Any(t => t.Category == Puma.Lexer.TokenCategory.Unknown), "Expected no Unknown tokens for numeric edge cases.");

            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "start",
                "decNeg", "=", "-", "42",
                "exp64", "=", "1.25e+3", "flt64",
                "exp32", "=", "6.5e-1", "flt32",
                "hex32", "=", "0x1F", "uint32",
                "bin8", "=", "0b1010", "uint8",
                "oct16", "=", "0o17", "uint16"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// start
int main()
{
    auto decNeg = (int64_t)-42;
    auto exp64 = (double)1.25e+3;
    auto exp32 = (float)6.5e-1;
    auto hex32 = (uint32_t)0x1F;
    auto bin8 = (uint8_t)0b1010;
    auto oct16 = (uint16_t)0o17;
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void LexerErrorPaths_AreCovered_WithUnknownTokens()
        {
            var invalidCases = new[]
            {
                "start\n    s = \"\\q\"\n",
                "start\n    c = '\\q'\n",
                "start\n    n = 0b102\n",
                "start\n    a = @\n"
            };

            foreach (var source in invalidCases)
            {
                AssertLexerHasUnknownToken(source);
            }
        }

        [TestMethod]
        public void LexerErrorPaths_AreAvoided_WithValidInputs()
        {
            var validCases = new[]
            {
                "start\n    s = \"\\n\"\n",
                "start\n    c = '\\n'\n",
                "start\n    n = 0b1010\n",
                "start\n    a = 1\n"
            };

            foreach (var source in validCases)
            {
                AssertLexerHasNoUnknownToken(source);
            }
        }

        [TestMethod]
        public void CodegenIncompleteExpressionAst_ThrowsCompilerError()
        {
            var ast = new List<Node>
            {
                Node.CreateSection(Puma.Parser.Section.Properties),
                Node.CreatePropertyDeclaration("p", null),
                Node.CreateSection(Puma.Parser.Section.Start)
            };

            var codegen = new Puma.Codegen();
            var ex = Assert.ThrowsException<InvalidOperationException>(() => codegen.Generate(ast));

            StringAssert.Contains(ex.Message, "Expression AST node is required");
        }

        [TestMethod]
        public void CodegenFallbackPaths_AreAvoided_WithValidInput()
        {
            const string src =
@"properties
    p = 1 int

start
    q = 2 int
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            var expected =
@"#include <cstdint>

// properties
auto p = (int64_t)1;

// start
int main()
{
    auto q = (int64_t)2;
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
            Assert.IsFalse(generated.Contains("{0}", StringComparison.Ordinal));
            Assert.IsFalse(generated.Contains(" = ;", StringComparison.Ordinal));
        }

        [TestMethod]
        public void Properties_LogicalExpression_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    enabled = ready and not disabled
";
            const string expected =
@"// properties
auto enabled = (ready && !disabled);
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();
            var generated = codegen.Generate(parser.Parse(lexer.Tokenize(src)));

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }
    }
}
