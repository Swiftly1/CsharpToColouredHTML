using CsharpToColouredHTML.Core.Miscs;
using CsharpToColouredHTML.Core.Nodes;
using Microsoft.CodeAnalysis.Classification;
using static System.Net.Mime.MediaTypeNames;

namespace CsharpToColouredHTML.Core.PassBasedApproach.PassInfra.Helpers;

internal class NameResolver
{
    private SharedPassContext Context;

    public NameResolver(SharedPassContext sharedPassContext)
    {
        Context = sharedPassContext;
    }

    public bool IsPopularEnum(string text)
    {
        return Context.Hints.ReallyPopularEnums.Any(x => string.Equals(x, text));
    }

    public bool IsPopularClass(string text)
    {
        return Context.Hints.ReallyPopularClasses.Any(x => string.Equals(x, text))
            ||
            Context.Hints.ReallyPopularClassSubstrings.Any(x => text.Contains(x));
    }

    public bool IsPopularStruct(string text)
    {
        return Context.Hints.ReallyPopularStructs.Any(x => string.Equals(x, text))
            ||
            Context.Hints.ReallyPopularStructsSubstrings.Any(x => text.Contains(x));
    }

    public static bool NameLikeInterface(string text)
    {
        return text.StartsWith('I') && text.Length > 1 && char.IsUpper(text[1]);
    }

    public static bool IsValidClassOrStructName(string text, bool ignoreCase = false)
    {
        if (string.IsNullOrWhiteSpace(text))
            return false;

        if (!char.IsLetter(text[0]) && text[0] != '_')
            return false;

        return text.Skip(1).All(x => char.IsLetter(x) || char.IsNumber(x) || x == '_');
    }

    public static readonly string[] CommonKeywordsBeforeTypeName =
    [
        "public", "private", "internal", "sealed", "protected", "readonly", "static", "override", "event", "required",
        "virtual", "unsafe", "partial", "delegate", "async"
    ];

    public static readonly List<string> AccessibilityModifiers = new List<string>
    {
        "public", "private", "protected", "internal", "protected internal", "private protected"
    };

    public static readonly string[] AssignmentOperators =
    [
        "=", "+=", "-=", "*=", "/=", "!=", "%=", "|=", "^=", "<<=", ">>=", "??=",
    ];

    public static readonly string[] Operators =
    [
        .. AssignmentOperators,
        "+", "-", "/", "*", "==", "!=", "&",
        "^", "|", "&&", "||", "??",
        ">>>", ">>>=", "<", ">", "is", "as", ">="
    ];

    public static bool SoundsLikeEventOrHandler(Node node)
    {
        var name = node.IsChain ? node.Nodes.Last().Text : node.Text;
        return name.StartsWith("On") || name.EndsWith("Event") || name.EndsWith("Handler") || name.EndsWith("Changed");
    }

    public string MapColourToClassificationType(string colour, string defaultClassification)
    {
        return colour switch
        {
            NodeColors.Numeric => ClassificationTypeNames.NumericLiteral,
            NodeColors.Method => ClassificationTypeNames.MethodName,
            NodeColors.Class => ClassificationTypeNames.ClassName,
            NodeColors.Keyword => ClassificationTypeNames.Keyword,
            NodeColors.String => ClassificationTypeNames.StringLiteral,
            NodeColors.Control => ClassificationTypeNames.ControlKeyword,
            NodeColors.Interface => ClassificationTypeNames.InterfaceName,
            NodeColors.Comment => ClassificationTypeNames.Comment,
            NodeColors.Preprocessor => ClassificationTypeNames.PreprocessorKeyword,
            NodeColors.PreprocessorText => ClassificationTypeNames.PreprocessorText,
            NodeColors.Struct => ClassificationTypeNames.StructName,
            NodeColors.Namespace => ClassificationTypeNames.NamespaceName,
            NodeColors.EnumMemberName => ClassificationTypeNames.EnumMemberName,
            NodeColors.EnumName => ClassificationTypeNames.EnumName,
            NodeColors.Identifier => ClassificationTypeNames.Identifier,
            NodeColors.Operator => ClassificationTypeNames.Operator,
            NodeColors.PropertyName => ClassificationTypeNames.PropertyName,
            NodeColors.FieldName => ClassificationTypeNames.FieldName,
            NodeColors.LabelName => ClassificationTypeNames.LabelName,
            NodeColors.OperatorOverloaded => ClassificationTypeNames.OperatorOverloaded,
            NodeColors.ConstantName => ClassificationTypeNames.ConstantName,
            NodeColors.ParameterName => ClassificationTypeNames.ParameterName,
            NodeColors.LocalName => ClassificationTypeNames.LocalName,
            NodeColors.ExtensionMethodName => ClassificationTypeNames.ExtensionMethodName,
            NodeColors.TypeParameterName => ClassificationTypeNames.TypeParameterName,
            NodeColors.RecordStructName => ClassificationTypeNames.RecordStructName,
            NodeColors.NumericLiteral => ClassificationTypeNames.NumericLiteral,
            NodeColors.Delegate => ClassificationTypeNames.DelegateName,
            NodeColors.EventName => ClassificationTypeNames.EventName,
            NodeColors.ExcludedCode => ClassificationTypeNames.ExcludedCode,
            _ => defaultClassification
        };
    }

