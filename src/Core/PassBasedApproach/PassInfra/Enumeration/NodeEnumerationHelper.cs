using CsharpToColouredHTML.Core.Nodes;

namespace CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Enumeration;

internal class NodeEnumerationHelper : EnumerationHelper<Node>
{
    public NodeEnumerationHelper(List<Node> nodes) : base(nodes)
    {

    }

    public bool IsSpecificText(Node node, string text) => !node.IsChain && node.Text == text;

    public bool IsSpecificText(string text) => !CurrentNode.IsChain && CurrentNode.Text == text;

    public bool IsChain => Nodes[CurrentIndex].IsChain;

    public string CurrentText => Nodes[CurrentIndex].IsChain ? "Chain" : Nodes[CurrentIndex].Text;

    // Current Classification - "CC" in short because it is used very often.
    public string CC => Nodes[CurrentIndex].IsChain ? "Chain" : Nodes[CurrentIndex].ClassificationType;

#if DEBUG
    public override string ToString()
    {
        return string.Join(" | ", Nodes.Select(x => x.ToString()));
    }
#endif
}
