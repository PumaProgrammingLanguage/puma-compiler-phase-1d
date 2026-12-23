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

using Microsoft.VisualStudio.TestTools.UnitTesting;
using Puma;

namespace test
{
    [TestClass]
    public class LexerParserCodeGenTest3
    {
        private static string Normalize(string s) =>
            s.Replace("\r\n", "\n").Replace("\r", "\n");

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
        public void Sanity_NewUnitTestFile_IsIncluded()
        {
            const string src =
@"start
    a = 1
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            var expected =
@"#include <cstdint>

// start
int main()
{
    auto a = (int64_t)1;
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesFunctions_OperatorPrecedenceMix_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = -20
    b = 20
    c = true
    d = false
    e = 40
    f = -40
    g = true
    h = false

functions
    F()
        x = a + b - e
        x = a - b + f
        x = a * b / e
        x = a / b * f

        x = a + b * e
        x = a - b / f
        x = a * b + e
        x = a / b - f

        x = a + b / e
        x = a - b * f
        x = a / b + e
        x = a * b - f
        x = ~a % b
        x = ~(a % b)

        y = c and d or g
        y = c or d and h

        z = a & b | e
        z = a | b & f
        z = a & b ^ e
        z = a ^ b & e
        z = a | b ^ f
        z = a ^ b | f
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            Assert.IsFalse(tokens.Any(t => t.Category == Puma.Lexer.TokenCategory.Unknown), "Expected lexer to tokenize all operators without Unknown tokens.");

            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "a", "=", "-", "20",
                "b", "=", "20",
                "c", "=", "true",
                "d", "=", "false",
                "e", "=", "40",
                "f", "=", "-", "40",
                "g", "=", "true",
                "h", "=", "false",
                "functions",
                "F", "(", ")",
                "x", "=", "a", "+", "b", "-", "e",
                "x", "=", "a", "-", "b", "+", "f",
                "x", "=", "a", "*", "b", "/", "e",
                "x", "=", "a", "/", "b", "*", "f",
                "x", "=", "a", "+", "b", "*", "e",
                "x", "=", "a", "-", "b", "/", "f",
                "x", "=", "a", "*", "b", "+", "e",
                "x", "=", "a", "/", "b", "-", "f",
                "x", "=", "a", "+", "b", "/", "e",
                "x", "=", "a", "-", "b", "*", "f",
                "x", "=", "a", "/", "b", "+", "e",
                "x", "=", "a", "*", "b", "-", "f",
                "x", "=", "~", "a", "%", "b",
                "x", "=", "~", "(", "a", "%", "b", ")",
                "y", "=", "c", "and", "d", "or", "g",
                "y", "=", "c", "or", "d", "and", "h",
                "z", "=", "a", "&", "b", "|", "e",
                "z", "=", "a", "|", "b", "&", "f",
                "z", "=", "a", "&", "b", "^", "e",
                "z", "=", "a", "^", "b", "&", "e",
                "z", "=", "a", "|", "b", "^", "f",
                "z", "=", "a", "^", "b", "|", "f"
            }, significant);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(8, properties.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e", "f", "g", "h" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyName).ToArray());

            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "F");
            Assert.AreEqual(22, function.FunctionBody.Count);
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
auto e = (int64_t)40;
auto f = (int64_t)-40;
auto g = true;
auto h = false;

// functions
void F(void)
{
    x = (a + b) - e;
    x = (a - b) + f;
    x = (a * b) / e;
    x = (a / b) * f;
    x = a + (b * e);
    x = a - (b / f);
    x = (a * b) + e;
    x = (a / b) - f;
    x = a + (b / e);
    x = a - (b * f);
    x = (a / b) + e;
    x = (a * b) - f;
    x = ~a % b;
    x = ~(a % b);
    y = (c && d) || g;
    y = c || (d && h);
    z = (a & b) | e;
    z = a | (b & f);
    z = (a & b) ^ e;
    z = a ^ (b & e);
    z = a | (b ^ f);
    z = (a ^ b) | f;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesStart_ReassignConstant_ThrowsParserError()
        {
            const string src =
@"properties
    PI = 3.14159 const
    MAX_RADIUS = 5.0 const

start
    MAX_RADIUS = 10
    PI = 3.14
    r = MAX_RADIUS
    area = 2.0 * PI * (r * r)
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to constant property");
        }

        [TestMethod]
        public void PropertiesStart_ConstantMutationDiagnostic_InStart_IsConsistent()
        {
            const string src =
@"properties
    MAX_RADIUS = 5.0 const

start
    MAX_RADIUS = 10
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to constant property");
            StringAssert.Contains(ex.Message, "MAX_RADIUS");
        }

        [TestMethod]
        public void PropertiesInitialize_ConstantMutationDiagnostic_InInitialize_IsConsistent()
        {
            const string src =
@"properties
    MAX_RADIUS = 5.0 const

initialize
    MAX_RADIUS = 10
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to constant property");
            StringAssert.Contains(ex.Message, "MAX_RADIUS");
        }

        [TestMethod]
        public void PropertiesFunctions_ConstantMutationDiagnostic_InFunctions_IsConsistent()
        {
            const string src =
@"properties
    MAX_RADIUS = 5.0 const

functions
    Update()
        MAX_RADIUS = 10
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to constant property");
            StringAssert.Contains(ex.Message, "MAX_RADIUS");
        }

        [TestMethod]
        public void PropertiesStart_ReadonlyMutationDiagnostic_InStart_IsConsistent()
        {
            const string src =
@"properties
    profile = Shape() readonly

start
    profile = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly property");
            StringAssert.Contains(ex.Message, "profile");
        }

        [TestMethod]
        public void PropertiesInitialize_ReadonlyMutationDiagnostic_InInitialize_IsConsistent()
        {
            const string src =
@"properties
    profile = Shape() readonly

initialize
    profile = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly property");
            StringAssert.Contains(ex.Message, "profile");
        }

        [TestMethod]
        public void PropertiesFunctions_ReadonlyMutationDiagnostic_InFunctions_IsConsistent()
        {
            const string src =
@"properties
    profile = Shape() readonly

functions
    Update()
        profile = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly property");
            StringAssert.Contains(ex.Message, "profile");
        }

        [TestMethod]
        public void Start_ReadwriteLocalVariable_Reassignment_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"start
    count = 1 readwrite
    count = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            var expected =
@"#include <cstdint>

// start
int main()
{
    auto count = (int64_t)1;
    count = 2;
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesStart_ReadwriteProperty_ReassignmentAndModifierParsed_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    total = 1 readwrite

start
    total = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var property = ast.Single(n => n.Kind == NodeKind.PropertyDeclaration && ((PropertyDeclarationAstNode)n).PropertyName == "total");
            CollectionAssert.Contains(((PropertyDeclarationAstNode)property).PropertyModifiers, "readwrite");

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

auto total = (int64_t)1;

// start
int main()
{
    total = (int64_t)2;

    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Functions_ReadwriteParameter_MutationAndModifierParsed_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"functions
    Increment(value int readwrite) int
        value = value + 1
        return value
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "Increment");
            CollectionAssert.Contains(function.FunctionParameterList[0].Modifiers, "readwrite");

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// functions
int64_t Increment(int64_t value)
{
    value = value + 1;
    return value;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Functions_ConstParameter_ModifierParsed_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"functions
    Echo(value int const) int
        return value
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "Echo");
            CollectionAssert.Contains(function.FunctionParameterList[0].Modifiers, "const");

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// functions
int64_t Echo(const int64_t value)
{
    return value;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Functions_ConstParameter_PairedOutput_QualifiesOnlyConstParameter()
        {
            const string src = """
                functions
                    Add(baseValue int const, increment int) int
                        return baseValue + increment
                """;
            const string expectedHeader = """
                #ifndef GUARD
                #define GUARD

                #include <cstdint>

                int64_t Add(const int64_t baseValue, int64_t increment);

                #endif // GUARD
                """;
            const string expectedSource = """
                #include "FunctionsAndProperties.hpp"

                // functions
                int64_t Add(const int64_t baseValue, int64_t increment)
                {
                    return baseValue + increment;
                }
                """;

            AssertPairedOutput(src, "FunctionsAndProperties.hpp", expectedHeader, expectedSource);
        }

        [TestMethod]
        public void FunctionsAndProperties_ProvidedExample_EmitsExactPairedOutput()
        {
            const string src = """
                properties
                        visits = 0

                start
                        second = Add(Add(5, 3), 4)
                        visit = RecordVisit()
                        label = Label(second)
                        WriteLn("nested call={second}, visits={visit}")
                        WriteLn(label)
                        Pause()

                functions
                        Add(baseValue int const, increment int) int
                                return baseValue + increment

                        Report(value int = 7)
                                PumaConsole.WriteLn("default argument={value}")

                        RecordVisit() int
                                Report()
                                visits += 1
                                return visits

                        Label(value int) str
                                return "Value: {value}"
                """;
            const string expectedSource = """
                #include "FunctionsAndProperties.hpp"

                #include <string>
                #include <PumaConsole/Console.hpp>

                static int64_t visits = (int64_t)0;

                // functions
                int64_t Add(const int64_t baseValue, int64_t increment)
                {
                    return baseValue + increment;
                }

                void Report(int64_t value)
                {
                    PumaConsole::WriteLn((PumaType::String("default argument=", (size_t)(sizeof("default argument=") - 1)) + [](const auto& value) { const auto puma_tmp_str_0 = std::to_string(value); return PumaType::String(puma_tmp_str_0.c_str(), (size_t)puma_tmp_str_0.size()); }(value)));
                }

                int64_t RecordVisit(void)
                {
                    Report(7);
                    visits += 1;
                    return visits;
                }

                PumaType::String Label(int64_t value)
                {
                    return PumaType::String("Value: ", (size_t)(sizeof("Value: ") - 1)) + [](const auto& value) { const auto puma_tmp_str_0 = std::to_string(value); return PumaType::String(puma_tmp_str_0.c_str(), (size_t)puma_tmp_str_0.size()); }(value);
                }

                // start
                int main()
                {
                    auto second = Add(Add(5, 3), 4);
                    auto visit = RecordVisit();
                    auto label = Label(second);
                    PumaConsole::WriteLn((PumaType::String("nested call=", (size_t)(sizeof("nested call=") - 1)) + [](const auto& value) { if constexpr (requires { value.ToUTF8(); value.Size(); }) { return PumaType::String(value.ToUTF8(), (size_t)value.Size()); } else if constexpr (requires { value.GetCharSize(); }) { return PumaType::String(value); } else { const auto puma_tmp_str_0 = std::to_string(value); return PumaType::String(puma_tmp_str_0.data(), (size_t)puma_tmp_str_0.size()); } }(second) + PumaType::String(", visits=", (size_t)(sizeof(", visits=") - 1)) + [](const auto& value) { if constexpr (requires { value.ToUTF8(); value.Size(); }) { return PumaType::String(value.ToUTF8(), (size_t)value.Size()); } else if constexpr (requires { value.GetCharSize(); }) { return PumaType::String(value); } else { const auto puma_tmp_str_0 = std::to_string(value); return PumaType::String(puma_tmp_str_0.data(), (size_t)puma_tmp_str_0.size()); } }(visit)));
                    PumaConsole::WriteLn(label);
                    PumaConsole::Pause();

                    return 0;
                }
                """;
            const string expectedHeader = """
                #ifndef GUARD
                #define GUARD

                #include <cstdint>
                #include <PumaType/String.hpp>

                int64_t Add(const int64_t baseValue, int64_t increment);
                void Report(int64_t value = 7);
                int64_t RecordVisit(void);
                PumaType::String Label(int64_t value);

                #endif // GUARD
                """;

            AssertPairedOutput(src, "FunctionsAndProperties.hpp", expectedHeader, expectedSource);
        }

        [TestMethod]
        public void StringIteration_ProvidedExample_MatchesGeneratedPairedFiles()
        {
            var repositoryRoot = FindRepositoryRoot();
            var exampleDirectory = Path.Combine(repositoryRoot, "ExampleCode");
            var source = File.ReadAllText(Path.Combine(exampleDirectory, "StringIteration.puma"));
            var expectedSource = Normalize(GeneratedCppExpectations.WithoutLineDirectives(
                File.ReadAllText(Path.Combine(exampleDirectory, "StringIteration.cpp"))));
            Assert.IsTrue(expectedSource.StartsWith(GeneratedCppExpectations.Disclaimer, StringComparison.Ordinal));
            expectedSource = expectedSource[GeneratedCppExpectations.Disclaimer.Length..].TrimEnd();

            var expectedHeader = Normalize(File.ReadAllText(Path.Combine(exampleDirectory, "StringIteration.hpp")));
            Assert.IsTrue(expectedHeader.StartsWith(GeneratedCppExpectations.Disclaimer, StringComparison.Ordinal));
            expectedHeader = expectedHeader[GeneratedCppExpectations.Disclaimer.Length..].TrimEnd();
            var guard = System.Text.RegularExpressions.Regex.Match(expectedHeader,
                @"\A#ifndef (STRINGITERATION_PUMA_[0-9A-F]{8})\n#define \1\n\n#endif // \1\n?\z");
            Assert.IsTrue(guard.Success, expectedHeader);
            expectedHeader = expectedHeader.Replace(guard.Groups[1].Value, "GUARD", StringComparison.Ordinal);

            AssertPairedOutput(source, "StringIteration.hpp", expectedHeader, expectedSource);
        }

        [TestMethod]
        public void NumericExpressions_ProvidedExample_MatchesGeneratedPairedFiles()
        {
            var repositoryRoot = FindRepositoryRoot();
            var sourcePath = Path.Combine(repositoryRoot, "ExampleCode", "NumericExpressions.puma");
            var fixtures = Path.Combine(repositoryRoot, "Puma.Tests", "Fixtures");
            var source = File.ReadAllText(sourcePath);
            var expectedSource = File.ReadAllText(Path.Combine(fixtures, "NumericExpressions.cpp.txt")).TrimEnd();
            expectedSource = System.Text.RegularExpressions.Regex.Replace(expectedSource, @"^\t", "    ",
                System.Text.RegularExpressions.RegexOptions.Multiline);
            var expectedHeader = File.ReadAllText(Path.Combine(fixtures, "NumericExpressions.hpp.txt")).TrimEnd();

            AssertPairedOutput(source, "NumericExpressions.hpp", expectedHeader, expectedSource, sourcePath, mapSourceLines: true);
        }

        [TestMethod]
        [DataRow("2A hex", "(int64_t)0x2A")]
        [DataRow("0FF hex", "(int64_t)0x0FF")]
        [DataRow("2A hex uint8", "(uint8_t)0x2A")]
        [DataRow("1010 bin uint8", "(uint8_t)0b1010")]
        [DataRow("77 oct uint16", "(uint16_t)077")]
        public void RadixLiteral_EmitsEquivalentCpp(string literal, string expected)
        {
            var ast = new Puma.Parser().Parse(new Puma.Lexer().Tokenize($"start\n    value = {literal}\n"));
            StringAssert.Contains(new Puma.Codegen().Generate(ast), $"auto value = {expected};");
        }

        [TestMethod]
        [DataRow("102 bin")]
        [DataRow("89 oct")]
        [DataRow("2G hex")]
        public void RadixLiteral_InvalidDigits_Throws(string literal)
        {
            var tokens = new Puma.Lexer().Tokenize($"start\n    value = {literal}\n");
            var error = Assert.ThrowsException<InvalidOperationException>(() => new Puma.Parser().Parse(tokens));
            StringAssert.Contains(error.Message, "Invalid");
        }

        [TestMethod]
        public void Main_StatementBeforeDeclaration_PreservesSourceOrder()
        {
            const string source = "start\n    value = 2\n    value += 3\n    result = value\n";
            var ast = new Puma.Parser().Parse(new Puma.Lexer().Tokenize(source));
            var generated = new Puma.Codegen().Generate(ast);
            var assignment = generated.IndexOf("value += 3;", StringComparison.Ordinal);
            var declaration = generated.IndexOf("auto result = value;", StringComparison.Ordinal);
            Assert.IsTrue(assignment >= 0 && declaration > assignment, generated);
        }

        private static string FindRepositoryRoot()
        {
            DirectoryInfo? directory = new(AppContext.BaseDirectory);
            while (directory != null)
            {
                if (Directory.Exists(Path.Combine(directory.FullName, "ExampleCode"))
                    && File.Exists(Path.Combine(directory.FullName, "Puma.Tests", "Puma.Tests.csproj")))
                {
                    return directory.FullName;
                }

                directory = directory.Parent;
            }

            throw new DirectoryNotFoundException("Could not locate the repository root for ExampleCode test fixtures.");
        }

        [TestMethod]
        public void Functions_ConstParameter_Mutation_ThrowsParserError()
        {
            const string src =
@"functions
    Increment(value int const) int
        value = value + 1
        return value
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            Assert.AreEqual("Line 3, column 9: Cannot assign to constant parameter 'value'.", ex.Message);
        }

        [TestMethod]
        public void Start_ReadonlyLocalMutationDiagnostic_IsConsistent()
        {
            const string src =
@"start
    value = 1 readonly
    value = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "value");
        }

        [TestMethod]
        public void Initialize_ReadonlyLocalMutationDiagnostic_IsConsistent()
        {
            const string src =
@"initialize
    value = 1 readonly
    value = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "value");
        }

        [TestMethod]
        public void Functions_ReadonlyLocalMutationDiagnostic_IsConsistent()
        {
            const string src =
@"functions
    Update()
        value = 1 readonly
        value = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "value");
        }

