using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using System.Text;

namespace Esolang.Whitespace.Generator;

/// <summary>Provides utility functions.</summary>
public static class Utils
{
    /// <summary>
    /// Escapes an identifier for emission in generated code: a
    /// keyword or contextual keyword name (declared by the user with
    /// <c>@</c>, for example <c>@event</c>) keeps its <c>@</c>, since
    /// the symbol's <see cref="ISymbol.Name"/> drops it and the bare
    /// keyword would not parse as an identifier in the generated
    /// declaration.
    /// </summary>
    public static string EscapeIdentifier(string name)
        => SyntaxFacts.GetKeywordKind(name) != SyntaxKind.None
            || SyntaxFacts.GetContextualKeywordKind(name) != SyntaxKind.None
            ? "@" + name
            : name;

    /// <summary>
    /// Whether a name returned by the shared binder refers to the
    /// parameter whose raw symbol name is
    /// <paramref name="parameterName"/>. The binder returns the raw
    /// name in Abstractions 4.1.1 and the escaped form
    /// (<c>@event</c>) for keyword names from the next release, so
    /// both forms must match. The escaped form is accepted for any
    /// name, not only names this generator considers keywords:
    /// <c>token</c> and <c>@token</c> are the same identifier, and
    /// matching must not depend on the two sides agreeing on the
    /// keyword set.
    /// </summary>
    internal static bool MatchesBinderName(string parameterName, string? binderName)
        => binderName is not null
            && (parameterName == binderName
                || binderName == "@" + parameterName);

    /// <summary>
    /// Picks a prefix for generated local names so none of
    /// <paramref name="baseNames"/> collides with a user name in
    /// scope: parameters and method type parameters (a generated
    /// local sharing their name is CS0136/CS0412), and containing
    /// type members, type parameters, and type names (a generated
    /// local would shadow the member a binder expression refers to,
    /// for example a logger field named like a generated local).
    /// Returns the empty prefix when no base name is taken, so the
    /// usual generated names are unchanged.
    /// </summary>
    public static string LocalNamePrefix(
        IMethodSymbol methodSymbol,
        string collisionPrefix,
        IEnumerable<string> baseNames)
    {
        var taken = new HashSet<string>(StringComparer.Ordinal);
        foreach (var parameter in methodSymbol.Parameters)
            taken.Add(parameter.Name);
        foreach (var typeParameter in methodSymbol.TypeParameters)
            taken.Add(typeParameter.Name);
        for (var type = methodSymbol.ContainingType; type is not null; type = type.ContainingType)
        {
            taken.Add(type.Name);
            foreach (var typeParameter in type.TypeParameters)
                taken.Add(typeParameter.Name);
            for (var current = type; current is not null; current = current.BaseType)
            {
                foreach (var member in current.GetMembers())
                    taken.Add(member.Name);
            }
            foreach (var interfaceType in type.AllInterfaces)
            {
                foreach (var member in interfaceType.GetMembers())
                    taken.Add(member.Name);
            }
            // Primary constructor parameters are in scope in the
            // type body (a logger can be one), so they count as
            // taken even though they are not members.
            foreach (var reference in type.DeclaringSyntaxReferences)
            {
                if (reference.GetSyntax() is TypeDeclarationSyntax { ParameterList: { } parameterList })
                {
                    foreach (var parameter in parameterList.Parameters)
                        taken.Add(parameter.Identifier.ValueText);
                }
            }
        }

        var names = baseNames.ToArray();
        var prefix = string.Empty;
        while (names.Any(name => taken.Contains(prefix + name)))
            prefix = prefix.Length == 0 ? collisionPrefix : prefix + "_";
        return prefix;
    }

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
        result.Append(EscapeIdentifier(namedTypeSymbol.Name));

        // Arity, not IsGenericType: a non-generic type nested in a generic
        // type is "generic" (IsGenericType) but declares no type parameters
        // of its own, so it must not get an (empty) "<>" list. Variance
        // modifiers are part of an interface declaration and must agree
        // across partial parts (CS1067), so they are copied. Constraints
        // are not copied: unlike partial methods, a partial type carries
        // its constraints on one part only. Type parameter names go
        // through EscapeIdentifier so a keyword name (@event) keeps its @.
        if (namedTypeSymbol.Arity > 0)
        {
            result.Append('<');
            result.Append(string.Join(",", namedTypeSymbol.TypeParameters.Select(parameter =>
                (parameter.Variance switch { VarianceKind.Out => "out ", VarianceKind.In => "in ", _ => "" })
                + EscapeIdentifier(parameter.Name))));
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
