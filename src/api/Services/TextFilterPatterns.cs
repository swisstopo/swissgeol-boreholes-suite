namespace BDMS.Services;

/// <summary>
/// The patterns a typed text filter value is matched with in the database. The text filters, the
/// identifier filter, the identifier type counts and the suggestions all take their patterns from here,
/// so they agree on what matches.
/// </summary>
/// <remarks>
/// A word-boundary match finds the typed text in a value without cutting into a word at either end.
/// A word ends at the start or end of the value, at a character that is neither letter nor digit, and
/// at a change between letter and digit. <see cref="WordBoundary"/> is a PostgreSQL regular expression
/// to be matched case-insensitively. The LIKE patterns escape their wildcards with
/// <see cref="LikeEscapeCharacter"/>.
/// </remarks>
internal sealed class TextFilterPatterns
{
    /// <summary>
    /// The escape character of <see cref="ExactLike"/>, <see cref="PrefixLike"/> and <see cref="ContainsLike"/>.
    /// </summary>
    public const string LikeEscapeCharacter = "\\";

    // [:alpha:] and [:alnum:] hold only ASCII letters under a C character classification, so the
    // Latin-1 letters are listed explicitly, plus Œ, œ and Ÿ, which French uses and Latin-1 lacks:
    // umlauts and accented letters count as letters whatever the locale.
    private const string NonAsciiLetters = "À-ÖØ-öø-ÿŒœŸ";
    private const string Letter = $"[[:alpha:]{NonAsciiLetters}]";
    private const string Digit = "[[:digit:]]";
    private const string Separator = $"[^[:alnum:]{NonAsciiLetters}]";

    // The characters PostgreSQL's regular expressions treat as special; every other character is literal.
    private const string RegexMetacharacters = @"\^$.|?*+()[]{}";

    private TextFilterPatterns(string wordBoundary, string exactLike, string prefixLike, string containsLike, string? equalWithoutSeparators)
    {
        WordBoundary = wordBoundary;
        ExactLike = exactLike;
        PrefixLike = prefixLike;
        ContainsLike = containsLike;
        EqualWithoutSeparators = equalWithoutSeparators;
    }

    /// <summary>
    /// Gets the PostgreSQL regular expression of the word-boundary match, to be matched case-insensitively.
    /// </summary>
    public string WordBoundary { get; }

    /// <summary>
    /// Gets the LIKE pattern that matches the typed text as the whole value.
    /// </summary>
    public string ExactLike { get; }

    /// <summary>
    /// Gets the LIKE pattern that matches values starting with the typed text.
    /// </summary>
    public string PrefixLike { get; }

    /// <summary>
    /// Gets the LIKE pattern that matches values containing the typed text.
    /// </summary>
    public string ContainsLike { get; }

    /// <summary>
    /// Gets the PostgreSQL regular expression that matches a whole value equal to the typed text once the
    /// characters that are neither letter nor digit are removed from both, to be matched case-insensitively;
    /// <see langword="null"/> if the typed text holds no letter or digit.
    /// </summary>
    /// <remarks>
    /// A regular expression with optional separators between the letters and digits, because the
    /// database's regexp_replace removes only the first separator unless told otherwise.
    /// </remarks>
    public string? EqualWithoutSeparators { get; }

    /// <summary>
    /// Builds the patterns for <paramref name="typedText"/>, ignoring white space around it.
    /// </summary>
    /// <param name="typedText">The text typed into a text filter.</param>
    /// <exception cref="ArgumentException">If <paramref name="typedText"/> is empty or holds only white space.</exception>
    public static TextFilterPatterns From(string typedText)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(typedText);

        var text = typedText.Trim();
        var escapedForLike = EscapeForLike(text);
        return new TextFilterPatterns(
            BoundaryBefore(text[0]) + EscapeForRegex(text) + BoundaryAfter(text[^1]),
            escapedForLike,
            $"{escapedForLike}%",
            $"%{escapedForLike}%",
            EqualWithoutSeparatorsPattern(text));
    }

    // Letters and digits are never regular expression metacharacters, so they need no escaping.
    private static string? EqualWithoutSeparatorsPattern(string text)
    {
        var lettersAndDigits = text.Where(char.IsLetterOrDigit).ToList();
        if (lettersAndDigits.Count == 0) return null;

        return $"^{Separator}*" + string.Concat(lettersAndDigits.Select(c => $"{c}{Separator}*")) + "$";
    }

    private static string BoundaryBefore(char first) =>
        BoundaryClass(first) is { } characterClass ? $"(?<!{characterClass})" : string.Empty;

    private static string BoundaryAfter(char last) =>
        BoundaryClass(last) is { } characterClass ? $"(?!{characterClass})" : string.Empty;

    // A letter at the edge of the typed text must not continue into a letter, a digit not into a digit.
    // Any other character at the edge is a separator itself and needs no boundary.
    private static string? BoundaryClass(char edge)
    {
        if (char.IsLetter(edge)) return Letter;
        if (char.IsDigit(edge)) return Digit;
        return null;
    }

    private static string EscapeForRegex(string text) =>
        string.Concat(text.Select(c => RegexMetacharacters.Contains(c, StringComparison.Ordinal) ? $"\\{c}" : c.ToString()));

    private static string EscapeForLike(string text) => text
        .Replace("\\", "\\\\", StringComparison.Ordinal)
        .Replace("%", "\\%", StringComparison.Ordinal)
        .Replace("_", "\\_", StringComparison.Ordinal);
}
