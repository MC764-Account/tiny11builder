using Tiny11Builder.Core;
using Xunit;

namespace Tiny11Builder.Core.Tests;

// The relay prompt and the engine both ask the mount list what is really there, so the reading of it is tested on its
// own: the DISM text, the job's own directory, and whether the image can be committed as this build's work.
public sealed class RelayConsoleTests
{
    private static readonly string Root = Path.Combine(Path.GetTempPath(), "tiny11", "job-1");
    private static readonly string Other = Path.Combine(Path.GetTempPath(), "tiny11", "job-2");
    private static readonly string Ours = Path.Combine(Root, "mount");
    private static readonly string Image = Path.Combine(Root, "working.wim");

    private static string MountList(string directory, string image, bool writable) =>
        $"Deployment Image Servicing and Management tool\r\nVersion: 10.0.26100.1\r\n\r\nMounted images:\r\n\r\n" +
        $"Mount Dir : {directory}\r\nImage File : {image}\r\nImage Index : 1\r\n" +
        $"Mounted Read/Write : {(writable ? "Yes" : "No")}\r\nStatus : Ok\r\n\r\nThe operation completed successfully.";

    [Fact]
    public void Our_own_writable_mount_is_the_one_the_relay_commits()
    {
        var mount = RelayConsole.Classify(MountList(Ours, Image, writable: true), Ours, Image);
        Assert.Equal(RelayMountKind.MountedWritable, mount.Kind);
        Assert.Equal(Ours, mount.MountDirectory);
    }

    [Fact]
    public void A_read_only_mount_of_our_image_is_not_ours_to_commit()
    {
        Assert.Equal(RelayMountKind.MountedReadOnly,
            RelayConsole.Classify(MountList(Ours, Image, writable: false), Ours, Image).Kind);
    }

    [Fact]
    public void A_foreign_image_in_our_directory_is_not_ours_to_commit()
    {
        var text = MountList(Ours, Path.Combine(Root, "other.wim"), writable: true);
        Assert.Equal(RelayMountKind.MountedOtherImage, RelayConsole.Classify(text, Ours, Image).Kind);
    }

    [Fact]
    public void A_mount_list_without_our_directory_means_the_image_was_taken_down()
    {
        var text = MountList(Path.Combine(Other, "mount"), Path.Combine(Other, "working.wim"), writable: true);
        Assert.Equal(RelayMountKind.Unmounted, RelayConsole.Classify(text, Ours, Image).Kind);
        Assert.Equal(RelayMountKind.Unmounted, RelayConsole.Classify("", Ours, Image).Kind);
    }

    [Fact]
    public void The_directory_is_compared_without_case_or_a_trailing_separator()
    {
        var text = MountList(Ours.ToUpperInvariant() + Path.DirectorySeparatorChar, Image, writable: true);
        Assert.Equal(RelayMountKind.MountedWritable, RelayConsole.Classify(text, Ours, Image).Kind);
    }

    [Fact]
    public void Every_listed_mount_is_read_not_only_the_first()
    {
        var text = MountList(Path.Combine(Other, "mount"), Path.Combine(Other, "working.wim"), writable: true) + "\r\n\r\n" +
            MountList(Ours, Image, writable: true);
        var mounts = RelayConsole.ParseMounts(text);
        Assert.Equal(2, mounts.Count);
        Assert.Equal(RelayMountKind.MountedWritable, RelayConsole.Classify(text, Ours, Image).Kind);
    }
}
