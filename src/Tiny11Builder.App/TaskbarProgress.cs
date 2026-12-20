using System.Runtime.InteropServices;

namespace Tiny11Builder.App;

/// <summary>
/// Draws the build's progress on the window's taskbar button, so a minimized or covered window still shows where the
/// build is and which stage it is in. Nothing here is required for a build to work: when the shell interface is
/// unavailable the progress stays on the page, and a failure to draw it never stops the operation.
/// </summary>
internal sealed class TaskbarProgress : IDisposable
{
    private const string TaskbarListClassId = "56FDF344-FD6D-11D0-958A-006097C9A090";

    private readonly nint window;
    private readonly ITaskbarList3 list;
    private string? tooltip;
    private bool disposed;

    private TaskbarProgress(nint window, ITaskbarList3 list)
    {
        this.window = window;
        this.list = list;
    }

    /// <summary>Attaches to a window, or returns null when the shell taskbar cannot be reached.</summary>
    public static TaskbarProgress? Attach(Microsoft.UI.Xaml.Window owner)
    {
        try
        {
            var window = WinRT.Interop.WindowNative.GetWindowHandle(owner);
            if (window == 0) return null;
            var factory = Type.GetTypeFromCLSID(new Guid(TaskbarListClassId));
            if (factory is null || Activator.CreateInstance(factory) is not ITaskbarList3 list) return null;
            list.HrInit();
            return new(window, list);
        }
        catch (Exception error) when (error is COMException or InvalidCastException or NotSupportedException or
                                          TypeLoadException or MissingMethodException or UnauthorizedAccessException)
        {
            return null;
        }
    }

    public void Apply(double percent, TaskbarProgressState state, string text)
    {
        if (disposed) return;
        try
        {
            var (completed, total) = TaskbarProgressModel.Units(percent);
            if (state is not TaskbarProgressState.None) list.SetProgressValue(window, completed, total);
            list.SetProgressState(window, (TbpFlag)state);
            // The tooltip is set only when it changes: it is read by the shell on hover, and rewriting it on every
            // progress tick would be pointless work inside the message loop.
            if (text == tooltip) return;
            tooltip = text;
            list.SetThumbnailTooltip(window, text);
        }
        catch (Exception error) when (error is COMException or InvalidCastException or ArgumentException)
        {
            // The taskbar can disappear with Explorer. That is not a build failure, and the page keeps showing progress.
        }
    }

    public void Dispose()
    {
        if (disposed) return;
        disposed = true;
        try
        {
            list.SetProgressState(window, TbpFlag.NoProgress);
        }
        catch (Exception error) when (error is COMException or InvalidCastException)
        {
            // Nothing left to clean up on a taskbar that is already gone.
        }
        if (Marshal.IsComObject(list)) Marshal.FinalReleaseComObject(list);
    }

    private enum TbpFlag
    {
        NoProgress = 0,
        Indeterminate = 1,
        Normal = 2,
        Error = 3,
        Paused = 4
    }

    // The shell interface is one flat vtable: ITaskbarList, then ITaskbarList2, then ITaskbarList3. Every method of the
    // earlier versions has to be declared in order, even the ones never called, or the later ones land at the wrong
    // slot and the call silently does nothing useful.
    [ComImport]
    [Guid("EA1AFB91-9E28-4B86-90E9-9E9F8A5EEFAF")]
    [InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    private interface ITaskbarList3
    {
        void HrInit();
        void AddTab(nint hwnd);
        void DeleteTab(nint hwnd);
        void ActivateTab(nint hwnd);
        void SetActiveAlt(nint hwnd);
        void MarkFullscreenWindow(nint hwnd, [MarshalAs(UnmanagedType.Bool)] bool fullscreen);
        void SetProgressValue(nint hwnd, ulong completed, ulong total);
        void SetProgressState(nint hwnd, TbpFlag state);
        void RegisterTab(nint hwnd, nint tab);
        void UnregisterTab(nint hwnd);
        void SetTabOrder(nint hwnd, nint insertBefore);
        void SetTabActive(nint hwnd, nint tab, uint reserved);
        void ThumbBarAddButtons(nint hwnd, uint count, nint buttons);
        void ThumbBarUpdateButtons(nint hwnd, uint count, nint buttons);
        void ThumbBarSetImageList(nint hwnd, nint imageList);
        void SetOverlayIcon(nint hwnd, nint icon, [MarshalAs(UnmanagedType.LPWStr)] string description);
        void SetThumbnailTooltip(nint hwnd, [MarshalAs(UnmanagedType.LPWStr)] string tooltip);
        void SetThumbnailClip(nint hwnd, nint clip);
    }
}