        [TestMethod]
        public void Functions_ReadonlyParameterMutationDiagnostic_IsConsistent()
        {
            const string src =
@"functions
    Update(value int readonly)
        value = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly parameter");
            StringAssert.Contains(ex.Message, "value");
        }

        [TestMethod]
        public void Functions_ReadwriteParameterMutation_IsAllowed()
        {
            const string src =
@"functions
    Update(value int readwrite) int
        value = 2
        return value
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ast = parser.Parse(tokens);
            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "Update");
            CollectionAssert.Contains(function.FunctionParameterList[0].Modifiers, "readwrite");
        }

        [TestMethod]
        public void Functions_VarDefaultParameterRebinding_IsAllowed()
        {
            const string src =
@"functions
    Update(value int) int
        value = 2
        return value
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            var expected =
@"#include <cstdint>

// functions
int64_t Update(int64_t value)
{
    value = 2;
    return value;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Start_VarDefaultLocalRebinding_IsAllowed()
        {
            const string src =
@"start
    count = 1
    count = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            var expected =
@"#include <cstdint>

// start
int main()
{
    auto count = (int64_t)1;
    count = 2;
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesStart_ConstPropertyRebinding_IsRejected()
        {
            const string src =
@"properties
    max = 1 const

start
    max = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to constant property");
            StringAssert.Contains(ex.Message, "max");
        }

        [TestMethod]
        public void PropertiesStart_ConstSourceToVarLocal_RebindingIsAllowed_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    max = 1 const

start
    local = max
    local = 2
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
const auto max = (int64_t)1;

// start
int main()
{
    auto local = max;
    local = 2;

    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Start_ReadonlySourceAssignment_PropagatesReadonlyAndRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

start
    source = Shape() readonly
    target = source
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void Start_ReadwriteSourceAssignment_PropagatesReadonlyAndRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

start
    source = Shape() readwrite
    target = source
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void Start_ReadwriteSourceAssignment_WithReadwriteCastAllowsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

start
    source = Shape() readwrite
    target = source readwrite
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            StringAssert.Contains(generated, "auto target = source;");
            StringAssert.Contains(generated, "target = Shape();");
        }

        [TestMethod]
        public void Functions_ReadonlyParameterSourceAssignment_PropagatesReadonlyAndRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

functions
    Update(source Shape readonly)
        target = source
        target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void PropertiesStart_ReadonlyPropertySourceAssignment_PropagatesReadonlyAndRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    source = Shape() readonly

start
    target = source
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void PropertiesStart_ReadwritePropertySourceAssignment_WithReadwriteCastAllowsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    source = Shape() readwrite

start
    target = source readwrite
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            StringAssert.Contains(generated, "auto target = source;");
            StringAssert.Contains(generated, "target = Shape();");
        }

        [TestMethod]
        public void Start_ReadonlyPropagationChain_SecondTargetMutationRejected()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

start
    a = Shape() readonly
    b = a
    c = b
    c = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "c");
        }

        [TestMethod]
        public void Start_ReadwriteSource_ReadonlyCastStillRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

start
    source = Shape() readwrite
    target = source readonly
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void Start_ReadwriteCastThenReadonlyCast_SecondTargetMutationRejected()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

start
    source = Shape() readwrite
    rw = source readwrite
    ro = rw readonly
    ro = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "ro");
        }

        [TestMethod]
        public void Initialize_ReadonlyParameterSourceAssignment_PropagatesReadonlyAndRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

