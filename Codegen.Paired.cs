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

using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using static Puma.Parser;

namespace Puma
{
    internal partial class Codegen
    {
        private static CodeGenerationResult GeneratePair(List<Node> ast, string headerFileName, HashSet<string> includes,
            List<Node> typeDeclarations, HashSet<Node> typeProperties, HashSet<Node> typeFunctions, string? moduleName,
            IReadOnlyDictionary<string, ExternalSymbol> symbols, string? pumaSourcePath)
        {
            if (string.IsNullOrWhiteSpace(headerFileName) || headerFileName.IndexOfAny(['"', '\r', '\n', '\\', '/']) >= 0)
            {
                throw new ArgumentException("The generated header name must be a C++ include filename, not a path.", nameof(headerFileName));
            }

            var interfaceBody = new CppOutput(mapLines: pumaSourcePath != null);
            var memberDefinitions = interfaceBody.CreateBuffer();
            var implementationBody = interfaceBody.CreateBuffer();
            var functions = ast.Where(node => node.Kind == NodeKind.FunctionDeclaration && !typeFunctions.Contains(node)).ToList();
            var exportedFunctions = functions.Where(IsExportedFunction).ToList();
            var publicGlobals = ast.Where(node => node.Kind == NodeKind.PropertyDeclaration && !typeProperties.Contains(node)
                && GetPropertyModifiers(node).Contains("public")).ToList();
            var hasStart = FindSection(ast, Section.Start).Item1 >= 0;

            EmitEnums(ast, interfaceBody);
            EmitRecords(ast, interfaceBody, paired: true);
            EmitTraits(ast, typeDeclarations, interfaceBody, memberDefinitions);
            EmitTypes(ast, typeDeclarations, interfaceBody, memberDefinitions, symbols);
            EmitDelegates(ast, interfaceBody, paired: true);
            foreach (var global in publicGlobals)
            {
                interfaceBody.AppendMappedLine(FormatPairedGlobal(global, ast, hasStart, declaration: true), global.SourceSpan);
            }
            if (publicGlobals.Count > 0) interfaceBody.AppendLine();
            foreach (var function in exportedFunctions)
            {
                interfaceBody.AppendMappedLine(FormatFunctionSignature(function, isMember: false, paired: true, includeDefaults: true) + ";", function.SourceSpan);
            }
            if (exportedFunctions.Count > 0) interfaceBody.AppendLine();
            EmitInitializeFinalize(ast, interfaceBody, paired: true, declarationsOnly: true);

            var privateFunctions = functions.Where(function => !IsExportedFunction(function)).ToList();
            foreach (var function in privateFunctions)
            {
                implementationBody.AppendMappedLine("static " + FormatFunctionSignature(function, isMember: false, paired: true, includeDefaults: true) + ";", function.SourceSpan);
            }
            if (privateFunctions.Count > 0) implementationBody.AppendLine();
            EmitGlobals(ast, implementationBody, typeProperties, paired: true);
            EmitFunctions(ast, implementationBody, typeFunctions, paired: true);
            EmitInitializeFinalize(ast, implementationBody, paired: true);
            implementationBody.Append(memberDefinitions);

            var layout = ast.Where(node => node.Kind is NodeKind.EnumDeclaration or NodeKind.RecordDeclaration)
                .Concat(typeProperties).Concat(publicGlobals).ToList();
            var lifecycle = ast.Where(node => node is SectionAstNode && node.Section is Section.Initialize or Section.Finalize);
            var signatures = exportedFunctions.Concat(typeFunctions).Concat(lifecycle)
                .Concat(ast.Where(node => node.Kind == NodeKind.DelegateDeclaration)).ToList();
            var useIncludes = ast.Where(node => node.Kind == NodeKind.UseStatement).Select(GetUseInclude)
                .Where(include => !string.IsNullOrWhiteSpace(include)).ToHashSet(StringComparer.Ordinal);
            var headerIncludes = new HashSet<string>(StringComparer.Ordinal);
            if (interfaceBody.Length > 0) headerIncludes.UnionWith(useIncludes);
            if (typeDeclarations.Any(node => GetTypeDeclarationKind(node) == "type"
                && GetTypeBaseTypeName(node) == "object"))
            {
                headerIncludes.Add("<PumaType/Object.hpp>");
            }
            AddPairedIncludes(headerIncludes, signatures, layout);

            var sourceIncludes = includes.Where(include => include != "<stdbool>" || useIncludes.Contains(include))
                .ToHashSet(StringComparer.Ordinal);
            var implementationLayout = ast.Where(node => node.Kind == NodeKind.PropertyDeclaration && !typeProperties.Contains(node));
            AddPairedIncludes(sourceIncludes, privateFunctions, implementationLayout);
            sourceIncludes.ExceptWith(headerIncludes);

            var headerContents = interfaceBody.CreateBuffer();
            EmitIncludes(headerContents, headerIncludes);
            AppendScopedCpp(headerContents, interfaceBody, moduleName);
            var headerIdentity = $"{headerFileName}\n{headerContents.GetUnmappedText()}".ReplaceLineEndings("\n");
            var headerId = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(headerIdentity)));
            var guardName = Regex.Replace(Path.GetFileNameWithoutExtension(headerFileName), "[^A-Za-z0-9]+", "_").Trim('_').ToUpperInvariant();
            if (guardName.Length == 0) guardName = "HEADER";
            else if (char.IsAsciiDigit(guardName[0])) guardName = $"FILE_{guardName}";
            var guard = $"{guardName}_PUMA_{headerId[..8]}";
            var header = CreateGeneratedFile(interfaceBody.CreateBuffer()).AppendLine($"#ifndef {guard}").AppendLine($"#define {guard}").AppendLine();
            header.Append(headerContents);
            if (interfaceBody.Length > 0) header.AppendLine();
            header.AppendLine($"#endif // {guard}");

