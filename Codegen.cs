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

using System.Text;
using static Puma.Parser;

namespace Puma
{
    internal sealed record CodeGenerationResult(string SourceCode, string HeaderCode, IReadOnlyList<string> RequiredRuntimeLibraries);

    internal partial class Codegen
    {
        public Codegen()
        {
        }

        internal string Generate(List<Node> ast, IEnumerable<ExternalSymbol>? externalSymbols = null) => GenerateResult(ast, externalSymbols).SourceCode;

        internal CodeGenerationResult GenerateResult(List<Node> ast, IEnumerable<ExternalSymbol>? externalSymbols = null, string? headerFileName = null,
            string? pumaSourcePath = null)
        {
            var sb = new CppOutput();
            var includes = new HashSet<string>(StringComparer.Ordinal);
            var allNodes = EnumerateAllNodes(ast).ToList();
            var externalSymbolTable = CreateExternalSymbolTable(externalSymbols);
            AddConsoleSymbols(externalSymbolTable, ast);
            AddFileTextSymbols(externalSymbolTable, ast);
            foreach (var declaration in ast)
            {
                var name = declaration switch
                {
                    FunctionDeclarationAstNode function => function.FunctionDeclarationName,
                    TypeDeclarationAstNode type => type.DeclarationName,
                    _ => null
                };
                if (name != null)
                {
                    externalSymbolTable.Remove(name);
                }
            }
            var ownedMembers = ast.OfType<TypeDeclarationAstNode>()
                .SelectMany(type => type.TypeProperties.Concat(type.TypeFunctions)).ToHashSet();
            var topLevelNodes = ast.Where(node => !ownedMembers.Contains(node)).ToList();
            BindInterpolationTypes(topLevelNodes, new Dictionary<string, string>(StringComparer.Ordinal));
            var globalShadows = topLevelNodes.OfType<PropertyDeclarationAstNode>().Select(property => property.PropertyName)
                .Concat(topLevelNodes.OfType<TypeDeclarationAstNode>().Select(type => type.DeclarationName))
                .Concat(topLevelNodes.OfType<FunctionDeclarationAstNode>().Select(function => function.FunctionDeclarationName))
                .Where(name => !string.IsNullOrWhiteSpace(name)).Select(name => name!).ToHashSet(StringComparer.Ordinal);
            BindScopedExternalSymbols(topLevelNodes, externalSymbolTable, globalShadows);
            var ownedObjectFunctions = GetFunctionsReturningConstructedObject(ast);
            BindPointerReceivers(topLevelNodes, ast, externalSymbolTable, ownedObjectFunctions, new HashSet<string>(StringComparer.Ordinal));
            if (allNodes.SelectMany(GetExpressionRoots).Any(expression => ContainsExpression(expression, node => node.Kind == ExpressionKind.InterpolatedString)))
            {
                includes.Add("<string>");
                includes.Add("<PumaType/String.hpp>");
            }
            if (allNodes.SelectMany(GetExpressionRoots).Any(expression => ContainsExpression(expression, node => node.FormatSpecifier != null)))
            {
                includes.Add("<format>");
            }
            if (allNodes.Any(node => node.Kind == NodeKind.WriteLine)
                || allNodes.SelectMany(GetExpressionRoots).Any(RequiresConsoleHeader))
            {
                includes.Add("<PumaConsole/Console.hpp>");
            }
            var defaultExpressions = allNodes.SelectMany(GetParameters)
                .Select(parameter => parameter.DefaultExpression).ToList();
            if (defaultExpressions.Any(ContainsStringLiteral)) includes.Add("<PumaType/String.hpp>");
            if (defaultExpressions.Any(ContainsCharacterLiteral)) includes.Add("<PumaType/Character.hpp>");
            if (defaultExpressions.Any(ContainsBooleanKeyword)) includes.Add("<stdbool>");

            if (allNodes.SelectMany(GetExpressionRoots).Any(RequiresTypedIntegerHeader))
            {
                includes.Add("<cstdint>");
            }

            if (allNodes.Any(node => node.Kind == NodeKind.TypeDeclaration
                && GetTypeDeclarationKind(node) == "type"
                && GetTypeBaseTypeName(node) == "object"))
            {
                includes.Add("<PumaType/Object.hpp>");
            }

            var needsStdBool = allNodes.Any(n => n.Kind == NodeKind.AssignmentStatement
                && GetAssignmentOperator(n) == "="
                && (ContainsBooleanKeyword(GetAssignmentRightExpression(n))
                    || IsIdentifier(GetAssignmentRightExpression(n), "bool")));
            if (!needsStdBool)
            {
                needsStdBool = allNodes.Any(n => n.Kind == NodeKind.RepeatStatement
                    && (GetRepeatExpressionNode(n) == null
                        || GetRepeatExpressionNode(n) is { Kind: ExpressionKind.Literal, Value: "1", DeclaredType: null }));
            }
            if (needsStdBool)
            {
                includes.Add("<stdbool>");
            }

            var needsString = allNodes.Any(n => n.Kind == NodeKind.AssignmentStatement
                && GetAssignmentOperator(n) == "="
                && (IsIdentifier(GetAssignmentRightExpression(n), "str")
                    || ContainsStringLiteral(GetAssignmentRightExpression(n))));
            if (needsString)
            {
                includes.Add("<PumaType/String.hpp>");
            }
            if (allNodes.Any(node => GetFunctionDeclarationReturnType(node) == "str"
                || GetParameters(node).Any(parameter => parameter.Type == "str")))
            {
                includes.Add("<PumaType/String.hpp>");
            }

            var needsCharacter = allNodes.Any(n => n.Kind == NodeKind.AssignmentStatement
                && GetAssignmentOperator(n) == "="
                && ContainsCharacterLiteral(GetAssignmentRightExpression(n)))
                || ast.Any(n => n.Kind == NodeKind.PropertyDeclaration
                    && (ContainsCharacterLiteral(GetPropertyValueExpression(n))
                        || string.Equals(GetPropertyType(n), "char", StringComparison.OrdinalIgnoreCase)))
                || allNodes.Any(n => (n.Kind == NodeKind.FunctionDeclaration
                        && (GetFunctionParameterList(n)?.Any(p => string.Equals(p.Type, "char", StringComparison.OrdinalIgnoreCase)) ?? false))
                    || (n.Kind == NodeKind.Section
                        && GetSectionParameterList(n).Any(p => string.Equals(p.Type, "char", StringComparison.OrdinalIgnoreCase)))
                    || (n.Kind == NodeKind.DelegateDeclaration
                        && (GetDelegateParameterList(n)?.Any(p => string.Equals(p.Type, "char", StringComparison.OrdinalIgnoreCase)) ?? false)));
            if (needsCharacter)
            {
                includes.Add("<PumaType/Character.hpp>");
            }

            var recordInitializers = ast.Where(n => n.Kind == NodeKind.RecordDeclaration)
                .SelectMany(GetRecordMemberDeclarations)
                .Select(member => member.ValueExpression)
                .ToList();
            var needsStdBoolForRecords = recordInitializers.Any(ContainsBooleanKeyword);
            if (needsStdBoolForRecords)
            {
                includes.Add("<stdbool>");
            }

            var needsStringForRecords = recordInitializers.Any(expression =>
                IsIdentifier(expression, "str") || ContainsStringLiteral(expression));
            if (needsStringForRecords)
            {
                includes.Add("<PumaType/String.hpp>");
            }

            if (recordInitializers.Any(ContainsCharacterLiteral))
            {
                includes.Add("<PumaType/Character.hpp>");
            }

            var needsCStdIntForRecords = recordInitializers.Any(expression =>
                TryGetTypedLiteralDeclaration(expression, out var typeName, out _)
                && typeName is "int64_t" or "int32_t" or "int16_t" or "int8_t"
                    or "uint64_t" or "uint32_t" or "uint16_t" or "uint8_t");
            if (needsCStdIntForRecords)
            {
                includes.Add("<cstdint>");
            }

            var hasStartSection = ast.Any(n => n.Kind == NodeKind.Section && n.Section == Section.Start);
            var propertyDeclarations = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            var autoPropertiesMode = !hasStartSection && propertyDeclarations.Count > 0;
            if (autoPropertiesMode)
            {
                if (propertyDeclarations.Any(p => TryGetTypedLiteralDeclaration(GetPropertyValueExpression(p), out var typeName, out _)
                    && typeName is "int64_t" or "int32_t" or "int16_t" or "int8_t" or "uint64_t" or "uint32_t" or "uint16_t" or "uint8_t"))
                {
                    includes.Add("<cstdint>");
                }

                if (propertyDeclarations.Any(p => ContainsBooleanKeyword(GetPropertyValueExpression(p))))
                {
                    includes.Add("<stdbool>");
                }

                if (propertyDeclarations.Any(p => ContainsStringLiteral(GetPropertyValueExpression(p))
                    || IsIdentifier(GetPropertyValueExpression(p), "str")))
                {
                    includes.Add("<PumaType/String.hpp>");
                }
            }

            var needsStdIntForFunctionSignatures = allNodes.Any(n => n.Kind == NodeKind.FunctionDeclaration
                && (MapNumericReturnType(GetFunctionDeclarationReturnType(n)) is "int64_t" or "int32_t" or "int16_t" or "int8_t" or "uint64_t" or "uint32_t" or "uint16_t" or "uint8_t"
                    || (GetFunctionParameterList(n)?.Any(p => MapType(p.Type) is "int64_t" or "int32_t" or "int16_t" or "int8_t" or "uint64_t" or "uint32_t" or "uint16_t" or "uint8_t") ?? false)));
            if (needsStdIntForFunctionSignatures)
            {
                includes.Add("<cstdint>");
            }

            var propertyNames = propertyDeclarations
                .Select(GetPropertyName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.Ordinal);

            var numericPropertyReassignmentMode = UsesTypedPropertyReassignmentMode(ast);

            var needsCStdIntForAssignments = hasStartSection && allNodes.Any(n => n.Kind == NodeKind.AssignmentStatement
                && GetAssignmentOperator(n) == "="
                && TryGetTypedLiteralDeclaration(n, out var typeName, out _)
                && typeName is "int64_t" or "int32_t" or "int16_t" or "int8_t" or "uint64_t" or "uint32_t" or "uint16_t" or "uint8_t");
            var shouldIncludeCStdIntForAssignments = needsCStdIntForAssignments
                && (numericPropertyReassignmentMode
                    || !propertyDeclarations.Any()
                    || includes.Contains("<PumaType/String.hpp>")
                    || !string.IsNullOrWhiteSpace(GetPropertyName(propertyDeclarations.FirstOrDefault())));
            if (shouldIncludeCStdIntForAssignments && !autoPropertiesMode)
            {
                includes.Add("<cstdint>");
            }

            foreach (var node in ast.Where(n => n.Kind == NodeKind.UseStatement))
            {
                var include = GetUseInclude(node);
                if (!string.IsNullOrWhiteSpace(include))
                {
                    includes.Add(include);
                }
            }

            var typeDeclarations = ast.Where(n => n.Kind == NodeKind.TypeDeclaration).ToList();
            var typeProperties = typeDeclarations.SelectMany(GetTypeProperties).ToHashSet();
            var typeFunctions = typeDeclarations.SelectMany(GetTypeFunctions).ToHashSet();
            var moduleName = ToCppQualifiedName(typeDeclarations.Where(n => GetTypeDeclarationKind(n) == "module")
                .Select(GetTypeDeclarationName).FirstOrDefault(name => !string.IsNullOrWhiteSpace(name)));
            if (headerFileName != null)
            {
                return GeneratePair(ast, headerFileName, includes, typeDeclarations, typeProperties, typeFunctions, moduleName, externalSymbolTable, pumaSourcePath);
            }

            EmitIncludes(sb, includes);
            EmitEnums(ast, sb);
            EmitRecords(ast, sb);
            EmitGlobals(ast, sb, typeProperties);
            EmitFunctions(ast, sb, typeFunctions);
            EmitInitializeFinalize(ast, sb);
            EmitMain(ast, sb);
            EmitTypes(ast, typeDeclarations, sb);
            EmitTraits(ast, typeDeclarations, sb);

            if (sb.Length == 0 && ast.Any(n => n.Kind == NodeKind.Section && n.Section == Section.Functions))
            {
                sb.Append("// functions\\n");
            }

            var output = sb.ToString();
            if (moduleName != null)
            {
                var normalizedOutput = output.Replace("\r\n", "\n", StringComparison.Ordinal)
                    .Replace("\r", "\n", StringComparison.Ordinal);
                var lines = normalizedOutput.Split('\n').ToList();
                var includeLines = new List<string>();
                var lineIndex = 0;

                while (lineIndex < lines.Count && lines[lineIndex].StartsWith("#include ", StringComparison.Ordinal))
                {
                    includeLines.Add(lines[lineIndex]);
                    lineIndex++;
                }

                if (includeLines.Count > 0 && lineIndex < lines.Count && string.IsNullOrEmpty(lines[lineIndex]))
                {
                    lineIndex++;
                }

                var moduleBody = string.Join("\n", lines.Skip(lineIndex)).TrimEnd();
                var wrappedModule = $"namespace {moduleName}\n{{\n{IndentBlock(moduleBody)}\n}}\n";
                output = includeLines.Count > 0
                    ? string.Join("\n", includeLines) + "\n\n" + wrappedModule
                    : wrappedModule;
            }

            return new CodeGenerationResult(output, string.Empty, GetRequiredRuntimeLibraries(includes));
        }

        private static void EmitIncludes(CppOutput output, IEnumerable<string> includes)
        {
            var hasIncludes = false;
            foreach (var include in includes.OrderBy(GetIncludePriority).ThenBy(i => i, StringComparer.Ordinal))
            {
                output.AppendLine($"#include {include}");
                hasIncludes = true;
            }

            if (hasIncludes) output.AppendLine();
        }

        private static string IndentBlock(string text)
        {
            if (string.IsNullOrEmpty(text))
            {
                return string.Empty;
            }

            var lines = text.Replace("\r\n", "\n", StringComparison.Ordinal)
                .Replace("\r", "\n", StringComparison.Ordinal)
                .Split('\n');
            return string.Join("\n", lines.Select(l => string.IsNullOrEmpty(l) ? string.Empty : $"    {l}"));
        }

