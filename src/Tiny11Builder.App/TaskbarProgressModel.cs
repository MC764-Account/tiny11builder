namespace Tiny11Builder.App;

// This file intentionally has no WinUI types, so the same source runs under the unit tests.

/// <summary>Taskbar button progress states, numbered as the shell's own TBPFLAG values.</summary>
internal enum TaskbarProgressState
{
    None = 0,
    Indeterminate = 1,
    Normal = 2,
    Error = 3,
    Paused = 4
}

/// <summary>
/// Turns the build's overall percentage and state into what the taskbar button shows. The shell only accepts whole
/// units, so a percentage is scaled to a thousand steps: a stage that creeps forward must not round to a standstill.
/// </summary>
internal static class TaskbarProgressModel
{
    public static (ulong Completed, ulong Total) Units(double percent) =>
        ((ulong)Math.Round(Math.Clamp(percent, 0d, 100d) * 10d, MidpointRounding.AwayFromZero), 1000);

    /// <summary>
    /// A failure outranks everything, a requested cancel shows as paused, and a stage without a percentage shows as
    /// indeterminate. The order matters: a cancel during an indeterminate stage must not look like a healthy build.
    /// </summary>
    public static TaskbarProgressState StateFor(bool failed, bool cancelled, bool indeterminate) =>
        failed ? TaskbarProgressState.Error
        : cancelled ? TaskbarProgressState.Paused
        : indeterminate ? TaskbarProgressState.Indeterminate
        : TaskbarProgressState.Normal;

    /// <summary>
    /// The wizard before any build: the welcome page is the zero point and the steps after it share the rest evenly,
    /// so the button shows how far along the session is even when nothing is being built yet.
    /// </summary>
    public static double StepPercent(int step, int steps) =>
        steps <= 1 ? 0d : Math.Clamp(step, 0, steps - 1) * 100d / (steps - 1);

    /// <summary>The tooltip that keeps the stage name next to the progress when the window is minimized.</summary>
    public static string Describe(string stage, double percent) =>
        (string.IsNullOrWhiteSpace(stage) ? "" : stage + " — ") + $"{Math.Clamp(percent, 0d, 100d):0}%";
}
