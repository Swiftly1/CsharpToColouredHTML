using CsharpToColouredHTML.Core.Miscs;
using CsharpToColouredHTML.Core.Nodes;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Enumeration;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Helpers;

namespace CsharpToColouredHTML.Core.PassBasedApproach.Passes.VariableAssignment;

internal class VariableAssignmentPass(SharedPassContext ctx) : Pass(ctx)
{
    public override string Name { get => "VariableAssignment"; }

    private NodeEnumerationHelper? Walker { get; set; }

    public override PassResult Run(List<Node> input)
    {
        Walker = new NodeEnumerationHelper(input);

        int? anchorIndex = null;
        do
        {
            if (Walker.CurrentText.EqualsAnyOf("{", ";"))
                anchorIndex = Walker.CurrentIndex;

            if (!NameResolver.AssignmentOperators.Contains(Walker.CurrentText))
                continue;

            var assignmentIndex = Walker.CurrentIndex;
            if (!Walker.MoveNext())
                continue;

            Logger.Info("");
            Logger.Info("VariableAssignment Attempt:");

            // Test test = new Test();
            // Perform marking if this ISNT "new" instance, because "new" instances should
            // be already marked in NewInstancesPass

            var expressionWalker = new ExpressionWalker(Walker, Context);
            expressionWalker.ConsumeExpressionAhead(ExpressionWalkState.Chain, ExpressionWalkMode.Default, tabsDepth: 2);

            var afterIndex = Walker.CurrentIndex;
            // int a = 5>>;<< anchor index
            // int test >>=<< assignment index
            // if the gap is >= 2, then there's type before variable's name 
            var anchorIndexReCalc = (anchorIndex.HasValue ? anchorIndex + 1 : 0);
            var diff = assignmentIndex - anchorIndexReCalc;
            if (diff >= 2)
            {
                Walker.CurrentIndex = anchorIndex is null ? 0 : anchorIndex.Value + 1;

                if (Walker.CurrentNode.IsChain)
                {
                    var typeEnumeration = new NodeEnumerationHelper(Walker.CurrentNode.Nodes);
                    var typeWalker = new TypeWalker(typeEnumeration, Context);
                    typeWalker.ConsumeTypeAhead(TypeWalkState.TypeName, TypeWalkMode.Default, tabsDepth: 2);
                }
                else
                {
                    var typeWalker = new TypeWalker(Walker, Context);
                    typeWalker.ConsumeTypeAhead(TypeWalkState.TypeName, TypeWalkMode.Default, tabsDepth: 2);
                }
            }
            else if (diff == 1 && assignmentIndex > 0)
            {
                Walker.CurrentIndex = assignmentIndex - 1;
                if (Walker.CurrentNode.IsChain)
                {
                    var leftSideExpressionWalker = new ExpressionWalker(Walker, Context);
                    leftSideExpressionWalker.ConsumeExpressionAhead(ExpressionWalkState.Chain, ExpressionWalkMode.Default, tabsDepth: 2);
                }
                else
                {
                    var resolve = Context.NameResolver.ResolveVariable(Walker.CurrentNode);
                    Context.MarkNodeAs(Walker.CurrentNode, resolve.Colour);
                }
            }

            Walker.CurrentIndex = afterIndex;

            // Step back, so ";" anchors are updated correctly on next iteration
            if (!Walker.CurrentNode.IsChain && Walker.CurrentText == ";" && Walker.CurrentIndex > 0)
                Walker.CurrentIndex--;

        } while (Walker.MoveNext());

        return new PassResult();
    }
}