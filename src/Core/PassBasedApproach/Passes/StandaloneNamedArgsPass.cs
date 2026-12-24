using CsharpToColouredHTML.Core.Miscs;
using CsharpToColouredHTML.Core.Nodes;
using Microsoft.CodeAnalysis.Classification;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra;
using CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Enumeration;

namespace CsharpToColouredHTML.Core.PassBasedApproach.Passes.StandaloneNamedArgs;

internal class StandaloneNamedArgsPass(SharedPassContext ctx) : Pass(ctx)
{
    public override string Name { get => "StandaloneNamedArgs"; }

    private NodeEnumerationHelper? Walker { get; set; }

    public override PassResult Run(List<Node> input)
    {
        Walker = new NodeEnumerationHelper(input);

        var isMethod = false;
        do
        {

        } while (Walker.MoveNext());

        return new PassResult();
    }
}