initialize(source Shape readonly)
    target = source
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void Initialize_ReadwriteParameterSourceAssignment_WithReadwriteOverrideAllowsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

initialize(source Shape readwrite)
    target = source readwrite
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            StringAssert.Contains(generated, "void initialize(Shape source)");
            StringAssert.Contains(generated, "auto target = source;");
            StringAssert.Contains(generated, "target = Shape();");
        }

        [TestMethod]
        public void Functions_ReadonlyPropertySourceAssignment_PropagatesReadonlyAndRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    source = Shape() readonly

functions
    Update()
        target = source
        target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void Functions_ReadwritePropertySourceAssignment_WithReadwriteOverrideAllowsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    source = Shape() readwrite

functions
    Update()
        target = source readwrite
        target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            StringAssert.Contains(generated, "target = source;");
            StringAssert.Contains(generated, "target = Shape();");
        }

        [TestMethod]
        public void Functions_ReadonlyParameterToReadwriteOverride_ThenPropagationRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

functions
    Update(source Shape readonly)
        rw = source readwrite
        ro = rw
        ro = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "ro");
        }

        [TestMethod]
        public void Functions_ReadwritePropertyToReadwriteOverride_ThenPropagationRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    source = Shape() readwrite

functions
    Update()
        rw = source readwrite
        ro = rw
        ro = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "ro");
        }

        [TestMethod]
        public void Initialize_MixedReadonlyPropertyAndReadwriteParameter_PropagationRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    seed = Shape() readonly