        private static int GetIncludePriority(string include)
        {
            return include switch
            {
                "<cstdint>" => 10,
                "<stdbool>" => 20,
                "<string>" => 21,
                "<format>" => 22,
                "<PumaType/Character.hpp>" => 30,
                "<PumaType/Object.hpp>" => 31,
                "<PumaType/StringIterator.hpp>" => 32,
                "<PumaType/String.hpp>" => 33,
                "<PumaConsole/Console.hpp>" => 40,
                "<PumaFile/Directory.hpp>" => 50,
                "<PumaFile/Text.hpp>" => 51,
                _ => 100
            };
        }

        private static IReadOnlyList<string> GetRequiredRuntimeLibraries(IEnumerable<string> includes)
        {
            var requiredLibraries = new HashSet<string>(StringComparer.Ordinal);

            foreach (var include in includes)
            {
                if (include.StartsWith("<PumaConsole/", StringComparison.Ordinal))
                {
                    requiredLibraries.Add("PumaConsole");
                    requiredLibraries.Add("PumaType");
                }

                if (include.StartsWith("<PumaFile/", StringComparison.Ordinal))
                {
                    requiredLibraries.Add("PumaFile");
                    requiredLibraries.Add("PumaType");
                }

                if (include.StartsWith("<PumaType/", StringComparison.Ordinal))
                {
                    requiredLibraries.Add("PumaType");
                }
            }

            return [.. new[] { "PumaConsole", "PumaFile", "PumaType" }.Where(requiredLibraries.Contains)];
        }

        private static string SectionToString(Section section) => section switch
        {
            Section.Use => "use",
            Section.Module => "module",
            Section.Type => "type",
            Section.Trait => "trait",
            Section.Enums => "enums",
            Section.Records => "records",
            Section.Properties => "properties",
            Section.Start => "start",
            Section.Initialize => "initialize",
            Section.Finalize => "finalize",
            Section.Functions => "functions",
            _ => string.Empty
        };

        private static void EmitEnums(List<Node> ast, CppOutput sb)
        {
            foreach (var node in ast.Where(n => n.Kind == NodeKind.EnumDeclaration))
            {
                sb.AppendLine("// enums");
                sb.AppendMappedLine($"enum {GetEnumName(node)}", node.SourceSpan);
                sb.AppendLine("{");
                foreach (var member in GetEnumMemberDeclarations(node))
                {
                    var declaration = member.ValueExpression == null
                        ? member.Name
                        : $"{member.Name}={GenerateExpression(member.ValueExpression)}";
                    sb.AppendMappedLine($"    {declaration},", member.SourceSpan);
                }
                sb.AppendLine("};");
                sb.AppendLine();
            }
        }

        private static void EmitRecords(List<Node> ast, CppOutput sb, bool paired = false)
        {
            foreach (var node in ast.Where(n => n.Kind == NodeKind.RecordDeclaration))
            {
                var recordMembers = GetRecordMemberDeclarations(node);
                var hasAssignedMembers = recordMembers.Any(m => m.ValueExpression != null);
                var packedSuffix = GetRecordPackSize(node).HasValue ? " [[gnu::packed]]" : string.Empty;
                var name = paired ? $"{packedSuffix.TrimStart()} {GetRecordName(node)}".TrimStart() : GetRecordName(node) + packedSuffix;
                if (hasAssignedMembers)
                {
                    sb.AppendLine("// records");
                    sb.AppendMappedLine($"struct {name}", node.SourceSpan);
                    sb.AppendLine("{");
                    foreach (var member in recordMembers)
                    {
                        using var mapping = sb.Map(member.SourceSpan);
                        if (member.ValueExpression != null)
                        {
                            var initializer = FormatInitializer(member.ValueExpression, ast, paired);
                            var type = paired ? GetInitializedType(member.ValueExpression, initializer) : "auto";
                            sb.AppendLine($"    {type} {member.Name} = {initializer};");
                        }
                        else
                        {
                            sb.AppendLine($"    int {member.Name};");
                        }
                    }
                    sb.AppendLine("};");
                    sb.AppendLine();
                    continue;
                }

                sb.AppendMappedLine($"typedef struct {(paired ? name : GetRecordName(node))} {{", node.SourceSpan);
                foreach (var member in recordMembers)
                {
                    var memberType = member.Name == "Name" ? paired ? "std::string" : "stdstr" : "int";
                    sb.AppendMappedLine($"    {memberType} {member.Name};", member.SourceSpan);
                }
                sb.AppendLine($"}} {GetRecordName(node)};");
                sb.AppendLine();
            }
        }

        private static string FormatInitializer(ExpressionNode? expression, IEnumerable<Node>? declarations = null, bool paired = false)
        {
            if (expression == null)
            {
                throw new InvalidOperationException("Expression AST node is required for code generation.");
            }

            if (TryGetTypedLiteralDeclaration(expression, out var typeName, out var literalValue))
            {
                return typeName switch
                {
                    "bool" => literalValue,
                    "PumaType::String" => ToPumaStringLiteral(literalValue),
                    "PumaType::Character" => ToPumaCharacterLiteral(literalValue),
                    _ => $"({typeName}){literalValue}"
                };
            }

            var initializer = GenerateExpression(expression);
            if (paired && expression is { Kind: ExpressionKind.Call, Left.Kind: ExpressionKind.Identifier } call
                && declarations?.Any(node => GetTypeDeclarationKind(node) == "type" && GetTypeBaseTypeName(node) == "value"
                    && GetTypeDeclarationName(node) == call.Left.Value) == true)
            {
                return initializer;
            }

            return IsObjectConstructorCall(expression, declarations) ? $"new {initializer}" : initializer;
        }

        private static void EmitGlobals(List<Node> ast, CppOutput sb, HashSet<Node> typeProperties, bool paired = false)
        {
            var hasStartSection = ast.Any(n => n.Kind == NodeKind.Section && n.Section == Section.Start);
            var globalProperties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration && !typeProperties.Contains(n)).ToList();

            if (!paired && !hasStartSection && globalProperties.Count > 0)
            {
                sb.AppendLine("// properties");
                foreach (var node in globalProperties)
                {
                    var initializer = FormatInitializer(GetPropertyValueExpression(node), ast);
                    sb.AppendLine($"auto {GetPropertyName(node)} = {initializer};");
                }

                sb.AppendLine();
                return;
            }

            var shouldEmitPropertiesHeaderWithStart = globalProperties.Any(p => GetPropertyModifiers(p).Contains("const"))
                || globalProperties.Any(p => !string.IsNullOrWhiteSpace(GetPropertyType(p)));

            if (hasStartSection && globalProperties.Count > 0 && shouldEmitPropertiesHeaderWithStart)
            {
                sb.AppendLine("// properties");
            }

            foreach (var node in globalProperties)
            {
                if (paired)
                {
                    sb.AppendMappedLine(FormatPairedGlobal(node, ast, hasStartSection, declaration: false), node.SourceSpan);
                    continue;
                }

                var propertyExpression = GetPropertyValueExpression(node);
                var propertyName = GetPropertyName(node);
                var modifiers = GetPropertyModifiers(node).Contains("const") ? "const " : string.Empty;
                var shouldUseAuto = propertyExpression?.Kind != ExpressionKind.Identifier
                    || IsIdentifier(propertyExpression, "true")
                    || IsIdentifier(propertyExpression, "false")
                    || IsIdentifier(propertyExpression, "bool")
                    || IsIdentifier(propertyExpression, "str");

                if (shouldUseAuto)
                {
                    var initializer = FormatInitializer(propertyExpression, ast);
                    sb.AppendLine($"{modifiers}auto {propertyName} = {initializer};");
                }
                else
                {
                    sb.AppendLine($"{modifiers}{propertyExpression!.Value} {propertyName} = {{0}};");
                }
            }

            if (globalProperties.Count > 0)
            {
                sb.AppendLine();
            }
        }

        private static bool IsCharacterLiteralText(string? value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            var text = value.Trim();
            return text.Length >= 3
                && text.StartsWith("'", StringComparison.Ordinal)
                && text.EndsWith("'", StringComparison.Ordinal);
        }

        private static List<Node.ParameterInfo> GetSectionParameterList(Node node)
        {
            return node is SectionAstNode typedNode
                ? typedNode.SectionParameterList
                : new List<Node.ParameterInfo>();
        }

        private static int GetSectionLeadingBlankLines(Node node)
        {
            return node is SectionAstNode typedNode
                ? typedNode.LeadingBlankLines
                : 0;
        }

        private static string? GetEnumName(Node node)
        {
            return node is EnumDeclarationAstNode typedNode
                ? typedNode.EnumName
                : null;
        }

        private static List<EnumMemberInfo> GetEnumMemberDeclarations(Node node)
        {
            return node is EnumDeclarationAstNode typedNode
                ? typedNode.MemberDeclarations
                : new List<EnumMemberInfo>();
        }

        private static string? GetRecordName(Node node)
        {
            return node is RecordDeclarationAstNode typedNode
                ? typedNode.RecordName
                : null;
        }

        private static int? GetRecordPackSize(Node node)
        {
            return node is RecordDeclarationAstNode typedNode
                ? typedNode.RecordPackSize
                : null;
        }

        private static List<RecordMemberInfo> GetRecordMemberDeclarations(Node node)
        {
            return node is RecordDeclarationAstNode typedNode
                ? typedNode.MemberDeclarations
                : new List<RecordMemberInfo>();
        }

        private static string? GetAssignmentOperator(Node node)
        {
            return node is AssignmentStatementAstNode typedNode
                ? typedNode.AssignmentOperator
                : null;
        }

        private static ExpressionNode? GetAssignmentLeftExpression(Node node)
        {
            return node is AssignmentStatementAstNode typedNode
                ? typedNode.AssignmentLeftExpression
                : null;
        }

        private static ExpressionNode? GetAssignmentRightExpression(Node node)
        {
            return node is AssignmentStatementAstNode typedNode
                ? typedNode.AssignmentRightExpression
                : null;
        }

        private static bool GetIsLoweredPostfixMutation(Node node)
        {
            return node is AssignmentStatementAstNode typedNode
                ? typedNode.IsLoweredPostfixMutation
                : false;
        }

        private static ExpressionNode? GetRepeatExpressionNode(Node node)
        {
            return node is RepeatStatementAstNode typedNode
                ? typedNode.RepeatExpressionNode
                : null;
        }

        private static string? GetPropertyName(Node? node)
        {
            if (node == null)
            {
                return null;
            }

            return node is PropertyDeclarationAstNode typedNode
                ? typedNode.PropertyName
                : null;
        }

        private static ExpressionNode? GetPropertyValueExpression(Node node)
        {
            return node is PropertyDeclarationAstNode typedNode
                ? typedNode.PropertyValueExpression
                : null;
        }

        private static string? GetPropertyType(Node node)
        {
            return node is PropertyDeclarationAstNode typedNode
                ? typedNode.PropertyValueExpression?.DeclaredType
                : null;
        }

        private static List<Node>? GetFunctionBody(Node node)
        {
            return node is FunctionDeclarationAstNode typedNode
                ? typedNode.FunctionBody
                : null;
        }

        private static List<Node.ParameterInfo>? GetFunctionParameterList(Node node)
        {
            return node is FunctionDeclarationAstNode typedNode
                ? typedNode.FunctionParameterList
                : null;
        }

        private static List<Node.ParameterInfo>? GetDelegateParameterList(Node node)
        {
            return node is DelegateDeclarationAstNode typedNode
                ? typedNode.DelegateParameterList
                : null;
        }

        private static string? GetUseStatementTarget(Node node)
        {
            return node is UseStatementAstNode typedNode
                ? typedNode.Target
                : null;
        }

        private static bool GetUseStatementIsFilePath(Node node)
        {
            return node is UseStatementAstNode typedNode
                ? typedNode.IsFilePath
                : false;
        }

        private static string GetUseInclude(Node node)
        {
            var target = GetUseStatementTarget(node);
            if (string.IsNullOrWhiteSpace(target))
            {
                return string.Empty;
            }

            if (node is UseStatementAstNode use && use.ResolvedImport is { } import
                && import.Target == target && import.Alias == use.Alias)
            {
                return $"\"{import.Header}\"";
            }

            if (GetUseStatementIsFilePath(node))
            {
                var includeTarget = target;
                if (includeTarget.EndsWith(".puma", StringComparison.OrdinalIgnoreCase))
                {
                    includeTarget = Path.ChangeExtension(includeTarget, ".hpp");
                }

                return $"\"{includeTarget}\"";
            }

            if (target == "PumaConsole")
            {
                return "<PumaConsole/Console.hpp>";
            }

            var normalizedTarget = target.Replace('.', '/');
            if (normalizedTarget.StartsWith("PumaType/", StringComparison.Ordinal)
                || normalizedTarget.StartsWith("PumaConsole/", StringComparison.Ordinal)
                || normalizedTarget.StartsWith("PumaFile/", StringComparison.Ordinal))
            {
                if (!normalizedTarget.EndsWith(".hpp", StringComparison.OrdinalIgnoreCase)
                    && !normalizedTarget.EndsWith(".h", StringComparison.OrdinalIgnoreCase))
                {
                    normalizedTarget += ".hpp";
                }
            }

            return $"<{normalizedTarget}>";
        }

        private static List<string> GetPropertyModifiers(Node node)
        {
            if (node is PropertyDeclarationAstNode typedNode && typedNode.PropertyModifiers.Count > 0)
            {
                return typedNode.PropertyModifiers;
            }

            return new List<string>();
        }

        private static List<string> GetFunctionModifiers(Node node)
        {
            if (node is FunctionDeclarationAstNode typedNode && typedNode.FunctionModifiers.Count > 0)
            {
                return typedNode.FunctionModifiers;
            }

            return new List<string>();
        }

        private static string? GetDelegateDeclarationName(Node node)
        {
            return node is DelegateDeclarationAstNode typedNode
                ? typedNode.DelegateName
                : null;
        }

        private static List<Node> GetTypeProperties(Node node)
        {
            return node is TypeDeclarationAstNode typedNode
                ? typedNode.TypeProperties
                : new List<Node>();
        }

        private static List<Node> GetTypeFunctions(Node node)
        {
            return node is TypeDeclarationAstNode typedNode
                ? typedNode.TypeFunctions
                : new List<Node>();
        }

        private static string? GetFunctionDeclarationName(Node node)
        {
            return node is FunctionDeclarationAstNode typedNode
                ? typedNode.FunctionDeclarationName
                : null;
        }

        private static string? GetFunctionDeclarationReturnType(Node node)
        {
            return node is FunctionDeclarationAstNode typedNode
                ? typedNode.FunctionDeclarationReturnType
                : null;
        }

