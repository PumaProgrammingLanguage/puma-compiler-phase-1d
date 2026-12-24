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

using static Puma.Parser;

namespace Puma
{
    internal enum NodeKind
    {
        Section,
        WriteLine,
        UseStatement,
        TypeDeclaration,
        EnumDeclaration,
        RecordDeclaration,
        PropertyDeclaration,
        AssignmentStatement,
        FunctionCall,
        IfStatement,
        MatchStatement,
        WhenStatement,
        WhileStatement,
        ForStatement,
        ForAllStatement,
        RepeatStatement,
        HasStatement,
        HasTraitStatement,
        FunctionDeclaration,
        ReturnStatement,
        YieldStatement,
        BreakStatement,
        ContinueStatement,
        ErrorStatement,
        CatchStatement,
        DelegateDeclaration,
        ElseStatement
    }

    internal enum ExpressionKind
    {
        Identifier,
        Literal,
        Unary,
        Cast,
        Conditional,
        Binary,
        MemberAccess,
        Index,
        Call,
        InterpolatedString,
        StringConversion
    }

    internal readonly record struct SourceSpan(int StartLine, int StartColumn, int EndLine, int EndColumn);

    internal sealed class ExpressionNode
    {
        public ExpressionKind Kind { get; set; }
        public string? Value { get; set; }
        public string? FormatSpecifier { get; set; }
        public ExpressionNode? Left { get; set; }
        public ExpressionNode? Right { get; set; }
        public string? DeclaredType { get; set; }
        public ExternalSymbol? ResolvedExternalSymbol { get; set; }
        public bool IsPointerReceiver { get; set; }
        public List<ExpressionNode> Arguments { get; } = new();
        public SourceSpan? SourceSpan { get; set; }
    }

    internal sealed class WriteLineAstNode : Node
    {
        public ExpressionNode? ArgumentExpression { get; set; }

        public WriteLineAstNode()
        {
            Kind = NodeKind.WriteLine;
        }
    }

    internal sealed class EnumDeclarationAstNode : Node
    {
        public string? EnumName { get; set; }
        public List<EnumMemberInfo> MemberDeclarations { get; } = new();

        public EnumDeclarationAstNode()
        {
            Kind = NodeKind.EnumDeclaration;
        }
    }

    internal sealed class EnumMemberInfo
    {
        public string Name { get; set; } = string.Empty;
        public ExpressionNode? ValueExpression { get; set; }
        public SourceSpan? SourceSpan { get; set; }
    }

    internal sealed class RecordMemberInfo
    {
        public string Name { get; set; } = string.Empty;
        public ExpressionNode? ValueExpression { get; set; }
        public SourceSpan? SourceSpan { get; set; }
    }

    internal sealed class RecordDeclarationAstNode : Node
    {
        public string? RecordName { get; set; }
        public int? RecordPackSize { get; set; }
        public List<RecordMemberInfo> MemberDeclarations { get; } = new();

        public RecordDeclarationAstNode()
        {
            Kind = NodeKind.RecordDeclaration;
        }
    }

    internal sealed class UseStatementAstNode : Node
    {
        public string? Target { get; set; }
        public string? Alias { get; set; }
        public bool IsFilePath { get; set; }
        public ResolvedPumaImport? ResolvedImport { get; set; }

        public UseStatementAstNode()
        {
            Kind = NodeKind.UseStatement;
        }
    }

    internal sealed class FunctionCallAstNode : Node
    {
        public ExpressionNode? Expression { get; set; }

        public FunctionCallAstNode()
        {
            Kind = NodeKind.FunctionCall;
        }
    }

    internal sealed class IfStatementAstNode : Node
    {
        public ExpressionNode? ConditionExpression { get; set; }
        public List<Node> IfBody { get; } = new();
        public List<Node> ElseBody { get; } = new();

        public IfStatementAstNode()
        {
            Kind = NodeKind.IfStatement;
        }
    }

    internal sealed class MatchStatementAstNode : Node
    {
        public ExpressionNode? ExpressionNode { get; set; }
        public List<Node> StatementBody { get; } = new();

        public MatchStatementAstNode()
        {
            Kind = NodeKind.MatchStatement;
        }
    }

    internal sealed class WhenStatementAstNode : Node
    {
        public ExpressionNode? WhenExpression { get; set; }
        public List<Node> StatementBody { get; } = new();

        public WhenStatementAstNode()
        {
            Kind = NodeKind.WhenStatement;
        }
    }

    internal sealed class WhileStatementAstNode : Node
    {
        public ExpressionNode? WhileExpression { get; set; }
        public List<Node> StatementBody { get; } = new();

        public WhileStatementAstNode()
        {
            Kind = NodeKind.WhileStatement;
        }
    }

    internal sealed class ForStatementAstNode : Node
    {
        public string? ForVariable { get; set; }
        public ExpressionNode? ForContainerExpression { get; set; }
        public List<Node> StatementBody { get; } = new();