initialize(input Shape readwrite)
    first = input readwrite
    second = seed
    third = first
    third = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "third");
        }

        [TestMethod]
        public void Initialize_ReadonlyLocalSourceAssignment_PropagatesReadonlyAndRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

initialize
    source = Shape() readonly
    target = source
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void Functions_ReadonlyLocalSourceAssignment_PropagatesReadonlyAndRejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

functions
    Update()
        source = Shape() readonly
        target = source
        target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void Functions_ReadwriteLocalSourceAssignment_WithReadwriteOverride_AllowsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

functions
    Update()
        source = Shape() readwrite
        target = source readwrite
        target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            StringAssert.Contains(generated, "target = Shape();");
        }

        [TestMethod]
        public void Initialize_ReadwriteLocalSource_WithReadonlyOverride_RejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

initialize
    source = Shape() readwrite
    target = source readonly
    target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void Functions_ReadwriteLocalSource_WithReadonlyOverride_RejectsMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

functions
    Update()
        source = Shape() readwrite
        target = source readonly
        target = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "target");
        }

        [TestMethod]
        public void Functions_MixedSourceChainAcrossParameterPropertyAndLocal_RejectsFinalMutation()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    root = Shape() readonly

functions
    Update(input Shape readwrite)
        first = input readwrite
        second = root
        third = first
        fourth = second
        fourth = Shape()
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign to readonly local variable");
            StringAssert.Contains(ex.Message, "fourth");
        }

        [TestMethod]
        public void PropertiesStart_ReadwriteByDefault_Reassignment_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    max_length = 100
    max_width = 50.0

