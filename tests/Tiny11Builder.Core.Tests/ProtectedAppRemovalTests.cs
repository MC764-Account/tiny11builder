using System.Runtime.Versioning;
using Xunit;

namespace Tiny11Builder.Core.Tests;

/// <summary>
/// Build 26300 answers DISM /Remove-ProvisionedAppxPackage with "Error: 15610" (0x80073CFA) for packages that ship as
/// part of Windows, and the original Core script never used that path for Defender: it removes the Defender client
/// package with /Remove-Package and stops its services. One refusal must never abort the whole build.
/// </summary>
[SupportedOSPlatform("windows")]
public sealed class ProtectedAppRemovalTests
{
    private const int ProtectedExitCode = 15610;

    private const string ReportedOutput = "Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.10068\r\n\r\n" +
        "Image Version: 10.0.26300.9457\r\n\r\n\r\nError: 15610\r\n\r\nRemoval failed. Please contact your software vendor.\r\n\r\n" +
        @"The DISM log file can be found at F:\tiny11\tiny11-75d22b6e4f674dceadd99a0122521ad0\dism.log" + "\r\n";

    private const string DefenderPackageListing =
        "Package Identity : Windows-Defender-Client-Package~31bf3856ad364e35~amd64~~10.0.26100.1\r\nState : Installed\r\n";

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

    // tiny11Coremaker.ps1: "Removing Windows-Defender-Client-Package..." through /Remove-Package, never the app path.
    [Fact]
    public async Task Defender_is_removed_as_a_component_package_not_as_a_provisioned_app()
    {
        using var fixture = new BuildFixture(26300, "x64");
        var engine = Engine(fixture, args => args.Contains("/Get-Packages") ? new ProcessResult(0, DefenderPackageListing) : null);
        var recipe = fixture.Recipe with { SelectedOptions = ["defender"] };

        var result = await engine.BuildAsync(recipe, null, CancellationToken.None);

        Assert.Contains(fixture.Events, item => item.Contains("/Remove-Package") && item.Contains("Windows-Defender-Client-Package"));
        Assert.DoesNotContain(fixture.Events, item => item.Contains("/Remove-ProvisionedAppxPackage"));
        Assert.DoesNotContain(result.Warnings, warning => warning.Contains("15610"));
        Assert.Contains(fixture.Events, item => item.Contains("/Unmount-Image") && item.Contains("/Commit"));
    }

    [Fact]
    public async Task A_refused_package_removal_is_a_warning_not_a_failed_build()
    {
        using var fixture = new BuildFixture(26300, "x64");
        var engine = Engine(fixture, args => args.Contains("/Get-Packages") ? new ProcessResult(0, DefenderPackageListing) :
            args.Contains("/Remove-Package") ? new ProcessResult(50, "Access is denied.") : null);
        var recipe = fixture.Recipe with { SelectedOptions = ["defender"] };

        var result = await engine.BuildAsync(recipe, null, CancellationToken.None);

        Assert.Contains(result.Warnings, warning => warning.Contains("Windows-Defender-Client-Package") && warning.Contains("50"));
        Assert.Equal("Completed", JobScenarios.StageStates(result.WorkDirectory)["Remove packages"]);
    }
}
