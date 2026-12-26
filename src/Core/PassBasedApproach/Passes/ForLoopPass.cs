using CsharpToColouredHTML.Core.Nodes;
using Microsoft.CodeAnalysis.Classification;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Enumeration;

namespace CsharpToColouredHTML.Core.PassBasedApproach.Passes.ForLoop;

internal class ForLoopPass : Pass
{
    public override string Name { get => "ForLoopPass"; }

    private NodeEnumerationHelper? Walker { get; set; }

    public ForLoopPass(SharedPassContext ctx) : base(ctx)
    {
    }

    public override PassResult Run(List<Node> input)
    {
        Walker = new NodeEnumerationHelper(input);

        do
        {
            if (Walker.CC != ClassificationTypeNames.ControlKeyword)
                continue;

            if (Walker.CurrentText != "for")
                continue;


            // for (int i = 0; i < data.Count; i++)
            //               ^-------------- ----------- we start from this ";".
            //                                           then we read expression, (i < data.Count)
            //                               ^---------- then we reach second ";"
            //                                           and we reach expression again (i++)
            //          ^------------- (int i = 0) gets marked by variable assignment pass

            var indexOfConditionalExpression = Walker.Nodes.FindIndex(Walker.CurrentIndex,
                x => !x.IsChain && Walker.IsSpecificText(x, ";"));

            if (indexOfConditionalExpression > -1)
            {
                // sanity check
                if (indexOfConditionalExpression > -1)
                {
                    var diff = indexOfConditionalExpression - Walker.CurrentIndex;

                    // if the gap is bigger than 50 then it is probably not valid loop
                    // 50 is arbitrary number.
                    if (diff < 0 || diff > 50)
                        continue;
                }

                Walker.CurrentIndex = indexOfConditionalExpression + 1;
                var expressionWalker = new ExpressionWalker(Walker, Context);
                expressionWalker.ConsumeExpressionAhead(ExpressionWalkState.Chain, ExpressionWalkMode.Default);

                if (Walker.IsSpecificText(Walker.CurrentNode, ";") && Walker.MoveNext())
                {
                    expressionWalker.ConsumeExpressionAhead(ExpressionWalkState.Chain, ExpressionWalkMode.Default);
                }
            }
        } while (Walker.MoveNext());

        return new PassResult();
    }
}