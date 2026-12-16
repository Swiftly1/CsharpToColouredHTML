using CsharpToColouredHTML.Core.Miscs;
using CsharpToColouredHTML.Core.Nodes;
using Microsoft.CodeAnalysis.Classification;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Enumeration;

namespace CsharpToColouredHTML.Core.PassBasedApproach.PassInfra;

public enum ExpressionHint
{
    Method,
    Type,
    Property,
    Default,
    MethodFromProperty
}

public enum ExpressionWalkState
{
    Chain,
    OperatorOrEnd,
    Generics,
    CallParameters,
    ParamChain,
}


public enum ExpressionWalkMode
{
    Default,
    FromTheMiddle,
    DelegateRegistrationUnregistration
}

internal class ExpressionWalker
{
    public NodeEnumerationHelper Walker { get; private set; }

    public SharedPassContext Context { get; }

    public ExpressionWalker(NodeEnumerationHelper walker, SharedPassContext context)
    {
        Walker = walker;
        Context = context;
    }

    public bool ConsumeExpressionAhead(ExpressionWalkState initialState, ExpressionWalkMode mode, bool markIt = true)
    {
        var foundColours = new List<(Node Node, string Colour)>();

        var currentState = initialState;
        var parenthesisCounter = 0;

        var isNew = false;

        do
        {
            var current = Walker.CurrentNode;

            if (IsSpecificText(current, ";"))
                break;

            if (IsSpecificText(current, "("))
                parenthesisCounter++;

            if (IsSpecificText(current, ")"))
                parenthesisCounter--;

            if (parenthesisCounter < 0)
                break;

            if (currentState == ExpressionWalkState.Chain)
            {
                var hasNext = Walker.TryPeekAhead(out var next);

                if (!hasNext)
                {
                    if (IsSpecificText(current, "new"))
                    {
                        foundColours.Add((current, NodeColors.Keyword));
                        break;
                    }
                    else if (IsSpecificText(current, "base"))
                    {
                        foundColours.Add((current, NodeColors.Keyword));
                        break;
                    }
                    else if (IsOperator(current))
                    {
                        foundColours.Add((current, NodeColors.Operator));
                        break;
                    }
                    else if (HasValidClassification(current))
                    {
                        Classify(current, ExpressionHint.Default, foundColours);
                        break;
                    }
                    else
                    {
                        throw new Exception("Unhandled case");
                        break;
                    }
                }
                else if (IsSpecificText(current, "new"))
                {
                    // new()
                    if (IsSpecificText(next, "("))
                    {
                        currentState = ExpressionWalkState.CallParameters;
                        continue;
                    }

                    currentState = ExpressionWalkState.Chain;
                    isNew = true;
                    continue;
                }
                else if (IsSpecificText(current, "base"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (IsOperator(current))
                {
                    foundColours.Add((current, NodeColors.Operator));
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (IsBuiltInType(current))
                {
                    foundColours.Add((current, NodeColors.Keyword));
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (HasValidClassification(current))
                {
                    var approach = ExpressionHint.Default;

                    if (current.IsGeneric)
                    {
                        approach = ExpressionHint.Type;
                    }
                    else
                    {
                        if (isNew)
                        {
                            if (IsSpecificText(next, "(") || IsSpecificText(next, "{"))
                            {
                                approach = ExpressionHint.Type;
                                isNew = false;
                            }
                            else if (next.IsGeneric)
                            {
                                approach = ExpressionHint.Type;
                            }
                        }
                        else
                        {
                            if (IsSpecificText(next, "("))
                            {
                                if (Walker.TryPeekBehind(out var prev, 1) && (IsSpecificText(prev, ".") || prev.IsGeneric))
                                {
                                    if (!isNew)
                                    {
                                        approach = ExpressionHint.MethodFromProperty;
                                    }
                                }
                                else
                                {
                                    approach = ExpressionHint.Method;
                                }
                            }
                            else if (next.IsGeneric)
                            {
                                approach = ExpressionHint.Type;
                                if (Walker.TryPeekAhead(out var afterGenerics, 2) && afterGenerics.Text == "(")
                                    approach = ExpressionHint.Method;
                            }
                            else
                            {
                                var prevIsDot = Walker.TryPeekBehind(out var prevDot) && IsSpecificText(prevDot, ".");
                                if (prevIsDot)
                                    approach = ExpressionHint.Property;
                            }
                        }
                    }

                    Classify(current, approach, foundColours);

                    // if 'abc()' then expect operator, else
                    // abc(5) expect chain
                    currentState = approach == ExpressionHint.Method ?
                         ExpressionWalkState.CallParameters :
                         ExpressionWalkState.OperatorOrEnd;

                    continue;
                }
                else if (IsSpecificText(current, "("))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (IsSpecificText(current, "this"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (IsSpecificText(current, "null"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else
                {
                    break;
                }
            }
            else if (currentState == ExpressionWalkState.OperatorOrEnd)
            {
                if (IsSpecificText(current, ","))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (IsSpecificText(current, "("))
                {
                    if (Walker.TryPeekAhead(out var next) && IsSpecificText(next, ")"))
                    {
                        currentState = ExpressionWalkState.OperatorOrEnd;
                    }
                    else
                    {
                        currentState = ExpressionWalkState.Chain;
                    }
                    continue;
                }
                else if (IsSpecificText(current, ")"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (IsSpecificText(current, "["))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (IsSpecificText(current, "]"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (IsOperator(current))
                {
                    foundColours.Add((current, NodeColors.Operator));
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (current.IsGeneric)
                {
                    var typeWalker = new TypeWalker(new NodeEnumerationHelper(Walker.CurrentNode.Nodes), Context);
                    typeWalker.ConsumeTypeAhead(TypeWalkState.GenericsName, TypeWalkMode.MustBeType);
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else
                {
                    break;
                }
            }
            else if (currentState == ExpressionWalkState.CallParameters)
            {
                if (IsSpecificText(current, "("))
                {
                    if (Walker.TryPeekAhead(out var next) && IsSpecificText(next, ")"))
                        currentState = ExpressionWalkState.OperatorOrEnd;
                    else
                        currentState = ExpressionWalkState.Chain;

                    continue;
                }
                else if (IsSpecificText(current, ")"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else
                {
                    break;
                }
            }

        } while (Walker.MoveNext());

        foreach (var entry in foundColours)
            Context.MarkNodeAs(entry.Node, entry.Colour);

        return foundColours.Any();
    }

    private bool Classify(Node node, ExpressionHint hint, List<(Node Node, string Colour)> foundColours)
    {
        if (node.IsChain)
        {
            return ClassifyChain(node.Nodes, hint, foundColours);
        }
        else
        {
            if (hint == ExpressionHint.Type)
            {
                var result = Context.NameResolver.TryResolveClassOrStructName(node);
                foundColours.Add((node, result.Color));
                return true;
            }
            else if (hint == ExpressionHint.Method || hint == ExpressionHint.MethodFromProperty)
            {
                foundColours.Add((node, NodeColors.Method));
                return true;
            }
            else
            {
                var propertyIfLowerCase = hint == ExpressionHint.Property;
                var result = Context.NameResolver.ResolveVariable(node, propertyIfLowerCase);
                foundColours.Add((node, result.Colour));
                return true;
            }
        }

        return false;
    }

    private bool ClassifyChain(List<Node> nodes, ExpressionHint hint, List<(Node Node, string Colour)> foundColours)
    {
        var initialAmount = foundColours.Count;

        var justNames = nodes.Where(x => !x.Text.EqualsAnyOf(".", "<", ">", ",", "?")).ToList();
        var last = justNames.Last();

        if (hint == ExpressionHint.Method || hint == ExpressionHint.MethodFromProperty)
        {
            foundColours.Add((last, NodeColors.Method));
        }
        else if (hint == ExpressionHint.Type)
        {
            var result = Context.NameResolver.ResolveClassOrStructName(last);
            foundColours.Add((last, result));
        }
        else
        {
            var propertyIfLowerCase = justNames.Count >= 2;
            var result = Context.NameResolver.ResolveVariable(last, propertyIfLowerCase);
            foundColours.Add((last, result.Colour));
        }

        var remaining = justNames.SkipLast(1).ToList();

        if (remaining.Count < 1)
            return true;

        if (hint == ExpressionHint.MethodFromProperty)
        {
            foreach (var item in remaining)
            {
                foundColours.Add((item, NodeColors.PropertyName));
            }
            return foundColours.Count == justNames.Count;
        }

        var rootId = remaining.Last().Id;

        var rootIsClassified = false;
        if (hint != ExpressionHint.Type)
        {
            foreach (var item in remaining.Select(x => x).Reverse())
            {
                var result1 = Context.NameResolver.TryResolveClassOrStructName(item);

                if (result1.Success)
                {
                    rootId = item.Id;
                    foundColours.Add((item, result1.Color));
                    rootIsClassified = true;
                }
                else
                {
                    var result2 = Context.NameResolver.IsAlreadyClassifiedExpression(item);
                    if (result2.Success)
                    {
                        rootId = item.Id;
                        foundColours.Add((item, result2.Color));
                        rootIsClassified = true;
                    }
                }
            }
        }

        if (hint == ExpressionHint.Type)
        {
            // TODO: Nested types :|
            foreach (var item in remaining)
                foundColours.Add((item, NodeColors.Namespace));
        }
        else
        {
            bool namespacePart = hint != ExpressionHint.Property;
            foreach (var item in remaining)
            {
                if (item.Id == rootId)
                {
                    if (!rootIsClassified)
                    {
                        var indexNo = justNames.IndexOf(item);

                        var propertyIfLowerCaseVariable =
                            (indexNo == 0 && hint == ExpressionHint.Property) ||
                            (indexNo > 0);

                        var unknownResult = Context.NameResolver.ResolveUnkownName(item, propertyIfLowerCaseVariable);
                        foundColours.Add((item, unknownResult));
                    }
                    namespacePart = false;
                    continue;
                }

                if (namespacePart)
                {
                    foundColours.Add((item, NodeColors.Namespace));
                }
                else
                {
                    foundColours.Add((item, NodeColors.PropertyName));
                }
            }
        }

        return foundColours.Count == justNames.Count;
    }

    private readonly string[] _expressionValidCCs =
    [
        ClassificationTypeNames.NamespaceName,
        ClassificationTypeNames.LocalName,
        ClassificationTypeNames.FieldName,
        ClassificationTypeNames.PropertyName,
        ClassificationTypeNames.Identifier,
        ClassificationTypeNames.ConstantName,
        ClassificationTypeNames.ParameterName,
        ClassificationTypeNames.MethodName,
        ClassificationTypeNames.StringLiteral,
        ClassificationTypeNames.NumericLiteral,

        ClassificationTypeNames.EnumName,
        ClassificationTypeNames.RecordClassName,
        ClassificationTypeNames.ClassName,
        ClassificationTypeNames.RecordClassName,
        ClassificationTypeNames.StructName,
        ClassificationTypeNames.RecordStructName,
        ClassificationTypeNames.InterfaceName,
        ClassificationTypeNames.Identifier,
    ];

    private bool IsOperator(Node node) => !node.IsChain &&
        node
        .ClassificationType
        .EqualsAnyOf(ClassificationTypeNames.Operator, ClassificationTypeNames.OperatorOverloaded);

    private bool IsSpecificText(Node node, string text) => !node.IsChain && node.Text == text;

    private bool HasValidClassification(Node node)
    {
        if (!node.IsChain && node.Text == "string")
            return true;

        return !node.IsChain && _expressionValidCCs.Contains(node.ClassificationType) || (node.IsChain && HasValidClassification(node.Nodes[0]));
    }

    private bool HasValidKeyword(Node node) => !node.IsChain && node.Text.EqualsAnyOf("new", "out", "var", "ref", "this", "null");

    private bool IsBuiltInType(Node node) => !node.IsChain && Context.Hints.BuiltInTypes.Contains(node.Text);

    public bool ExpressionHasValidIdentifier(Node node)
    {
        if (HasValidClassification(node))
            return true;

        if (HasValidKeyword(node))
            return true;

        if (node.ClassificationType == ClassificationTypeNames.Keyword)
            return IsBuiltInType(node);

        return false;
    }
}
