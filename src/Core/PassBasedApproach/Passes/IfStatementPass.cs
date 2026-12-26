using CsharpToColouredHTML.Core.Miscs;
using CsharpToColouredHTML.Core.Nodes;
using Microsoft.CodeAnalysis.Classification;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Enumeration;

namespace CsharpToColouredHTML.Core.PassBasedApproach.Passes.Functions;

internal class IfStatementPass : Pass
{
    public override string Name { get => "IfStatement"; }

    private NodeEnumerationHelper? Walker { get; set; }

    public IfStatementPass(SharedPassContext ctx) : base(ctx)
    {
    }

    public override PassResult Run(List<Node> input)
    {
        Walker = new NodeEnumerationHelper(input);

        do
        {
            // if (TEST)
            // #if (TEST)
            if (!Walker.CC.EqualsAnyOf(ClassificationTypeNames.ControlKeyword, ClassificationTypeNames.PreprocessorKeyword))
                continue;

            if (Walker.CurrentText != "if")
                continue;

            var ifIndex = Walker.CurrentIndex;
            if (Walker.MoveNext(1))
            {
                var expressionWalker = new ExpressionWalker(Walker, Context);
                expressionWalker.ConsumeExpressionAhead(ExpressionWalkState.Chain, ExpressionWalkMode.Default);

                // In such case ConsumeExpr leaves at second if, which we skip when performing MoveNext
                // if (A) if (B)
                if (Walker.IsSpecificText("if") && Walker.CurrentIndex > ifIndex)
                    Walker.MoveBehind();
            }
        } while (Walker.MoveNext());

        return new PassResult();
    }
}