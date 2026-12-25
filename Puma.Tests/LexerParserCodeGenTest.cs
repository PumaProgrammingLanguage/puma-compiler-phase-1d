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
    public class LexerParserCodeGenTest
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
        public void EmptySource_LexerParserCodegen_AreConsistent()
        {
            const string src = "";
            const string expected = "";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);

            Assert.AreEqual(0, significantTokens.Count);
            Assert.AreEqual(0, ast.Count);
            Assert.AreEqual(Normalize(expected), Normalize(generated));
        }

        [TestMethod]
        public void StartExample_Integers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"start
    a = 1
    b = 2 int
    c = 3 int64
    d = 4 int32
    e = 5 int16
    f = 6 int8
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
                "a", "=", "1",
                "b", "=", "2", "int",
                "c", "=", "3", "int64",
                "d", "=", "4", "int32",
                "e", "=", "5", "int16",
                "f", "=", "6", "int8"
            }, significant);

            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[3].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[6].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[10].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[14].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[18].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[22].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[7].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[11].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[15].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[19].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[23].Category);

            var ast = parser.Parse(tokens);
            var assignments = ast.Where(n => n.Kind == NodeKind.AssignmentStatement).ToList();
            Assert.AreEqual(6, assignments.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e", "f" }, assignments.Select(a => ((AssignmentStatementAstNode)a).AssignmentLeftExpression?.Value).ToArray());
            CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5", "6" }, assignments.Select(a => ((AssignmentStatementAstNode)a).AssignmentRightExpression?.Value).ToArray());
            CollectionAssert.AreEqual(new string?[] { null, "int", "int64", "int32", "int16", "int8" }, assignments.Select(a => ((AssignmentStatementAstNode)a).AssignmentRightExpression?.DeclaredType).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// start
int main()
{
    auto a = (int64_t)1;
    auto b = (int64_t)2;
    auto c = (int64_t)3;
    auto d = (int32_t)4;
    auto e = (int16_t)5;
    auto f = (int8_t)6;
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ModuleInitializeOnly_NoMainGenerated_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"module
    MyModule

properties
    a = 1

initialize
    a = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "module", "MyModule",
                "properties",
                "a", "=", "1",
                "initialize",
                "a", "=", "2"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

namespace MyModule
{
    // properties
    auto a = (int64_t)1;

    // initialize
    void initialize(void)
    {
        a = 2;
    }
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ModuleWithStartAndInitialize_Parser_ThrowsCompilerError()
        {
            const string src =
@"module
    MyModule

start
    a = 1

initialize
    a = 2
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var tokens = lexer.Tokenize(src);

            var ex = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens));
            StringAssert.Contains(ex.Message, "Only one of 'start' or 'initialize' sections may appear in a file.");
        }

        [TestMethod]
        public void PropertiesAndInitialize_NoMainGenerated_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = 0
    b = 0.0
    c = """"

initialize
    a = 5
    b = 6.5
    c = ""Hello""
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
                "a", "=", "0",
                "b", "=", "0.0",
                "c", "=", "\"\"",
                "initialize",
                "a", "=", "5",
                "b", "=", "6.5",
                "c", "=", "\"Hello\""
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>
#include <PumaType/String.hpp>

// properties
auto a = (int64_t)0;
auto b = (double)0.0;
auto c = PumaType::String("""", (size_t)(sizeof("""") - 1));

// initialize
void initialize(void)
{
    a = 5;
    b = 6.5;
    c = PumaType::String(""Hello"", (size_t)(sizeof(""Hello"") - 1));
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void TraitInitializeExample_Floats_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"trait
    MyTrait

properties
    a = 1.1
    b = 2.2 flt
    c = 3.3 flt64
    d = 4.4 flt32
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "trait", "MyTrait",
                "properties",
                "a", "=", "1.1",
                "b", "=", "2.2", "flt",
                "c", "=", "3.3", "flt64",
                "d", "=", "4.4", "flt32"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"class MyTrait
{
    // properties
    protected:
    auto a = (double)1.1;
    auto b = (double)2.2;
    auto c = (double)3.3;
    auto d = (float)4.4;
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ModuleStartExample_Integers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"module
    MyModule

start
    a = 1
    b = 2 int
    c = 3 int64
    d = 4 int32
    e = 5 int16
    f = 6 int8
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "module", "MyModule",
                "start",
                "a", "=", "1",
                "b", "=", "2", "int",
                "c", "=", "3", "int64",
                "d", "=", "4", "int32",
                "e", "=", "5", "int16",
                "f", "=", "6", "int8"
            }, significant);

            var ast = parser.Parse(tokens);
            var assignments = ast.Where(n => n.Kind == NodeKind.AssignmentStatement).ToList();
            Assert.AreEqual(6, assignments.Count);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

namespace MyModule
{
    // start
    int main()
    {
        auto a = (int64_t)1;
        auto b = (int64_t)2;
        auto c = (int64_t)3;
        auto d = (int32_t)4;
        auto e = (int16_t)5;
        auto f = (int8_t)6;
        return 0;
    }
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void TraitInitializeExample_BoolAndString_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"trait
    MyTrait

properties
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
                "trait", "MyTrait",
                "properties",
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

class MyTrait
{
    // properties
    protected:
    auto a = false;
    auto b = true;
    auto c = false;
    auto d = PumaType::String("""", (size_t)(sizeof("""") - 1));
    auto e = PumaType::String("""", (size_t)(sizeof("""") - 1));
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }


        [TestMethod]
        public void StartExample_UnsignedIntegers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"start
    b = 2 uint64
    c = 3 uint64
    d = 4 uint32
    e = 5 uint16
    f = 6 uint8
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
                "b", "=", "2", "uint64",
                "c", "=", "3", "uint64",
                "d", "=", "4", "uint32",
                "e", "=", "5", "uint16",
                "f", "=", "6", "uint8"
            }, significant);

            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[3].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[7].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[11].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[15].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[19].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[4].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[8].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[12].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[16].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[20].Category);

            var ast = parser.Parse(tokens);
            var assignments = ast.Where(n => n.Kind == NodeKind.AssignmentStatement).ToList();
            Assert.AreEqual(5, assignments.Count);
            CollectionAssert.AreEqual(new[] { "b", "c", "d", "e", "f" }, assignments.Select(a => ((AssignmentStatementAstNode)a).AssignmentLeftExpression?.Value).ToArray());
            CollectionAssert.AreEqual(new[] { "2", "3", "4", "5", "6" }, assignments.Select(a => ((AssignmentStatementAstNode)a).AssignmentRightExpression?.Value).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// start
int main()
{
    auto b = (uint64_t)2;
    auto c = (uint64_t)3;
    auto d = (uint32_t)4;
    auto e = (uint16_t)5;
    auto f = (uint8_t)6;
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void ModuleStartExample_UnsignedIntegers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"module
    MyModule

start
    b = 2 uint64
    c = 3 uint64
    d = 4 uint32
    e = 5 uint16
    f = 6 uint8
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "module", "MyModule",
                "start",
                "b", "=", "2", "uint64",
                "c", "=", "3", "uint64",
                "d", "=", "4", "uint32",
                "e", "=", "5", "uint16",
                "f", "=", "6", "uint8"
            }, significant);

            var ast = parser.Parse(tokens);
            var assignments = ast.Where(n => n.Kind == NodeKind.AssignmentStatement).ToList();
            Assert.AreEqual(5, assignments.Count);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

namespace MyModule
{
    // start
    int main()
    {
        auto b = (uint64_t)2;
        auto c = (uint64_t)3;
        auto d = (uint32_t)4;
        auto e = (uint16_t)5;
        auto f = (uint8_t)6;
        return 0;
    }
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void InitializeExample_Floats_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"initialize
    a = 1.1
    b = 2.2 flt
    c = 3.3 flt64
    d = 4.4 flt32
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "initialize",
                "a", "=", "1.1",
                "b", "=", "2.2", "flt",
                "c", "=", "3.3", "flt64",
                "d", "=", "4.4", "flt32"
            }, significant);

            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[3].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[6].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[10].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.NumericLiteral, significantTokens[14].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[7].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[11].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.Keyword, significantTokens[15].Category);

            var ast = parser.Parse(tokens);
            var assignments = ast.Where(n => n.Kind == NodeKind.AssignmentStatement).ToList();
            Assert.AreEqual(4, assignments.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d" }, assignments.Select(a => ((AssignmentStatementAstNode)a).AssignmentLeftExpression?.Value).ToArray());
            CollectionAssert.AreEqual(new[] { "1.1", "2.2", "3.3", "4.4" }, assignments.Select(a => ((AssignmentStatementAstNode)a).AssignmentRightExpression?.Value).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"// initialize
void initialize(void)
{
    auto a = (double)1.1;
    auto b = (double)2.2;
    auto c = (double)3.3;
    auto d = (float)4.4;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void TypeInitializeExample_Floats_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"type
    MyType is object

initialize
    a = 1.1
    b = 2.2 flt
    c = 3.3 flt64
    d = 4.4 flt32
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "type", "MyType", "is", "object",
                "initialize",
                "a", "=", "1.1",
                "b", "=", "2.2", "flt",
                "c", "=", "3.3", "flt64",
                "d", "=", "4.4", "flt32"
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <PumaType/Object.hpp>

class MyType : public PumaType::Object
{
public:
    MyType()
    {
        auto a = (double)1.1;
        auto b = (double)2.2;
        auto c = (double)3.3;
        auto d = (float)4.4;
    }
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void InitializeExample_BoolAndString_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"initialize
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
                "initialize",
                "a", "=", "false",
                "b", "=", "true",
                "c", "=", "bool",
                "d", "=", "\"\"",
                "e", "=", "str"
            }, significant);

            var ast = parser.Parse(tokens);
            var assignments = ast.Where(n => n.Kind == NodeKind.AssignmentStatement).ToList();
            Assert.AreEqual(5, assignments.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e" }, assignments.Select(a => ((AssignmentStatementAstNode)a).AssignmentLeftExpression?.Value).ToArray());
            CollectionAssert.AreEqual(new[] { "false", "true", "bool", "\"\"", "str" }, assignments.Select(a => ((AssignmentStatementAstNode)a).AssignmentRightExpression?.Value).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"#include <stdbool>
#include <PumaType/String.hpp>

// initialize
void initialize(void)
{
    auto a = false;
    auto b = true;
    auto c = false;
    auto d = PumaType::String("""", (size_t)(sizeof("""") - 1));
    auto e = PumaType::String("""", (size_t)(sizeof("""") - 1));
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void TypeInitializeExample_BoolAndString_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"type
    MyType is object

initialize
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
                "type", "MyType", "is", "object",
                "initialize",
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
#include <PumaType/Object.hpp>
#include <PumaType/String.hpp>

class MyType : public PumaType::Object
{
public:
    MyType()
    {
        auto a = false;
        auto b = true;
        auto c = false;
        auto d = PumaType::String("""", (size_t)(sizeof("""") - 1));
        auto e = PumaType::String("""", (size_t)(sizeof("""") - 1));
    }
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesExample_BoolAndString_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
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
                "properties",
                "a", "=", "false",
                "b", "=", "true",
                "c", "=", "bool",
                "d", "=", "\"\"",
                "e", "=", "str"
            }, significant);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(5, properties.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyName).ToArray());
            CollectionAssert.AreEqual(new[] { "false", "true", "bool", "\"\"", "str" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyValueExpression?.Value).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"#include <stdbool>
#include <PumaType/String.hpp>

// properties
auto a = false;
auto b = true;
auto c = false;
auto d = PumaType::String("""", (size_t)(sizeof("""") - 1));
auto e = PumaType::String("""", (size_t)(sizeof("""") - 1));
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesExample_Integers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = 1
    b = 2 int
    c = 3 int64
    d = 4 int32
    e = 5 int16
    f = 6 int8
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
                "b", "=", "2", "int",
                "c", "=", "3", "int64",
                "d", "=", "4", "int32",
                "e", "=", "5", "int16",
                "f", "=", "6", "int8"
            }, significant);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(6, properties.Count);
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e", "f" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyName).ToArray());
            CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5", "6" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyValueExpression?.Value).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// properties
auto a = (int64_t)1;
auto b = (int64_t)2;
auto c = (int64_t)3;
auto d = (int32_t)4;
auto e = (int16_t)5;
auto f = (int8_t)6;
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesExample_UnsignedIntegers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    b = 2 uint
    c = 3 uint64
    d = 4 uint32
    e = 5 uint16
    f = 6 uint8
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
                "b", "=", "2", "uint",
                "c", "=", "3", "uint64",
                "d", "=", "4", "uint32",
                "e", "=", "5", "uint16",
                "f", "=", "6", "uint8"
            }, significant);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(5, properties.Count);
            CollectionAssert.AreEqual(new[] { "b", "c", "d", "e", "f" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyName).ToArray());
            CollectionAssert.AreEqual(new[] { "2", "3", "4", "5", "6" }, properties.Select(p => ((PropertyDeclarationAstNode)p).PropertyValueExpression?.Value).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// properties
auto b = (uint64_t)2;
auto c = (uint64_t)3;
auto d = (uint32_t)4;
auto e = (uint16_t)5;
auto f = (uint8_t)6;
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void RecordsExample_BoolAndString_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"records
    MyRecord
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
                "MyRecord",
                "a", "=", "false",
                "b", "=", "true",
                "c", "=", "bool",
                "d", "=", "\"\"",
                "e", "=", "str"
            }, significant);

            var ast = parser.Parse(tokens);
            var record = (RecordDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.RecordDeclaration && ((RecordDeclarationAstNode)n).RecordName == "MyRecord");
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e" }, record.MemberDeclarations.Select(member => member.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "false", "true", "bool", "\"\"", "str" }, record.MemberDeclarations.Select(member => member.ValueExpression?.Value).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"#include <stdbool>
#include <PumaType/String.hpp>

// records
struct MyRecord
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

        [TestMethod]
        public void RecordsExample_Integers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"records
    MyRecord
        a = 1
        b = 2 int
        c = 3 int64
        d = 4 int32
        e = 5 int16
        f = 6 int8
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
                "MyRecord",
                "a", "=", "1",
                "b", "=", "2", "int",
                "c", "=", "3", "int64",
                "d", "=", "4", "int32",
                "e", "=", "5", "int16",
                "f", "=", "6", "int8"
            }, significant);

            var ast = parser.Parse(tokens);
            var record = (RecordDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.RecordDeclaration && ((RecordDeclarationAstNode)n).RecordName == "MyRecord");
            CollectionAssert.AreEqual(new[] { "a", "b", "c", "d", "e", "f" }, record.MemberDeclarations.Select(member => member.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "1", "2", "3", "4", "5", "6" }, record.MemberDeclarations.Select(member => member.ValueExpression?.Value).ToArray());
            CollectionAssert.AreEqual(new string?[] { null, "int", "int64", "int32", "int16", "int8" }, record.MemberDeclarations.Select(member => member.ValueExpression?.DeclaredType).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// records
struct MyRecord
{
    auto a = (int64_t)1;
    auto b = (int64_t)2;
    auto c = (int64_t)3;
    auto d = (int32_t)4;
    auto e = (int16_t)5;
    auto f = (int8_t)6;
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void RecordsExample_UnsignedIntegers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"records
    MyRecord
        b = 2 uint
        c = 3 uint64
        d = 4 uint32
        e = 5 uint16
        f = 6 uint8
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
                "MyRecord",
                "b", "=", "2", "uint",
                "c", "=", "3", "uint64",
                "d", "=", "4", "uint32",
                "e", "=", "5", "uint16",
                "f", "=", "6", "uint8"
            }, significant);

            var ast = parser.Parse(tokens);
            var record = (RecordDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.RecordDeclaration && ((RecordDeclarationAstNode)n).RecordName == "MyRecord");
            CollectionAssert.AreEqual(new[] { "b", "c", "d", "e", "f" }, record.MemberDeclarations.Select(member => member.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "2", "3", "4", "5", "6" }, record.MemberDeclarations.Select(member => member.ValueExpression?.Value).ToArray());
            CollectionAssert.AreEqual(new[] { "uint", "uint64", "uint32", "uint16", "uint8" }, record.MemberDeclarations.Select(member => member.ValueExpression?.DeclaredType).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>

// records
struct MyRecord
{
    auto b = (uint64_t)2;
    auto c = (uint64_t)3;
    auto d = (uint32_t)4;
    auto e = (uint16_t)5;
    auto f = (uint8_t)6;
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void EnumsExample_UnassignedMembers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"enums
    MyEnum
        A
        B
        C
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "enums",
                "MyEnum",
                "A",
                "B",
                "C"
            }, significant);

            var ast = parser.Parse(tokens);
            var enumNode = (EnumDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.EnumDeclaration && ((EnumDeclarationAstNode)n).EnumName == "MyEnum");
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, enumNode.MemberDeclarations.Select(member => member.Name).ToArray());
            Assert.IsTrue(enumNode.MemberDeclarations.All(member => member.ValueExpression == null));

            var generated = codegen.Generate(ast);
            var expected =
@"// enums
enum MyEnum
{
    A,
    B,
    C,
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void EnumsExample_AssignedMembers_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"enums
    MyEnum
        A = 1
        B = 3
        C = 5
";

            var lexer = new Puma.Lexer();
            var parser = new Puma.Parser();
            var codegen = new Puma.Codegen();

            var tokens = lexer.Tokenize(src);
            var significantTokens = GetSignificantTokens(tokens);
            var significant = significantTokens.Select(t => t.TokenText).ToArray();

            CollectionAssert.AreEqual(new[]
            {
                "enums",
                "MyEnum",
                "A", "=", "1",
                "B", "=", "3",
                "C", "=", "5"
            }, significant);

            var ast = parser.Parse(tokens);
            var enumNode = (EnumDeclarationAstNode)ast.Single(n => n.Kind == NodeKind.EnumDeclaration && ((EnumDeclarationAstNode)n).EnumName == "MyEnum");
            CollectionAssert.AreEqual(new[] { "A", "B", "C" }, enumNode.MemberDeclarations.Select(member => member.Name).ToArray());
            CollectionAssert.AreEqual(new[] { "1", "3", "5" }, enumNode.MemberDeclarations.Select(member => member.ValueExpression?.Value).ToArray());

            var generated = codegen.Generate(ast);
            var expected =
@"// enums
enum MyEnum
{
    A=1,
    B=3,
    C=5,
};
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesAndFinalizeExample_StringLifecycle_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    s = ""Hello, World!\n""
finalize
    s = """"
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
                "s", "=", "\"Hello, World!\\n\"",
                "finalize",
                "s", "=", "\"\""
            }, significant);

            Assert.AreEqual(Puma.Lexer.TokenCategory.StringLiteral, significantTokens[3].Category);
            Assert.AreEqual(Puma.Lexer.TokenCategory.StringLiteral, significantTokens[7].Category);

            var ast = parser.Parse(tokens);
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            Assert.AreEqual(1, properties.Count);
            Assert.AreEqual("s", ((PropertyDeclarationAstNode)properties[0]).PropertyName);
            Assert.AreEqual("\"Hello, World!\\n\"", ((PropertyDeclarationAstNode)properties[0]).PropertyValueExpression?.Value);

            var finalizeSection = ast.Single(n => n.Kind == NodeKind.Section && n.Section == Puma.Parser.Section.Finalize);
            Assert.IsNotNull(finalizeSection);
            var finalizeAssignments = ast.Where(n => n.Kind == NodeKind.AssignmentStatement && ((AssignmentStatementAstNode)n).AssignmentLeftExpression?.Value == "s").ToList();
            Assert.AreEqual(1, finalizeAssignments.Count);
            Assert.AreEqual("\"\"", ((AssignmentStatementAstNode)finalizeAssignments[0]).AssignmentRightExpression?.Value);

            var generated = codegen.Generate(ast);
            var expected =
