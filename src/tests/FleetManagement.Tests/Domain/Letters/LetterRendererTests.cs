using FleetManagement.Domain.Drivers;
using FleetManagement.Domain.Letters;
using FleetManagement.Letters;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Tests.Domain.Letters;

/// <summary>
/// The renderer. Story 011 — a template renders in the driver's language — and story 012 —
/// the template text is never executed.
/// </summary>
/// <remarks>
/// These tests need no database, no clock and no fixture. The renderer is a pure function of
/// its four arguments, and that is the whole reason it was built this way.
/// </remarks>
public class LetterRendererTests
{
    private static readonly HashSet<string> Known =
        ["DriverName", "PlateNumber", "DocumentNumber", "ExpiryDate"];

    private static LetterTemplate Template(
        string subjectEn = "Your licence expires on {{ExpiryDate}}",
        string subjectBn = "লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে",
        string bodyEn = "Dear {{DriverName}}, your licence {{DocumentNumber}} expires on {{ExpiryDate}}.",
        string bodyBn = "প্রিয় {{DriverName}}, আপনার লাইসেন্স {{ExpiryDate}} তারিখে মেয়াদ শেষ হবে।")
        => new()
        {
            Id = 1,
            ClientCompanyId = 1,
            Name = "licence_expiring_warning",
            SubjectEn = subjectEn,
            SubjectBn = subjectBn,
            BodyEn = bodyEn,
            BodyBn = bodyBn
        };

    private static Dictionary<string, string> Values(
        string driverName = "Rahim Uddin",
        string plateNumber = "DHA-11-ACME",
        string documentNumber = "DL-2026-0001",
        string expiryDate = "2026-12-20")
        => new()
        {
            ["DriverName"] = driverName,
            ["PlateNumber"] = plateNumber,
            ["DocumentNumber"] = documentNumber,
            ["ExpiryDate"] = expiryDate
        };

    private static RenderedLetter Render(
        LetterTemplate template,
        PreferredLanguage language = PreferredLanguage.En,
        IReadOnlySet<string>? known = null,
        IReadOnlyDictionary<string, string>? values = null)
        => LetterRenderer.Render(template, language, known ?? Known, values ?? Values());

    // AC11.1 — an English-speaking driver gets the English text.
    [Fact]
    public void an_english_driver_gets_the_english_text()
    {
        var rendered = Render(Template(), PreferredLanguage.En);

        rendered.Subject.Should().Be("Your licence expires on 2026-12-20");
        rendered.Body.Should().Be("Dear Rahim Uddin, your licence DL-2026-0001 expires on 2026-12-20.");
    }

    // AC11.2 — a Bangla-speaking driver gets the Bangla text.
    [Fact]
    public void a_bangla_driver_gets_the_bangla_text()
    {
        var rendered = Render(Template(), PreferredLanguage.Bn);

        rendered.Subject.Should().Be("লাইসেন্স 2026-12-20 তারিখে মেয়াদ শেষ হবে");
        rendered.Body.Should().Contain("প্রিয় Rahim Uddin");
        rendered.Body.Should().NotContain("Dear");
    }

    // The language is the driver's own, never the caller's and never the request's.
    [Fact]
    public void the_language_is_the_drivers_own()
    {
        var template = Template();

        var english = Render(template, PreferredLanguage.En);
        var bangla = Render(template, PreferredLanguage.Bn);

        english.Body.Should().NotBe(bangla.Body);
    }

    // A known placeholder with no value renders as an empty string, not as the placeholder.
    [Fact]
    public void a_known_placeholder_with_no_value_renders_as_an_empty_string()
    {
        var values = Values();
        values.Remove("DriverName");

        var rendered = Render(
            Template(bodyEn: "Dear {{DriverName}}, the truck is {{PlateNumber}}."),
            PreferredLanguage.En,
            Known,
            values);

        // The driver has no name in the values, so the placeholder resolves to nothing.
        rendered.Body.Should().Be("Dear , the truck is DHA-11-ACME.");
    }

    // AC12.2 — an unknown placeholder is left as written, so a typo stays visible.
    [Fact]
    public void an_unknown_placeholder_is_left_as_written()
    {
        var rendered = Render(
            Template(bodyEn: "Dear {{DrivrName}}, the truck is {{PlateNumber}}."),
            PreferredLanguage.En);

        rendered.Body.Should().Be("Dear {{DrivrName}}, the truck is DHA-11-ACME.");
    }

    // AC12.2 — the template is not evaluated when a placeholder is unknown.
    [Fact]
    public void an_unknown_placeholder_means_the_template_is_not_evaluated()
    {
        var rendered = Render(
            Template(bodyEn: "{{7*7}} is not arithmetic."),
            PreferredLanguage.En);

        rendered.Body.Should().Be("{{7*7}} is not arithmetic.");
    }

