using System.Text;
using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Letters;

namespace FleetManagement.Letters;

/// <summary>
/// The rendered subject and body of a letter.
/// </summary>
public sealed record RenderedLetter
{
    public required string Subject { get; init; }

    public required string Body { get; init; }
}

/// <summary>
/// Substitutes a driver's details into a template's plain text.
/// </summary>
/// <remarks>
/// The renderer is a pure function. It takes a template, a language, the names the letter
/// knows and the values for the ones it could fill, and it returns the rendered text. It reads
/// no clock, no database and no request context, so it takes no I/O and needs no fixture.
///
/// There is deliberately no interpreter here — no templating engine, no <c>string.Format</c>,
/// no Razor, no regular expression, no expression parser. There is therefore nothing for
/// stored text to escape into. <c>{{7*7}}</c> renders as the literal characters
/// <c>{{7*7}}</c> because the renderer has no arithmetic, not because a rule caught it.
/// </remarks>
public static class LetterRenderer
{
    private const string Open = "{{";
    private const string Close = "}}";

    /// <summary>
    /// Renders the template in the given language.
    /// </summary>
    /// <param name="template">The text to render.</param>
    /// <param name="language">
    /// The language of the letter. This is the driver's own language, never the caller's and
    /// never the request's.
    /// </param>
    /// <param name="knownPlaceholders">
    /// The names the letter's shape defines. A name in this set with no value renders as an
    /// empty string; a name outside it is left as written, so a typo stays visible.
    /// </param>
    /// <param name="values">The values, by name.</param>
    public static RenderedLetter Render(
        LetterTemplate template,
        PreferredLanguage language,
        IReadOnlySet<string> knownPlaceholders,
        IReadOnlyDictionary<string, string> values)
    {
        ArgumentNullException.ThrowIfNull(template);
        ArgumentNullException.ThrowIfNull(knownPlaceholders);
        ArgumentNullException.ThrowIfNull(values);

        var isBangla = language == PreferredLanguage.Bn;

        return new RenderedLetter
        {
            Subject = Substitute(isBangla ? template.SubjectBn : template.SubjectEn, knownPlaceholders, values),
            Body = Substitute(isBangla ? template.BodyBn : template.BodyEn, knownPlaceholders, values)
        };
    }

    /// <summary>
    /// Substitutes the placeholders in one piece of text.
    /// </summary>
    /// <remarks>
    /// The scan is single-pass: it advances past the placeholder it has just handled and
    /// continues from the character after it, so a value containing <c>{{</c> is written to the
    /// output and never looked at again.
    /// </remarks>
    private static string Substitute(
        string text,
        IReadOnlySet<string> knownPlaceholders,
        IReadOnlyDictionary<string, string> values)
    {
        if (string.IsNullOrEmpty(text))
        {
            return text;
        }

        var start = text.IndexOf(Open, StringComparison.Ordinal);

        if (start < 0)
        {
            return text;
        }

        var output = new StringBuilder(text.Length);

        var cursor = 0;

        while (start >= 0)
        {
            // The text before the placeholder is copied as it stands.
            output.Append(text, cursor, start - cursor);

            var nameStart = start + Open.Length;
            var nameEnd = text.IndexOf(Close, nameStart, StringComparison.Ordinal);

            if (nameEnd < 0)
            {
                // An unclosed placeholder is left as written. The renderer cannot know whether
                // the author meant to close it further down.
                output.Append(text, start, text.Length - start);
                return output.ToString();
            }

            var name = text[nameStart..nameEnd].Trim();

            if (!knownPlaceholders.Contains(name))
            {
                // An unknown name is left exactly as written. Dropping it would hide a typo;
                // throwing would lose the letter over one misspelt word.
                output.Append(text, start, (nameEnd + Close.Length) - start);
            }
            else if (values.TryGetValue(name, out var value))
            {
                output.Append(value);
            }
            else
            {
                // A known placeholder with no value renders as an empty string. "Dear ," is
                // ugly but readable; "Dear {{DriverName}}" sends the bug to the driver.
            }

            cursor = nameEnd + Close.Length;
            start = text.IndexOf(Open, cursor, StringComparison.Ordinal);
        }

        output.Append(text, cursor, text.Length - cursor);

        return output.ToString();
    }
}
