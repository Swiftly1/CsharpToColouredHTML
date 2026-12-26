using CsharpToColouredHTML.Core.Nodes;
using CsharpToColouredHTML.Core.Miscs;
using Microsoft.CodeAnalysis.Classification;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Enumeration;

namespace CsharpToColouredHTML.Core.PassBasedApproach.Passes.StandaloneFunctionCalls;

internal class StandaloneExpressionsPass(SharedPassContext ctx) : Pass(ctx)
{
    public override string Name { get => "StandaloneExpressionsPass"; }

    private NodeEnumerationHelper? Walker { get; set; }

    public override PassResult Run(List<Node> input)
    {
        Walker = new NodeEnumerationHelper(input);

        do
        {
            if (!Walker.CurrentNode.IsChain)
            {
                if (!Walker.CurrentText.EqualsAnyOf("new", "base", "typeof") && Walker.CurrentNode.Colour != NodeColors.DefaultColour)
                    continue;
            }

            var lookBehindIndex = 1;
            Node separator = null;

            // Skip Comments
            do
            {
                Walker.TryPeekBehind(out separator, lookBehindIndex++);
            } while (separator != null && separator.ClassificationType == ClassificationTypeNames.Comment);

            if (separator != null)
            {
                if (separator.IsChain)
                    continue;

                if (!separator.Text.EqualsAnyOf(";", "{", "}", ")", "else", "throw", "await"))
                    continue;
            }

            var isNew = Walker.CurrentText == "new";
            var looksLikeExpression = Walker.TryPeekAhead(out var next) && next.IsChain || next.Text.EqualsAnyOf("(", ".", ",", "}", "<");
            var isValid = isNew || looksLikeExpression;

            if (!isValid)
                continue;

            var expressionWalker = new ExpressionWalker(Walker, Context);
            expressionWalker.ConsumeExpressionAhead(ExpressionWalkState.Chain, ExpressionWalkMode.Default);

            Logger.Info("____________");
        } while (Walker.MoveNext());

        return new PassResult();
    }
}