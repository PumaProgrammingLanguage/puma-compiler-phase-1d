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
    public class CharacterRuntimeExpressionTest
    {
        [DataTestMethod]
        [DataRow("'A'", "\\x41")]
        [DataRow("'\\n'", "\\x0A")]
        [DataRow("'\\0'", "\\x00")]
        [DataRow("'\\a'", "\\x07")]
        [DataRow("'\\b'", "\\x08")]
        [DataRow("'\\f'", "\\x0C")]
        [DataRow("'\\r'", "\\x0D")]
        [DataRow("'\\t'", "\\x09")]
        [DataRow("'\\v'", "\\x0B")]
        [DataRow("5C hex char", "\\x5C")]
        [DataRow("'\\\''", "\\x27")]
        [DataRow("'\"'", "\\x22")]
        [DataRow("'\\\"'", "\\x22")]
        [DataRow("41 hex char", "\\x41")]
        [DataRow("0E9 hex char", "\\xC3\\xA9")]
        [DataRow("'é'", "\\xC3\\xA9")]
        [DataRow("000020AC hex char", "\\xE2\\x82\\xAC")]
        [DataRow("0001F600 hex char", "\\xF0\\x9F\\x98\\x80")]
        [DataRow("20AC hex char", "\\xE2\\x82\\xAC")]
        [DataRow("1F600 hex char", "\\xF0\\x9F\\x98\\x80")]
        public void CharacterExpressions_EmitExactUtf8AndExecuteAgainstRuntime(string literal, string bytes)
        {
            var source = $"properties\n    value = {literal}\n\nfunctions\n    Echo(c char = {literal}) char\n        return c\n    Literal() char\n        return {literal}\n    Apply()\n        value = Echo(Literal())\n    Default()\n        value = Echo()\n";
            var character = $"PumaType::Character(reinterpret_cast<const uint8_t*>(\"{bytes}\"))";
            var expected = $"#include <PumaType/Character.hpp>\n\n// properties\nauto value = {character};\n\n// functions\nPumaType::Character Echo(PumaType::Character c)\n{{\n    return c;\n}}\n\nPumaType::Character Literal(void)\n{{\n    return {character};\n}}\n\nvoid Apply(void)\n{{\n    value = Echo(Literal());\n}}\n\nvoid Default(void)\n{{\n    value = Echo({character});\n}}";
            var ast = new Parser().Parse(new Lexer().Tokenize(source));
            var generated = new Codegen().GenerateResult(ast);
            Assert.AreEqual(expected, generated.SourceCode.Replace("\r\n", "\n").Trim());
            CollectionAssert.AreEqual(new[] { "PumaType" }, generated.RequiredRuntimeLibraries.ToArray());

            var nativeAssertions = $"\n#include <cstring>\nint main()\n{{\n    const char expected[] = \"{bytes}\";\n    if (value.Size() != sizeof(expected) - 1 || std::memcmp(value.ToUTF8(), expected, sizeof(expected) - 1) != 0) return 1;\n    Apply();\n    if (std::memcmp(value.ToUTF8(), expected, sizeof(expected) - 1) != 0) return 2;\n    Default();\n    if (std::memcmp(value.ToUTF8(), expected, sizeof(expected) - 1) != 0) return 3;\n    return 0;\n}}\n";
            CompileAndRun(generated.SourceCode + nativeAssertions);
        }

        [DataTestMethod]
        [DataRow("0D800 hex char")]
        [DataRow("110000 hex char")]
        [DataRow("0FFFFFFFFFFFFFFFF hex char")]
        public void HexCharacter_InvalidCodePoint_ReportsError(string literal)
        {
            var tokens = new Lexer().Tokenize($"start\n    value = {literal}\n");
            var error = Assert.ThrowsException<InvalidOperationException>(() => new Parser().Parse(tokens));
            StringAssert.Contains(error.Message, "Invalid hexadecimal character literal");
        }

        [TestMethod]
        public void RadixNumbers_EmitAndExecuteWithExpectedValues()
        {
            const string source = "properties\n    hexValue = 0FFFF hex\n    octValue = 077 oct\n";
            const string expected = "#include <cstdint>\n\n// properties\nauto hexValue = (int64_t)0x0FFFF;\nauto octValue = (int64_t)0077;";
            var generated = new Codegen().Generate(new Parser().Parse(new Lexer().Tokenize(source)));
            Assert.AreEqual(expected, generated.Replace("\r\n", "\n").Trim());
            CompileAndRun(generated + "\nint main() { return hexValue == 65535 && octValue == 63 ? 0 : 1; }\n");
        }

        [TestMethod]
        public void CharacterAstReplacement_UpdatesUtf8OutputAndSupportsCodegenReuse()
        {
            const string source = "start\n    value = 'A'\n";
            const string replacementSource = "start\n    value = 20AC hex char\n";
            const string expected = "#include <PumaType/Character.hpp>\n\n// start\nint main()\n{\n    auto value = PumaType::Character(reinterpret_cast<const uint8_t*>(\"\\xE2\\x82\\xAC\"));\n\n    return 0;\n}";
            var parser = new Parser();
            var ast = parser.Parse(new Lexer().Tokenize(source));
            var replacement = parser.Parse(new Lexer().Tokenize(replacementSource));
            ast.OfType<AssignmentStatementAstNode>().Single().AssignmentRightExpression =
                replacement.OfType<AssignmentStatementAstNode>().Single().AssignmentRightExpression;
            var codegen = new Codegen();
            Assert.AreEqual(expected, codegen.Generate(ast).Replace("\r\n", "\n").Trim());
            CompileAndRun(codegen.Generate(ast));
            Assert.AreEqual(expected, codegen.Generate(replacement).Replace("\r\n", "\n").Trim());
        }

        private static void CompileAndRun(string generated)
        {
            var runtime = Program.FindInstalledPumaRuntime();
            Assert.IsNotNull(runtime, "Set PUMA_STDLIB_ROOT to the installed standard-library root.");
            var compilerPath = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles), "LLVM", "bin", "clang++.exe");
            var includePath = runtime.IncludeDirectory;
            var typeLibrary = Path.Combine(runtime.LibraryDirectory, "PumaType.lib");
            var directory = Path.Combine(Path.GetTempPath(), $"PumaCharacterTests-{Guid.NewGuid():N}");
            Directory.CreateDirectory(directory);
            try
            {
                Assert.IsTrue(File.Exists(compilerPath), $"clang++ was not found at '{compilerPath}'.");
                Assert.IsTrue(File.Exists(Path.Combine(includePath, "PumaType", "Character.hpp")), "Character runtime header was not found.");
                Assert.IsTrue(File.Exists(typeLibrary), $"PumaType library was not found at '{typeLibrary}'.");
                var sourcePath = Path.Combine(directory, "generated.cpp");
                var executablePath = Path.Combine(directory, "generated.exe");
                File.WriteAllText(sourcePath, generated);
                var startInfo = new ProcessStartInfo
                {
                    FileName = compilerPath,
                    RedirectStandardError = true,
                    UseShellExecute = false,
                    ArgumentList = { "-std=c++20", "--target=x86_64-pc-windows-msvc", "-fms-runtime-lib=dll", "-I", includePath, sourcePath, typeLibrary, "-o", executablePath }
                };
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
                using var process = Process.Start(startInfo);
                Assert.IsNotNull(process);
                var standardError = process.StandardError.ReadToEnd();
                process.WaitForExit();
                Assert.AreEqual(0, process.ExitCode, standardError);
                using var executable = Process.Start(new ProcessStartInfo { FileName = executablePath, UseShellExecute = false });
                Assert.IsNotNull(executable);
                executable.WaitForExit();
                Assert.AreEqual(0, executable.ExitCode, "Generated character program failed its UTF-8 assertions.");
            }
            finally
            {
                Directory.Delete(directory, recursive: true);
            }
        }
    }
}
