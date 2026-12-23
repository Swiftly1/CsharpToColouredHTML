using CsharpToColouredHTML.Core.Nodes;
using CsharpToColouredHTML.Core.Miscs;
using Microsoft.CodeAnalysis.Classification;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Enumeration;

namespace CsharpToColouredHTML.Core.PassBasedApproach.Passes.EventsRegistration;

internal class EventsRegistrationPass(SharedPassContext ctx) : Pass(ctx)
{
    public override string Name { get => "EventsRegistration"; }

    private NodeEnumerationHelper? Walker { get; set; }

    public override PassResult Run(List<Node> input)
    {
        Walker = new NodeEnumerationHelper(input);

        do
        {
            if (Walker.TryPeekBehind(out var op))
            {
                if (op.IsChain)
                    continue;

                if (op.ClassificationType != ClassificationTypeNames.Operator)
                    continue;

                if (!op.Text.EqualsAnyOf("+=", "-="))
                    continue;
            }
            else
                continue;

            var expressionWalker = new ExpressionWalker(Walker, Context);
            expressionWalker.ConsumeExpressionAhead(ExpressionWalkState.Chain, ExpressionWalkMode.DelegateRegistrationUnregistration);
        } while (Walker.MoveNext());

        return new PassResult();
    }
}