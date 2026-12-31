using CXFiles.Services;
using CXFiles.UI.Components;
using Xunit;

namespace CXFiles.Tests;

/// <summary>The tree follows the folder of the file list; only the user picking a folder in it goes there.</summary>
public class FolderTreeFollowsTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("cxfiles-tree").FullName;

    public void Dispose() => Directory.Delete(_root, recursive: true);

    [Theory]
    [InlineData("listed")]
    [InlineData(".hidden")] // not in the tree, so its parent gets selected
    public void FollowingAFolder_NeverNavigates(string name)
    {
        var folder = Directory.CreateDirectory(Path.Combine(_root, name)).FullName;
        var tree = new FolderTreePanel(new FileSystemService());
        tree.LoadRoots();
        var picked = new List<string>();
        tree.FolderSelected += picked.Add;

        tree.ExpandToPath(folder, expandTarget: true);

        Assert.Empty(picked);
        Assert.NotNull(tree.Control.SelectedNode);
    }
}
