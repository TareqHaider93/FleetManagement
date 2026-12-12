using FleetManagement.Domain.Letters;
using FluentAssertions;
using Xunit;

namespace FleetManagement.Tests.Domain.Letters;

/// <summary>
/// The two vocabularies the dry run introduces. The mode set and the dry-run status set.
/// </summary>
/// <remarks>
/// Both sets are closed, and both are tested as such. A closed set that grows by accident is a
/// set the API would have to spell, and a spelling that grows is a contract that grows.
/// </remarks>
public class RunModeTests
{
    // The mode set is closed: live and dry, and nothing else.
    [Fact]
    public void the_run_mode_set_is_closed()
    {
        Enum.GetValues<RunMode>().Should().BeEquivalentTo([RunMode.Live, RunMode.Dry]);
    }

    // The dry run's status set is closed: two values, and nothing else.
    [Fact]
    public void the_dry_run_status_set_is_closed()
    {
        Enum.GetValues<DryRunStatus>().Should().BeEquivalentTo([DryRunStatus.WouldSend, DryRunStatus.WouldSuppress]);
    }

    // The dry run's statuses are not letter statuses.
    [Fact]
    public void the_dry_run_status_is_not_a_letter_status()
    {
        // A dry run writes no letter row, so there is no letter whose status could be reported.
        // Reusing `sent` would be a lie in the field name.
        Enum.GetNames<DryRunStatus>()
            .Should().NotContain(Enum.GetNames<LetterStatus>());
    }

    // The modes are distinct, and the default is the live run.
    [Fact]
    public void the_live_run_is_the_default_mode()
    {
        default(RunMode).Should().Be(RunMode.Live);
        ((int)RunMode.Live).Should().Be(0);
        ((int)RunMode.Dry).Should().Be(1);
    }
}