start
    max_length = 200
    max_width = 25.0
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significant = GetSignificantTokens(tokens).Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "max_length", "=", "100",
                "max_width", "=", "50.0",
                "start",
                "max_length", "=", "200",
                "max_width", "=", "25.0"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

auto max_length = (int64_t)100;
auto max_width = (double)50.0;

// start
int main()
{
    max_length = (int64_t)200;
    max_width = (double)25.0;

    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void TypePropertiesAndFunctions_DefaultVisibility_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"type
    DemoType is object

properties
    value = 1

functions
    GetValue() int
        return value
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significant = GetSignificantTokens(tokens).Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "type", "DemoType", "is", "object",
                "properties",
                "value", "=", "1",
                "functions",
                "GetValue", "(", ")", "int",
                "return", "value"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

class DemoType : public object
{
    // properties
    protected:
    auto value = (int64_t)1;

    // functions
    public:
    int64_t GetValue()
    {
        return value;
    }
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }
        [TestMethod]
        public void TypePublicPropertyAndPrivateFunction_VisibilityMapsToCpp_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"type
    DemoType is object

properties
    value = 1 public

functions
    GetValue() private int
        return value
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significant = GetSignificantTokens(tokens).Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "type", "DemoType", "is", "object",
                "properties",
                "value", "=", "1", "public",
                "functions",
                "GetValue", "(", ")", "int", "private",
                "return", "value"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

class DemoType : public object
{
    // properties
    public:
    auto value = (int64_t)1;

    // functions
    protected:
    int64_t GetValue()
    {
        return value;
    }
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesStart_ConstantsAndAreaExpression_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    PI = 3.14159 const
    MAX_RADIUS = 5.0 const

start
    r = MAX_RADIUS
    area = PI * (r * r)
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significant = GetSignificantTokens(tokens).Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "PI", "=", "3.14159", "const",
                "MAX_RADIUS", "=", "5.0", "const",
                "start",
                "r", "=", "MAX_RADIUS",
                "area", "=", "PI", "*", "(", "r", "*", "r", ")"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            StringAssert.Contains(generated, "const auto PI = (double)3.14159;");
            StringAssert.Contains(generated, "const auto MAX_RADIUS = (double)5.0;");
            StringAssert.Contains(generated, "// start");
            StringAssert.Contains(generated, "int main()");
            StringAssert.Contains(generated, "auto r = MAX_RADIUS;");
            StringAssert.Contains(generated, "auto area =");
            StringAssert.Contains(generated, "PI");
            StringAssert.Contains(generated, "r * r");

            var expected =
@"// properties
const auto PI = (double)3.14159;
const auto MAX_RADIUS = (double)5.0;

// start
int main()
{
    auto r = MAX_RADIUS;
    auto area = PI * (r * r);

    return 0;
}";
            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesFunctions_AssignmentOperators_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = 64
    b = 8

functions
    F()
        x = a
        x /= b
        x *= b
        x %= b
        x += b
        x -= b
        x <<= 1
        x >>= 1
        x &= b
        x ^= b
        x |= b
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            Assert.IsFalse(tokens.Any(t => t.Category == Puma.Lexer.TokenCategory.Unknown), "Expected lexer to tokenize assignment operators without Unknown tokens.");

            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "a", "=", "64",
                "b", "=", "8",
                "functions",
                "F", "(", ")",
                "x", "=", "a",
                "x", "/=", "b",
                "x", "*=", "b",
                "x", "%=", "b",
                "x", "+=", "b",
                "x", "-=", "b",
                "x", "<<=", "1",
                "x", ">>=", "1",
                "x", "&=", "b",
                "x", "^=", "b",
                "x", "|=", "b"
            }, significant);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(2, properties.Count);
            CollectionAssert.AreEqual(new[] { "a", "b" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyName).ToArray());

            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "F");
            Assert.AreEqual(11, function.FunctionBody.Count);
            Assert.IsTrue(function.FunctionBody.All(n => n.Kind == NodeKind.AssignmentStatement));

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// properties
auto a = (int64_t)64;
auto b = (int64_t)8;

