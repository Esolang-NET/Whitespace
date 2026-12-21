namespace Esolang.Whitespace.Parser;

/// <summary>Predefined alphabets for Whitespace source text.</summary>
public enum WhitespaceSyntax
{
    /// <summary>The language itself: space, tab, and linefeed.</summary>
    Raw,

    /// <summary>Visible <c>S</c>/<c>T</c>/<c>L</c> notation.</summary>
    Stl,

    /// <summary>Visible symbols U+2423, U+21E5, and U+23CE.</summary>
    Symbols,
}

/// <summary>
/// The three tokens that stand for Space, Tab, and Linefeed in
/// Whitespace source text. An alphabet is only an encoding used at
/// the parse/format boundary; it is not part of a parsed program's
/// identity.
/// </summary>
public sealed class WhitespaceAlphabet : IEquatable<WhitespaceAlphabet>
{
    WhitespaceAlphabet(string space, string tab, string linefeed)
    {
        Space = space;
        Tab = tab;
        Linefeed = linefeed;
    }

    /// <summary>The language itself: <c>" "</c>, <c>"\t"</c>, <c>"\n"</c>.</summary>
    public static WhitespaceAlphabet Raw { get; } = new(" ", "\t", "\n");

    /// <summary>Visible notation: <c>"S"</c>, <c>"T"</c>, <c>"L"</c>.</summary>
    public static WhitespaceAlphabet Stl { get; } = new("S", "T", "L");

    /// <summary>Display symbols: U+2423, U+21E5, and U+23CE.</summary>
    public static WhitespaceAlphabet Symbols { get; } = new("\u2423", "\u21e5", "\u23ce");

    /// <summary>Token standing for Space.</summary>
    public string Space { get; }

    /// <summary>Token standing for Tab.</summary>
    public string Tab { get; }

    /// <summary>Token standing for Linefeed.</summary>
    public string Linefeed { get; }

    /// <summary>Creates a validated custom alphabet.</summary>
    /// <param name="space">Token standing for Space.</param>
    /// <param name="tab">Token standing for Tab.</param>
    /// <param name="linefeed">Token standing for Linefeed.</param>
    /// <returns>The alphabet.</returns>
    /// <exception cref="ArgumentNullException">A token is null.</exception>
    /// <exception cref="ArgumentException">
    /// A token is empty or two tokens are identical. Prefix relations
    /// are allowed and resolved by longest match while tokenizing.
    /// </exception>
    public static WhitespaceAlphabet Create(string space, string tab, string linefeed)
    {
        if (space is null) throw new ArgumentNullException(nameof(space));
        if (tab is null) throw new ArgumentNullException(nameof(tab));
        if (linefeed is null) throw new ArgumentNullException(nameof(linefeed));
        if (space.Length == 0) throw new ArgumentException("Alphabet tokens must not be empty.", nameof(space));
        if (tab.Length == 0) throw new ArgumentException("Alphabet tokens must not be empty.", nameof(tab));
        if (linefeed.Length == 0) throw new ArgumentException("Alphabet tokens must not be empty.", nameof(linefeed));
        if (space == tab || space == linefeed || tab == linefeed)
            throw new ArgumentException("Alphabet tokens must be pairwise distinct.");
        return new(space, tab, linefeed);
    }

    /// <summary>Returns a predefined alphabet.</summary>
    /// <param name="syntax">The predefined syntax.</param>
    /// <returns>The alphabet.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="syntax"/> is not defined.</exception>
    public static WhitespaceAlphabet FromSyntax(WhitespaceSyntax syntax) => syntax switch
    {
        WhitespaceSyntax.Raw => Raw,
        WhitespaceSyntax.Stl => Stl,
        WhitespaceSyntax.Symbols => Symbols,
        _ => throw new ArgumentOutOfRangeException(nameof(syntax), syntax, "Unknown Whitespace syntax."),
    };

    /// <summary>Returns the token for a significant Whitespace token.</summary>
    /// <param name="token">The token.</param>
    /// <returns>The alphabet token.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="token"/> is not defined.</exception>
    public string this[WhitespaceToken token] => token switch
    {
        WhitespaceToken.Space => Space,
        WhitespaceToken.Tab => Tab,
        WhitespaceToken.Linefeed => Linefeed,
        _ => throw new ArgumentOutOfRangeException(nameof(token), token, "Unknown Whitespace token."),
    };

    /// <inheritdoc/>
    public bool Equals(WhitespaceAlphabet? other)
        => other is not null && Space == other.Space && Tab == other.Tab && Linefeed == other.Linefeed;

    /// <inheritdoc/>
    public override bool Equals(object? obj) => Equals(obj as WhitespaceAlphabet);

    /// <inheritdoc/>
    public override int GetHashCode()
    {
        unchecked
        {
            var hash = Space.GetHashCode();
            hash = (hash * 397) ^ Tab.GetHashCode();
            return (hash * 397) ^ Linefeed.GetHashCode();
        }
    }

    /// <summary>Compares two alphabets for equality.</summary>
    public static bool operator ==(WhitespaceAlphabet? left, WhitespaceAlphabet? right)
        => left is null ? right is null : left.Equals(right);

    /// <summary>Compares two alphabets for inequality.</summary>
    public static bool operator !=(WhitespaceAlphabet? left, WhitespaceAlphabet? right) => !(left == right);

    /// <inheritdoc/>
    public override string ToString() => $"Space={Space}, Tab={Tab}, Linefeed={Linefeed}";
}