        public ForStatementAstNode()
        {
            Kind = NodeKind.ForStatement;
        }
    }

    internal sealed class ForAllStatementAstNode : Node
    {
        public string? ForVariable { get; set; }
        public ExpressionNode? ForContainerExpression { get; set; }
        public List<Node> StatementBody { get; } = new();

        public ForAllStatementAstNode()
        {
            Kind = NodeKind.ForAllStatement;
        }
    }

    internal sealed class RepeatStatementAstNode : Node
    {
        public ExpressionNode? RepeatExpressionNode { get; set; }
        public List<Node> StatementBody { get; } = new();

        public RepeatStatementAstNode()
        {
            Kind = NodeKind.RepeatStatement;
        }
    }

    internal sealed class HasStatementAstNode : Node
    {
        public ExpressionNode? HasExpression { get; set; }
        public List<Node> StatementBody { get; } = new();

        public HasStatementAstNode()
        {
            Kind = NodeKind.HasStatement;
        }
    }

    internal sealed class HasTraitStatementAstNode : Node
    {
        public ExpressionNode? HasTraitExpression { get; set; }
        public string? HasTraitTypeName { get; set; }
        public List<Node> StatementBody { get; } = new();

        public HasTraitStatementAstNode()
        {
            Kind = NodeKind.HasTraitStatement;
        }
    }

    internal sealed class AssignmentStatementAstNode : Node
    {
        public string? AssignmentOperator { get; set; }
        public ExpressionNode? AssignmentLeftExpression { get; set; }
        public ExpressionNode? AssignmentRightExpression { get; set; }
        public SourceSpan? AssignmentLeftSourceSpan { get; set; }
        public bool IsLoweredPostfixMutation { get; set; }

        public AssignmentStatementAstNode()
        {
            Kind = NodeKind.AssignmentStatement;
        }
    }

    internal sealed class TypeDeclarationAstNode : Node
    {
        public string? DeclarationKind { get; set; }
        public string? DeclarationName { get; set; }
        public string? BaseTypeName { get; set; }
        public List<string> TraitNames { get; } = new();
        public List<Node> TypeProperties { get; } = new();
        public List<Node> TypeFunctions { get; } = new();

        public TypeDeclarationAstNode()
        {
            Kind = NodeKind.TypeDeclaration;
        }
    }

    internal sealed class PropertyDeclarationAstNode : Node
    {
        public string? PropertyName { get; set; }
        public ExpressionNode? PropertyValueExpression { get; set; }
        public List<string> PropertyModifiers { get; } = new();

        public PropertyDeclarationAstNode()
        {
            Kind = NodeKind.PropertyDeclaration;
        }
    }

    internal sealed class FunctionDeclarationAstNode : Node
    {
        public string? FunctionDeclarationName { get; set; }
        public string? FunctionDeclarationReturnType { get; set; }
        public List<string> FunctionModifiers { get; } = new();
        public List<Node> FunctionBody { get; } = new();
        public List<Node.ParameterInfo> FunctionParameterList { get; } = new();

        public FunctionDeclarationAstNode()
        {
            Kind = NodeKind.FunctionDeclaration;
        }
    }

    internal sealed class DelegateDeclarationAstNode : Node
    {
        public string? DelegateName { get; set; }
        public List<Node.ParameterInfo> DelegateParameterList { get; } = new();

        public DelegateDeclarationAstNode()
        {
            Kind = NodeKind.DelegateDeclaration;
        }
    }

    internal sealed class StatementAstNode : Node
    {
        public List<Node> StatementBody { get; } = new();
        public ExpressionNode? StatementExpression { get; set; }

        public StatementAstNode(NodeKind kind)
        {
            Kind = kind;
        }
    }

    internal sealed class SectionAstNode : Node
    {
        public string? SectionName { get; set; }
        public List<Node.ParameterInfo> SectionParameterList { get; } = new();
        public int LeadingBlankLines { get; set; }

        public SectionAstNode(Section section)
        {
            Kind = NodeKind.Section;
            Section = section;
            SectionName = section.ToString();
        }
    }

    internal class Node
    {
        internal sealed class ParameterInfo
        {
            public string Name { get; set; } = string.Empty;
            public string Type { get; set; } = string.Empty;
            public ExpressionNode? DefaultExpression { get; set; }
            public List<string> Modifiers { get; } = new();
        }
        public NodeKind Kind { get; set; } = NodeKind.Section;
        public Section Section { get; set; } = Section.None;
        public SourceSpan? SourceSpan { get; set; }

        public Node()
        {
        }

        public static Node CreateSection(Section section, int leadingBlankLines = 0)
        {
            return new SectionAstNode(section)
            {
                LeadingBlankLines = leadingBlankLines
            };
        }

        public static Node CreateWriteLine(ExpressionNode argument)
        {
            return new WriteLineAstNode
            {
                ArgumentExpression = argument
            };
        }