// functions
void F(void)
{
    x = a;
    x /= b;
    x *= b;
    x %= b;
    x += b;
    x -= b;
    x <<= 1;
    x >>= 1;
    x &= b;
    x ^= b;
    x |= b;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesFunctions_PrefixPostfixMemberAccess_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    counter = 0
    obj = state

functions
    F()
        preInc = ++counter
        preDec = --counter
        counter++
        counter--
        memberVal = obj.value
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            Assert.IsFalse(tokens.Any(t => t.Category == Puma.Lexer.TokenCategory.Unknown), "Expected lexer to tokenize increment/decrement/member-access operators without Unknown tokens.");

            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "counter", "=", "0",
                "obj", "=", "state",
                "functions",
                "F", "(", ")",
                "preInc", "=", "++", "counter",
                "preDec", "=", "--", "counter",
                "counter", "++",
                "counter", "--",
                "memberVal", "=", "obj", ".", "value"
            }, significant);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(2, properties.Count);
            CollectionAssert.AreEqual(new[] { "counter", "obj" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyName).ToArray());

            var function = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "F");
            Assert.AreEqual(5, function.FunctionBody.Count);
            Assert.IsTrue(function.FunctionBody.All(n => n.Kind == NodeKind.AssignmentStatement));

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// properties
auto counter = (int64_t)0;
auto obj = state;

