using CsharpToColouredHTML.Core.Miscs;
using CsharpToColouredHTML.Core.Nodes;
using Microsoft.CodeAnalysis.Classification;

namespace CsharpToColouredHTML.Core.PassBasedApproach.PassInfra
{
    internal class NodeChaining
    {
        public static List<Node> ChainNodes(List<Node> nodes, Hints hints)
        {
            var namesAndDots = ChainNamesAndDots(nodes, hints);
            var output = ChainGenerics(namesAndDots);

            return output;
        }

        private static List<Node> ChainGenerics(List<Node> namesAndDots)
        {
            var genericsCounter = 0;

            var output = new List<Node>();
            var chain = new List<Node>();

            for (int i = 0; i < namesAndDots.Count; i++)
            {
                var current = namesAndDots[i];

                var isChain = false;

                if (!current.IsChain && current.ClassificationType == ClassificationTypeNames.Punctuation)
                {
                    if (current.Text == "<")
                    {
                        genericsCounter++;
                    }
                    else if (current.Text == ">")
                    {
                        genericsCounter--;

                        if (genericsCounter <= 0)
                            genericsCounter = 0;

                        isChain = true;
                    }
                    else if (current.Text == ";")
                    {
                        genericsCounter = 0;
                    }
                }

                isChain |= genericsCounter > 0;

                if (isChain)
                {
                    chain.Add(current);
                }
                else
                {
                    if (chain.Count >= 1)
                    {
                        output.Add(new Node(chain));
                        chain.Clear();
                    }

                    output.Add(current);
                }
            }

            if (chain.Any())
                output.Add(new Node(chain));

            return output;
        }

        private static List<Node> ChainNamesAndDots(List<Node> nodes, Hints hints)
        {
            var validIdentifiers = new string[]
            {
                ClassificationTypeNames.NamespaceName,
                ClassificationTypeNames.LocalName,
                ClassificationTypeNames.FieldName,
                ClassificationTypeNames.PropertyName,
                ClassificationTypeNames.Identifier,
                ClassificationTypeNames.ConstantName,
                ClassificationTypeNames.ParameterName,
                ClassificationTypeNames.MethodName,
                ClassificationTypeNames.NamespaceName,
                ClassificationTypeNames.ClassName,
                ClassificationTypeNames.StructName,
                ClassificationTypeNames.RecordClassName,
                ClassificationTypeNames.RecordStructName,
                ClassificationTypeNames.InterfaceName,
                ClassificationTypeNames.TypeParameterName,
                ClassificationTypeNames.StringLiteral,
                ClassificationTypeNames.EnumName,
            };

            var output = new List<Node>();
            var chain = new List<Node>();

            var state = 0;
            for (int i = 0; i < nodes.Count; i++)
            {
                var current = nodes[i];

                var isChain = false;

                if (state == 0)
                {
                    isChain = current.ClassificationType.EqualsAnyOf(validIdentifiers);

                    isChain |= current.ClassificationType == ClassificationTypeNames.Keyword && current.Text == "this";

                    isChain |= current.ClassificationType == ClassificationTypeNames.Keyword && current.Text == "base";

                    isChain |= current.Text.EqualsAnyOf(hints.BuiltInTypes.ToArray());

                    if (isChain)
                        state = 1;
                }
                else
                {
                    isChain = current.Text == ".";
                    state = 0;
                }

                if (isChain)
                {
                    chain.Add(current);
                }
                else
                {
                    if (chain.Count >= 1)
                    {
                        output.Add(new Node(chain));
                        chain.Clear();
                    }

                    output.Add(current);
                }
            }

            if (chain.Any())
                output.Add(new Node(chain));

            return output;
        }

        internal static List<Node> GetAllSubNodes(Node n)
        {
            var list = new List<Node>();
            var queue = new Queue<Node>();
            queue.Enqueue(n);

            while (queue.Count > 0)
            {
                var current = queue.Dequeue();

                if (current.IsChain)
                {
                    foreach (var item in current.Nodes)
                        list.AddRange(GetAllSubNodes(item));
                }
                else
                {
                    list.Add(current);
                }
            }

            return list;
        }

        internal static List<Node> FlattenNodes(List<Node> chained)
        {
            var output = new List<Node>();

            foreach (var item in chained)
                output.AddRange(GetAllSubNodes(item));

            return output;
        }
    }
}