@"#include <PumaType/String.hpp>

// properties
auto s = PumaType::String(""Hello, World!\n"", (size_t)(sizeof(""Hello, World!\n"") - 1));

// finalize
void finalize(void)
{
    s = PumaType::String("""", (size_t)(sizeof("""") - 1));
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }

        [TestMethod]
        public void PropertiesAndStart_AssignmentsAndStringUpdate_LexerParserCodegen_AreConsistent()
        {
            const string src =
@"properties
    a = 0
    b = 0.0
    c = """"

start
    a = 5
    b = 6.5
    c = ""Hello""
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
                "a", "=", "0",
                "b", "=", "0.0",
                "c", "=", "\"\"",
                "start",
                "a", "=", "5",
                "b", "=", "6.5",
                "c", "=", "\"Hello\""
            }, significant);

            var ast = parser.Parse(tokens);
            var generated = codegen.Generate(ast);
            var expected =
@"#include <cstdint>
#include <PumaType/String.hpp>

auto a = (int64_t)0;
auto b = (double)0.0;
auto c = PumaType::String("""", (size_t)(sizeof("""") - 1));

// start
int main()
{
    a = 5;
    b = 6.5;
    c = PumaType::String(""Hello"", (size_t)(sizeof(""Hello"") - 1));
    return 0;
}
";

            Assert.AreEqual(Normalize(expected).Trim(), Normalize(generated).Trim());
        }
    }
}



