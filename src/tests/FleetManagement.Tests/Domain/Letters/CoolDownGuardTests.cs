using FleetManagement.Letters;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Tests.Domain.Letters;

/// <summary>
/// The cool-down rule. ADR 0009: the window opens at the last **successful** send, and at
/// nothing else.
/// </summary>
/// <remarks>
/// The guard is pure — the last send and the current instant are passed in — so the window's
/// edges are testable at a fixed instant, with no database and no frozen clock.
/// </remarks>
public class CoolDownGuardTests
{
    private static readonly DateTime Now = new(2026, 12, 12, 6, 0, 0, DateTimeKind.Utc);

    [Fact]
    public void a_letter_that_was_never_sent_is_due()
    {
        var decision = CoolDownGuard.Check(30, lastSuccessfulSendUtc: null, Now);

        decision.MaySend.Should().BeTrue();
        decision.SuppressionReason.Should().BeNull();
        decision.LastSuccessfulSendUtc.Should().BeNull();
        decision.WindowClosesAtUtc.Should().BeNull();
    }

    [Fact]
    public void a_letter_sent_inside_the_window_is_suppressed()
    {
        var decision = CoolDownGuard.Check(30, Now.AddDays(-5), Now);

        decision.MaySend.Should().BeFalse();
        decision.SuppressionReason.Should().NotBeNullOrEmpty();
        decision.LastSuccessfulSendUtc.Should().Be(Now.AddDays(-5));
    }

    [Fact]
    public void the_window_closes_thirty_days_after_the_last_successful_send()
    {
        var decision = CoolDownGuard.Check(30, Now.AddDays(-5), Now);

        decision.WindowClosesAtUtc.Should().Be(Now.AddDays(25));
    }

    // The window's last instant is inside the window. A send one second short of the full
    // thirty days still has its window open.
    [Fact]
    public void the_last_instant_of_the_window_is_still_inside_it()
    {
        var decision = CoolDownGuard.Check(30, Now.AddDays(-30).AddSeconds(1), Now);

        decision.MaySend.Should().BeFalse();
        decision.WindowClosesAtUtc.Should().Be(Now.AddSeconds(1));
    }

    [Fact]
    public void a_letter_is_due_again_the_moment_the_window_closes()
    {
        var decision = CoolDownGuard.Check(30, Now.AddDays(-30), Now);

        decision.MaySend.Should().BeTrue();
        decision.SuppressionReason.Should().BeNull();
        decision.LastSuccessfulSendUtc.Should().Be(Now.AddDays(-30));
    }

    [Fact]
    public void a_letter_sent_long_ago_is_due()
    {
        var decision = CoolDownGuard.Check(30, Now.AddDays(-365), Now);

        decision.MaySend.Should().BeTrue();
    }

    // The cool-down is read from the rule, so a shorter window closes sooner.
    [Fact]
    public void a_shorter_cool_down_closes_sooner()
    {
        var decision = CoolDownGuard.Check(7, Now.AddDays(-5), Now);

        decision.MaySend.Should().BeFalse();
        decision.WindowClosesAtUtc.Should().Be(Now.AddDays(2));
    }

    // A cool-down of zero is a policy — send every time — not a broken feature.
    [Fact]
    public void a_zero_cool_down_sends_every_time()
    {
        var decision = CoolDownGuard.Check(0, Now.AddMinutes(-1), Now);

        decision.MaySend.Should().BeTrue();
    }

    // The reason is what HR reads when they ask why a driver was not warned, so it names the
    // date and the length of the window.
    [Fact]
    public void the_suppression_reason_names_the_send_date_and_the_window()
    {
        var decision = CoolDownGuard.Check(30, Now.AddDays(-5), Now);

        decision.SuppressionReason.Should().Contain(Now.AddDays(-5).ToString("yyyy-MM-dd"));
        decision.SuppressionReason.Should().Contain("30");
    }
}
