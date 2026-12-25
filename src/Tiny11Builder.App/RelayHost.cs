using Tiny11Builder.Core;

namespace Tiny11Builder.App;

/// <summary>
/// The host the window gives the engine. Preflight checks are the real ones; the only addition is the relay prompt,
/// which has to live in the window because the mounted image has to stay open while the user works elsewhere.
/// </summary>
internal sealed class RelayHost(MainWindow window) : IBuildHost
{
    private readonly BuildHost inner = new();

    public void ValidateTools(BuildRecipe recipe) => inner.ValidateTools(recipe);

    public void ValidateImage(BuildRecipe recipe, WindowsImage image) => inner.ValidateImage(recipe, image);

    public void ValidateInventory(BuildRecipe recipe, WindowsImage image) => inner.ValidateInventory(recipe, image);

    public void ValidateResume(BuildRecipe recipe, WindowsImage image, long requiredWorkspaceBytes) =>
        inner.ValidateResume(recipe, image, requiredWorkspaceBytes);

    public Task<RelayDecision> RelayAsync(RelayRequest request, CancellationToken token) =>
        window.WaitForRelayAsync(request, token);
}
