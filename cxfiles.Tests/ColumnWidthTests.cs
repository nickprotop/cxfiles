using CXFiles.Models;
using CXFiles.UI.Components;
using SharpConsoleUI;
using SharpConsoleUI.Builders;
using SharpConsoleUI.Configuration;
using SharpConsoleUI.Drivers;
using SharpConsoleUI.Layout;
using SharpConsoleUI.Surfaces;

namespace CXFiles.Tests;

/// <summary>The names stay readable when a wide preview leaves little room for the list.</summary>
public class ColumnWidthTests
{
    private const string Name = "a-name-of-20-chars.x";

    [Theory]
    [InlineData(56)]
    [InlineData(45)]
    [InlineData(30)]
    [InlineData(120)]
    public async Task A_name_is_not_squeezed_to_a_few_letters(int width)
    {
        var folder = Directory.CreateTempSubdirectory("cxfiles-test-").FullName;
        try
        {
            File.WriteAllText(Path.Combine(folder, Name), "x");
            var system = new ConsoleWindowSystem(new HeadlessConsoleDriver(width, 20),
                options: new ConsoleWindowSystemOptions(ShowTopPanel: false, ShowBottomPanel: false));
            var list = new FileListPanel(new CXFiles.Services.FileSystemService());
            new WindowBuilder(system).Borderless().Maximized().AddControl(list.Control).BuildAndShow();
            list.Navigate(folder);
            using var running = system.RunInBackground();

            // The last letters may fade out, so the beginning is what counts.
            string screen = "";
            for (int i = 0; i < 60 && !screen.Contains(Name[..14]); i++)
            {
                await Task.Delay(50);
                screen = system.ComposedSurface().ToText();
            }
            Assert.True(screen.Contains(Name[..14]), screen);
        }
        finally
        {
            Directory.Delete(folder, recursive: true);
        }
    }

    [Fact]
    public void Every_list_keeps_its_names_and_places_readable()
    {
        Assert.All(new[] { 0 }, col => Assert.Equal(20, new FileDataSource().GetColumnMinWidth(col)));
        Assert.All(new[] { 0, 1 }, col => Assert.Equal(20, new SearchResultsDataSource().GetColumnMinWidth(col)));
        Assert.All(new[] { 0, 1 }, col => Assert.Equal(20, new TrashDataSource().GetColumnMinWidth(col)));
    }
}