        public static Node CreateUseStatement(string target, string? alias, bool isFilePath, SourceSpan? sourceSpan = null)
        {
            return new UseStatementAstNode
            {
                Target = target,
                Alias = alias,
                IsFilePath = isFilePath,
                SourceSpan = sourceSpan
            };
        }

        public static Node CreateTypeDeclaration(string declarationKind, string name, string? baseType, IEnumerable<string>? traits = null)
        {
            var node = new TypeDeclarationAstNode
            {
                DeclarationKind = declarationKind,
                DeclarationName = name,
                BaseTypeName = baseType
            };

            if (traits != null)
            {
                foreach (var trait in traits)
                {
                    node.TraitNames.Add(trait);
                }
            }

            return node;
        }

        public static Node CreateEnumDeclaration(string name, IEnumerable<EnumMemberInfo> members)
        {
            var node = new EnumDeclarationAstNode
            {
                EnumName = name
            };
            foreach (var member in members)
            {
                node.MemberDeclarations.Add(member);
            }
            return node;
        }

        public static Node CreateRecordDeclaration(string name, int? packSize, IEnumerable<RecordMemberInfo> members)
        {
            var node = new RecordDeclarationAstNode
            {
                RecordName = name,
                RecordPackSize = packSize
            };
            foreach (var member in members)
            {
                node.MemberDeclarations.Add(member);
            }
            return node;
        }

        public static Node CreatePropertyDeclaration(string name, ExpressionNode? valueExpression, IEnumerable<string>? modifiers = null)
        {
            var node = new PropertyDeclarationAstNode
            {
                PropertyName = name,
                PropertyValueExpression = valueExpression
            };

            if (modifiers != null)
            {
                node.PropertyModifiers.AddRange(modifiers);
            }

            return node;
        }

        public static Node CreateAssignmentStatement(ExpressionNode? left, ExpressionNode? right, string assignmentOperator, bool isLoweredPostfixMutation = false)
        {
            return new AssignmentStatementAstNode
            {
                AssignmentLeftExpression = left,
                AssignmentRightExpression = right,
                AssignmentOperator = assignmentOperator,
                AssignmentLeftSourceSpan = left?.SourceSpan,
                IsLoweredPostfixMutation = isLoweredPostfixMutation
            };
        }

        public static Node CreateFunctionCall(ExpressionNode? expression)
        {
            return new FunctionCallAstNode
            {
                Expression = expression
            };
        }

        public static Node CreateIfStatement(ExpressionNode? condition)
        {
            return new IfStatementAstNode
            {
                ConditionExpression = condition
            };
        }

        public static Node CreateMatchStatement(ExpressionNode? expression)
        {
            return new MatchStatementAstNode
            {
                ExpressionNode = expression
            };
        }

        public static Node CreateWhenStatement(ExpressionNode? condition)
        {
            return new WhenStatementAstNode
            {
                WhenExpression = condition
            };
        }

        public static Node CreateWhileStatement(ExpressionNode? condition)
        {
            return new WhileStatementAstNode
            {
                WhileExpression = condition
            };
        }

        public static Node CreateForStatement(string variable, ExpressionNode? container)
        {
            return new ForStatementAstNode
            {
                ForVariable = variable,
                ForContainerExpression = container
            };
        }

        public static Node CreateForAllStatement(string variable, ExpressionNode? container)
        {
            return new ForAllStatementAstNode
            {
                ForVariable = variable,
                ForContainerExpression = container
            };
        }

        public static Node CreateRepeatStatement(ExpressionNode? expression)
        {
            return new RepeatStatementAstNode
            {
                RepeatExpressionNode = expression
            };
        }

        public static Node CreateHasStatement(ExpressionNode? condition)
        {
            return new HasStatementAstNode
            {
                HasExpression = condition
            };
        }

        public static Node CreateHasTraitStatement(ExpressionNode? expression, string traitTypeName)
        {
            return new HasTraitStatementAstNode
            {
                HasTraitExpression = expression,
                HasTraitTypeName = traitTypeName
            };
        }

        public static Node CreateFunctionDeclaration(string name, string? returnType, IEnumerable<Node> body, IEnumerable<ParameterInfo> parameterList, IEnumerable<string>? modifiers = null)
        {
            var node = new FunctionDeclarationAstNode
            {
                FunctionDeclarationName = name,
                FunctionDeclarationReturnType = returnType
            };

            node.FunctionParameterList.AddRange(parameterList);
            node.FunctionBody.AddRange(body);
            if (modifiers != null)
            {
                node.FunctionModifiers.AddRange(modifiers);
            }
            return node;
        }

        public static Node CreateStatement(NodeKind kind, ExpressionNode? expression = null)
        {
            return new StatementAstNode(kind)
            {
                StatementExpression = expression
            };
        }

        public static Node CreateDelegateDeclaration(string name, IEnumerable<ParameterInfo> parameterList)
        {
            var node = new DelegateDeclarationAstNode
            {
                DelegateName = name
            };

            node.DelegateParameterList.AddRange(parameterList);
            return node;
        }
    }
}