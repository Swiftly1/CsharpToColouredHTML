using System.Xml.Linq;
using CsharpToColouredHTML.Core.Miscs;
using CsharpToColouredHTML.Core.Nodes;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Enumeration;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Helpers;
using Microsoft.CodeAnalysis.Classification;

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
    String
}


public enum ExpressionWalkMode
{
    Default,
    FromTheMiddle,
    DelegateRegistrationUnregistration
}

internal enum ClassifyApproach
{
    KnownClassFound,
    KnownLocalOrPropertyFound,
    Default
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

    public bool ConsumeExpressionAhead(ExpressionWalkState initialState, ExpressionWalkMode mode, bool markIt = true, int tabsDepth = 0)
    {
        var foundColours = new List<(Node Node, string Colour)>();

        var currentState = initialState;
        var parenthesisCounter = 0;

        var isNew = false;

        do
        {
            Logger.Info("", tabsDepth);

            Logger.Info($"CE Current: {Walker.CurrentNode}", tabsDepth);
            Logger.Info($"CE State: {currentState}", tabsDepth);

            var current = Walker.CurrentNode;

            if (Walker.IsSpecificText(";"))
                break;

            if (Walker.IsSpecificText("("))
                parenthesisCounter++;

            if (Walker.IsSpecificText(")"))
                parenthesisCounter--;

            if (parenthesisCounter < 0)
                break;

            if (currentState == ExpressionWalkState.Chain)
            {
                var hasNext = Walker.TryPeekAhead(out var next);

                if (!hasNext)
                {
                    if (Walker.IsSpecificText("new"))
                    {
                        foundColours.Add((current, NodeColors.Keyword));
                        break;
                    }
                    else if (Walker.IsSpecificText("base"))
                    {
                        foundColours.Add((current, NodeColors.Keyword));
                        break;
                    }
                    else if (Walker.IsSpecificText("this"))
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
                        Classify(current, ExpressionHint.Default, foundColours, tabsDepth: tabsDepth);
                        break;
                    }
                    else
                    {
                        throw new Exception("Unhandled case");
                        break;
                    }
                }
                else if (Walker.IsSpecificText("new"))
                {
                    // new()
                    if (Walker.IsSpecificText(next, "("))
                    {
                        currentState = ExpressionWalkState.CallParameters;
                        continue;
                    }

                    currentState = ExpressionWalkState.Chain;
                    isNew = true;
                    continue;
                }
                else if (IsString(current))
                {
                    currentState = ExpressionWalkState.String;
                    continue;
                }
                else if (Walker.IsSpecificText("base"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (Walker.IsSpecificText("this"))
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
                else if (IsBuiltInType(current))
                {
                    foundColours.Add((current, NodeColors.Keyword));
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (HasValidClassification(current))
                {
                    var approach = ExpressionHint.Default;

                    var castDetected = false;

                    if (current.IsGeneric)
                    {
                        approach = ExpressionHint.Type;
                    }
                    else
                    {
                        if (isNew)
                        {
                            if (Walker.IsSpecificText(next, "(") || Walker.IsSpecificText(next, "{"))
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
                            if (Walker.IsSpecificText(next, "("))
                            {
                                if (Walker.TryPeekBehind(out var prev, 1) && (Walker.IsSpecificText(prev, ".") || prev.IsGeneric))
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
                            else if (CastDetected())
                            {
                                approach = ExpressionHint.Type;
                                castDetected = true;
                            }
                            else if (next.IsGeneric)
                            {
                                approach = ExpressionHint.Type;
                                if (Walker.TryPeekAhead(out var afterGenerics, 2) && afterGenerics.Text == "(")
                                    approach = ExpressionHint.Method;
                            }
                            else if (mode == ExpressionWalkMode.DelegateRegistrationUnregistration && NameResolver.SoundsLikeEventOrHandler(current))
                            {
                                approach = ExpressionHint.Method;
                            }
                            else if (Walker.IsSpecificText(next, ")") && Walker.TryPeekBehind(out var typeOfCandidate, 2) && Walker.IsSpecificText(typeOfCandidate, "typeof"))
                            {
                                approach = ExpressionHint.Type;
                            }
                            else
                            {
                                var prevIsDot = Walker.TryPeekBehind(out var prevDot) && Walker.IsSpecificText(prevDot, ".");
                                if (prevIsDot)
                                    approach = ExpressionHint.Property;
                            }
                        }
                    }

                    Classify(current, approach, foundColours, tabsDepth: tabsDepth);


                    if (castDetected && Walker.TryPeekAhead(out var newNext) && Walker.IsSpecificText(newNext, ")"))
                    {
                        parenthesisCounter--;
                        Walker.MoveNext();
                    }

                    // if 'abc()' then expect operator, else
                    // abc(5) expect chain
                    currentState = approach switch
                    {
                        ExpressionHint.Method => next.IsGeneric ? ExpressionWalkState.Generics : ExpressionWalkState.CallParameters,
                        ExpressionHint.Type => castDetected ? ExpressionWalkState.Chain : ExpressionWalkState.OperatorOrEnd,
                        _ => ExpressionWalkState.OperatorOrEnd
                    };

                    continue;
                }
                else if (Walker.IsSpecificText("("))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (Walker.IsSpecificText("null"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (Walker.IsSpecificText("await"))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (Walker.IsSpecificText("typeof"))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else
                {
                    break;
                }
            }
            else if (currentState == ExpressionWalkState.OperatorOrEnd)
            {
                if (Walker.IsSpecificText(","))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (Walker.IsSpecificText("("))
                {
                    if (Walker.TryPeekAhead(out var next) && Walker.IsSpecificText(next, ")"))
                    {
                        currentState = ExpressionWalkState.OperatorOrEnd;
                    }
                    else
                    {
                        currentState = ExpressionWalkState.Chain;
                    }
                    continue;
                }
                else if (Walker.IsSpecificText(")"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (Walker.IsSpecificText("!"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (Walker.IsSpecificText("["))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (Walker.IsSpecificText("]"))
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
                    typeWalker.ConsumeTypeAhead(TypeWalkState.GenericsDotOrEnd, TypeWalkMode.Default, tabsDepth + 2);
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else if (IsString(current))
                {
                    currentState = ExpressionWalkState.String;
                    continue;
                }
                else if (Walker.IsSpecificText("}") && Walker.TryPeekAhead(out var stringCandidate) && IsString(stringCandidate))
                {
                    currentState = ExpressionWalkState.String;
                    continue;
                }
                else
                {
                    break;
                }
            }
            else if (currentState == ExpressionWalkState.CallParameters)
            {
                if (Walker.IsSpecificText("("))
                {
                    if (Walker.TryPeekAhead(out var next) && Walker.IsSpecificText(next, ")"))
                        currentState = ExpressionWalkState.OperatorOrEnd;
                    else
                        currentState = ExpressionWalkState.Chain;

                    continue;
                }
                else if (Walker.IsSpecificText(")"))
                {
                    currentState = ExpressionWalkState.OperatorOrEnd;
                    continue;
                }
                else
                {
                    break;
                }
            }
            else if (currentState == ExpressionWalkState.Generics)
            {
                var typeWalker = new TypeWalker(new NodeEnumerationHelper(Walker.CurrentNode.Nodes), Context);
                typeWalker.ConsumeTypeAhead(TypeWalkState.GenericsDotOrEnd, TypeWalkMode.Default, tabsDepth + 2);
                currentState = ExpressionWalkState.OperatorOrEnd;
                continue;
            }
            else if (currentState == ExpressionWalkState.String)
            {
                if (IsString(current))
                {
                    currentState = ExpressionWalkState.String;
                    continue;
                }
                else if (Walker.IsSpecificText("{"))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (Walker.IsSpecificText(")"))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else if (Walker.IsSpecificText(","))
                {
                    currentState = ExpressionWalkState.Chain;
                    continue;
                }
                else
                {
                    break;
                }
                continue;
            }

        } while (Walker.MoveNext());

        foreach (var entry in foundColours)
            Context.MarkNodeAs(entry.Node, entry.Colour, tabsDepth: tabsDepth);

        return foundColours.Any();
    }

    private bool Classify(Node node, ExpressionHint hint, List<(Node Node, string Colour)> foundColours, int tabsDepth = 0)
    {
        Logger.Info($"Classify: {node}", tabsDepth);

        if (node.IsChain)
        {
            return ClassifyChain(node.Nodes, hint, foundColours, tabsDepth: tabsDepth);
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

    private bool ClassifyChain(List<Node> nodes, ExpressionHint hint, List<(Node Node, string Colour)> foundColours, int tabsDepth = 0)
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

        if (remaining.Count <= 0)
            return true;

        if (hint == ExpressionHint.Type || hint == ExpressionHint.MethodFromProperty)
        {
            var color = hint == ExpressionHint.Type ? NodeColors.Namespace : NodeColors.PropertyName;

            // TODO: Nested types for Type e.g Namespace.Class.Class :|
            foreach (var item in remaining)
                foundColours.Add((item, color));

            return foundColours.Count == justNames.Count;
        }

        var (rootId, CA) = TryToFindKnownThing(remaining, hint, foundColours);

        if (CA == ClassifyApproach.KnownClassFound)
        {
            var beforeRoot = true;

            foreach (var item in remaining)
            {
                if (item.Id == rootId)
                {
                    beforeRoot = false;
                    continue;
                }

                if (beforeRoot)
                {
                    foundColours.Add((item, NodeColors.Namespace));
                }
                else
                {
                    foundColours.Add((item, NodeColors.PropertyName));
                }
            }
        }
        else if (CA == ClassifyApproach.KnownLocalOrPropertyFound)
        {
            var rootIndex = remaining.FindIndex(x => x.Id == rootId);

            for (int i = 0; i < remaining.Count; i++)
            {
                var current = remaining[i];
                if (i == rootIndex - 1)
                {
                    var result = Context.NameResolver.ResolveClassOrStructName(current);
                    foundColours.Add((current, result));
                }
                else if (i > rootIndex)
                {
                    var result = Context.NameResolver.ResolveVariable(current, true).Colour;
                    foundColours.Add((current, result));
                }
                else if (i == rootIndex)
                {
                    // already handled by TryToFindKnownThings
                }
                else
                {
                    var indexNo = justNames.IndexOf(current);

                    var shouldBePropertyIfLowerCaseVariable =
                        (indexNo == 0 && hint == ExpressionHint.Property) || (indexNo > 0);

                    var unknownResult = Context.NameResolver.ResolveUnkownName(current, shouldBePropertyIfLowerCaseVariable);
                    foundColours.Add((current, unknownResult));
                }
            }
        }
        else
        {
            var canBeClass = true;
            var mustBeProperty = false;

            for (int i = 0; i < remaining.Count; i++)
            {
                Node? current = remaining[i];

                if (current.Text.EqualsAnyOf("this", "base"))
                {
                    canBeClass = false;
                    mustBeProperty = true;
                    continue;
                }

                if (!current.Text.FirstCharIsUpper() || current.Text.StartsWith("_"))
                {
                    canBeClass = false;
                }

                if (canBeClass)
                {
                    if (remaining.Count >= 2 && ((i + 1) < remaining.Count))
                    {
                        var classAttempt = Context.NameResolver.TryResolveClassOrStructName(remaining[i + 1]);

                        if (classAttempt.Success)
                        {
                            foundColours.Add((current, NodeColors.Namespace));
                            foundColours.Add((remaining[i + 1], classAttempt.Color));
                            i++;
                            continue;
                        }
                        else
                        {
                            foundColours.Add((current, NodeColors.Namespace));
                            continue;
                        }
                    }

                    var indexNo = justNames.IndexOf(current);

                    var shouldBePropertyIfLowerCaseVariable =
                        (indexNo == 0 && hint == ExpressionHint.Property) || (indexNo > 0);

                    var unknownResult = Context.NameResolver.ResolveUnkownName(current, shouldBePropertyIfLowerCaseVariable);
                    foundColours.Add((current, unknownResult));

                    if (!unknownResult.EqualsAnyOf(NodeColors.Namespace))
                        canBeClass = false;
                }
                else
                {
                    if (mustBeProperty)
                    {
                        var result = Context.NameResolver.ResolveVariable(current, true).Colour;
                        foundColours.Add((current, result));
                    }
                    else
                    {
                        var result = Context.NameResolver.ResolveVariable(current).Colour;
                        foundColours.Add((current, result));
                    }
                }
            }
        }

        return foundColours.Count == justNames.Count;
    }

    private (Guid rootId, ClassifyApproach Approach) TryToFindKnownThing(List<Node> remaining, ExpressionHint hint, List<(Node Node, string Colour)> foundColours)
    {
        var rootId = remaining.Last().Id;
        ClassifyApproach CA = ClassifyApproach.Default;

        if (hint != ExpressionHint.Type)
        {
            foreach (var item in remaining.Select(x => x).Reverse())
            {
                var result1 = Context.NameResolver.TryResolveClassOrStructName(item);

                if (result1.Success)
                {
                    rootId = item.Id;
                    foundColours.Add((item, result1.Color));
                    CA = ClassifyApproach.KnownClassFound;
                }
                else
                {
                    var result2 = Context.NameResolver.IsAlreadyClassifiedExpression(item);
                    if (result2.Success)
                    {
                        rootId = item.Id;
                        foundColours.Add((item, result2.Color));
                        CA = ClassifyApproach.KnownLocalOrPropertyFound;
                    }
                }
            }
        }

        return (rootId, CA);
    }

    private bool CastDetected()
    {
        var counterOnTheRightSide = 0;
        var indexAhead = 1;

        while (Walker.TryPeekAhead(out var nodeAhead, indexAhead) && Walker.IsSpecificText(nodeAhead, ")"))
        {
            counterOnTheRightSide++;
            indexAhead++;
        }

        if (!Walker.TryPeekAhead(out var nodeAfter, indexAhead))
            return false;

        if (counterOnTheRightSide < 1)
            return false;

        var indexBehind = 1;

        while (Walker.TryPeekBehind(out var nodeBehind, indexBehind) && Walker.IsSpecificText(nodeBehind, "("))
        {
            counterOnTheRightSide--;
            indexBehind++;

            if (counterOnTheRightSide < 1)
                break;
        }

        if (counterOnTheRightSide > 0)
            return false;

        if (!Walker.TryPeekBehind(out var nodeBefore, indexBehind))
            return false;

        if (nodeBefore == null || nodeAfter == null)
            return false;

        if (IsOperator(nodeAfter))
            return false;

        if (IsOperator(nodeBefore) && !Walker.IsSpecificText(nodeBefore, "="))
            return false;

        if (LooksLikeVariableUsage(nodeAfter))
            return true;

        if (Walker.IsSpecificText(nodeAfter, "("))
            return true;

        if (Walker.IsSpecificText(nodeAfter, "await"))
            return true;

        return false;
    }

    private static readonly string[] _expressionValidCCsVariables =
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
        ClassificationTypeNames.Identifier,
    ];

    private static readonly string[] _expressionValidCCs =
    [
        .. _expressionValidCCsVariables,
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

    private bool IsString(Node node) => !node.IsChain &&
        node
        .ClassificationType
        .EqualsAnyOf(
            ClassificationTypeNames.StringLiteral,
            ClassificationTypeNames.StringEscapeCharacter,
            ClassificationTypeNames.VerbatimStringLiteral);

    private bool HasValidClassification(Node node)
    {
        if (!node.IsChain && node.Text == "string")
            return true;

        if (!node.IsChain && node.ClassificationType == ClassificationTypeNames.Keyword && node.Text == "this")
            return true;

        if (!node.IsChain && node.ClassificationType == ClassificationTypeNames.Keyword && node.Text == "base")
            return true;

        return !node.IsChain && _expressionValidCCs.Contains(node.ClassificationType) || (node.IsChain && HasValidClassification(node.Nodes[0]));
    }

    private bool LooksLikeVariableUsage(Node node)
    {
        return !node.IsChain && _expressionValidCCsVariables.Contains(node.ClassificationType);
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
