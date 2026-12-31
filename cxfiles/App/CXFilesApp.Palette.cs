using SharpConsoleUI.Builders;
using SharpConsoleUI.Controls;

namespace CXFiles.App;

// The command palette (Ctrl+K): everything the keys and menus do, the favorites, and the folders here after a '/'.
public partial class CXFilesApp
{
    private const int CommonPriority = 10;

    private CommandPalette? _palette;

    private void OpenPalette()
    {
        _palette ??= Controls.CommandPalette()
            .WithPlaceholder("Type a command, or / for the folders here")
            .WithItems(PaletteCommands)
            .AddSource("/", "folders", FoldersHere)
            .Build();
        _palette.Open(_ws);
    }

    /// <summary>The commands as they apply now: to the selection, the clipboard, the terminal and the trash.</summary>
    private IEnumerable<PaletteItem> PaletteCommands()
    {
        var inTrash = ActiveTab.ViewingTrash;
        var selected = GetCheckedCount();
        var selection = ActiveFileList.GetSelectedEntry();
        var canOpenTab = _tabs.Count < _config.Config.MaxTabs;

        string? InFolder() => inTrash ? "Not in the trash" : null;
        string? OnSelection() => InFolder() ?? (selected == 0 ? "Select something first" : null);
        string? OnOne() => OnSelection() ?? (selected > 1 ? "Select only one" : null);

        PaletteItem Command(string category, string text, string? shortcut, Action run, string? notNow = null, bool common = false, string? keywords = null) =>
            new(text, run)
            {
                Id = $"{category}:{shortcut ?? text}", // the text changes with the selection
                Category = category,
                Shortcut = shortcut,
                Keywords = keywords,
                Priority = notNow != null ? -1 : common ? CommonPriority : 0, // what does not apply now comes last
                IsEnabled = notNow == null,
                DisabledReason = notNow
            };

        var several = selected > 1 ? $" {selected} items" : "";
        yield return Command("File", "New file", "Ctrl+N", () => _ = NewItemAsync(isDirectory: false), InFolder(), common: true, keywords: "create");
        yield return Command("File", "New folder", "Ctrl+Shift+N", () => _ = NewItemAsync(isDirectory: true), InFolder(), common: true, keywords: "create directory mkdir");
        yield return Command("File", "Open in the editor", "Ctrl+E", () => OpenInEditor(selection!.FullPath),
            OnOne() ?? (selection is null or { IsDirectory: true } ? "Select a file first" : null), keywords: "edit");
        yield return Command("File", "Rename", "F2", () => _ = RenameSelectedAsync(), OnOne());
        yield return Command("File", $"Copy{several}", "Ctrl+C", CopySelected, OnSelection());
        yield return Command("File", $"Cut{several}", "Ctrl+X", CutSelected, OnSelection(), keywords: "move");
        yield return Command("File", "Paste", "Ctrl+V", () => _ = PasteAsync(), InFolder() ?? (_clipboard.HasContent ? null : "Nothing copied or cut"));
        yield return Command("File", $"Delete{several}", "Del", () => _ = DeleteSelectedAsync(), OnSelection(), keywords: "remove trash");
        yield return Command("File", "Properties", "F4", () => _ = ShowPropertiesAsync(), InFolder());

        yield return Command("Go", "Go to a path", "Ctrl+L", _breadcrumb.EnterEditMode, common: true);
        yield return Command("Go", "Go to the folder above", "Backspace", NavigateUp, keywords: "up parent");
        yield return Command("Go", "Search in this folder", "Ctrl+F", ActiveTab.SearchBar.Focus, InFolder(), common: true, keywords: "find");
        yield return Command("Go", "Show the trash", null, NavigateToTrash, inTrash ? "This is the trash" : null);
        yield return Command("Go", "Refresh", "F5", Refresh, keywords: "reload");
        foreach (var favorite in _config.Config.Bookmarks)
        {
            yield return new PaletteItem($"Go to {favorite.Name}", () => NavigateTo(favorite.Path))
            {
                Id = $"favorite:{favorite.Path}",
                Category = "Favorites",
                Description = favorite.Path
            };
        }
        yield return Command("Favorites", "Add this folder to the favorites", "Ctrl+D", AddCurrentFolderToFavorites,
            InFolder() ?? (_config.Config.Bookmarks.Any(b => b.Path == ActiveTab.Path) ? "It is one already" : null), keywords: "bookmark");

        yield return Command("Tab", "New tab", "Ctrl+T", NewTab, canOpenTab ? null : "No more tabs, see the options");
        yield return Command("Tab", "Close the tab", "Ctrl+W", CloseActiveTab, _tabs.Count > 1 ? null : "It is the only one");
        yield return Command("Tab", "Next tab", "Alt+→", () => _tabControl.NextTab(), _tabControl.TabCount > 1 ? null : "It is the only one");
        yield return Command("Tab", "Previous tab", "Alt+←", () => _tabControl.PreviousTab(), _tabControl.TabCount > 1 ? null : "It is the only one");

        yield return Command("View", _config.Config.ShowHiddenFiles ? "Hide the hidden files" : "Show the hidden files", "Ctrl+H", ToggleHiddenFiles);
        yield return Command("View", _detailVisible ? "Hide the detail panel" : "Show the detail panel", "F3", ToggleDetailPanel);
        yield return Command("View", "Show the operations", "Ctrl+P", ShowOperationsPortal, keywords: "progress copy");
        yield return Command("View", "Show the clipboard", "Ctrl+B", ShowClipboardPortal, _clipboard.HasContent ? null : "Nothing copied or cut");

        yield return Command("Terminal", "Open the terminal here", "F7", OpenOrSwitchTerminal, InFolder(), common: true, keywords: "shell");
        yield return Command("Terminal", _terminalInMiddle ? "Dock the terminal at the right" : "Dock the terminal in the center", "F8", ToggleTerminalPosition,
            _terminal != null ? null : "No terminal is open");

        if (inTrash)
        {
            yield return Command("Trash", "Restore the selected", "Enter", () => _ = RestoreFromTrashAsync(), selected > 0 ? null : "Select something first", common: true);
            yield return Command("Trash", "Delete the selected for good", "Del", () => _ = DeleteFromTrashAsync(), selected > 0 ? null : "Select something first");
            yield return Command("Trash", "Empty the trash", null, () => _ = EmptyTrashAsync());
        }

        yield return Command("App", "Options", "Ctrl+O", () => _ = ShowOptionsAsync(), keywords: "settings preferences");
        yield return Command("App", "Help", "F1", () => _ = ShowHelpAsync(), keywords: "keys about");
        yield return Command("App", "Quit", "Ctrl+Q", () => _ = QuitAsync(), keywords: "exit");
    }

    /// <summary>The folders in the current one, read when '/' is typed.</summary>
    private async Task<IReadOnlyList<PaletteItem>> FoldersHere(CancellationToken token)
    {
        var path = ActiveTab.Path;
        var showHidden = _config.Config.ShowHiddenFiles;
        var names = await Task.Run(() => new DirectoryInfo(path)
            .EnumerateDirectories("*", new EnumerationOptions { IgnoreInaccessible = true, AttributesToSkip = 0 })
            .Where(d => showHidden || !(d.Name.StartsWith('.') || d.Attributes.HasFlag(FileAttributes.Hidden)))
            .Select(d => d.Name)
            .OrderBy(name => name, StringComparer.CurrentCultureIgnoreCase)
            .TakeWhile(_ => !token.IsCancellationRequested)
            .ToList(), token);

        return names.Select(name => new PaletteItem(name, () => NavigateTo(Path.Combine(path, name)))
        {
            Id = Path.Combine(path, name),
            Icon = "▸"
        }).ToList();
    }
}
