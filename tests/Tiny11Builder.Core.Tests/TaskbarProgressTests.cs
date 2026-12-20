using Tiny11Builder.App;
using Xunit;

namespace Tiny11Builder.Core.Tests;

public sealed class TaskbarProgressTests
{
    private const int StepCount = 6;

    [Theory]
    [InlineData(0, 0ul)]
    [InlineData(1, 10ul)]
    [InlineData(42.4, 424ul)]
    [InlineData(42.5, 425ul)]
    [InlineData(100, 1000ul)]
    public void A_percentage_becomes_a_thousand_step_position(double percent, ulong completed)
    {
        var (units, total) = TaskbarProgressModel.Units(percent);

        Assert.Equal(completed, units);
        Assert.Equal(1000ul, total);
    }

    [Theory]
    [InlineData(-20, 0ul)]
    [InlineData(140, 1000ul)]
    public void Positions_outside_the_bar_are_clamped_instead_of_overflowing(double percent, ulong completed) =>
        Assert.Equal(completed, TaskbarProgressModel.Units(percent).Completed);

    [Fact]
    public void A_finished_stage_that_is_still_running_does_not_round_to_a_standstill()
    {
        // 0.04% is what a long stage looks like between two ticks; it must still move the bar.
        Assert.Equal(0ul, TaskbarProgressModel.Units(0).Completed);
        Assert.Equal(1ul, TaskbarProgressModel.Units(0.05).Completed);
    }

    [Fact]
    public void Failure_outranks_a_cancel_which_outranks_an_indeterminate_stage()
    {
        Assert.Equal(TaskbarProgressState.Error, TaskbarProgressModel.StateFor(true, true, true));
        Assert.Equal(TaskbarProgressState.Paused, TaskbarProgressModel.StateFor(false, true, true));
        Assert.Equal(TaskbarProgressState.Indeterminate, TaskbarProgressModel.StateFor(false, false, true));
        Assert.Equal(TaskbarProgressState.Normal, TaskbarProgressModel.StateFor(false, false, false));
    }


    [Theory]
    [InlineData(0, 0d)]
    [InlineData(1, 20d)]
    [InlineData(3, 60d)]
    [InlineData(5, 100d)]
    public void Each_wizard_step_fills_a_fifth_of_the_button(int step, double percent) =>
        Assert.Equal(percent, TaskbarProgressModel.StepPercent(step, StepCount), 3);

    [Fact]
    public void The_step_share_is_clamped_and_a_single_step_cannot_divide_by_zero()
    {
        Assert.Equal(100d, TaskbarProgressModel.StepPercent(9, StepCount), 3);
        Assert.Equal(0d, TaskbarProgressModel.StepPercent(-2, StepCount), 3);
        Assert.Equal(0d, TaskbarProgressModel.StepPercent(1, 1), 3);
    }

    [Fact]
    public void The_tooltip_keeps_the_stage_name_next_to_the_number()
    {
        Assert.Equal("Cleanup — 42%", TaskbarProgressModel.Describe("Cleanup", 42.4));
        Assert.Equal("42%", TaskbarProgressModel.Describe("", 42.4));
        Assert.Equal("Cleanup — 100%", TaskbarProgressModel.Describe("Cleanup", 180));
    }
}