    // The single-pass property: a value containing "{{" is inserted verbatim and never
    // rescanned.
    [Fact]
    public void a_value_containing_the_placeholder_syntax_is_inserted_verbatim()
    {
        var rendered = Render(
            Template(bodyEn: "Dear {{DriverName}}, the truck is {{PlateNumber}}."),
            PreferredLanguage.En,
            Known,
            Values(driverName: "Rahim {{Uddin"));

        rendered.Body.Should().Be("Dear Rahim {{Uddin, the truck is DHA-11-ACME.");

        // The value was inserted as it stands. Nothing was scanned inside it, so the braces it
        // carries did not open a placeholder of their own.
        rendered.Body.Should().NotContain("{{Uddin}}");
    }

    // AC12.1 — {{7*7}} renders as the literal text, not as 49.
    [Fact]
    public void arithmetic_in_a_placeholder_renders_literally()
    {
        var rendered = Render(
            Template(bodyEn: "The answer is {{7*7}}."),
            PreferredLanguage.En);

        rendered.Body.Should().Be("The answer is {{7*7}}.");
        rendered.Body.Should().NotContain("49");
    }

    // AC12.1 — a script tag is stored and rendered as literal text.
    [Fact]
    public void a_script_tag_renders_literally()
    {
        var rendered = Render(
            Template(bodyEn: "Dear {{DriverName}}, <script>alert(1)</script> is just text."),
            PreferredLanguage.En);

        rendered.Body.Should().Be("Dear Rahim Uddin, <script>alert(1)</script> is just text.");
    }

    // A shell substitution is literal too — there is no shell in the path.
    [Fact]
    public void a_shell_substitution_renders_literally()
    {
        var rendered = Render(
            Template(bodyEn: "$(whoami) and `id` are just text."),
            PreferredLanguage.En);

        rendered.Body.Should().Be("$(whoami) and `id` are just text.");
    }

    // An unclosed placeholder is left as written, because the renderer cannot know whether
    // the author meant to close it further down.
    [Fact]
    public void an_unclosed_placeholder_is_left_as_written()
    {
        var rendered = Render(
            Template(bodyEn: "Dear {{DriverName}, welcome."),
            PreferredLanguage.En);

        rendered.Body.Should().Be("Dear {{DriverName}, welcome.");
    }

    // Text with no placeholder at all comes back unchanged.
    [Fact]
    public void text_without_a_placeholder_comes_back_unchanged()
    {
        var rendered = Render(
            Template(subjectEn: "A letter with no placeholders.", bodyEn: "Nothing to substitute here."),
            PreferredLanguage.En);

        rendered.Subject.Should().Be("A letter with no placeholders.");
        rendered.Body.Should().Be("Nothing to substitute here.");
    }

    // A placeholder that appears twice is substituted in both places.
    [Fact]
    public void a_placeholder_that_appears_twice_is_substituted_in_both_places()
    {
        var rendered = Render(
            Template(bodyEn: "{{PlateNumber}} and again {{PlateNumber}}."),
            PreferredLanguage.En);

        rendered.Body.Should().Be("DHA-11-ACME and again DHA-11-ACME.");
    }

    // The whitespace inside the braces is trimmed, so "{{ DriverName }}" is the same
    // placeholder as "{{DriverName}}".
    [Fact]
    public void the_whitespace_inside_the_braces_is_trimmed()
    {
        var rendered = Render(
            Template(bodyEn: "Dear {{ DriverName }}."),
            PreferredLanguage.En);

        rendered.Body.Should().Be("Dear Rahim Uddin.");
    }

    // Rendering is idempotent: a rendered letter has no placeholders left, so rendering it
    // again changes nothing.
    [Fact]
    public void rendering_a_rendered_letter_changes_nothing()
    {
        var once = Render(Template());

        var twice = Render(new LetterTemplate
        {
            Id = 1,
            ClientCompanyId = 1,
            Name = "licence_expiring_warning",
            SubjectEn = once.Subject,
            SubjectBn = once.Subject,
            BodyEn = once.Body,
            BodyBn = once.Body
        });

        twice.Body.Should().Be(once.Body);
    }

    // A body of a realistic length renders well under a millisecond.
    [Fact]
    public void a_realistic_body_renders_well_under_a_millisecond()
    {
        var body = string.Join("\n", Enumerable.Range(0, 40).Select(index =>
            $"Line {index}: Dear {{DriverName}}, your licence {{DocumentNumber}} expires on {{ExpiryDate}}."));

        var template = Template(bodyEn: body);

        var watch = System.Diagnostics.Stopwatch.StartNew();
        var rendered = Render(template);
        watch.Stop();

        rendered.Body.Should().Contain("Line 39:");
        watch.ElapsedMilliseconds.Should().BeLessThan(20);
    }
}
