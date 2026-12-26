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
    public class EscapeSyntaxTest
    {
        [DataTestMethod]
        [DataRow("\\\\")]
        [DataRow("\\u20AC")]
        [DataRow("\\U0001F600")]
        [DataRow("\\x41")]
        [DataRow("\\077")]
        [DataRow("\\00")]
        [DataRow("\\u00G1")]
        [DataRow("\\x")]
        public void DiscontinuedEscapes_AreRejectedInStringsAndCharacters(string escape)
        {
            var lexer = new Lexer();
            var parser = new Parser();
            foreach (var quote in new[] { "\"", "'" })
            {
                var literal = quote + escape + quote;
                var tokens = lexer.Tokenize("start\n    value = " + literal + "\n");
                Assert.IsTrue(tokens.Any(token => token.Category == Lexer.TokenCategory.Unknown && token.TokenText == literal), literal);
                var error = Assert.ThrowsException<InvalidOperationException>(() => parser.Parse(tokens), literal);
                StringAssert.Contains(error.Message, "Line 2, column 13:");
                StringAssert.Contains(error.Message, "literal");
                Assert.IsNotNull(parser.Parse(lexer.Tokenize("start\n    value = 'A'\n")));
            }
        }

        [DataTestMethod]
        [DataRow("properties\n    value = '\\u20AC'\n")]
        [DataRow("functions\n    Echo(value char = '\\u20AC') char\n        return value\n")]
        [DataRow("functions\n    Render() char\n        return '\\u20AC'\n")]
        [DataRow("start\n    value = Echo('\\u20AC')\n")]
        [DataRow("start\n    value = \"{'\\u20AC'}\"\n")]
        public void InvalidEscape_IsRejectedInExpressionContexts(string source)
        {
            var error = Assert.ThrowsException<InvalidOperationException>(() => new Parser().Parse(new Lexer().Tokenize(source)));
            StringAssert.Contains(error.Message, "Line ");
        }

        [DataTestMethod]
        [DataRow("\\0")]
        [DataRow("\\a")]
        [DataRow("\\b")]
        [DataRow("\\f")]
        [DataRow("\\n")]
        [DataRow("\\r")]
        [DataRow("\\t")]
        [DataRow("\\v")]
        [DataRow("\\\"")]
        [DataRow("\\'")]
        [DataRow("\\08")]
        public void SupportedStringEscapes_ArePreserved(string escape)
        {
            var ast = new Parser().Parse(new Lexer().Tokenize($"start\n    value = \"{escape}\"\n"));
            StringAssert.Contains(new Codegen().Generate(ast), escape);
        }

        [DataTestMethod]
        [DataRow("FFFF hex")]
        [DataRow("FFFF hex char")]
        [DataRow("2G hex")]
        [DataRow("089 oct")]
        public void InvalidRadixSpelling_IsRejected(string literal)
        {
            var error = Assert.ThrowsException<InvalidOperationException>(() => new Parser().Parse(new Lexer().Tokenize($"start\n    value = {literal}\n")));
            StringAssert.Contains(error.Message, "Line 2, column 13:");
        }

        [TestMethod]
        public void VerbatimAndLineContinuation_PreserveTheirBehavior()
        {
            const string source = "start\n    path = \"C:\\puma\\file\" vstr\n    value = 1 + \\\n        2\n    text = \"{value}\"\n";
            var ast = new Parser().Parse(new Lexer().Tokenize(source));
            var output = new Codegen().Generate(ast);
            StringAssert.Contains(output, "C:\\\\puma\\\\file");
            StringAssert.Contains(output, "auto value = 1 + 2;");
        }

        [DataTestMethod]
        [DataRow("0FFFF hex", "(int64_t)0x0FFFF")]
        [DataRow("077 oct", "(int64_t)0077")]
        public void RadixNumbers_EmitExpectedValue(string literal, string expected)
        {
            var ast = new Parser().Parse(new Lexer().Tokenize($"start\n    value = {literal}\n"));
            StringAssert.Contains(new Codegen().Generate(ast), expected);
        }

        [TestMethod]
        public void HexCharacter_InInterpolation_EmitsCharacterValue()
        {
            const string source = "start\n    value = \"currency: {20AC hex char}\"\n";
            var ast = new Parser().Parse(new Lexer().Tokenize(source));
            StringAssert.Contains(new Codegen().Generate(ast), "PumaType::Character(reinterpret_cast<const uint8_t*>(\"\\xE2\\x82\\xAC\"))");
        }

        [DataTestMethod]
        [DataRow("0000 hex char", "\\x00")]
        [DataRow("0D7FF hex char", "\\xED\\x9F\\xBF")]
        [DataRow("0E000 hex char", "\\xEE\\x80\\x80")]
        [DataRow("0001F600 hex char", "\\xF0\\x9F\\x98\\x80")]
        [DataRow("00000000000020AC hex char", "\\xE2\\x82\\xAC")]
        [DataRow("10FFFF hex char", "\\xF4\\x8F\\xBF\\xBF")]
        public void HexCharacterBoundaries_EmitUtf8(string literal, string bytes)
        {
            var ast = new Parser().Parse(new Lexer().Tokenize($"start\n    value = {literal}\n"));
            var expression = ast.OfType<AssignmentStatementAstNode>().Single().AssignmentRightExpression;
            Assert.AreEqual(new SourceSpan(2, 13, 2, 13 + literal.Length), expression!.SourceSpan);
            StringAssert.Contains(new Codegen().Generate(ast), $"reinterpret_cast<const uint8_t*>(\"{bytes}\")");
        }
    }
}