// functions
void F(void)
{
    preInc = ++counter;
    preDec = --counter;
    counter++;
    counter--;
    memberVal = obj.value;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void UseSection_NamespaceAndFilePath_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"use
    ""System/IO""
    ""a/b.h""

start
    x = 1
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significant = GetSignificantTokens(tokens).Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "use",
                "\"System/IO\"",
                "\"a/b.h\"",
                "start",
                "x", "=", "1"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>
#include <""System/IO"">
#include <""a/b/h"">

// start
int main()
{
    auto x = (int64_t)1;
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void TypeCounter_ValueDefinition_EmitsExactCppOutput()
        {
            const string src =
@"type
        Counter is value

functions
        Next(number int) int
                return number + 1
";

            const string expected =
@"#include <cstdint>

struct Counter
{
    // functions
    int64_t Next(int64_t number)
    {
        return number + 1;
    }
};";

            var ast = new Puma.Parser().Parse(new Puma.Lexer().Tokenize(src));
            var generated = new Puma.Codegen().Generate(ast);

            Assert.AreEqual(Normalize(expected), Normalize(generated).TrimEnd());

            const string expectedHeader = """
                #ifndef GUARD
                #define GUARD

                #include <cstdint>

                struct Counter
                {
                    // functions
                    int64_t Next(int64_t number);
                };

                #endif // GUARD
                """;
            const string expectedSource = """
                #include "Counter.hpp"

                int64_t Counter::Next(int64_t number)
                {
                    return number + 1;
                }
                """;

            AssertPairedOutput(src, "Counter.hpp", expectedHeader, expectedSource);
        }

        [TestMethod]
        public void TypeCounter_PairedOutput_SeparatesDefaultArgumentAndMethodBody()
        {
            const string src = """
                type
                    Counter is value

                functions
                    Next(number int = 0) int
                        return number + 1
                """;
            const string expectedHeader = """
                #ifndef GUARD
                #define GUARD

                #include <cstdint>

                struct Counter
                {
                    // functions
                    int64_t Next(int64_t number = 0);
                };

                #endif // GUARD
                """;
            const string expectedSource = """
                #include "Counter.hpp"

                int64_t Counter::Next(int64_t number)
                {
                    return number + 1;
                }
                """;

            AssertPairedOutput(src, "Counter.hpp", expectedHeader, expectedSource);
        }

        [TestMethod]
        public void TypeCounter_PairedOutput_SeparatesConstructorAndPreservesMemberAccess()
        {
            const string src = """
                type
                    Counter is value
                properties
                    count = 0
                initialize(number int = 1)
                    count = number
                functions
                    Get() int
                        return count
                """;
            const string expectedHeader = """
                #ifndef GUARD
                #define GUARD

                #include <cstdint>

                struct Counter
                {
                    Counter(int64_t number = 1);
                    // properties
                    protected:
                    int64_t count = (int64_t)0;

                    // functions
                    public:
                    int64_t Get();
                };

                #endif // GUARD
                """;
            const string expectedSource = """
                #include "Counter.hpp"

                Counter::Counter(int64_t number)
                {
                    count = number;
                }

                int64_t Counter::Get()
                {
                    return count;
                }
                """;

            AssertPairedOutput(src, "Counter.hpp", expectedHeader, expectedSource);
        }

        [TestMethod]
        public void Start_PairedOutput_EmitsMainOnlyInSource()
        {
            const string src = """
                start
                    value = 5 int32
                """;
            const string expectedHeader = """
                #ifndef GUARD
                #define GUARD

                #endif // GUARD
                """;
            const string expectedSource = """
                #include "App.hpp"

                #include <cstdint>

                // start
                int main()
                {
                    auto value = (int32_t)5;
                    return 0;
                }
                """;

            AssertPairedOutput(src, "App.hpp", expectedHeader, expectedSource);
        }

        [TestMethod]
        public void ModuleInitialize_PairedOutput_EmitsNoMain()
        {
            const string src = """
                module
                    Example
                initialize
                    value = 5 int32
                """;
            const string expectedHeader = """
                #ifndef GUARD
                #define GUARD

                namespace Example
                {
                    void initialize(void);
                }

                #endif // GUARD
                """;
            const string expectedSource = """
                #include "Example.hpp"

                #include <cstdint>

                namespace Example
                {
                    // initialize
                    void initialize(void)
                    {
                        auto value = (int32_t)5;
                    }
                }
                """;

            AssertPairedOutput(src, "Example.hpp", expectedHeader, expectedSource);
        }

        [TestMethod]
        public void Imports_PairedOutput_UsesGeneratedPumaHeaderAndPreservesNativeExtension()
        {
            const string src = """
                use
                    library.puma
                    native.h
                functions
                    Read() double
                        return Count()
                """;
            const string expectedHeader = """
                #ifndef GUARD
                #define GUARD

                #include "library.hpp"
                #include "native.h"

                double Read(void);

                #endif // GUARD
                """;
            const string expectedSource = """
                #include "Reader.hpp"

                // functions
                double Read(void)
                {
                    return Count();
                }
                """;

            var directory = Directory.CreateTempSubdirectory("PumaPairedImports-");
            try
            {
                File.WriteAllText(Path.Combine(directory.FullName, "library.puma"), "functions\n    Count() double\n        return 1.25\n");
                AssertPairedOutput(src, "Reader.hpp", expectedHeader, expectedSource, Path.Combine(directory.FullName, "Reader.puma"));
            }
            finally
            {
                directory.Delete(recursive: true);
            }
        }

        private static void AssertPairedOutput(string src, string headerFileName, string expectedHeader, string expectedSource, string? sourcePath = null, bool mapSourceLines = false)
        {
            var ast = new Puma.Parser().Parse(new Puma.Lexer().Tokenize(src));
            var symbols = sourcePath == null ? null : new PumaImportResolver().Resolve(ast, sourcePath);
            var generated = new Puma.Codegen().GenerateResult(ast, symbols, headerFileName, mapSourceLines ? sourcePath : null);
            var header = Normalize(generated.HeaderCode);
            var expectedName = Path.GetFileNameWithoutExtension(headerFileName).ToUpperInvariant();
            var guard = System.Text.RegularExpressions.Regex.Match(header, $@"^#ifndef ({expectedName}_PUMA_[0-9A-F]{{8}})\n",
                System.Text.RegularExpressions.RegexOptions.Multiline);
            Assert.IsTrue(guard.Success, header);
            Assert.AreEqual(GeneratedCppExpectations.Disclaimer + Normalize(expectedHeader).Replace("GUARD", guard.Groups[1].Value, StringComparison.Ordinal), header.TrimEnd());
            Assert.AreEqual(GeneratedCppExpectations.Disclaimer + Normalize(expectedSource), Normalize(generated.SourceCode).TrimEnd());
        }

        [TestMethod]
        public void TypeShape_ObjectDefinition_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"type
    Shape is object

properties
    x = 1
    y = 2

functions
    GetX() int
        return x

    GetY() int
        return y
";

            var expected =
@"#include <cstdint>

class Shape : public object
{
    // properties
    protected:
    auto x = (int64_t)1;
    auto y = (int64_t)2;

    // functions
    public:
    int64_t GetX()
    {
        return x;
    }
    int64_t GetY()
    {
        return y;
    }
};
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ObjectReference_NonOptionalUsage_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    a = Shape()
    b = Shape()

start
    m = a.GetX()
    n = b.GetY()
";

            var expected =
@"#include ""PumaObjectSourceFile.hpp""

auto a = new Shape();
auto b = new Shape();

// start
int main()
{
    auto m = a.GetX();
    auto n = b.GetY();

    delete a;
    delete b;
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast, new[] { new ExternalSymbol("Shape", ExternalSymbolKind.Type) });

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ObjectReference_OptionalAndNonOptionalUsage_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    a = Shape()
    b = Shape() optional

start
    m = a.GetX()
    n = b.GetY()

    b = none
";

            var expected =
@"#include ""PumaObjectSourceFile.hpp""

auto a = new Shape();
auto b = new Shape();

// start
int main()
{
    auto m = a.GetX();
    auto n = b.GetY();
    b = null;

    delete a;
    delete n;
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast, new[] { new ExternalSymbol("Shape", ExternalSymbolKind.Type) });

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ObjectReference_NonOptionalPropertyAssignedNone_ParserError()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    a = Shape()
    b = Shape() optional

start
    m = a.GetX()
    n = b.GetY()

    a = none
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();

            var tokens = lexer.Tokenize(src);
            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Cannot assign none to non-optional property");
            StringAssert.Contains(ex.Message, "a");
        }

        [TestMethod]
        public void ObjectReference_CoOwnerReassignmentToNone_LastCoOwnerDeleted_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    b = Shape() optional

start
    n = b.GetY()
    b = none
";

            var expected =
@"#include ""PumaObjectSourceFile.hpp""

auto b = new Shape();

// start
int main()
{
    auto n = b.GetY();
    b = null;

    delete n;
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast, new[] { new ExternalSymbol("Shape", ExternalSymbolKind.Type) });

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ObjectReference_BorrowerOnlyInnerScope_NotDeleted_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    a = Shape()

start
    m = a.GetX()
";

            var expected =
@"#include ""PumaObjectSourceFile.hpp""

auto a = new Shape();

// start
int main()
{
    auto m = a.GetX();

    delete a;
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast, new[] { new ExternalSymbol("Shape", ExternalSymbolKind.Type) });

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ObjectReference_OwnKeywordTransfer_ParsesAndDeletesNewOwner_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    b = Shape() optional

start
    n = own b
    b = none
";

            var expected =
@"#include ""PumaObjectSourceFile.hpp""

auto b = new Shape();

// start
int main()
{
    auto n = b;
    b = null;

    delete n;
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast, new[] { new ExternalSymbol("Shape", ExternalSymbolKind.Type) });

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ObjectReference_ReturnOwnershipHandoff_OuterVariableDeleted_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

start
    a = MakeShape()

functions
    MakeShape() Shape own
        return Shape()
";

            var expected =
@"#include ""PumaObjectSourceFile.hpp""

// functions
Shape MakeShape(void)
{
    return Shape();
}

// start
int main()
{
    auto a = MakeShape();

    delete a;
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast, new[] { new ExternalSymbol("Shape", ExternalSymbolKind.Type) });

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ObjectReference_OptionalLocalOwnedFactory_AssignAndNone_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

start
    b = Shape() optional
    b = none
";

            var expected =
@"#include ""PumaObjectSourceFile.hpp""

// start
int main()
{
    auto b = Shape();
    b = null;

    delete b;
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast, new[] { new ExternalSymbol("Shape", ExternalSymbolKind.Function, ReturnsOwnedObject: true) });

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void OptionalNullCheck_HasStatement_UsesNullLiteralConsistency_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"use
    PumaObjectSourceFile.puma

properties
    b = Shape() optional

start
    has b
        b.GetY()
";

            var expected =
@"#include ""PumaObjectSourceFile.hpp""

auto b = new Shape();

// start
int main()
{
    if (b != null)
    {
        b.GetY();
    }
    delete b;
    return 0;
}
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast, new[] { new ExternalSymbol("Shape", ExternalSymbolKind.Type) });

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void Start_HasTraitStatement_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"start
    has trait Printable obj
        WriteLn(""Obj is printable!"")
        WriteLn(obj.ToString())
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significant = GetSignificantTokens(tokens).Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "start",
                "has", "trait", "Printable", "obj",
                "WriteLn", "(", "\"Obj is printable!\"", ")",
                "WriteLn", "(", "obj", ".", "ToString", "(", ")", ")"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"// start
