using System.Runtime.Versioning;
using Xunit;

namespace Tiny11Builder.Core.Tests;

/// <summary>
/// Build 26300 refuses to uninstall packages that ship as part of Windows: DISM answers "Removal failed. Please contact
/// your software vendor." with error 15610 (0x80073CFA). One protected package must not abort the whole build, and the
/// Windows Security system app is removed with its files instead of a DISM call that can never succeed.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ProtectedAppRemovalTests
{
    private const int ProtectedExitCode = 15610;

    private const string ReportedOutput = "Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.10068\r\n\r\n" +
        "Image Version: 10.0.26300.9457\r\n\r\n\r\nError: 15610\r\n\r\nRemoval failed. Please contact your software vendor.\r\n\r\n" +
        @"The DISM log file can be found at F:\tiny11\tiny11-75d22b6e4f674dceadd99a0122521ad0\dism.log" + "\r\n";

    private static BuildEngine Engine(BuildFixture fixture, Func<IReadOnlyList<string>, ProcessResult?> replace) =>
        new(new CommandResultRunner(fixture.Runner, replace), new FakeMediaFactory(), fixture.Registry, fixture.Operations, new FakeHost());

    [Fact]
    public void The_protected_exit_code_is_the_reported_number()
    {
        Assert.Equal(15610, ProtectedExitCode);
        Assert.Equal(ProtectedExitCode, BuildEngine.ProtectedPackageExitCode);
        Assert.True(BuildEngine.IsProtectedPackageExitCode(15610));
        Assert.True(BuildEngine.IsProtectedPackageExitCode(unchecked((int)0x80073CFA)));
        Assert.False(BuildEngine.IsProtectedPackageExitCode(50));
    }

    [Fact]
    public async Task A_protected_app_is_left_in_the_image_instead_of_failing_the_build()
    {
        using var fixture = new BuildFixture(26300, "x64");
        var engine = Engine(fixture, args => args.Contains("/Remove-ProvisionedAppxPackage") ?
            new ProcessResult(ProtectedExitCode, ReportedOutput) : null);

        var result = await engine.BuildAsync(fixture.Recipe, null, CancellationToken.None);

        Assert.Contains(result.Warnings, warning =>
            warning.Contains("protected by Windows", StringComparison.OrdinalIgnoreCase) && warning.Contains("15610"));
        Assert.Equal("Completed", JobScenarios.StageStates(result.WorkDirectory)["Remove apps"]);
        Assert.Contains(fixture.Events, item => item.Contains("/Unmount-Image") && item.Contains("/Commit"));
    }

    [Fact]
    public async Task Windows_Security_is_removed_with_its_files_and_never_sent_to_DISM()
    {
        using var fixture = new BuildFixture(26300, "x64");
        const string listing = "DisplayName : Windows Security\r\nPackageName : Microsoft.SecHealthUI_1000.27777.1008.0_x64__8wekyb3d8bbwe\r\n";
        var engine = Engine(fixture, args => args.Contains("/Get-ProvisionedAppxPackages") ? new ProcessResult(0, listing) : null);
        var recipe = fixture.Recipe with { SelectedOptions = ["defender"] };

        var result = await engine.BuildAsync(recipe, null, CancellationToken.None);

        Assert.DoesNotContain(fixture.Events, item => item.Contains("/Remove-ProvisionedAppxPackage"));
        Assert.Contains(fixture.Events, item => item.Contains("/Unmount-Image") && item.Contains("/Commit"));
        Assert.DoesNotContain(result.Warnings, warning => warning.Contains("15610"));
    }
}