            var source = CreateGeneratedFile(interfaceBody.CreateBuffer()).AppendLine($"#include \"{headerFileName}\"").AppendLine();
            EmitIncludes(source, sourceIncludes);
            if (moduleName != null && hasStart)
            {
                var startName = $"puma_start_{headerId}";
                EmitMain(ast, implementationBody, $"static int {startName}()");
                AppendScopedCpp(source, implementationBody, moduleName);
                source.AppendLine().AppendLine("int main()").AppendLine("{")
                    .AppendLine($"    return {moduleName}::{startName}();").AppendLine("}");
            }
            else
            {
                AppendScopedCpp(source, implementationBody, moduleName);
                if (implementationBody.Length > 0 && hasStart) source.AppendLine();
                EmitMain(ast, source);
            }

            return new CodeGenerationResult(source.Render(pumaSourcePath), header.Render(pumaSourcePath),
                GetRequiredRuntimeLibraries(headerIncludes.Concat(sourceIncludes)));
        }

        private static CppOutput CreateGeneratedFile(CppOutput output) => output
            .AppendLine("// This file was generated by the Puma Programming Language compiler.")
            .AppendLine("// Compiler author: Anthony Burchfield.")
            .AppendLine("// Manual changes may be overwritten when this file is regenerated.")
            .AppendLine();

        private static void AppendScopedCpp(CppOutput destination, CppOutput body, string? namespaceName)
        {
            if (body.Length == 0) return;

            var text = body.ToString().TrimEnd();
            if (namespaceName == null)
            {
                destination.AppendLine(text);
                return;
            }

            destination.AppendLine($"namespace {namespaceName}").AppendLine("{")
                .AppendLine(IndentBlock(text)).AppendLine("}");
        }

        private static void AddPairedIncludes(HashSet<string> includes, IEnumerable<Node> signatures, IEnumerable<Node> layout)
        {
            var declarations = signatures.Concat(layout).ToList();
            foreach (var type in declarations.SelectMany(node => GetParameters(node).Select(parameter => parameter.Type)
                .Append(GetFunctionDeclarationReturnType(node))))
            {
                switch (MapPairedType(type))
                {
                    case "int64_t" or "int32_t" or "int16_t" or "int8_t" or "uint64_t" or "uint32_t" or "uint16_t" or "uint8_t":
                        includes.Add("<cstdint>");
                        break;
                    case "PumaType::Character":
                        includes.Add("<PumaType/Character.hpp>");
                        break;
                    case "PumaType::String":
                        includes.Add("<PumaType/String.hpp>");
                        break;
                    case "std::string":
                        includes.Add("<string>");
                        break;
                }
            }

            var expressions = declarations.SelectMany(GetExpressionRoots).ToList();
            if (expressions.Any(expression => RequiresTypedIntegerHeader(expression)
                || TryGetTypedLiteralDeclaration(expression, out var type, out _) && type.EndsWith("int64_t", StringComparison.Ordinal)))
                includes.Add("<cstdint>");
            if (expressions.Any(ContainsCharacterLiteral)) includes.Add("<PumaType/Character.hpp>");
            if (expressions.Any(expression => ContainsStringLiteral(expression) || IsIdentifier(expression, "str")))
                includes.Add("<PumaType/String.hpp>");
            if (expressions.Any(expression => ContainsExpression(expression, node => node.Kind == ExpressionKind.InterpolatedString)))
                includes.Add("<string>");
            if (expressions.Any(expression => ContainsExpression(expression, node => node.FormatSpecifier != null)))
                includes.Add("<format>");
            if (expressions.Any(RequiresConsoleHeader)) includes.Add("<PumaConsole/Console.hpp>");
            if (declarations.Any(node => node.Kind == NodeKind.RecordDeclaration
                && GetRecordMemberDeclarations(node).Any(member => member.Name == "Name")
                && GetRecordMemberDeclarations(node).All(member => member.ValueExpression == null)))
                includes.Add("<string>");
        }

        private static bool IsExportedFunction(Node function)
        {
            var modifiers = GetFunctionModifiers(function);
            return !modifiers.Contains("private") && !modifiers.Contains("internal");
        }

        private static string? MapPairedType(string? type) => type switch
        {
            "bool" => "bool",
            "stdstr" => "std::string",
            _ => ToCppQualifiedName(MapType(type))
        };

        private static string? ResolvePairedTypeName(string name, IReadOnlyDictionary<string, ExternalSymbol>? symbols) =>
            name == "object"
                ? "PumaType::Object"
                : symbols?.GetValueOrDefault(name)?.CppName ?? ToCppQualifiedName(name);

        private static string FormatPairedParameter(Node.ParameterInfo parameter) =>
            FormatParameterDeclaration(parameter, MapPairedType(parameter.Type) ?? "int64_t");

        private static string FormatPairedParameters(List<Node.ParameterInfo> parameters, bool includeDefaults)
        {
            var lastRequired = parameters.FindLastIndex(parameter => parameter.DefaultExpression == null);
            return string.Join(", ", parameters.Select((parameter, index) =>
                FormatPairedParameter(parameter) + (includeDefaults && index > lastRequired ? $" = {FormatDefaultArgument(parameter)}" : string.Empty)));
        }

        private static string GetInitializedType(ExpressionNode expression, string initializer)
        {
            if (TryGetTypedLiteralDeclaration(expression, out var literalType, out _)) return literalType;
            if (expression.Kind == ExpressionKind.InterpolatedString) return "PumaType::String";
            return $"decltype({initializer})";
        }

        private static (string Type, string Initializer) GetPairedPropertyInitializer(ExpressionNode? expression, IEnumerable<Node> ast)
        {
            if (expression is { Kind: ExpressionKind.Identifier, Value: { } name }
                && !TryGetTypedLiteralDeclaration(expression, out _, out _))
            {
                return (MapPairedType(name) ?? name, "{}");
            }

            var initializer = FormatInitializer(expression, ast, paired: true);
            return (GetInitializedType(expression!, initializer), initializer);
        }

        private static string FormatPairedGlobal(Node node, List<Node> ast, bool hasStart, bool declaration)
        {
            var modifiers = GetPropertyModifiers(node);
            var exported = modifiers.Contains("public");
            var constant = modifiers.Contains("const") ? "const " : string.Empty;
            var name = GetPropertyName(node);
            var expression = GetPropertyValueExpression(node);
            var (type, initializer) = hasStart || exported
                ? GetPairedPropertyInitializer(expression, ast) : ("auto", FormatInitializer(expression, ast, paired: true));
            if (declaration) return $"extern {constant}{type} {name};";
            return $"{(exported ? string.Empty : "static ")}{constant}{type} {name} = {initializer};";
        }

        private static void EmitPairedType(List<Node> ast, Node node, CppOutput header, CppOutput source, string qualifiedName,
            bool isValueType, string inheritance, Node? initializeSection, List<Node> initializeStatements)
        {
            var classBody = header.CreateBuffer();
            var separator = qualifiedName.LastIndexOf("::", StringComparison.Ordinal);
            var namespaceName = separator < 0 ? null : qualifiedName[..separator];
            var name = separator < 0 ? qualifiedName : qualifiedName[(separator + 2)..];
            classBody.AppendMappedLine($"{(isValueType ? "struct" : "class")} {name}{inheritance}", node.SourceSpan);
            classBody.AppendLine("{");
            if (initializeSection != null)
            {
                if (!isValueType) classBody.AppendLine("public:");
                var parameters = GetSectionParameterList(initializeSection);
                classBody.AppendMappedLine($"    {name}({FormatPairedParameters(parameters, includeDefaults: true)});", initializeSection.SourceSpan);
                source.AppendMappedLine($"{qualifiedName}::{name}({FormatPairedParameters(parameters, includeDefaults: false)})", initializeSection.SourceSpan);
                source.AppendLine("{");
                var names = GetTypeProperties(node).Select(GetPropertyName).Concat(parameters.Select(parameter => parameter.Name))
                    .ToHashSet(StringComparer.Ordinal);
                EmitStatementsWithLocalDeclarations(initializeStatements, source, "    ", names, ast);
                source.AppendLine("}").AppendLine();
            }
            var endsWithProtectedProperties = EmitTypeProperties(node, classBody, "    ", ast, paired: true);
            EmitTypeFunctions(node, classBody, "    ", hasPublicAccess: (isValueType || initializeSection != null) && !endsWithProtectedProperties,
                definitions: source, ownerName: qualifiedName, emitVirtualFunctions: !isValueType);
            classBody.AppendLine("};");
            AppendScopedCpp(header, classBody, namespaceName);
            header.AppendLine();
        }
    }
}