        private static ExpressionNode? GetFunctionCallExpression(Node node)
        {
            return node is FunctionCallAstNode typedNode
                ? typedNode.Expression
                : null;
        }

        private static ExpressionNode? GetWriteLineArgumentExpression(Node node)
        {
            return node is WriteLineAstNode typedNode
                ? typedNode.ArgumentExpression
                : null;
        }

        private static string? GetTypeDeclarationKind(Node node)
        {
            return node is TypeDeclarationAstNode typedNode
                ? typedNode.DeclarationKind
                : null;
        }

        private static string? GetTypeDeclarationName(Node node)
        {
            return node is TypeDeclarationAstNode typedNode
                ? typedNode.DeclarationName
                : null;
        }

        private static string? GetTypeBaseTypeName(Node node)
        {
            return node is TypeDeclarationAstNode typedNode
                ? typedNode.BaseTypeName
                : null;
        }

        private static List<string> GetTypeTraitNames(Node node)
        {
            return node is TypeDeclarationAstNode typedNode
                ? typedNode.TraitNames
                : new List<string>();
        }

        private static ExpressionNode? GetStatementExpression(Node node)
        {
            return node is StatementAstNode typedNode
                ? typedNode.StatementExpression
                : null;
        }

        private static List<Node> GetStatementBody(Node node)
        {
            return node.Kind switch
            {
                NodeKind.IfStatement when node is IfStatementAstNode typedIf => typedIf.IfBody,
                NodeKind.MatchStatement when node is MatchStatementAstNode typedMatch => typedMatch.StatementBody,
                NodeKind.WhenStatement when node is WhenStatementAstNode typedWhen => typedWhen.StatementBody,
                NodeKind.WhileStatement when node is WhileStatementAstNode typedWhile => typedWhile.StatementBody,
                NodeKind.ForStatement when node is ForStatementAstNode typedFor => typedFor.StatementBody,
                NodeKind.ForAllStatement when node is ForAllStatementAstNode typedForAll => typedForAll.StatementBody,
                NodeKind.RepeatStatement when node is RepeatStatementAstNode typedRepeat => typedRepeat.StatementBody,
                NodeKind.HasStatement when node is HasStatementAstNode typedHas => typedHas.StatementBody,
                NodeKind.HasTraitStatement when node is HasTraitStatementAstNode typedHasTrait => typedHasTrait.StatementBody,
                NodeKind.ErrorStatement or NodeKind.CatchStatement or NodeKind.ElseStatement when node is StatementAstNode typedStatement => typedStatement.StatementBody,
                _ => new List<Node>()
            };
        }

        private static ExpressionNode? GetIfConditionExpression(Node node)
        {
            return node is IfStatementAstNode typedNode
                ? typedNode.ConditionExpression
                : null;
        }

        private static List<Node> GetIfElseBody(Node node)
        {
            return node is IfStatementAstNode typedNode
                ? typedNode.ElseBody
                : new List<Node>();
        }

        private static ExpressionNode? GetMatchExpressionNode(Node node)
        {
            return node is MatchStatementAstNode typedNode
                ? typedNode.ExpressionNode
                : null;
        }

        private static ExpressionNode? GetWhenExpression(Node node)
        {
            return node is WhenStatementAstNode typedNode
                ? typedNode.WhenExpression
                : null;
        }

        private static ExpressionNode? GetWhileExpression(Node node)
        {
            return node is WhileStatementAstNode typedNode
                ? typedNode.WhileExpression
                : null;
        }

        private static string? GetForVariable(Node node)
        {
            return node.Kind switch
            {
                NodeKind.ForStatement when node is ForStatementAstNode typedNode => typedNode.ForVariable,
                NodeKind.ForAllStatement when node is ForAllStatementAstNode typedNode => typedNode.ForVariable,
                _ => null
            };
        }

        private static ExpressionNode? GetForContainerExpression(Node node)
        {
            return node.Kind switch
            {
                NodeKind.ForStatement when node is ForStatementAstNode typedNode => typedNode.ForContainerExpression,
                NodeKind.ForAllStatement when node is ForAllStatementAstNode typedNode => typedNode.ForContainerExpression,
                _ => null
            };
        }

        private static ExpressionNode? GetHasExpression(Node node)
        {
            return node is HasStatementAstNode typedNode
                ? typedNode.HasExpression
                : null;
        }

        private static string? GetHasTraitTypeName(Node node)
        {
            return node is HasTraitStatementAstNode typedNode
                ? typedNode.HasTraitTypeName
                : null;
        }

        private static ExpressionNode? GetHasTraitExpression(Node node)
        {
            return node is HasTraitStatementAstNode typedNode
                ? typedNode.HasTraitExpression
                : null;
        }

        private static bool IsObjectConstructorCall(ExpressionNode? expression, IEnumerable<Node>? declarations = null)
        {
            if (expression?.Kind == ExpressionKind.Call && expression.Left?.ResolvedExternalSymbol is { } resolved)
            {
                return resolved.Kind == ExternalSymbolKind.Type;
            }

            if (expression?.Kind != ExpressionKind.Call
                || expression.Left?.Kind != ExpressionKind.Identifier
                || expression.Left.Value is not { Length: > 0 } name
                || name is "List" or "Range" or "Array")
            {
                return false;
            }

            if (declarations?.Any(node => node.Kind == NodeKind.FunctionDeclaration
                && string.Equals(GetFunctionDeclarationName(node), name, StringComparison.Ordinal)) == true)
            {
                return false;
            }

            if (declarations?.Any(node => node.Kind == NodeKind.TypeDeclaration
                    && GetTypeDeclarationKind(node) == "type"
                    && string.Equals(GetTypeDeclarationName(node), name, StringComparison.Ordinal)) == true)
            {
                return true;
            }

            return false;
        }

        private static string ToPumaStringLiteral(string literal)
        {
            return $"PumaType::String({literal}, (size_t)(sizeof({literal}) - 1))";
        }

        private static string ToPumaCharacterLiteral(string literal)
        {
            var value = literal[1..^1];
            if (value.StartsWith('\\'))
            {
                value = value[1] switch
                {
                    'U' => new Rune(Convert.ToInt32(value[2..], 16)).ToString(),
                    '0' => "\0",
                    'a' => "\a",
                    'b' => "\b",
                    'f' => "\f",
                    'n' => "\n",
                    'r' => "\r",
                    't' => "\t",
                    'v' => "\v",
                    '\'' => "'",
                    '"' => "\"",
                    _ => throw new InvalidOperationException("Unsupported character literal escape.")
                };
            }

            var bytes = string.Concat(Encoding.UTF8.GetBytes(value).Select(b => $"\\x{b:X2}"));
            return $"PumaType::Character(reinterpret_cast<const uint8_t*>(\"{bytes}\"))";
        }

        private static void EmitFunctions(List<Node> ast, CppOutput sb, HashSet<Node> typeFunctions, bool paired = false)
        {
            var globalNames = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration)
                .Select(GetPropertyName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.Ordinal);

            if (!paired) EmitDelegates(ast, sb);

            var globalFunctions = ast.Where(n => n.Kind == NodeKind.FunctionDeclaration && !typeFunctions.Contains(n)).ToList();
            if (globalFunctions.Count > 0)
            {
                sb.AppendLine("// functions");
            }