int main()
{
    if (obj != null && typeof(obj) == typeof(Printable))
    {
        WriteLn(""Obj is printable!"");
        WriteLn(obj.ToString());
    }
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }


        [TestMethod]
        public void PropertiesFunctions_IndexExpression_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    arr = Array(items, 2)

functions
    F()
        i = 0
        x = arr[i]
        x = arr[i + 1]
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significant = GetSignificantTokens(tokens).Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "properties",
                "arr", "=", "Array", "(", "items", ",", "2", ")",
                "functions",
                "F", "(", ")",
                "i", "=", "0",
                "x", "=", "arr", "[", "i", "]",
                "x", "=", "arr", "[", "i", "+", "1", "]"
            }, significant);

            var ast = parser.Parse(tokens);
            var fn = (FunctionDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.FunctionDeclaration && ((FunctionDeclarationAstNode)n).FunctionDeclarationName == "F");
            Assert.AreEqual(3, fn.FunctionBody.Count);

            var generated = codegen.Generate(ast);
            var expected =
@"// properties
auto arr = Array(items, 2);

// functions
void F(void)
{
    i = 0;
    x = arr[i];
    x = arr[(i + 1)];
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void RecordsExample_BoolAndString_Packed_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"records
    MyRecord packed
        a = false
        b = true
        c = bool
        d = """"
        e = str
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "records",
                "MyRecord", "packed",
                "a", "=", "false",
                "b", "=", "true",
                "c", "=", "bool",
                "d", "=", "\"\"",
                "e", "=", "str"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <stdbool>
#include <PumaType/String.hpp>

// records
struct MyRecord [[gnu::packed]]
{
    auto a = false;
    auto b = true;
    auto c = false;
    auto d = PumaType::String("""", (size_t)(sizeof("""") - 1));
    auto e = PumaType::String("""", (size_t)(sizeof("""") - 1));
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }
    }
}
