using Microsoft.CodeAnalysis;
using System.Text;

namespace Esolang.Whitespace.Generator;

/// <summary>Provides utility functions.</summary>
public static class Utils
{
    static readonly SymbolDisplayFormat EscapedNameFormat =
        SymbolDisplayFormat.FullyQualifiedFormat.WithMiscellaneousOptions(
            SymbolDisplayMiscellaneousOptions.EscapeKeywordIdentifiers);

    /// <summary>
    /// Gets a type declaration string such as <c>"partial class C&lt;T&gt;"</c> for the
    /// generated partial part of a containing type. Accessibility, <c>static</c>,
    /// <c>abstract</c>, and <c>sealed</c> are omitted, so this is not a
    /// standalone declaration of the type even when <paramref name="isPartial"/> is
    /// <see langword="false"/>.
    /// </summary>
    public static string ToTypeDeclarationBeforeOpeningBrace(INamedTypeSymbol namedTypeSymbol, bool isPartial)
    {
        if (!namedTypeSymbol.IsType) { throw new NotSupportedException(); }

        // Accessibility, abstract, static, and sealed are deliberately not
        // copied (matching the Piet/Funge generators): a partial declaration
        // that omits them merges with the user's declaration, which carries
        // the real modifiers. The record/struct kind (record, readonly, ref)
        // is kept so the generated part declares the same kind of type.
        var result = new StringBuilder();
        if (namedTypeSymbol.IsReadOnly) { result.Append("readonly "); }
        if (namedTypeSymbol.IsRefLikeType) { result.Append("ref "); }
        if (isPartial) { result.Append("partial "); }

        // "record" without "class" for record classes (as in the Piet/Funge
        // generators): the "record class" syntax requires C# 10, while the
        // generated code only requires C# 9 (see WS0010), and the short form
        // merges with a "partial record class" declaration as well.
        var typeKind = namedTypeSymbol.TypeKind switch
        {
            TypeKind.Class when namedTypeSymbol.IsRecord => "record",
            TypeKind.Class => "class",
            TypeKind.Interface => "interface",
            TypeKind.Struct when namedTypeSymbol.IsRecord => "record struct",
            TypeKind.Struct => "struct",
            _ => throw new ArgumentException($"Unknown {nameof(namedTypeSymbol.TypeKind)}: {namedTypeSymbol.TypeKind}", nameof(namedTypeSymbol)),
        };
        result.Append(typeKind);
        result.Append(' ');
        result.Append(namedTypeSymbol.Name);

        // Arity, not IsGenericType: a non-generic type nested in a generic
        // type is "generic" (IsGenericType) but declares no type parameters
        // of its own, so it must not get an (empty) "<>" list. Variance
        // modifiers are part of an interface declaration and must agree
        // across partial parts (CS1067), so they are copied. Constraints
        // are not copied: unlike partial methods, a partial type carries
        // its constraints on one part only. Type parameter names go
        // through ToDisplayString so a keyword name (@event) keeps its @.
        if (namedTypeSymbol.Arity > 0)
        {
            result.Append('<');
            result.Append(string.Join(",", namedTypeSymbol.TypeParameters.Select(parameter =>
                (parameter.Variance switch { VarianceKind.Out => "out ", VarianceKind.In => "in ", _ => "" })
                + parameter.ToDisplayString(EscapedNameFormat))));
            result.Append('>');
        }

        return result.ToString();
    }

    /// <summary>Gets a string pair such as <c>("namespace N { partial class C {", "}}")</c>.</summary>
    public static (string CodeForOpeningDefinition, string CodeForClosingDefinition) GenerateOpeningClosingTypeDefinitionCode(IMethodSymbol methodSymbol)
    {
        var openingDefinitionCode = new StringBuilder();
        var closingBracketCount = 0;
        if (!methodSymbol.ContainingNamespace.IsGlobalNamespace)
        {
            openingDefinitionCode.Append($$"""namespace {{methodSymbol.ContainingNamespace}} {""");
            closingBracketCount++;
        }

        var typeDeclaretionChain = new List<INamedTypeSymbol>();
        for (var currentTypeSymbol = methodSymbol.ContainingType;
            currentTypeSymbol != null;
            currentTypeSymbol = currentTypeSymbol.ContainingType)
        {
            typeDeclaretionChain.Add(currentTypeSymbol);
        }

        foreach (var typeSymbol in typeDeclaretionChain.AsEnumerable().Reverse()) // enumerate from an outermost type to an innermost type
        {
            if (openingDefinitionCode.Length > 0)
            {
                openingDefinitionCode.Append(' ');
            }

            openingDefinitionCode.Append(ToTypeDeclarationBeforeOpeningBrace(typeSymbol, true));
            openingDefinitionCode.Append(" {");
            closingBracketCount++;
        }

        return (openingDefinitionCode.ToString(), new string('}', count: closingBracketCount));
    }
}