            foreach (var node in globalFunctions)
            {
                var functionBody = GetFunctionBody(node) ?? new List<Node>();
                var linkage = paired && !IsExportedFunction(node) ? "static " : string.Empty;
                sb.AppendMappedLine(linkage + FormatFunctionSignature(node, isMember: false, paired: paired), node.SourceSpan);
                sb.AppendLine("{");
                if (string.Equals(GetFunctionDeclarationReturnType(node), "char", StringComparison.OrdinalIgnoreCase))
                {
                    EmitStatementsWithLocalDeclarations(functionBody, sb, "    ", new HashSet<string?>(globalNames, StringComparer.Ordinal), ast);
                }
                else
                {
                    EmitStatementsWithStringLocalDeclarations(functionBody, sb, "    ", ast);
                }
                sb.AppendLine("}");
                sb.AppendLine();
            }
        }

        private static void EmitDelegates(List<Node> ast, CppOutput sb, bool paired = false)
        {
            var delegates = ast.Where(n => n.Kind == NodeKind.DelegateDeclaration).ToList();

            foreach (var node in delegates)
            {
                var parameters = string.Join(", ", (GetDelegateParameterList(node) ?? new List<Node.ParameterInfo>())
                    .Select(parameter => paired ? FormatPairedParameter(parameter) : FormatParameter(parameter)));
                sb.AppendMappedLine($"typedef void (*{GetDelegateDeclarationName(node)})({parameters});", node.SourceSpan);
            }

            if (delegates.Count > 0) sb.AppendLine();
        }

        private static string FormatFunctionSignature(Node function, bool isMember, bool paired = false,
            bool includeDefaults = false, string? ownerName = null)
        {
            var declaredReturnType = GetFunctionDeclarationReturnType(function);
            var returnType = paired ? MapPairedType(declaredReturnType) ?? "void" : isMember
                ? MapType(declaredReturnType) ?? "void"
                : string.IsNullOrWhiteSpace(declaredReturnType)
                    ? "void"
                    : declaredReturnType is "char" or "str"
                        ? MapType(declaredReturnType)
                        : MapNumericReturnType(declaredReturnType) ?? declaredReturnType;
            var parameterList = GetFunctionParameterList(function) ?? new List<Node.ParameterInfo>();
            var parameters = !isMember && parameterList.Count == 0
                ? "void"
                : paired ? FormatPairedParameters(parameterList, includeDefaults)
                    : string.Join(", ", parameterList.Select(parameter =>
                        FormatParameter(parameter, isMember ? "int64_t" : parameter.Type)));
            var name = GetFunctionDeclarationName(function);
            return ownerName == null ? $"{returnType} {name}({parameters})" : $"{returnType} {ownerName}::{name}({parameters})";
        }

        private static string FormatParameter(Node.ParameterInfo parameter, string fallbackType) =>
            FormatParameterDeclaration(parameter, MapType(parameter.Type) ?? fallbackType);

        private static string FormatParameterDeclaration(Node.ParameterInfo parameter, string type)
        {
            if (parameter.Modifiers.Contains("const"))
            {
                type = type.EndsWith('*') ? $"{type} const" : $"const {type}";
            }

            if (string.IsNullOrWhiteSpace(parameter.Name))
            {
                return type;
            }

            return $"{type} {parameter.Name}";
        }

        private static void EmitInitializeFinalize(List<Node> ast, CppOutput sb, bool paired = false, bool declarationsOnly = false)
        {
            var hasTypeOrTrait = ast.Any(n => n.Kind == NodeKind.TypeDeclaration
                && (string.Equals(GetTypeDeclarationKind(n), "type", StringComparison.Ordinal)
                    || string.Equals(GetTypeDeclarationKind(n), "trait", StringComparison.Ordinal)));

            if (!hasTypeOrTrait)
            {
                EmitSectionFunction(ast, sb, Section.Initialize, "initialize", paired, declarationsOnly);
            }
            EmitSectionFunction(ast, sb, Section.Finalize, "finalize", paired, declarationsOnly);
        }

        private static void EmitSectionFunction(List<Node> ast, CppOutput sb, Section section, string name, bool paired, bool declarationsOnly)
        {
            var (index, sectionNode) = FindSection(ast, section);
            if (index < 0 || sectionNode == null)
            {
                return;
            }

            var sectionParameters = GetSectionParameterList(sectionNode);
            var parameters = sectionParameters.Count == 0
                ? "void"
                : paired ? FormatPairedParameters(sectionParameters, declarationsOnly)
                    : string.Join(", ", sectionParameters.Select(FormatParameter));
            if (declarationsOnly)
            {
                sb.AppendMappedLine($"void {name}({parameters});", sectionNode.SourceSpan);
                return;
            }

            sb.AppendLine($"// {name}");
            sb.AppendMappedLine($"void {name}({parameters})", sectionNode.SourceSpan);
            sb.AppendLine("{");
            var statements = CollectStatements(ast, index + 1);
            if (section == Section.Initialize)
            {
                var globalNames = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration)
                    .Select(GetPropertyName)
                    .Where(n => !string.IsNullOrWhiteSpace(n))
                    .ToHashSet(StringComparer.Ordinal);
                EmitStatementsWithLocalDeclarations(statements, sb, "    ", new HashSet<string?>(globalNames, StringComparer.Ordinal), ast);
            }
            else
            {
                EmitStatements(statements, sb, "    ");
            }
            sb.AppendLine("}");
            sb.AppendLine();
        }

        private static void EmitMain(List<Node> ast, CppOutput sb, string entryPoint = "int main()")
        {
            var (initIndex, initSection) = FindSection(ast, Section.Initialize);
            var (finalIndex, finalSection) = FindSection(ast, Section.Finalize);
            var (startIndex, startSection) = FindSection(ast, Section.Start);
            var globalPropertyNames = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration)
                .Select(GetPropertyName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.Ordinal);

            if (startIndex < 0)
            {
                return;
            }

            if (startSection != null)
            {
                for (var i = 0; i < GetSectionLeadingBlankLines(startSection); i++)
                {
                    sb.AppendLine();
                }
            }

            sb.AppendLine("// start");
            sb.AppendMappedLine(entryPoint, startSection?.SourceSpan);
            sb.AppendLine("{");
            if (initIndex >= 0 && initSection != null)
            {
                sb.AppendLine($"    initialize({FormatArguments(GetSectionParameterList(initSection))});");
            }
            var statements = startIndex >= 0 ? CollectStatements(ast, startIndex + 1) : new List<Node>();
            var numericPropertyReassignmentMode = UsesTypedPropertyReassignmentMode(ast);
            var globalNames = globalPropertyNames;
            var localNames = new HashSet<string>(StringComparer.Ordinal);
            var temporaryNames = GetInterpolationReservedNames(ast);
            var bufferedStatements = new List<Node>();
            var emittedExpressionBasedLocalDeclaration = false;
            var emittedPropertyTypedAssignment = false;
            var functionsReturningConstructedObject = GetFunctionsReturningConstructedObject(ast);
            var heapAllocatedGlobalProperties = ast
                .Where(n => n.Kind == NodeKind.PropertyDeclaration
                    && !string.IsNullOrWhiteSpace(GetPropertyName(n))
                    && (IsObjectConstructorCall(GetPropertyValueExpression(n), ast)
                        || CallsFunctionReturningConstructedObject(GetPropertyValueExpression(n), functionsReturningConstructedObject)))
                .Select(n => GetPropertyName(n)!)
                .ToList();
            var propertiesAssignedToNone = new HashSet<string>(StringComparer.Ordinal);
            var transferredOwnershipLocals = new Dictionary<string, string>(StringComparer.Ordinal);
            var ownedLocalsToDelete = new HashSet<string>(StringComparer.Ordinal);

            foreach (var statement in statements)
            {
                TrackOwnershipTransfer(statement, heapAllocatedGlobalProperties, globalNames, propertiesAssignedToNone, transferredOwnershipLocals, functionsReturningConstructedObject, ownedLocalsToDelete, ast);

                var declaration = sb.CreateBuffer();
                if (TryEmitMainLocalDeclaration(statement, globalNames, localNames, temporaryNames, declaration, "    ", out var usedExpressionFallback, out var usedPropertyTypedAssignment))
                {
                    emittedExpressionBasedLocalDeclaration |= usedExpressionFallback;
                    emittedPropertyTypedAssignment |= usedPropertyTypedAssignment;
                    if (bufferedStatements.Count > 0)
                    {
                        EmitStatements(bufferedStatements, sb, "    ", ast, () => emittedPropertyTypedAssignment = true);
                        bufferedStatements.Clear();
                    }
                    sb.Append(declaration);
                    continue;
                }

                bufferedStatements.Add(statement);
            }

            if (bufferedStatements.Count > 0)
            {
                EmitStatements(bufferedStatements, sb, "    ", ast, () => emittedPropertyTypedAssignment = true);
            }

            if (emittedExpressionBasedLocalDeclaration || emittedPropertyTypedAssignment)
            {
                sb.AppendLine();
            }

            if (finalIndex >= 0 && finalSection != null)
            {
                sb.AppendLine($"    finalize({FormatArguments(GetSectionParameterList(finalSection))});");
            }

            foreach (var propertyName in heapAllocatedGlobalProperties)
            {
                if (propertiesAssignedToNone.Contains(propertyName)
                    && transferredOwnershipLocals.TryGetValue(propertyName, out var localOwner)
                    && !string.IsNullOrWhiteSpace(localOwner))
                {
                    sb.AppendLine($"    delete {localOwner};");
                    ownedLocalsToDelete.Remove(localOwner);
                    continue;
                }

                sb.AppendLine($"    delete {propertyName};");
            }

            foreach (var localOwner in ownedLocalsToDelete)
            {
                sb.AppendLine($"    delete {localOwner};");
            }

            sb.AppendLine("    return 0;");
            sb.AppendLine("}");
            sb.AppendLine();
        }

        private static void EmitTypes(List<Node> ast, List<Node> typeDeclarations, CppOutput sb,
            CppOutput? definitions = null, IReadOnlyDictionary<string, ExternalSymbol>? symbols = null)
        {
            var (initIndex, initSection) = FindSection(ast, Section.Initialize);
            var initializeStatements = initIndex >= 0 ? CollectStatements(ast, initIndex + 1) : new List<Node>();

            foreach (var node in typeDeclarations.Where(n => GetTypeDeclarationKind(n) == "type"))
            {
                var name = ToCppQualifiedName(GetTypeDeclarationName(node)) ?? "Type";
                var baseTypeName = GetTypeBaseTypeName(node);
                var isValueType = baseTypeName == "value";
                var bases = new List<string>();
                if (!isValueType && !string.IsNullOrWhiteSpace(baseTypeName))
                {
                    var baseName = ResolvePairedTypeName(baseTypeName, symbols);
                    bases.Add($"public {baseName}");
                }

                foreach (var trait in GetTypeTraitNames(node))
                {
                    bases.Add($"public {ResolvePairedTypeName(trait, symbols)}");
                }

                var inheritance = bases.Count > 0 ? $" : {string.Join(", ", bases)}" : string.Empty;
                if (definitions != null)
                {
                    EmitPairedType(ast, node, sb, definitions, name, isValueType, inheritance, initSection, initializeStatements);
                    continue;
                }

                sb.AppendLine($"{(isValueType ? "struct" : "class")} {name}{inheritance}");
                sb.AppendLine("{");
                if (initializeStatements.Count > 0)
                {
                    if (!isValueType)
                    {
                        sb.AppendLine("public:");
                    }
                    sb.AppendLine($"    {name}()");
                    sb.AppendLine("    {");
                    EmitStatementsWithLocalDeclarations(initializeStatements, sb, "        ", new HashSet<string?>(StringComparer.Ordinal), ast);
                    sb.AppendLine("    }");
                }
                var endsWithProtectedProperties = EmitTypeProperties(node, sb, "    ", ast);
                EmitTypeFunctions(node, sb, "    ", hasPublicAccess: isValueType && !endsWithProtectedProperties,
                    emitVirtualFunctions: !isValueType);
                sb.AppendLine("};");
                sb.AppendLine();
            }
        }

        private static void EmitTraits(List<Node> ast, List<Node> typeDeclarations, CppOutput sb, CppOutput? definitions = null)
        {
            var (initIndex, initSection) = FindSection(ast, Section.Initialize);
            var initializeStatements = initIndex >= 0 ? CollectStatements(ast, initIndex + 1) : new List<Node>();

            foreach (var node in typeDeclarations.Where(n => GetTypeDeclarationKind(n) == "trait"))
            {
                var name = ToCppQualifiedName(GetTypeDeclarationName(node)) ?? "Trait";
                if (definitions != null)
                {
                    EmitPairedType(ast, node, sb, definitions, name, isValueType: false, string.Empty, initSection, initializeStatements);
                    continue;
                }

                sb.AppendLine($"class {name}");
                sb.AppendLine("{");
                if (initializeStatements.Count > 0)
                {
                    sb.AppendLine("public:");
                    sb.AppendLine($"    {name}()");
                    sb.AppendLine("    {");
                    EmitTraitInitializeStatements(initializeStatements, sb, "        ", ast);
                    sb.AppendLine("    }");
                }
                EmitTypeProperties(node, sb, "    ", ast);
                EmitTypeFunctions(node, sb, "    ");
                sb.AppendLine("};");
                sb.AppendLine();
            }
        }

        private static void EmitStatementsWithLocalDeclarations(List<Node> statements, CppOutput sb, string indent, HashSet<string?> globalNames, List<Node> ast)
        {
            var localNames = new HashSet<string>(StringComparer.Ordinal);
            var temporaryNames = GetInterpolationReservedNames(ast);
            var bufferedStatements = new List<Node>();

            foreach (var statement in statements)
            {
                if (TryEmitMainLocalDeclaration(statement, globalNames, localNames, temporaryNames, sb, indent))
                {
                    if (bufferedStatements.Count > 0)
                    {
                        EmitStatements(bufferedStatements, sb, indent);
                        bufferedStatements.Clear();
                    }
                    continue;
                }

                bufferedStatements.Add(statement);
            }

            if (bufferedStatements.Count > 0)
            {
                EmitStatements(bufferedStatements, sb, indent);
            }
        }

        private static void EmitStatementsWithStringLocalDeclarations(List<Node> statements, CppOutput sb, string indent, List<Node>? ast)
        {
            var declared = new HashSet<string>(StringComparer.Ordinal);
            var temporaryNames = GetInterpolationReservedNames(ast ?? statements);
            foreach (var statement in statements)
            {
                var left = GetSimpleIdentifier(GetAssignmentLeftExpression(statement));
                var rightExpression = GetAssignmentRightExpression(statement);
                if (statement.Kind == NodeKind.AssignmentStatement
                    && GetAssignmentOperator(statement) == "="
                    && !string.IsNullOrWhiteSpace(left)
                    && IsSimpleIdentifier(left)
                    && !declared.Contains(left)
                    && (ContainsStringLiteral(rightExpression)
                        || ContainsCharacterLiteral(rightExpression)
                        || rightExpression is { Kind: ExpressionKind.Call, Left.ResolvedExternalSymbol.Kind: ExternalSymbolKind.ValueType }))
                {
                    using var mapping = sb.Map(statement.SourceSpan);
                    if (rightExpression?.Kind == ExpressionKind.InterpolatedString)
                    {
                        EmitInterpolatedStringDeclaration(left, rightExpression, sb, indent, temporaryNames);
                        declared.Add(left);
                        continue;
                    }
                    var value = rightExpression?.Kind == ExpressionKind.Literal
                        ? FormatInitializer(rightExpression)
                        : GenerateExpression(rightExpression);
                    sb.AppendLine($"{indent}auto {left} = {value};");
                    declared.Add(left);
                    continue;
                }

                EmitStatements(new List<Node> { statement }, sb, indent, ast);
            }
        }

        private static string BuildCallWithDefaultArguments(string functionName, ExpressionNode callExpressionNode, List<Node>? ast)
        {
            if (ast == null)
            {
                return GenerateExpression(callExpressionNode);
            }

            var declaration = ast.FirstOrDefault(n => n.Kind == NodeKind.FunctionDeclaration
                && string.Equals(GetFunctionDeclarationName(n), functionName, StringComparison.Ordinal));
            if (declaration == null)
            {
                return GenerateExpression(callExpressionNode);
            }

            var arguments = callExpressionNode.Arguments
                .Select(GenerateExpression)
                .ToList();

            var declarationParameters = GetFunctionParameterList(declaration) ?? new List<Node.ParameterInfo>();

            for (var i = arguments.Count; i < declarationParameters.Count; i++)
            {
                arguments.Add(FormatDefaultArgument(declarationParameters[i]));
            }

            return $"{functionName}({string.Join(", ", arguments)})";
        }

        private static void EmitTraitInitializeStatements(List<Node> statements, CppOutput sb, string indent, List<Node> ast)
        {
            var localNames = new HashSet<string>(StringComparer.Ordinal);
            var globalNames = new HashSet<string?>(StringComparer.Ordinal);
            var temporaryNames = GetInterpolationReservedNames(ast);

            foreach (var statement in statements)
            {
                if (TryEmitMainLocalDeclaration(statement, globalNames, localNames, temporaryNames, sb, indent))
                {
                    continue;
                }

                EmitStatements(new List<Node> { statement }, sb, indent);
            }
        }

        private static bool EmitTypeProperties(Node node, CppOutput sb, string indent, List<Node> ast, bool paired = false)
        {
            var protectedProperties = new List<Node>();
            var publicProperties = new List<Node>();

            foreach (var property in GetTypeProperties(node))
            {
                if (GetPropertyModifiers(property).Contains("public"))
                {
                    publicProperties.Add(property);
                }
                else
                {
                    // Puma private/internal/default map to C++ protected.
                    protectedProperties.Add(property);
                }
            }

            var declarations = ast.Concat(GetTypeFunctions(node));
            EmitPropertiesForAccess(protectedProperties, "protected", sb, indent, declarations, paired);
            EmitPropertiesForAccess(publicProperties, "public", sb, indent, declarations, paired);

            if ((protectedProperties.Count > 0 || publicProperties.Count > 0) && GetTypeFunctions(node).Count > 0)
            {
                sb.AppendLine();
            }

            return protectedProperties.Count > 0 && publicProperties.Count == 0;
        }

        private static void EmitPropertiesForAccess(List<Node> properties, string access, CppOutput sb, string indent, IEnumerable<Node> declarations, bool paired)
        {
            if (properties.Count == 0)
            {
                return;
            }

            sb.AppendLine($"{indent}// properties");
            sb.AppendLine($"{indent}{access}:");
            foreach (var property in properties)
            {
                var expression = GetPropertyValueExpression(property);
                var (type, value) = paired ? GetPairedPropertyInitializer(expression, declarations)
                    : ("auto", FormatInitializer(expression, declarations));
                var modifiers = GetPropertyModifiers(property).Contains(paired ? "const" : "constant") ? "const " : string.Empty;
                sb.AppendMappedLine($"{indent}{modifiers}{type} {GetPropertyName(property)} = {value};", property.SourceSpan);
            }
        }

        private static void EmitTypeFunctions(Node node, CppOutput sb, string indent, bool hasPublicAccess = false,
            CppOutput? definitions = null, string? ownerName = null, bool emitVirtualFunctions = false)
        {
            var protectedFunctions = new List<Node>();
            var publicFunctions = new List<Node>();

            foreach (var function in GetTypeFunctions(node))
            {
                if (!IsExportedFunction(function))
                {
                    protectedFunctions.Add(function);
                }
                else
                {
                    publicFunctions.Add(function);
                }
            }

            EmitFunctionsForAccess(protectedFunctions, "protected", sb, indent, definitions, ownerName,
                emitVirtualFunctions: emitVirtualFunctions);
            EmitFunctionsForAccess(publicFunctions, "public", sb, indent, definitions, ownerName,
                emitAccessLabel: !hasPublicAccess || protectedFunctions.Count > 0,
                emitVirtualFunctions: emitVirtualFunctions);
        }

        private static void EmitFunctionsForAccess(List<Node> functions, string access, CppOutput sb, string indent,
            CppOutput? definitions, string? ownerName, bool emitAccessLabel = true, bool emitVirtualFunctions = false)
        {
            if (functions.Count == 0)
            {
                return;
            }

            sb.AppendLine($"{indent}// functions");
            if (emitAccessLabel)
            {
                sb.AppendLine($"{indent}{access}:");
            }

            foreach (var function in functions)
            {
                if (definitions != null)
                {
                    sb.AppendMappedLine($"{indent}{(emitVirtualFunctions ? "virtual " : string.Empty)}{FormatFunctionSignature(function, isMember: true, paired: true, includeDefaults: true)};", function.SourceSpan);
                    definitions.AppendMappedLine(FormatFunctionSignature(function, isMember: true, paired: true, ownerName: ownerName), function.SourceSpan);
                    definitions.AppendLine("{");
                    EmitStatements(GetFunctionBody(function) ?? new List<Node>(), definitions, "    ");
                    definitions.AppendLine("}");
                    definitions.AppendLine();
                    continue;
                }

                sb.AppendLine($"{indent}{(emitVirtualFunctions ? "virtual " : string.Empty)}{FormatFunctionSignature(function, isMember: true)}");
                sb.AppendLine($"{indent}{{");
                EmitStatements(GetFunctionBody(function) ?? new List<Node>(), sb, indent + "    ");
                sb.AppendLine($"{indent}}}");
            }
        }

        private static void EmitStatements(List<Node> statements, CppOutput sb, string indent)
        {
            EmitStatements(statements, sb, indent, null, null);
        }

        private static void EmitStatements(List<Node> statements, CppOutput sb, string indent, List<Node>? ast)
        {
            EmitStatements(statements, sb, indent, ast, null);
        }

        private static void EmitStatements(List<Node> statements, CppOutput sb, string indent, List<Node>? ast, Action? onTypedPropertyLiteralAssignment)
        {
            for (var i = 0; i < statements.Count; i++)
            {
                var node = statements[i];
                using var mapping = sb.Map(node.SourceSpan);
                switch (node.Kind)
                {
                    case NodeKind.AssignmentStatement:
                        {
                            var leftExpression = GenerateExpression(GetAssignmentLeftExpression(node));
                            var rightExpression = GenerateExpression(GetAssignmentRightExpression(node));

                            if (GetAssignmentRightExpression(node) is { Kind: ExpressionKind.Call, Left.Kind: ExpressionKind.Identifier } call
                                && !string.IsNullOrWhiteSpace(call.Left.Value))
                            {
                                rightExpression = BuildCallWithDefaultArguments(call.Left.Value, call, ast);
                            }

                            if (GetIsLoweredPostfixMutation(node) && (GetAssignmentOperator(node) == "+=" || GetAssignmentOperator(node) == "-="))
                            {
                                var op = GetAssignmentOperator(node) == "+=" ? "++" : "--";
                                sb.AppendLine($"{indent}{leftExpression}{op};");
                                break;
                            }

                            if (GetAssignmentOperator(node) == "="
                                && GetAssignmentLeftExpression(node)?.Kind == ExpressionKind.Binary && GetAssignmentLeftExpression(node)!.Value == ","
                                && GetAssignmentRightExpression(node)?.Kind == ExpressionKind.Binary && GetAssignmentRightExpression(node)!.Value == ",")
                            {
                                var left0 = GenerateExpression(GetAssignmentLeftExpression(node)!.Left);
                                var left1 = GenerateExpression(GetAssignmentLeftExpression(node)!.Right);
                                var right0 = GenerateExpression(GetAssignmentRightExpression(node)!.Left);
                                var right1 = GenerateExpression(GetAssignmentRightExpression(node)!.Right);
                                sb.AppendLine($"{indent}{left0} = {right0};");
                                sb.AppendLine($"{indent}{left1} = {right1});");
                                break;
                            }

                            if (GetAssignmentOperator(node) == "=" && GetAssignmentRightExpression(node)?.Kind == ExpressionKind.Binary)
                            {
                                rightExpression = UnwrapOutermostParentheses(rightExpression);
                            }

                            if (GetAssignmentOperator(node) == "="
                                && GetAssignmentRightExpression(node)?.Kind == ExpressionKind.Literal
                                && ContainsStringLiteral(GetAssignmentRightExpression(node)))
                            {
                                rightExpression = ToPumaStringLiteral(GetAssignmentRightExpression(node)!.Value!);
                            }

                            var emittedTypedPropertyLiteral = false;
                            if (GetAssignmentOperator(node) == "=" && GetAssignmentRightExpression(node)?.Kind == ExpressionKind.Literal)
                            {
                                var propertyNode = ast?.FirstOrDefault(n => n.Kind == NodeKind.PropertyDeclaration
                                    && string.Equals(GetPropertyName(n), GetSimpleIdentifier(GetAssignmentLeftExpression(node)), StringComparison.Ordinal));
                                if (propertyNode != null
                                    && ast != null
                                    && UsesTypedPropertyReassignmentMode(ast)
                                    && TryGetTypedLiteralDeclaration(node, out var typedLiteralName, out var typedLiteralValue))
                                {
                                    rightExpression = typedLiteralName switch
                                    {
                                        "PumaType::String" => ToPumaStringLiteral(typedLiteralValue),
                                        "PumaType::Character" => ToPumaCharacterLiteral(typedLiteralValue),
                                        "bool" => typedLiteralValue,
                                        _ => $"({typedLiteralName}){typedLiteralValue}"
                                    };
                                    emittedTypedPropertyLiteral = true;
                                }
                            }

                            if (emittedTypedPropertyLiteral)
                            {
                                onTypedPropertyLiteralAssignment?.Invoke();
                            }

                            if (GetAssignmentOperator(node) == "=" && GetAssignmentRightExpression(node)?.Kind == ExpressionKind.Conditional)
                            {
                                var allConditionalAssignments = statements.Count > 1
                                    && statements.All(s => s.Kind == NodeKind.AssignmentStatement
                                        && GetAssignmentRightExpression(s)?.Kind == ExpressionKind.Conditional);

                                if (allConditionalAssignments && i == 0)
                                {
                                    rightExpression = $"({rightExpression}";
                                }

                                if (allConditionalAssignments && i == statements.Count - 1)
                                {
                                    rightExpression = $"{rightExpression})";
                                }
                            }

                            if (GetAssignmentOperator(node) == "="
                                && GetAssignmentRightExpression(node)?.Kind == ExpressionKind.InterpolatedString)
                            {
                                sb.AppendLine($"{indent}[](auto& target, auto value) {{ target = value; value.SetBorrower(); target.SetOwner(); }}({leftExpression}, {rightExpression});");
                                break;
                            }
                            sb.AppendLine($"{indent}{leftExpression} {GetAssignmentOperator(node)} {rightExpression};");
                            break;
                        }
                    case NodeKind.FunctionCall:
                        {
                            var callExpressionNode = GetFunctionCallExpression(node);
                            var callExpression = GenerateExpression(callExpressionNode);
                            if (callExpressionNode?.Kind == ExpressionKind.Call
                                && callExpressionNode.Left?.Kind == ExpressionKind.Identifier
                                && !string.IsNullOrWhiteSpace(callExpressionNode.Left.Value))
                            {
                                callExpression = BuildCallWithDefaultArguments(callExpressionNode.Left.Value, callExpressionNode, ast);
                            }

                            sb.AppendLine($"{indent}{callExpression};");
                            break;
                        }
                    case NodeKind.WriteLine:
                        sb.AppendLine($"{indent}PumaConsole::WriteLn({GenerateExpression(GetWriteLineArgumentExpression(node))});");
                        break;
                    case NodeKind.IfStatement:
                        sb.AppendLine($"{indent}if ({UnwrapOutermostParentheses(GenerateExpression(GetIfConditionExpression(node)))})");
                        sb.AppendLine($"{indent}{{");
                        EmitStatements(GetStatementBody(node), sb, indent + "    ");
                        sb.AppendLine($"{indent}}}");
                        if (GetIfElseBody(node).Count > 0)
                        {
                            sb.AppendLine($"{indent}else");
                            sb.AppendLine($"{indent}{{");
                            EmitStatements(GetIfElseBody(node), sb, indent + "    ");
                            sb.AppendLine($"{indent}}}");
                        }
                        break;
                    case NodeKind.MatchStatement:
                        sb.AppendLine($"{indent}switch ({GenerateExpression(GetMatchExpressionNode(node))})");
                        sb.AppendLine($"{indent}{{");
                        foreach (var when in GetStatementBody(node).Where(n => n.Kind == NodeKind.WhenStatement))
                        {
                            sb.AppendMappedLine($"{indent}    case {GenerateExpression(GetWhenExpression(when))}:", when.SourceSpan);
                            EmitStatements(GetStatementBody(when), sb, indent + "        ");
                            sb.AppendLine($"{indent}        break;");
                        }
                        sb.AppendLine($"{indent}}}");
                        break;
                    case NodeKind.WhenStatement:
                        sb.AppendLine($"{indent}/* when {GenerateExpression(GetWhenExpression(node))} */");
                        break;
                    case NodeKind.WhileStatement:
                        sb.AppendLine($"{indent}while ({UnwrapOutermostParentheses(GenerateExpression(GetWhileExpression(node)))})");
                        sb.AppendLine($"{indent}{{");
                        EmitStatements(GetStatementBody(node), sb, indent + "    ");
                        sb.AppendLine($"{indent}}}");
                        break;
                    case NodeKind.ForStatement:
                    case NodeKind.ForAllStatement:
                        sb.AppendLine($"{indent}for (auto {GetForVariable(node)} : {GenerateExpression(GetForContainerExpression(node))})");
                        sb.AppendLine($"{indent}{{");
                        EmitStatements(GetStatementBody(node), sb, indent + "    ");
                        sb.AppendLine($"{indent}}}");
                        break;
                    case NodeKind.RepeatStatement:
                        {
                            var repeatCondition = GetRepeatExpressionNode(node) is { } expression
                                ? GenerateExpression(expression)
                                : "true";
                            sb.AppendLine($"{indent}do");
                            sb.AppendLine($"{indent}{{");
                            EmitStatements(GetStatementBody(node), sb, indent + "    ");
                            sb.AppendLine($"{indent}}} while ({repeatCondition});");
                            break;
                        }
                    case NodeKind.HasStatement:
                        sb.AppendLine($"{indent}if ({GenerateExpression(GetHasExpression(node))} != null)");
                        sb.AppendLine($"{indent}{{");
                        EmitStatements(GetStatementBody(node), sb, indent + "    ");
                        sb.AppendLine($"{indent}}}");
                        break;
                    case NodeKind.HasTraitStatement:
                        {
                            var variable = GenerateExpression(GetHasTraitExpression(node));
                            var traitType = GetHasTraitTypeName(node) ?? "Trait";
                            sb.AppendLine($"{indent}if ({variable} != null && typeof({variable}) == typeof({traitType}))");
                            sb.AppendLine($"{indent}{{");
                            EmitStatements(GetStatementBody(node), sb, indent + "    ");
                            sb.AppendLine($"{indent}}}");
                            break;
                        }
                    case NodeKind.ReturnStatement:
                        {
                            if (GetStatementExpression(node) is not { } expression)
                            {
                                sb.AppendLine($"{indent}return;");
                            }
                            else
                            {
                                var returnExpression = UnwrapOutermostParentheses(GenerateExpression(expression));
                                sb.AppendLine($"{indent}return {returnExpression};");
                            }

                            break;
                        }
                    case NodeKind.YieldStatement:
                        sb.AppendLine($"{indent}/* yield {GenerateExpression(GetStatementExpression(node))} */");
                        break;
                    case NodeKind.BreakStatement:
                        sb.AppendLine($"{indent}break;");
                        break;
                    case NodeKind.ContinueStatement:
                        sb.AppendLine($"{indent}continue;");
                        break;
                    case NodeKind.ErrorStatement:
                        sb.AppendLine($"{indent}/* error {GenerateExpression(GetStatementExpression(node))} */");
                        break;
                    case NodeKind.CatchStatement:
                        sb.AppendLine($"{indent}/* catch {GenerateExpression(GetStatementExpression(node))} */");
                        break;
                }
            }
        }

        private static string GenerateExpression(ExpressionNode? node)
        {
            if (node == null)
            {
                throw new InvalidOperationException("Expression AST node is required for code generation.");
            }

            if (node.Kind == ExpressionKind.Call
                && node.Left?.ResolvedExternalSymbol is { Kind: ExternalSymbolKind.Trait or ExternalSymbolKind.Module } symbol)
            {
                var location = node.SourceSpan is { } span ? $"Line {span.StartLine}, column {span.StartColumn}: " : string.Empty;
                throw new InvalidOperationException($"{location}Cannot instantiate imported {symbol.Kind.ToString().ToLowerInvariant()} '{symbol.Name}'.");
            }

            if (node.Kind == ExpressionKind.Call && node.Left is { Kind: ExpressionKind.MemberAccess, ResolvedExternalSymbol: null } callee
                && callee.Left?.ResolvedExternalSymbol?.Kind == ExternalSymbolKind.Module)
            {
                var location = node.SourceSpan is { } span ? $"Line {span.StartLine}, column {span.StartColumn}: " : string.Empty;
                throw new InvalidOperationException($"{location}Unknown callable '{GetQualifiedIdentifier(callee)}' in imported Puma module.");
            }

            return node.Kind switch
            {
                ExpressionKind.Identifier => string.Equals(node.Value, "none", StringComparison.OrdinalIgnoreCase)
                    ? "null"
                    : node.ResolvedExternalSymbol?.CppName ?? node.Value ?? string.Empty,
                ExpressionKind.Literal when ContainsCharacterLiteral(node) => ToPumaCharacterLiteral(node.Value!),
                ExpressionKind.InterpolatedString => "(" + string.Join(" + ", node.Arguments.Select(GenerateStringPart)) + ")",
                ExpressionKind.StringConversion => GenerateStringConversion(node),
                ExpressionKind.Literal => !string.IsNullOrWhiteSpace(node.DeclaredType)
                    ? $"({MapType(node.DeclaredType) ?? node.DeclaredType}){node.Value}"
                    : node.Value ?? string.Empty,
                ExpressionKind.Unary => string.Equals(node.Value, "not", StringComparison.Ordinal)
                    ? $"!{GenerateExpression(node.Left)}"
                    : $"{node.Value}{GenerateExpression(node.Left)}",
                ExpressionKind.Cast => $"({MapType(node.Value) ?? node.Value}) {GenerateExpression(node.Left)}",
                ExpressionKind.Conditional => $"({GenerateExpression(node.Left)} ? {GenerateExpression(node.Right)} : {GenerateExpression(node.Arguments.FirstOrDefault())})",
                ExpressionKind.Binary => $"({GenerateExpression(node.Left)} {MapBinaryOperator(node.Value)} {GenerateExpression(node.Right)})",
                ExpressionKind.MemberAccess => node.ResolvedExternalSymbol?.CppName
                    ?? $"{GenerateExpression(node.Left)}{(node.Left?.ResolvedExternalSymbol?.Kind == ExternalSymbolKind.Module ? "::" : node.IsPointerReceiver ? "->" : ".")}{node.Value}",
                ExpressionKind.Index => $"{GenerateExpression(node.Left)}[{GenerateExpression(node.Right)}]",
                ExpressionKind.Call => $"{GenerateExpression(node.Left)}({string.Join(", ", node.Arguments.Select(GenerateExpression))})",
                _ => throw new InvalidOperationException($"Unsupported expression kind '{node.Kind}'.")
            };
        }

        private static string? MapBinaryOperator(string? value) => value switch
        {
            "and" => "&&",
            "or" => "||",
            _ => value
        };

        private static string GenerateStringPart(ExpressionNode part) => part.Kind == ExpressionKind.Literal
            ? ToPumaStringLiteral(part.Value!)
            : GenerateExpression(part);

        private static string GenerateStringConversion(ExpressionNode conversion)
        {
            var value = conversion.Left!;
            if (conversion.FormatSpecifier == null && value.Kind == ExpressionKind.Literal && ContainsStringLiteral(value))
                return ToPumaStringLiteral(value.Value!);
            var expression = GenerateExpression(value);
            if (conversion.FormatSpecifier != null || IsSimpleNumericStringConversion(conversion))
            {
                return $"[](const auto& value) {{ const auto puma_tmp_str_0 = {GenerateNumericStringConversion(conversion, "value")}; "
                    + "return PumaType::String(puma_tmp_str_0.c_str(), (size_t)puma_tmp_str_0.size()); }"
                    + $"({expression})";
            }

            return "[](const auto& value) { "
                + "if constexpr (requires { value.ToUTF8(); value.Size(); }) { return PumaType::String(value.ToUTF8(), (size_t)value.Size()); } "
                + "else { const auto puma_tmp_str_0 = std::to_string(value); return PumaType::String(puma_tmp_str_0.data(), (size_t)puma_tmp_str_0.size()); } "
                + $"}}({expression})";
        }

        private static string GenerateNumericStringConversion(ExpressionNode conversion, string value) => conversion.FormatSpecifier is { } format
            ? $"std::format(\"{{:{format}}}\", {value})"
            : $"std::to_string({value})";

        private static bool IsSimpleNumericStringConversion(ExpressionNode expression) => expression.Kind == ExpressionKind.StringConversion
            && expression.DeclaredType is not (null or "str" or "char")
            && expression.Left?.Kind is ExpressionKind.Identifier or ExpressionKind.Literal;

        private static HashSet<string> GetInterpolationReservedNames(IEnumerable<Node> nodes)
        {
            var names = new HashSet<string>(StringComparer.Ordinal);
            foreach (var node in EnumerateAllNodes(nodes))
            {
                foreach (var parameter in GetParameters(node)) names.Add(parameter.Name);
                var name = node switch
                {
                    PropertyDeclarationAstNode property => property.PropertyName,
                    FunctionDeclarationAstNode function => function.FunctionDeclarationName,
                    TypeDeclarationAstNode type => type.DeclarationName,
                    ForStatementAstNode loop => loop.ForVariable,
                    ForAllStatementAstNode loop => loop.ForVariable,
                    _ => null
                };
                if (name != null) names.Add(name);
                if (node is TypeDeclarationAstNode owner)
                {
                    foreach (var property in owner.TypeProperties) names.Add(GetPropertyName(property)!);
                }
                foreach (var root in GetExpressionRoots(node)) ReserveExpressionNames(root);
            }
            return names;

            void ReserveExpressionNames(ExpressionNode? expression)
            {
                if (expression == null) return;
                if (expression.Kind == ExpressionKind.Identifier)
                {
                    if (expression.Value != null) names.Add(expression.Value);
                    if (expression.ResolvedExternalSymbol?.CppName is { } cppName) names.Add(cppName);
                }
                ReserveExpressionNames(expression.Left);
                ReserveExpressionNames(expression.Right);
                foreach (var argument in expression.Arguments) ReserveExpressionNames(argument);
            }
        }

        private static void EmitInterpolatedStringDeclaration(string name, ExpressionNode expression, CppOutput sb, string indent, HashSet<string> temporaryNames)
        {
            sb.AppendLine($"{indent}auto {name} = {GenerateStringPart(expression.Arguments[0])};");
            foreach (var part in expression.Arguments.Skip(1))
            {
                if (part.FormatSpecifier != null || IsSimpleNumericStringConversion(part))
                {
                    var temporaryName = "puma_tmp_str_0";
                    for (var suffix = 1; !temporaryNames.Add(temporaryName); suffix++) temporaryName = "puma_tmp_str_" + suffix;
                    var conversion = GenerateNumericStringConversion(part, GenerateExpression(part.Left));
                    sb.AppendLine($"{indent}auto {temporaryName} = {conversion};");
                    sb.AppendLine($"{indent}{name} += PumaType::String({temporaryName}.c_str(), (size_t){temporaryName}.size());");
                }
                else
                {
                    sb.AppendLine($"{indent}{name} += {GenerateStringPart(part)};");
                }
            }
        }

        private static bool ContainsExpression(ExpressionNode? expression, Func<ExpressionNode, bool> predicate) => expression != null
            && (predicate(expression) || ContainsExpression(expression.Left, predicate)
                || ContainsExpression(expression.Right, predicate) || expression.Arguments.Any(argument => ContainsExpression(argument, predicate)));

        private static void BindInterpolationTypes(IEnumerable<Node> nodes, Dictionary<string, string> inheritedTypes)
        {
            var types = new Dictionary<string, string>(inheritedTypes, StringComparer.Ordinal);
            foreach (var property in nodes.OfType<PropertyDeclarationAstNode>())
            {
                if (property.PropertyName is { } name && (GetPropertyType(property) ?? InferInterpolationType(property.PropertyValueExpression, types)) is { } type)
                    types[name] = type;
            }
            foreach (var node in nodes)
            {
                if (node is TypeDeclarationAstNode owner)
                {
                    BindInterpolationTypes(owner.TypeProperties.Concat(owner.TypeFunctions), types);
                    continue;
                }
                if (node is FunctionDeclarationAstNode function)
                {
                    var parameters = new Dictionary<string, string>(types, StringComparer.Ordinal);
                    foreach (var parameter in function.FunctionParameterList) parameters[parameter.Name] = parameter.Type;
                    foreach (var root in GetExpressionRoots(function)) BindInterpolationExpression(root, parameters);
                    BindInterpolationTypes(function.FunctionBody, parameters);
                    continue;
                }
                if (node is SectionAstNode section)
                {
                    types = new Dictionary<string, string>(inheritedTypes, StringComparer.Ordinal);
                    foreach (var parameter in section.SectionParameterList) types[parameter.Name] = parameter.Type;
                }
                foreach (var root in GetExpressionRoots(node)) BindInterpolationExpression(root, types);
                if (node is AssignmentStatementAstNode assignment && GetSimpleIdentifier(assignment.AssignmentLeftExpression) is { } local)
                {
                    var type = InferInterpolationType(assignment.AssignmentRightExpression, types);
                    if (type != null) types[local] = type;
                    else types.Remove(local);
                }
                BindInterpolationTypes(GetStatementBody(node), types);
                if (node is IfStatementAstNode) BindInterpolationTypes(GetIfElseBody(node), types);
            }
        }

        private static void BindInterpolationExpression(ExpressionNode? expression, Dictionary<string, string> types)
        {
            if (expression == null) return;
            if (expression.Kind == ExpressionKind.StringConversion) expression.DeclaredType = InferInterpolationType(expression.Left, types);
            BindInterpolationExpression(expression.Left, types);
            BindInterpolationExpression(expression.Right, types);
            foreach (var argument in expression.Arguments) BindInterpolationExpression(argument, types);
        }

        private static string? InferInterpolationType(ExpressionNode? expression, Dictionary<string, string> types) => expression?.Kind switch
        {
            ExpressionKind.InterpolatedString => "str",
            ExpressionKind.Literal when ContainsStringLiteral(expression) => "str",
            ExpressionKind.Literal when ContainsCharacterLiteral(expression) => "char",
            ExpressionKind.Literal => expression.DeclaredType ?? "flt",
            ExpressionKind.Identifier => types.GetValueOrDefault(expression.Value ?? string.Empty),
            ExpressionKind.Cast => expression.Value,
            ExpressionKind.Unary => InferInterpolationType(expression.Left, types),
            ExpressionKind.Binary when InferInterpolationType(expression.Left, types) is { } left
                && InferInterpolationType(expression.Right, types) is { } right => left == "str" || right == "str" ? "str" : "flt",
            _ => null
        };

        private static string FormatParameter(Node.ParameterInfo parameter) => FormatParameter(parameter, "int64_t");

        private static string FormatArguments(List<Node.ParameterInfo> parameters)
        {
            if (parameters.Count == 0)
            {
                return string.Empty;
            }

            return string.Join(", ", parameters.Select(FormatDefaultArgument));
        }

        private static string FormatDefaultArgument(Node.ParameterInfo parameter)
        {
            if (parameter.DefaultExpression is { } expression)
            {
                return expression.Kind == ExpressionKind.Literal
                    && (ContainsStringLiteral(expression) || ContainsCharacterLiteral(expression))
                    ? FormatInitializer(expression)
                    : GenerateExpression(expression);
            }

            var type = MapType(parameter.Type) ?? "int64_t";
            return type switch
            {
                "PumaType::String" => ToPumaStringLiteral("\"\""),
                "bool_t" => "false",
                _ => "0"
            };
        }

        private static string? MapNumericReturnType(string? type) => type switch
        {
            "int" or "int64" or "int32" or "int16" or "int8"
                or "uint" or "uint64" or "uint32" or "uint16" or "uint8"
                or "flt" or "flt64" or "flt32" => MapType(type),
            _ => null
        };

        private static string? MapType(string? type)
        {
            if (string.IsNullOrWhiteSpace(type))
            {
                return null;
            }

            return type switch
            {
                "int" or "int64" => "int64_t",
                "int32" => "int32_t",
                "int16" => "int16_t",
                "int8" => "int8_t",
                "uint" or "uint64" => "uint64_t",
                "uint32" => "uint32_t",
                "uint16" => "uint16_t",
                "uint8" => "uint8_t",
                "flt" or "flt64" => "double",
                "flt32" => "float",
                "fix" or "fix64" => "int64_t",
                "fix32" => "int32_t",
                "bool" => "bool_t",
                "char" => "PumaType::Character",
                "str" => "PumaType::String",
                _ => type
            };
        }

        private static bool UsesBool(Node node)
        {
            if (node.Kind == NodeKind.PropertyDeclaration && ContainsBooleanKeyword(GetPropertyValueExpression(node)))
            {
                return true;
            }

            return node.Kind == NodeKind.FunctionDeclaration
                && (GetFunctionParameterList(node)?.Any(p => string.Equals(p.Type, "bool", StringComparison.OrdinalIgnoreCase)) ?? false)
                || (node.Kind == NodeKind.DelegateDeclaration
                    && (GetDelegateParameterList(node)?.Any(p => string.Equals(p.Type, "bool", StringComparison.OrdinalIgnoreCase)) ?? false));
        }

        private static void TrackOwnershipTransfer(
            Node statement,
            List<string> heapAllocatedGlobalProperties,
            HashSet<string?> globalNames,
            HashSet<string> propertiesAssignedToNone,
            Dictionary<string, string> transferredOwnershipLocals,
            HashSet<string> functionsReturningConstructedObject,
            HashSet<string> ownedLocalsToDelete,
            List<Node> declarations)
        {
            if (statement.Kind != NodeKind.AssignmentStatement || GetAssignmentOperator(statement) != "=")
            {
                return;
            }

            var leftName = GetSimpleIdentifier(GetAssignmentLeftExpression(statement)) ?? string.Empty;
            if (!string.IsNullOrWhiteSpace(leftName)
                && heapAllocatedGlobalProperties.Contains(leftName)
                && IsNoneExpression(GetAssignmentRightExpression(statement)))
            {
                propertiesAssignedToNone.Add(leftName);
                return;
            }

            if (string.IsNullOrWhiteSpace(leftName)
                || !IsSimpleIdentifier(leftName)
                || globalNames.Contains(leftName))
            {
                return;
            }

            if (GetAssignmentRightExpression(statement)?.Kind == ExpressionKind.Identifier)
            {
                var source = GetAssignmentRightExpression(statement)!.Value ?? string.Empty;
                if (heapAllocatedGlobalProperties.Contains(source))
                {
                    transferredOwnershipLocals[source] = leftName;
                    ownedLocalsToDelete.Add(leftName);
                }

                return;
            }

            if (GetAssignmentRightExpression(statement)?.Kind != ExpressionKind.Call)
            {
                return;
            }

            if (GetAssignmentRightExpression(statement)!.Left?.Kind == ExpressionKind.Identifier
                || GetAssignmentRightExpression(statement)!.Left?.ResolvedExternalSymbol != null)
            {
                var functionName = GetAssignmentRightExpression(statement)!.Left!.ResolvedExternalSymbol?.Name
                    ?? GetAssignmentRightExpression(statement)!.Left!.Value ?? string.Empty;
                if (IsObjectConstructorCall(GetAssignmentRightExpression(statement), declarations))
                {
                    ownedLocalsToDelete.Add(leftName);
                    return;
                }

                if (functionsReturningConstructedObject.Contains(functionName))
                {
                    ownedLocalsToDelete.Add(leftName);
                }

                return;
            }

            var callTarget = GetAssignmentRightExpression(statement)!.Left;
            if (callTarget?.Kind != ExpressionKind.MemberAccess || callTarget.Left?.Kind != ExpressionKind.Identifier)
            {
                return;
            }

            var sourceName = callTarget.Left.Value ?? string.Empty;
            if (heapAllocatedGlobalProperties.Contains(sourceName))
            {
                transferredOwnershipLocals[sourceName] = leftName;
            }
        }

        private static bool CallsFunctionReturningConstructedObject(ExpressionNode? expression, HashSet<string> functions)
        {
            return expression?.Kind == ExpressionKind.Call
                && (expression.Left?.ResolvedExternalSymbol?.Name ?? GetSimpleIdentifier(expression.Left)) is { } name
                && functions.Contains(name);
        }

        private static HashSet<string> GetFunctionsReturningConstructedObject(List<Node> ast)
        {
            var functions = ast.Where(n => n.Kind == NodeKind.FunctionDeclaration).ToList();
            var localNames = functions.Select(GetFunctionDeclarationName)
                .Concat(ast.Where(n => n.Kind == NodeKind.TypeDeclaration).Select(GetTypeDeclarationName))
                .ToHashSet(StringComparer.Ordinal);
            var ownedFunctions = new HashSet<string>(StringComparer.Ordinal);
            foreach (var expression in EnumerateAllNodes(ast).SelectMany(GetExpressionRoots))
            {
                CollectExternalOwnedFunctions(expression, ownedFunctions, localNames);
            }

            bool changed;
            do
            {
                changed = false;
                foreach (var function in functions)
                {
                    if (GetFunctionDeclarationName(function) is not { Length: > 0 } name
                        || ownedFunctions.Contains(name))
                    {
                        continue;
                    }

                    if (EnumerateAllNodes(GetFunctionBody(function) ?? new List<Node>())
                        .Any(statement => statement.Kind == NodeKind.ReturnStatement
                            && (IsObjectConstructorCall(GetStatementExpression(statement), ast)
                                || CallsFunctionReturningConstructedObject(GetStatementExpression(statement), ownedFunctions))))
                    {
                        changed |= ownedFunctions.Add(name);
                    }
                }
            } while (changed);

            return ownedFunctions;
        }

        private static void CollectExternalOwnedFunctions(ExpressionNode? expression, HashSet<string> functions, HashSet<string?> localNames)
        {
            if (expression == null)
            {
                return;
            }

            if (expression.ResolvedExternalSymbol is { Kind: ExternalSymbolKind.Function, ReturnsOwnedObject: true } symbol
                && !localNames.Contains(symbol.Name))
            {
                functions.Add(symbol.Name);
            }

            CollectExternalOwnedFunctions(expression.Left, functions, localNames);
            CollectExternalOwnedFunctions(expression.Right, functions, localNames);
            foreach (var argument in expression.Arguments)
            {
                CollectExternalOwnedFunctions(argument, functions, localNames);
            }
        }

        private static bool IsNoneExpression(ExpressionNode? expression)
        {
            return expression?.Kind == ExpressionKind.Identifier
                && string.Equals(expression.Value, "none", StringComparison.OrdinalIgnoreCase);
        }

        private static bool UsesTypedPropertyReassignmentMode(List<Node> ast)
        {
            var properties = ast.Where(n => n.Kind == NodeKind.PropertyDeclaration).ToList();
            if (properties.Count == 0)
            {
                return false;
            }

            var propertyNames = properties
                .Select(GetPropertyName)
                .Where(n => !string.IsNullOrWhiteSpace(n))
                .ToHashSet(StringComparer.Ordinal);

            if (!properties.All(p => TryGetTypedLiteralDeclaration(GetPropertyValueExpression(p), out var typeName, out _)
                && typeName is not "PumaType::String" and not "bool"))
            {
                return false;
            }

            var (startIndex, _) = FindSection(ast, Section.Start);
            if (startIndex < 0)
            {
                return false;
            }

            var startStatements = CollectStatements(ast, startIndex + 1);
            return startStatements.Count > 0
                && startStatements.All(s => s.Kind == NodeKind.AssignmentStatement
                    && GetAssignmentOperator(s) == "="
                    && GetSimpleIdentifier(GetAssignmentLeftExpression(s)) is { } assignmentName
                    && propertyNames.Contains(assignmentName));
        }

        private static bool TryGetExpressionInitializer(Node statement, out string initializer)
        {
            initializer = string.Empty;

            var expression = GetAssignmentRightExpression(statement);
            if (expression == null)
            {
                return false;
            }

            if (IsIdentifier(expression, "bool"))
            {
                initializer = "false";
                return true;
            }

            if (IsIdentifier(expression, "str"))
            {
                initializer = ToPumaStringLiteral("\"\"");
                return true;
            }

            initializer = GenerateExpression(expression);
            return true;
        }

        private static bool ContainsStringLiteral(ExpressionNode? expression)
        {
            if (expression == null)
            {
                return false;
            }

            if (expression.Kind == ExpressionKind.Literal
                && !string.IsNullOrWhiteSpace(expression.Value)
                && expression.Value.StartsWith("\"", StringComparison.Ordinal))
            {
                return true;
            }

            return ContainsStringLiteral(expression.Left)
                || ContainsStringLiteral(expression.Right)
                || expression.Arguments.Any(ContainsStringLiteral);
        }

        private static bool ContainsBooleanKeyword(ExpressionNode? expression)
        {
            if (expression == null)
            {
                return false;
            }

            if (expression.Kind == ExpressionKind.Identifier
                && (string.Equals(expression.Value, "true", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(expression.Value, "false", StringComparison.OrdinalIgnoreCase)
                    || string.Equals(expression.Value, "bool", StringComparison.OrdinalIgnoreCase)))
            {
                return true;
            }

            return ContainsBooleanKeyword(expression.Left)
                || ContainsBooleanKeyword(expression.Right)
                || expression.Arguments.Any(ContainsBooleanKeyword);
        }

        private static string? ToCppQualifiedName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                return null;
            }

            return name.Replace(".", "::", StringComparison.Ordinal);
        }

        private static string UnwrapOutermostParentheses(string? expression)
        {
            if (string.IsNullOrWhiteSpace(expression))
            {
                return expression ?? string.Empty;
            }

            var trimmed = expression.Trim();
            if (trimmed.Length < 2 || trimmed[0] != '(' || trimmed[^1] != ')')
            {
                return trimmed;
            }

            var depth = 0;
            for (var i = 0; i < trimmed.Length; i++)
            {
                var ch = trimmed[i];
                if (ch == '(')
                {
                    depth++;
                }
                else if (ch == ')')
                {
                    depth--;
                }

                if (depth == 0 && i < trimmed.Length - 1)
                {
                    return trimmed;
                }
            }

            return trimmed[1..^1];
        }

        private static (int Index, Node? SectionNode) FindSection(List<Node> ast, Section section)
        {
            for (int i = 0; i < ast.Count; i++)
            {
                if (ast[i].Kind == NodeKind.Section && ast[i].Section == section)
                {
                    return (i, ast[i]);
                }
            }

            return (-1, null);
        }

        private static List<Node> CollectStatements(List<Node> ast, int startIndex)
        {
            var statements = new List<Node>();
            for (int i = startIndex; i < ast.Count; i++)
            {
                if (ast[i].Kind == NodeKind.Section)
                {
                    break;
                }

                statements.Add(ast[i]);
            }

            return statements;
        }

        private static bool TryEmitMainLocalDeclaration(Node statement, HashSet<string?> globalNames, HashSet<string> localNames, HashSet<string> temporaryNames, CppOutput sb, string indent)
        {
            return TryEmitMainLocalDeclaration(statement, globalNames, localNames, temporaryNames, sb, indent, out _, out _);
        }

        private static bool TryEmitMainLocalDeclaration(Node statement, HashSet<string?> globalNames, HashSet<string> localNames, HashSet<string> temporaryNames, CppOutput sb, string indent, out bool usedExpressionFallback, out bool usedPropertyTypedAssignment)
        {
            usedExpressionFallback = false;
            usedPropertyTypedAssignment = false;

            if (statement.Kind != NodeKind.AssignmentStatement || GetAssignmentOperator(statement) != "=")
            {
                return false;
            }

            var leftName = GetSimpleIdentifier(GetAssignmentLeftExpression(statement));
            if (string.IsNullOrWhiteSpace(leftName) || !IsSimpleIdentifier(leftName))
            {
                return false;
            }

            if (globalNames.Contains(leftName) || localNames.Contains(leftName))
            {
                return false;
            }

            using var mapping = sb.Map(statement.SourceSpan);
            if (GetAssignmentRightExpression(statement) is { Kind: ExpressionKind.InterpolatedString } interpolation)
            {
                EmitInterpolatedStringDeclaration(leftName, interpolation, sb, indent, temporaryNames);
                localNames.Add(leftName);
                usedExpressionFallback = true;
                return true;
            }

            var expressionFallback = false;
            string typeName;
            string value;
            var structuredInitializer = GenerateExpression(GetAssignmentRightExpression(statement));
            if (GetAssignmentRightExpression(statement)?.Kind is ExpressionKind.Cast or ExpressionKind.Binary or ExpressionKind.Conditional)
            {
                typeName = "int64_t";
                value = structuredInitializer;
                expressionFallback = true;
            }
            else if (!TryGetTypedLiteralDeclaration(statement, out typeName, out value))
            {
                if (!TryGetExpressionInitializer(statement, out value))
                {
                    return false;
                }

                if (GetAssignmentRightExpression(statement) is { Kind: ExpressionKind.Call, Left.ResolvedExternalSymbol.Kind: ExternalSymbolKind.Type })
                {
                    value = $"new {value}";
                }

                expressionFallback = true;
            }

            if (expressionFallback)
            {
                usedExpressionFallback = true;
                var normalized = GetAssignmentRightExpression(statement)?.Kind == ExpressionKind.Conditional
                    ? value
                    : UnwrapOutermostParentheses(value);
                sb.AppendLine($"{indent}auto {leftName} = {normalized};");
                localNames.Add(leftName);
                return true;
            }

            if (typeName == "PumaType::Character")
            {
                usedExpressionFallback = true;
            }

            var initializer = typeName switch
            {
                "PumaType::String" => ToPumaStringLiteral(value),
                "PumaType::Character" => ToPumaCharacterLiteral(value),
                "bool" => value,
                _ => $"({typeName}){value}"
            };

            sb.AppendLine($"{indent}auto {leftName} = {initializer};");
            localNames.Add(leftName);
            return true;
        }

        private static bool IsSimpleIdentifier(string value)
        {
            if (string.IsNullOrWhiteSpace(value))
            {
                return false;
            }

            if (!(char.IsLetter(value[0]) || value[0] == '_'))
            {
                return false;
            }

            for (var i = 1; i < value.Length; i++)
            {
                if (!(char.IsLetterOrDigit(value[i]) || value[i] == '_'))
                {
                    return false;
                }
            }

            return true;
        }

        private static string? GetSimpleIdentifier(ExpressionNode? expression)
        {
            return expression?.Kind == ExpressionKind.Identifier && IsSimpleIdentifier(expression.Value ?? string.Empty)
                ? expression.Value
                : null;
        }

        private static bool IsIdentifier(ExpressionNode? expression, string value)
        {
            return expression?.Kind == ExpressionKind.Identifier
                && string.Equals(expression.Value, value, StringComparison.OrdinalIgnoreCase);
        }

        private static bool ContainsLiteral(ExpressionNode? expression, Func<string, bool> predicate)
        {
            if (expression == null)
            {
                return false;
            }

            return expression.Kind == ExpressionKind.Literal && predicate(expression.Value ?? string.Empty)
                || ContainsLiteral(expression.Left, predicate)
                || ContainsLiteral(expression.Right, predicate)
                || expression.Arguments.Any(argument => ContainsLiteral(argument, predicate));
        }

        private static bool ContainsCharacterLiteral(ExpressionNode? expression) =>
            ContainsLiteral(expression, IsCharacterLiteralText);

        private static bool TryGetTypedLiteralDeclaration(ExpressionNode? expression, out string typeName, out string literalValue)
        {
            typeName = "int64_t";
            literalValue = string.Empty;

            if (expression == null)
            {
                return false;
            }

            var literal = expression;
            var unaryOperator = string.Empty;
            if (literal.Kind == ExpressionKind.Unary && literal.Value is "+" or "-")
            {
                unaryOperator = literal.Value;
                literal = literal.Left;
            }

            if (literal?.Kind is not (ExpressionKind.Literal or ExpressionKind.Identifier)
                || string.IsNullOrWhiteSpace(literal.Value))
            {
                return false;
            }

            var value = literal.Value;
            literalValue = unaryOperator + value;
            if (value is "true" or "false" or "bool")
            {
                typeName = "bool";
                literalValue = value == "bool" ? "false" : value;
                return true;
            }

            if (value == "str" || value.StartsWith('"'))
            {
                typeName = "PumaType::String";
                literalValue = value == "str" ? "\"\"" : value;
                return true;
            }

            if (IsCharacterLiteralText(value))
            {
                typeName = "PumaType::Character";
                return true;
            }

            var unsignedValue = value.TrimStart('+', '-');
            if (literal.Kind != ExpressionKind.Literal || unsignedValue.Length == 0 || !char.IsDigit(unsignedValue[0]))
            {
                return false;
            }

            var isPrefixedInteger = unsignedValue.StartsWith("0x", StringComparison.OrdinalIgnoreCase)
                || unsignedValue.StartsWith("0b", StringComparison.OrdinalIgnoreCase)
                || unsignedValue.StartsWith("0o", StringComparison.OrdinalIgnoreCase);
            var isFloatingPoint = !isPrefixedInteger && (value.Contains('.') || value.Contains('e') || value.Contains('E'));
            typeName = MapType(literal.DeclaredType) ?? (isFloatingPoint ? "double" : "int64_t");
            return true;
        }

        private static bool TryGetTypedLiteralDeclaration(Node statement, out string typeName, out string literalValue)
        {
            return TryGetTypedLiteralDeclaration(GetAssignmentRightExpression(statement), out typeName, out literalValue);
        }

        private static IEnumerable<Node.ParameterInfo> GetParameters(Node node) => node switch
        {
            FunctionDeclarationAstNode function => function.FunctionParameterList,
            SectionAstNode section => section.SectionParameterList,
            DelegateDeclarationAstNode declaration => declaration.DelegateParameterList,
            _ => Enumerable.Empty<Node.ParameterInfo>()
        };

        private static void AddConsoleSymbols(Dictionary<string, ExternalSymbol> symbols, List<Node> ast)
        {
            var imports = ast.OfType<UseStatementAstNode>()
                .Where(use => !use.IsFilePath && use.Target == "PumaConsole" && use.ResolvedImport == null)
                .ToList();
            foreach (var name in new[] { "WriteLn", "ReadLn", "Pause" })
            {
                var qualifiedName = $"PumaConsole.{name}";
                var symbol = new ExternalSymbol(qualifiedName, ExternalSymbolKind.Function, CppName: $"PumaConsole::{name}");
                symbols.TryAdd(qualifiedName, symbol);
                if (name == "Pause" || imports.Count > 0)
                {
                    symbols.TryAdd(name, symbol with { Name = name });
                    foreach (var import in imports.Where(use => use.Alias != null))
                    {
                        var aliasName = $"{import.Alias}.{name}";
                        symbols.TryAdd(aliasName, symbol with { Name = aliasName });
                    }
                }
            }
        }

        private static void AddFileTextSymbols(Dictionary<string, ExternalSymbol> symbols, List<Node> ast)
        {
            foreach (var import in ast.OfType<UseStatementAstNode>()
                .Where(use => !use.IsFilePath && use.Target == "PumaFile.Text" && use.ResolvedImport == null))
            {
                Register("PumaFile.Text", "PumaFile::Text");
                foreach (var mode in new[] { "READ", "WRITE", "WRITE_NEW", "READ_WRITE", "READ_WRITE_NEW" })
                {
                    Register($"PumaFile.Text.OpenMode.{mode}", $"PumaFile::Text::OpenMode::{mode}");
                }

                void Register(string name, string cppName)
                {
                    var symbol = new ExternalSymbol(name, ExternalSymbolKind.ValueType, CppName: cppName);
                    symbols.TryAdd(name, symbol);
                    if (import.Alias is { } alias)
                    {
                        var aliasName = alias + name["PumaFile.Text".Length..];
                        symbols.TryAdd(aliasName, symbol with { Name = aliasName });
                    }
                }
            }
        }

        private static Dictionary<string, ExternalSymbol> CreateExternalSymbolTable(IEnumerable<ExternalSymbol>? symbols)
        {
            var table = new Dictionary<string, ExternalSymbol>(StringComparer.Ordinal);
            foreach (var symbol in symbols ?? Enumerable.Empty<ExternalSymbol>())
            {
                if (string.IsNullOrWhiteSpace(symbol.Name))
                {
                    throw new InvalidOperationException("External symbol names must not be empty.");
                }

                if (!Enum.IsDefined(symbol.Kind)
                    || (symbol.Kind != ExternalSymbolKind.Function && symbol.ReturnsOwnedObject))
                {
                    throw new InvalidOperationException($"Invalid metadata for external symbol '{symbol.Name}'.");
                }

                if (!table.TryAdd(symbol.Name, symbol))
                {
                    throw new InvalidOperationException($"Duplicate external symbol metadata for '{symbol.Name}'.");
                }
            }

            return table;
        }

        private static string? GetQualifiedIdentifier(ExpressionNode? expression) => expression?.Kind switch
        {
            ExpressionKind.Identifier => expression.Value,
            ExpressionKind.MemberAccess when GetQualifiedIdentifier(expression.Left) is { } receiver => receiver + "." + expression.Value,
            _ => null
        };

        private static void BindScopedExternalSymbols(IEnumerable<Node> nodes, IReadOnlyDictionary<string, ExternalSymbol> symbols, HashSet<string> inheritedShadows)
        {
            var shadows = new HashSet<string>(inheritedShadows, StringComparer.Ordinal);
            foreach (var node in nodes)
            {
                if (node is TypeDeclarationAstNode type)
                {
                    var ownerShadows = new HashSet<string>(inheritedShadows, StringComparer.Ordinal);
                    ownerShadows.UnionWith(type.TypeProperties.OfType<PropertyDeclarationAstNode>()
                        .Select(property => property.PropertyName).Where(name => name != null).Select(name => name!));
                    BindScopedExternalSymbols(type.TypeProperties.Concat(type.TypeFunctions), symbols, ownerShadows);
                    continue;
                }
                if (node is FunctionDeclarationAstNode function)
                {
                    var functionShadows = new HashSet<string>(inheritedShadows, StringComparer.Ordinal);
                    functionShadows.UnionWith(function.FunctionParameterList.Select(parameter => parameter.Name));
                    foreach (var expression in GetExpressionRoots(function)) BindExternalSymbols(expression, symbols, functionShadows);
                    BindScopedExternalSymbols(function.FunctionBody, symbols, functionShadows);
                    continue;
                }
                if (node is SectionAstNode section)
                {
                    shadows = new HashSet<string>(inheritedShadows, StringComparer.Ordinal);
                    shadows.UnionWith(section.SectionParameterList.Select(parameter => parameter.Name));
                }
                foreach (var expression in GetExpressionRoots(node)) BindExternalSymbols(expression, symbols, shadows);
                if (node is AssignmentStatementAstNode assignment && GetSimpleIdentifier(assignment.AssignmentLeftExpression) is { } local)
                {
                    assignment.AssignmentLeftExpression!.ResolvedExternalSymbol = null;
                    shadows.Add(local);
                }
                var bodyShadows = new HashSet<string>(shadows, StringComparer.Ordinal);
                if (GetForVariable(node) is { } loopVariable) bodyShadows.Add(loopVariable);
                BindScopedExternalSymbols(GetStatementBody(node), symbols, bodyShadows);
                if (node is IfStatementAstNode) BindScopedExternalSymbols(GetIfElseBody(node), symbols, shadows);
            }
        }

        private static void BindExternalSymbols(ExpressionNode? expression, IReadOnlyDictionary<string, ExternalSymbol> symbols, HashSet<string> shadows)
        {
            if (expression == null)
            {
                return;
            }

            var name = GetQualifiedIdentifier(expression);
            var root = name?.Split('.')[0];
            expression.ResolvedExternalSymbol = name != null && root != null && !shadows.Contains(root)
                && symbols.TryGetValue(name, out var symbol)
                    ? symbol
                    : null;
            BindExternalSymbols(expression.Left, symbols, shadows);
            BindExternalSymbols(expression.Right, symbols, shadows);
            foreach (var argument in expression.Arguments)
            {
                BindExternalSymbols(argument, symbols, shadows);
            }
        }

        private static void BindPointerReceivers(IEnumerable<Node> nodes, List<Node> ast,
            IReadOnlyDictionary<string, ExternalSymbol> symbols, HashSet<string> ownedObjectFunctions,
            HashSet<string> inheritedPointers)
        {
            var pointers = new HashSet<string>(inheritedPointers, StringComparer.Ordinal);
            foreach (var property in nodes.OfType<PropertyDeclarationAstNode>())
            {
                if (property.PropertyName is not { } name) continue;
                if (IsObjectPointerTypeName(GetPropertyType(property), ast, symbols)
                    || IsPointerExpression(property.PropertyValueExpression, ast, symbols, ownedObjectFunctions, pointers))
                {
                    pointers.Add(name);
                }
                else
                {
                    pointers.Remove(name);
                }
            }
            foreach (var node in nodes)
            {
                if (node is TypeDeclarationAstNode type)
                {
                    BindPointerReceivers(type.TypeProperties.Concat(type.TypeFunctions), ast, symbols, ownedObjectFunctions, pointers);
                    continue;
                }
                if (node is FunctionDeclarationAstNode function)
                {
                    var functionPointers = new HashSet<string>(pointers, StringComparer.Ordinal);
                    foreach (var parameter in function.FunctionParameterList)
                    {
                        if (IsObjectPointerTypeName(parameter.Type, ast, symbols)) functionPointers.Add(parameter.Name);
                        else functionPointers.Remove(parameter.Name);
                    }
                    foreach (var expression in GetExpressionRoots(function)) BindPointerReceiverExpression(expression, ast, symbols, ownedObjectFunctions, functionPointers);
                    BindPointerReceivers(function.FunctionBody, ast, symbols, ownedObjectFunctions, functionPointers);
                    continue;
                }
                if (node is SectionAstNode section)
                {
                    pointers = new HashSet<string>(inheritedPointers, StringComparer.Ordinal);
                    foreach (var parameter in section.SectionParameterList)
                    {
                        if (IsObjectPointerTypeName(parameter.Type, ast, symbols)) pointers.Add(parameter.Name);
                        else pointers.Remove(parameter.Name);
                    }
                }
                foreach (var expression in GetExpressionRoots(node)) BindPointerReceiverExpression(expression, ast, symbols, ownedObjectFunctions, pointers);
                if (node is AssignmentStatementAstNode assignment && GetSimpleIdentifier(assignment.AssignmentLeftExpression) is { } local)
                {
                    if (IsPointerExpression(assignment.AssignmentRightExpression, ast, symbols, ownedObjectFunctions, pointers))
                        pointers.Add(local);
                    else
                        pointers.Remove(local);
                }
                var bodyPointers = new HashSet<string>(pointers, StringComparer.Ordinal);
                if (GetForVariable(node) is { } loopVariable) bodyPointers.Remove(loopVariable);
                BindPointerReceivers(GetStatementBody(node), ast, symbols, ownedObjectFunctions, bodyPointers);
                if (node is IfStatementAstNode) BindPointerReceivers(GetIfElseBody(node), ast, symbols, ownedObjectFunctions, pointers);
            }
        }

        private static void BindPointerReceiverExpression(ExpressionNode? expression, List<Node> ast,
            IReadOnlyDictionary<string, ExternalSymbol> symbols, HashSet<string> ownedObjectFunctions,
            HashSet<string> pointers)
        {
            if (expression == null) return;
            expression.IsPointerReceiver = expression.Kind == ExpressionKind.MemberAccess
                && expression.Left?.ResolvedExternalSymbol?.Kind != ExternalSymbolKind.Module
                && IsPointerExpression(expression.Left, ast, symbols, ownedObjectFunctions, pointers);
            BindPointerReceiverExpression(expression.Left, ast, symbols, ownedObjectFunctions, pointers);
            BindPointerReceiverExpression(expression.Right, ast, symbols, ownedObjectFunctions, pointers);
            foreach (var argument in expression.Arguments)
            {
                BindPointerReceiverExpression(argument, ast, symbols, ownedObjectFunctions, pointers);
            }
        }

        private static bool IsPointerExpression(ExpressionNode? expression, List<Node> ast,
            IReadOnlyDictionary<string, ExternalSymbol> symbols, HashSet<string> ownedObjectFunctions,
            HashSet<string> pointers)
        {
            if (expression == null) return false;
            if (expression.Kind == ExpressionKind.Identifier && expression.Value is { } identifier)
            {
                return pointers.Contains(identifier);
            }
            if (expression.Kind == ExpressionKind.Call)
            {
                if (expression.Left?.ResolvedExternalSymbol is { Kind: ExternalSymbolKind.Type }) return true;
                if (expression.Left?.ResolvedExternalSymbol is { Kind: ExternalSymbolKind.ValueType }) return false;
                if (expression.Left?.ResolvedExternalSymbol is { Kind: ExternalSymbolKind.Function, ReturnsOwnedObject: true }) return true;
                if (expression.Left?.Kind == ExpressionKind.Identifier && expression.Left.Value is { } calleeName)
                {
                    if (ownedObjectFunctions.Contains(calleeName)) return true;
                    return IsObjectPointerTypeName(calleeName, ast, symbols)
                        && !ast.Any(node => node.Kind == NodeKind.FunctionDeclaration
                            && string.Equals(GetFunctionDeclarationName(node), calleeName, StringComparison.Ordinal));
                }
            }
            return false;
        }

        private static bool IsObjectPointerTypeName(string? typeName, List<Node> ast, IReadOnlyDictionary<string, ExternalSymbol> symbols)
        {
            if (string.IsNullOrWhiteSpace(typeName)) return false;
            if (symbols.TryGetValue(typeName, out var symbol))
            {
                return symbol.Kind == ExternalSymbolKind.Type;
            }
            return ast.Any(node => node.Kind == NodeKind.TypeDeclaration
                && GetTypeDeclarationKind(node) == "type"
                && GetTypeBaseTypeName(node) != "value"
                && string.Equals(GetTypeDeclarationName(node), typeName, StringComparison.Ordinal));
        }

        private static IEnumerable<ExpressionNode?> GetExpressionRoots(Node node) => node switch
        {
            FunctionDeclarationAstNode or SectionAstNode or DelegateDeclarationAstNode => GetParameters(node).Select(parameter => parameter.DefaultExpression),
            AssignmentStatementAstNode assignment => new[] { assignment.AssignmentLeftExpression, assignment.AssignmentRightExpression },
            PropertyDeclarationAstNode property => new[] { property.PropertyValueExpression },
            EnumDeclarationAstNode declaration => declaration.MemberDeclarations.Select(member => member.ValueExpression),
            RecordDeclarationAstNode record => record.MemberDeclarations.Select(member => member.ValueExpression),
            TypeDeclarationAstNode type => type.TypeProperties.SelectMany(GetExpressionRoots),
            FunctionCallAstNode call => new[] { call.Expression },
            WriteLineAstNode writeLine => new[] { writeLine.ArgumentExpression },
            IfStatementAstNode conditional => new[] { conditional.ConditionExpression },
            MatchStatementAstNode match => new[] { match.ExpressionNode },
            WhenStatementAstNode whenStatement => new[] { whenStatement.WhenExpression },
            WhileStatementAstNode loop => new[] { loop.WhileExpression },
            ForStatementAstNode loop => new[] { loop.ForContainerExpression },
            ForAllStatementAstNode loop => new[] { loop.ForContainerExpression },
            RepeatStatementAstNode loop => new[] { loop.RepeatExpressionNode },
            HasStatementAstNode has => new[] { has.HasExpression },
            HasTraitStatementAstNode has => new[] { has.HasTraitExpression },
            StatementAstNode statement => new[] { statement.StatementExpression },
            _ => Enumerable.Empty<ExpressionNode?>()
        };

        private static bool RequiresConsoleHeader(ExpressionNode? expression)
        {
            return expression != null
                && (expression.ResolvedExternalSymbol is
                    { Kind: ExternalSymbolKind.Function, CppName: "PumaConsole::WriteLn" or "PumaConsole::ReadLn" or "PumaConsole::Pause" }
                    || RequiresConsoleHeader(expression.Left)
                    || RequiresConsoleHeader(expression.Right)
                    || expression.Arguments.Any(RequiresConsoleHeader));
        }

        private static bool RequiresTypedIntegerHeader(ExpressionNode? expression)
        {
            if (expression == null)
            {
                return false;
            }

            var type = expression.Kind == ExpressionKind.Cast ? expression.Value : expression.DeclaredType;
            return MapType(type) is "int64_t" or "int32_t" or "int16_t" or "int8_t"
                    or "uint64_t" or "uint32_t" or "uint16_t" or "uint8_t"
                || RequiresTypedIntegerHeader(expression.Left)
                || RequiresTypedIntegerHeader(expression.Right)
                || expression.Arguments.Any(RequiresTypedIntegerHeader);
        }

        private static IEnumerable<Node> EnumerateAllNodes(IEnumerable<Node> nodes)
        {
            foreach (var node in nodes)
            {
                yield return node;

                foreach (var functionNode in node.Kind == NodeKind.FunctionDeclaration
                    ? EnumerateAllNodes(GetFunctionBody(node) ?? new List<Node>())
                    : Enumerable.Empty<Node>())
                {
                    yield return functionNode;
                }

                foreach (var statementNode in EnumerateAllNodes(GetStatementBody(node) ?? new List<Node>()))
                {
                    yield return statementNode;
                }

                foreach (var elseNode in node.Kind == NodeKind.IfStatement
                    ? EnumerateAllNodes(GetIfElseBody(node))
                    : Enumerable.Empty<Node>())
                {
                    yield return elseNode;
                }

                foreach (var typeFunction in node.Kind == NodeKind.TypeDeclaration
                    ? EnumerateAllNodes(GetTypeFunctions(node))
                    : Enumerable.Empty<Node>())
                {
                    yield return typeFunction;
                }
            }
        }
    }
}