    public string ResolveUnkownName(Node node, bool propertyIfLowerCaseVariable)
    {
        var result = ResolveVariable(node, propertyIfLowerCaseVariable);

        if (result.Success)
            return result.Colour;

        var checkResult = IsAlreadyClassifiedExpression(node);

        if (checkResult.Success)
            return checkResult.Color;

        return ResolveClassOrStructName(node);
    }

    public string ResolveClassOrStructName(Node node)
    {
        return TryResolveClassOrStructName(node).Color;
    }

    public (bool Success, string Color) IsPopular(Node node)
    {
        if (node.IsChain)
            return (false, string.Empty);

        var text = node.Text;

        if (IsPopularStruct(text))
            return (true, NodeColors.Struct);

        if (IsPopularClass(text))
            return (true, NodeColors.Class);

        if (IsPopularEnum(text) || text.EndsWith("Enum"))
            return (true, NodeColors.EnumName);

        return (false, string.Empty);
    }

    public (bool Success, string Color) TryResolveClassOrStructName(Node node)
    {
        var checkResult = IsAlreadyClassOrStruct(node);

        if (checkResult.Success)
            return checkResult;

        var text = node.Text;

        var isPopular = IsPopular(node);

        if (isPopular.Success)
            return (true, isPopular.Color);

        if (Context.FoundClasses.Contains(text))
            return (true, NodeColors.Class);

        if (Context.FoundStructs.Contains(text))
            return (true, NodeColors.Struct);

        if (NameLikeInterface(text))
            return (true, NodeColors.Interface);

        if (Context.Hints.BuiltInTypes.Contains(text))
            return (true, NodeColors.Keyword);

        return (false, NodeColors.Class);
    }

    private static (bool Success, string Value) IsAlreadyClassOrStruct(Node node)
    {
        if (node.ClassificationType == ClassificationTypeNames.StructName)
            return (Success: true, Value: NodeColors.Struct);

        if (node.ClassificationType == ClassificationTypeNames.ClassName)
            return (Success: true, Value: NodeColors.Class);

        if (node.ClassificationType == ClassificationTypeNames.InterfaceName)
            return (Success: true, Value: NodeColors.Interface);

        if (node.ClassificationType == ClassificationTypeNames.RecordStructName)
            return (Success: true, Value: NodeColors.RecordStructName);

        if (node.ClassificationType == ClassificationTypeNames.RecordClassName)
            return (Success: true, Value: NodeColors.RecordStructName);

        return (Success: false, Value: string.Empty);
    }

    public (bool Success, string Colour) ResolveVariable(Node node, bool propertyIfLowerCase = false)
    {
        var checkResult = IsAlreadyClassifiedExpression(node);

        if (checkResult.Success)
            return (true, checkResult.Color);

        var text = node.Text;

        if (text.StartsWith('_'))
            return (true, NodeColors.PropertyName);

        if (!text.FirstCharIsUpper())
            return (true, propertyIfLowerCase ? NodeColors.PropertyName : NodeColors.LocalName);

        return (false, NodeColors.PropertyName);
    }

    public (bool Success, string Color) IsAlreadyClassifiedExpression(Node node)
    {
        if (node.ClassificationType == ClassificationTypeNames.ParameterName)
            return (Success: true, Color: NodeColors.ParameterName);

        if (node.ClassificationType == ClassificationTypeNames.LocalName)
            return (Success: true, Color: NodeColors.LocalName);

        if (node.ClassificationType == ClassificationTypeNames.FieldName)
            return (Success: true, Color: NodeColors.FieldName);

        if (node.ClassificationType == ClassificationTypeNames.PropertyName)
            return (Success: true, Color: NodeColors.PropertyName);

        if (node.ClassificationType == ClassificationTypeNames.ConstantName)
            return (Success: true, Color: NodeColors.ConstantName);

        if (node.ClassificationType == ClassificationTypeNames.NumericLiteral)
            return (Success: true, Color: NodeColors.NumericLiteral);

        if (node.ClassificationType == ClassificationTypeNames.StringLiteral)
            return (Success: true, Color: NodeColors.String);

        if (Context.FoundLocalNames.Contains(node.Text))
            return (true, NodeColors.LocalName);

        if (Context.FoundProperties.Contains(node.Text))
            return (true, NodeColors.PropertyName);

        if (Context.FoundFields.Contains(node.Text))
            return (true, NodeColors.FieldName);

        return (Success: false, Color: string.Empty);
    }

    public (bool Success, string Colour) IsAlreadyFound(string text)
    {
        if (Context.FoundClasses.Contains(text))
        {
            return (true, NodeColors.Class);
        }

        if (Context.FoundStructs.Contains(text))
        {
            return (true, NodeColors.Struct);
        }

        if (Context.FoundInterfaces.Contains(text))
        {
            return (true, NodeColors.Interface);
        }

        return (false, string.Empty);
    }
}