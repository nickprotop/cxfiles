using SharpConsoleUI;
using SharpConsoleUI.Events;
using CXFiles.Models;
using CXFiles.UI.Modals;

namespace CXFiles.App;

public partial class CXFilesApp
{
    private void OnGlobalKeyPressed(object? sender, KeyPressedEventArgs e)
    {
        var key = e.KeyInfo;
        bool ctrl = key.Modifiers.HasFlag(ConsoleModifiers.Control);
        bool shift = key.Modifiers.HasFlag(ConsoleModifiers.Shift);
        bool alt = key.Modifiers.HasFlag(ConsoleModifiers.Alt);

        // When the terminal has focus, only allow app-level keys through.
        // The PreviewKeyPressed handler (Layout.cs) already intercepted these
        // keys before the terminal could convert them to escape sequences.
        // For all other keys, let the terminal own them.
        if (_terminal != null && _terminal.HasFocus)
        {
            switch (key.Key)
            {
                case ConsoleKey.F1:
                case ConsoleKey.F6:
                case ConsoleKey.F7:
                case ConsoleKey.F8:
                case ConsoleKey.Oem3 when ctrl:
                case ConsoleKey.Q when ctrl:
                    break; // fall through to app handlers
                default:
                    return; // terminal owns this key
            }
        }

        // When the search bar has focus, defer text-editing keys to it.
        // Without this guard, e.g. Backspace would call NavigateUp() and
        // mutate tab.Path mid-search — the next walker would start from
        // the parent folder instead of the original search root.
        if (ActiveTab.SearchBar.HasFocus)
        {
            switch (key.Key)
            {
                case ConsoleKey.Backspace:
                case ConsoleKey.Delete:
                case ConsoleKey.LeftArrow:
                case ConsoleKey.RightArrow:
                case ConsoleKey.Home:
                case ConsoleKey.End:
                    return; // prompt owns these
                case ConsoleKey.C when ctrl:
                case ConsoleKey.X when ctrl:
                case ConsoleKey.V when ctrl:
                case ConsoleKey.A when ctrl:
                    return; // prompt owns clipboard/select-all
                case ConsoleKey.K when ctrl:
                    return; // delete to the end of the line
            }
            // Escape and Ctrl+F still need to flow through to our handlers below
            // (Escape cancels the search; Ctrl+F is harmless re-focus).
        }

        // Breadcrumb edit mode: text keys flow to the PromptControl. Esc, Tab,
        // Ctrl+Space, Enter, and arrow navigation are intercepted in
        // PreviewKeyPressed (Layout.cs) so they don't reach the prompt.
        if (_breadcrumb.InEditMode && _breadcrumb.EditInput.HasFocus)
        {
            switch (key.Key)
            {
                case ConsoleKey.Backspace:
                case ConsoleKey.Delete:
                case ConsoleKey.LeftArrow:
                case ConsoleKey.RightArrow:
                case ConsoleKey.Home:
                case ConsoleKey.End:
                    return; // input owns these
                case ConsoleKey.C when ctrl:
                case ConsoleKey.X when ctrl:
                case ConsoleKey.V when ctrl:
                case ConsoleKey.A when ctrl:
                case ConsoleKey.K when ctrl:
                    return;
            }
        }

        switch (key.Key)
        {
            case ConsoleKey.Backspace when !ctrl:
                NavigateUp();
                e.Handled = true;
                break;

            case ConsoleKey.F1:
                _ = ShowHelpAsync();
                e.Handled = true;
                break;

            case ConsoleKey.F2:
                _ = RenameSelectedAsync();
                e.Handled = true;
                break;

            case ConsoleKey.F3:
                ToggleDetailPanel();
                e.Handled = true;
                break;

            case ConsoleKey.F5:
                Refresh();
                e.Handled = true;
                break;

            case ConsoleKey.Delete:
                if (_folderTree.Control.HasFocus)
                {
                    var selected = _folderTree.Control.SelectedNode;
                    if (selected != null && _folderTree.IsBookmarkNode(selected)
                        && selected.Tag is string bmPath)
                    {
                        RemoveBookmark(bmPath);
                        e.Handled = true;
                        break;
                    }
                }
                _ = DeleteSelectedAsync();
                e.Handled = true;
                break;

            case ConsoleKey.F4: // Properties
                _ = ShowPropertiesAsync();
                e.Handled = true;
                break;

            case ConsoleKey.N when ctrl && !shift:
                _ = NewItemAsync(isDirectory: false);
                e.Handled = true;
                break;

            case ConsoleKey.N when ctrl && shift:
                _ = NewItemAsync(isDirectory: true);
                e.Handled = true;
                break;

            case ConsoleKey.OemComma when ctrl: // Ctrl+,
            case ConsoleKey.O when ctrl:       // Ctrl+O for options
                _ = ShowOptionsAsync();
                e.Handled = true;
                break;

            case ConsoleKey.C when ctrl: // Ctrl+C copy
                CopySelected();
                e.Handled = true;
                break;

            case ConsoleKey.X when ctrl: // Ctrl+X cut
                CutSelected();
                e.Handled = true;
                break;

            case ConsoleKey.V when ctrl: // Ctrl+V paste
                _ = PasteAsync();
                e.Handled = true;
                break;

            case ConsoleKey.F when ctrl: // Ctrl+F focus search bar
                ActiveTab.SearchBar.Focus();
                e.Handled = true;
                break;

            case ConsoleKey.L when ctrl: // Ctrl+L open go-to-path
                _breadcrumb.EnterEditMode();
                e.Handled = true;
                break;

            case ConsoleKey.Escape when ActiveTab.Search.Restore != null:
                CancelAndRestore(ActiveTab);
                e.Handled = true;
                break;

            case ConsoleKey.D when ctrl: // Ctrl+D add current folder to favorites
                AddCurrentFolderToFavorites();
                e.Handled = true;
                break;

            case ConsoleKey.H when ctrl: // Ctrl+H toggle hidden
                ToggleHiddenFiles();
                e.Handled = true;
                break;

            case ConsoleKey.K when ctrl: // Ctrl+K command palette
                OpenPalette();
                e.Handled = true;
                break;

            case ConsoleKey.P when ctrl: // Ctrl+P operations portal
                ShowOperationsPortal();
                e.Handled = true;
                break;

            case ConsoleKey.B when ctrl: // Ctrl+B clipboard portal
                if (_clipboard.HasContent) ShowClipboardPortal();
                e.Handled = true;
                break;

            case ConsoleKey.E when ctrl: // Ctrl+E open in editor
                var editorEntry = ActiveFileList.GetSelectedEntry();
                if (editorEntry != null && !editorEntry.IsDirectory)
                    OpenInEditor(editorEntry.FullPath);
                e.Handled = true;
                break;

            case ConsoleKey.Oem3 when ctrl: // Ctrl+` toggle terminal
            case ConsoleKey.F7: // F7 toggle terminal (fallback)
                if (!ActiveTab.ViewingTrash)
                    OpenOrSwitchTerminal();
                e.Handled = true;
                break;

            case ConsoleKey.F8: // Toggle terminal position (right panel / center)
                if (_terminal != null)
                    ToggleTerminalPosition();
                e.Handled = true;
                break;

            case ConsoleKey.F6: // Toggle focus to/from terminal
                if (_terminal != null)
                {
                    if (_terminal.HasFocus)
                        SharpConsoleUI.Extensions.WindowControlExtensions.RequestFocus(
                            ActiveFileList.Control, SharpConsoleUI.Controls.FocusReason.Keyboard);
                    else
                        _mainWindow?.FocusManager?.SetFocus(
                            _terminal, SharpConsoleUI.Controls.FocusReason.Keyboard);
                }
                e.Handled = true;
                break;

            case ConsoleKey.T when ctrl: // Ctrl+T new tab
                NewTab();
                e.Handled = true;
                break;

            case ConsoleKey.W when ctrl: // Ctrl+W close tab
                CloseActiveTab();
                e.Handled = true;
                break;

            case ConsoleKey.RightArrow when alt: // Alt+Right next tab
                if (_tabControl.TabCount > 1)
                    _tabControl.NextTab();
                e.Handled = true;
                break;

            case ConsoleKey.LeftArrow when alt: // Alt+Left prev tab
                if (_tabControl.TabCount > 1)
                    _tabControl.PreviousTab();
                e.Handled = true;
                break;

            case ConsoleKey.D1 when ctrl: JumpToTab(0); e.Handled = true; break;
            case ConsoleKey.D2 when ctrl: JumpToTab(1); e.Handled = true; break;
            case ConsoleKey.D3 when ctrl: JumpToTab(2); e.Handled = true; break;
            case ConsoleKey.D4 when ctrl: JumpToTab(3); e.Handled = true; break;
            case ConsoleKey.D5 when ctrl: JumpToTab(4); e.Handled = true; break;

            case ConsoleKey.Q when ctrl:
                _ = QuitAsync();
                e.Handled = true;
                break;
        }
    }

    private void ToggleHiddenFiles()
    {
        _config.Config.ShowHiddenFiles = !_config.Config.ShowHiddenFiles;
        foreach (var t in _tabs)
            t.FileList.SetShowHidden(_config.Config.ShowHiddenFiles);
        _folderTree.SetShowHidden(_config.Config.ShowHiddenFiles);
        _config.Save();
        UpdateStatusLine();
    }

    private async Task ShowOptionsAsync()
    {
        var saved = await UI.Modals.OptionsModal.ShowAsync(_ws, _config, _mainWindow);
        if (saved)
        {
            foreach (var t in _tabs)
                t.FileList.SetShowHidden(_config.Config.ShowHiddenFiles);
            _folderTree.SetShowHidden(_config.Config.ShowHiddenFiles);
            Refresh();
        }
    }

    private async Task DeleteSelectedAsync()
    {
        var entries = GetCheckedEntries();
        if (entries.Count == 0) return;

        string message;
        if (entries.Count == 1)
        {
            var type = entries[0].IsDirectory ? "folder" : "file";
            message = $"Delete {type} \"{entries[0].Name}\"?";
        }
        else
        {
            message = $"Delete {entries.Count} items?";
        }

        var action = await DeleteConfirmModal.ShowAsync(_ws, message, _trash.IsAvailable, _mainWindow);
        if (action == DeleteAction.Cancel) return;

        bool useTrash = action == DeleteAction.Trash;
        ExecuteDelete(entries, useTrash);
    }

    private void ExecuteDelete(List<FileEntry> entries, bool useTrash)
    {
        var verb = useTrash ? "Trashing" : "Deleting";
        var desc = entries.Count == 1 ? $"{verb} {entries[0].Name}" : $"{verb} {entries.Count} items";
        var op = _operations.StartOperation(Services.OperationType.Delete, desc);
        UpdateStatusLine();

        _ = Task.Run(async () =>
        {
            try
            {
                foreach (var entry in entries)
                {
                    op.Cts.Token.ThrowIfCancellationRequested();
                    op.CurrentFile = entry.Name;

                    if (useTrash)
                        await _trash.TrashAsync(entry.FullPath, op.Cts.Token);
                    else
                        await _fs.DeleteAsync(entry.FullPath, entry.IsDirectory, op.Cts.Token);
                }
                _operations.CompleteOperation(op, Services.OperationStatus.Completed);
                _ws.EnqueueOnUIThread(Refresh);
            }
            catch (OperationCanceledException)
            {
                _operations.CompleteOperation(op, Services.OperationStatus.Cancelled);
            }
            catch (UnauthorizedAccessException)
            {
                if (_sudo.IsSupported && _config.Config.AllowSudoElevation)
                {
                    _operations.RemoveOperation(op);
                    var sudoEntries = entries;
                    if (useTrash)
                        _ws.EnqueueOnUIThread(() => PromptSudoTrash(sudoEntries));
                    else
                        _ws.EnqueueOnUIThread(() => PromptSudoDelete(sudoEntries));
                }
                else if (_sudo.IsSupported && !_config.Config.SuppressSudoHint)
                {
                    _operations.RemoveOperation(op);
                    var hintOp = useTrash ? "Move to trash" : "Delete";
                    _ws.EnqueueOnUIThread(() => _ = ShowElevationHint(hintOp));
                }
                else
                {
                    _operations.CompleteOperation(op, Services.OperationStatus.Failed, "Permission denied");
                }
            }
            catch (Exception ex)
            {
                _operations.CompleteOperation(op, Services.OperationStatus.Failed, ex.Message);
            }
            _ws.EnqueueOnUIThread(UpdateStatusLine);
        });
    }

    private async Task ShowElevationHint(string operation)
    {
        var result = await UI.Modals.ElevationHintModal.ShowAsync(_ws, operation, _mainWindow);
        if (result.DontShowAgain)
        {
            _config.Config.SuppressSudoHint = true;
            _config.Save();
        }
        if (result.OpenSettings)
            await ShowOptionsAsync();
    }

    private void PromptSudoDelete(List<FileEntry> entries)
    {
        var paths = entries.Select(e => e.FullPath).ToList();
        var commonDir = Path.GetDirectoryName(paths[0]) ?? "";
        string what;
        if (entries.Count == 1)
        {
            var type = entries[0].IsDirectory ? "folder" : "file";
            what = $"{type} \"{entries[0].Name}\"";
        }
        else
            what = $"{entries.Count} items";

        var sudoDesc = $"Permanently delete {what} in {commonDir}\n\nThis requires elevated privileges (sudo rm).";

        UI.Modals.SudoDialog.Show(sudoDesc, _ws, result =>
        {
            if (result.Cancelled || !result.Success) return;

            var desc = entries.Count == 1
                ? $"Deleting {entries[0].Name} (sudo)"
                : $"Deleting {entries.Count} items (sudo)";
            var op = _operations.StartOperation(Services.OperationType.Delete, desc);
            UpdateStatusLine();

            _ = Task.Run(async () =>
            {
                try
                {
                    foreach (var entry in entries)
                    {
                        op.Cts.Token.ThrowIfCancellationRequested();
                        op.CurrentFile = entry.Name;

                        var (ok, err) = await _sudo.DeleteAsync(
                            entry.FullPath, entry.IsDirectory, result.Password, op.Cts.Token);
                        if (!ok)
                            throw new InvalidOperationException(err ?? "sudo delete failed");
                    }
                    _operations.CompleteOperation(op, Services.OperationStatus.Completed);
                    _ws.EnqueueOnUIThread(Refresh);
                }
                catch (OperationCanceledException)
                {
                    _operations.CompleteOperation(op, Services.OperationStatus.Cancelled);
                }
                catch (Exception ex)
                {
                    _operations.CompleteOperation(op, Services.OperationStatus.Failed, ex.Message);
                }
                _ws.EnqueueOnUIThread(UpdateStatusLine);
            });
        });
    }

    private void PromptSudoTrash(List<FileEntry> entries)
    {
        var commonDir = Path.GetDirectoryName(entries[0].FullPath) ?? "";
        string what;
        if (entries.Count == 1)
        {
            var type = entries[0].IsDirectory ? "folder" : "file";
            what = $"{type} \"{entries[0].Name}\"";
        }
        else
            what = $"{entries.Count} items";

        var sudoDesc = $"Move {what} in {commonDir} to trash\n\nThis requires elevated privileges (sudo mv).";

        UI.Modals.SudoDialog.Show(sudoDesc, _ws, result =>
        {
            if (result.Cancelled || !result.Success) return;

            var desc = entries.Count == 1
                ? $"Trashing {entries[0].Name} (sudo)"
                : $"Trashing {entries.Count} items (sudo)";
            var op = _operations.StartOperation(Services.OperationType.Delete, desc);
            UpdateStatusLine();

            _ = Task.Run(async () =>
            {
                try
                {
                    foreach (var entry in entries)
                    {
                        op.Cts.Token.ThrowIfCancellationRequested();
                        op.CurrentFile = entry.Name;

                        await _trash.TrashWithMoverAsync(entry.FullPath, async (src, dest, token) =>
                        {
                            var (ok, err) = await _sudo.MoveAsync(src, dest, result.Password, token);
                            if (!ok)
                                throw new InvalidOperationException(err ?? "sudo move failed");
                        }, op.Cts.Token);
                    }
                    _operations.CompleteOperation(op, Services.OperationStatus.Completed);
                    _ws.EnqueueOnUIThread(Refresh);
                }
                catch (OperationCanceledException)
                {
                    _operations.CompleteOperation(op, Services.OperationStatus.Cancelled);
                }
                catch (Exception ex)
                {
                    _operations.CompleteOperation(op, Services.OperationStatus.Failed, ex.Message);
                }
                _ws.EnqueueOnUIThread(UpdateStatusLine);
            });
        });
    }

    private async Task RenameSelectedAsync()
    {
        var entry = ActiveFileList.GetSelectedEntry();
        if (entry == null) return;

        var newName = await RenameModal.ShowAsync(_ws, entry.Name, _mainWindow);
        if (newName != null)
        {
            var newPath = Path.Combine(Path.GetDirectoryName(entry.FullPath)!, newName);
            try
            {
                _fs.Rename(entry.FullPath, newName);
                Refresh();
            }
            catch (UnauthorizedAccessException)
            {
                if (_sudo.IsSupported && _config.Config.AllowSudoElevation)
                {
                    var desc = $"Rename \"{entry.Name}\" to \"{newName}\" in {Path.GetDirectoryName(entry.FullPath)}\n\nThis requires elevated privileges (sudo mv).";
                    var capturedPath = entry.FullPath;
                    UI.Modals.SudoDialog.Show(desc, _ws, result =>
                    {
                        if (result.Cancelled || !result.Success) return;
                        _ = Task.Run(async () =>
                        {
                            var (ok, err) = await _sudo.RenameAsync(capturedPath, newPath, result.Password, CancellationToken.None);
                            _ws.EnqueueOnUIThread(() =>
                            {
                                if (ok) Refresh();
                                else _ws.NotificationStateService.ShowNotification(
                                    "Error", $"Rename failed: {err}", SharpConsoleUI.Core.NotificationSeverity.Danger);
                            });
                        });
                    });
                }
                else if (_sudo.IsSupported && !_config.Config.SuppressSudoHint)
                {
                    await ShowElevationHint("Rename");
                }
                else
                {
                    _ws.NotificationStateService.ShowNotification(
                        "Error", "Rename failed: Permission denied", SharpConsoleUI.Core.NotificationSeverity.Danger);
                }
            }
            catch (Exception ex)
            {
                _ws.NotificationStateService.ShowNotification(
                    "Error", $"Rename failed: {ex.Message}", SharpConsoleUI.Core.NotificationSeverity.Danger);
            }
        }
    }

    private void CopySelected()
    {
        var entries = GetCheckedEntries();
        if (entries.Count == 0) return;
        _clipboard.SetCopy(entries.Select(e => e.FullPath));
        UpdateToolbar();
        UpdateStatusLine();
    }

    private void CutSelected()
    {
        var entries = GetCheckedEntries();
        if (entries.Count == 0) return;
        _clipboard.SetCut(entries.Select(e => e.FullPath));
        UpdateToolbar();
        UpdateStatusLine();
    }

    private async Task PasteAsync()
    {
        if (!_clipboard.HasContent) return;

        var isCut = _clipboard.Action == Services.ClipboardAction.Cut;
        var opType = isCut ? Services.OperationType.Move : Services.OperationType.Copy;
        var paths = _clipboard.Paths.ToList();
        var destDir = ActiveTab.Path;
        var desc = $"{(isCut ? "Moving" : "Copying")} {paths.Count} item{(paths.Count > 1 ? "s" : "")}";
        var op = _operations.StartOperation(opType, desc);
        UpdateStatusLine();

        if (isCut) _clipboard.Clear();

        // Pause watchers on every tab that's viewing the destination dir. A large write
        // to a slow filesystem (NFS, USB) emits dozens of Changed events; if any tab
        // watches that dir, the UI thread drowns in listing refreshes. Resumed + refreshed
        // once in finally, where we're sure we have the final state.
        var pausedWatchers = _tabs
            .Where(t => string.Equals(t.Path, destDir, StringComparison.Ordinal))
            .Select(t => t.FileWatcher)
            .OfType<Services.IDirectoryWatcher>()
            .ToList();
        foreach (var w in pausedWatchers) w.Pause();

        _ = Task.Run(async () =>
        {
            try
            {
                long totalBytes = EstimateTotalBytes(paths);
                op.BytesTotal = totalBytes > 0 ? totalBytes : paths.Count;

                long doneBytes = 0;
                for (int i = 0; i < paths.Count; i++)
                {
                    op.Cts.Token.ThrowIfCancellationRequested();
                    var sourcePath = paths[i];
                    var name = Path.GetFileName(sourcePath);
                    var destPath = Path.Combine(destDir, name);
                    op.CurrentFile = name;

                    long fileBase = doneBytes;
                    var progress = new CallbackProgress<(long bytes, long total)>(p =>
                        _operations.ReportProgress(op,
                            fileBase + p.bytes,
                            Math.Max(totalBytes, fileBase + p.total)));

                    if (isCut)
                        await _fs.MoveAsync(sourcePath, destPath, false, progress, op.Cts.Token);
                    else
                        await _fs.CopyAsync(sourcePath, destPath, false, progress, op.Cts.Token);

                    try
                    {
                        if (File.Exists(destPath))
                            doneBytes = fileBase + new FileInfo(destPath).Length;
                        else if (Directory.Exists(destPath))
                            doneBytes = fileBase; // dir sizes already accounted via streaming progress
                    }
                    catch { }
                }
                var finalBytes = Math.Max(doneBytes, totalBytes);
                _operations.ReportProgress(op, finalBytes, finalBytes);
                _operations.CompleteOperation(op, Services.OperationStatus.Completed);
            }
            catch (OperationCanceledException)
            {
                _operations.CompleteOperation(op, Services.OperationStatus.Cancelled);
            }
            catch (UnauthorizedAccessException)
            {
                if (_sudo.IsSupported && _config.Config.AllowSudoElevation)
                {
                    _operations.RemoveOperation(op);
                    var sudoPaths = paths;
                    var sudoCut = isCut;
                    _ws.EnqueueOnUIThread(() => PromptSudoPaste(sudoPaths, sudoCut, destDir));
                }
                else if (_sudo.IsSupported && !_config.Config.SuppressSudoHint)
                {
                    _operations.RemoveOperation(op);
                    var hintOp = isCut ? "Move" : "Copy";
                    _ws.EnqueueOnUIThread(() => _ = ShowElevationHint(hintOp));
                }
                else
                {
                    _operations.CompleteOperation(op, Services.OperationStatus.Failed, "Permission denied");
                }
            }
            catch (Exception ex)
            {
                _operations.CompleteOperation(op, Services.OperationStatus.Failed, ex.Message);
            }
            finally
            {
                foreach (var w in pausedWatchers) w.Resume();
                _ws.EnqueueOnUIThread(Refresh);
                _ws.EnqueueOnUIThread(UpdateStatusLine);
            }
        });
    }

    private static long EstimateTotalBytes(IList<string> paths)
    {
        long total = 0;
        foreach (var p in paths)
        {
            try
            {
                if (Directory.Exists(p))
                {
                    foreach (var f in Directory.EnumerateFiles(p, "*", SearchOption.AllDirectories))
                    {
                        try { total += new FileInfo(f).Length; } catch { }
                    }
                }
                else if (File.Exists(p))
                {
                    total += new FileInfo(p).Length;
                }
            }
            catch { }
        }
        return total;
    }

    private sealed class CallbackProgress<T> : IProgress<T>
    {
        private readonly Action<T> _callback;
        public CallbackProgress(Action<T> callback) { _callback = callback; }
        public void Report(T value) => _callback(value);
    }

    private void PromptSudoPaste(List<string> paths, bool isCut, string destDir)
    {
        var verb = isCut ? "Move" : "Copy";
        var cmd = isCut ? "sudo mv" : "sudo cp";
        var what = paths.Count == 1 ? $"\"{Path.GetFileName(paths[0])}\"" : $"{paths.Count} items";
        var sudoDesc = $"{verb} {what} to {destDir}\n\nThis requires elevated privileges ({cmd}).";

        UI.Modals.SudoDialog.Show(sudoDesc, _ws, result =>
        {
            if (result.Cancelled || !result.Success) return;

            var desc = $"{verb}ing {paths.Count} item{(paths.Count > 1 ? "s" : "")} (sudo)";
            var opType = isCut ? Services.OperationType.Move : Services.OperationType.Copy;
            var op = _operations.StartOperation(opType, desc);
            UpdateStatusLine();

            _ = Task.Run(async () =>
            {
                try
                {
                    foreach (var sourcePath in paths)
                    {
                        op.Cts.Token.ThrowIfCancellationRequested();
                        var destPath = Path.Combine(destDir, Path.GetFileName(sourcePath));
                        op.CurrentFile = Path.GetFileName(sourcePath);

                        var (ok, err) = isCut
                            ? await _sudo.MoveAsync(sourcePath, destPath, result.Password, op.Cts.Token)
                            : await _sudo.CopyAsync(sourcePath, destPath, result.Password, op.Cts.Token);
                        if (!ok)
                            throw new InvalidOperationException(err ?? $"{verb} failed");
                    }
                    _operations.CompleteOperation(op, Services.OperationStatus.Completed);
                    _ws.EnqueueOnUIThread(Refresh);
                }
                catch (OperationCanceledException)
                {
                    _operations.CompleteOperation(op, Services.OperationStatus.Cancelled);
                }
                catch (Exception ex)
                {
                    _operations.CompleteOperation(op, Services.OperationStatus.Failed, ex.Message);
                }
                _ws.EnqueueOnUIThread(UpdateStatusLine);
            });
        });
    }

    private async Task ShowPropertiesAsync()
    {
        var entry = ActiveFileList.GetSelectedEntry();
        if (entry == null)
        {
            // Null selection → show properties for the current folder.
            try { entry = _fs.GetFileInfo(ActiveTab.Path); }
            catch { return; }
        }
        await PropertiesModal.ShowAsync(_ws, _fs, entry, _mainWindow);
    }

    private async Task ShowHelpAsync()
    {
        await HelpModal.ShowAsync(_ws, _mainWindow);
    }

    private async Task NewItemAsync(bool isDirectory)
    {
        var result = await NewItemModal.ShowAsync(_ws, isDirectory, _mainWindow);
        if (result?.Name != null)
        {
            var path = Path.Combine(ActiveTab.Path, result.Name);
            var isDir = result.IsDirectory;
            try
            {
                if (isDir)
                    _fs.CreateDirectory(path);
                else
                    _fs.CreateFile(path);
                Refresh();
            }
            catch (UnauthorizedAccessException)
            {
                if (_sudo.IsSupported && _config.Config.AllowSudoElevation)
                {
                    var type = isDir ? "folder" : "file";
                    var cmd = isDir ? "sudo mkdir" : "sudo touch";
                    var desc = $"Create {type} \"{result.Name}\" in {ActiveTab.Path}\n\nThis requires elevated privileges ({cmd}).";
                    UI.Modals.SudoDialog.Show(desc, _ws, sudoResult =>
                    {
                        if (sudoResult.Cancelled || !sudoResult.Success) return;
                        _ = Task.Run(async () =>
                        {
                            var (ok, err) = isDir
                                ? await _sudo.CreateDirectoryAsync(path, sudoResult.Password, CancellationToken.None)
                                : await _sudo.CreateFileAsync(path, sudoResult.Password, CancellationToken.None);
                            _ws.EnqueueOnUIThread(() =>
                            {
                                if (ok) Refresh();
                                else _ws.NotificationStateService.ShowNotification(
                                    "Error", $"Create failed: {err}", SharpConsoleUI.Core.NotificationSeverity.Danger);
                            });
                        });
                    });
                }
                else if (_sudo.IsSupported && !_config.Config.SuppressSudoHint)
                {
                    await ShowElevationHint(isDir ? "Create folder" : "Create file");
                }
                else
                {
                    _ws.NotificationStateService.ShowNotification(
                        "Error", "Create failed: Permission denied", SharpConsoleUI.Core.NotificationSeverity.Danger);
                }
            }
            catch (Exception ex)
            {
                _ws.NotificationStateService.ShowNotification(
                    "Error", $"Create failed: {ex.Message}", SharpConsoleUI.Core.NotificationSeverity.Danger);
            }
        }
    }

    private async Task QuitAsync()
    {
        var warnings = new List<string>();

        if (_operations.ActiveCount > 0)
            warnings.Add($"{_operations.ActiveCount} operation{(_operations.ActiveCount > 1 ? "s" : "")} in progress");

        if (_terminal != null)
            warnings.Add("embedded terminal is running");

        if (warnings.Count == 0)
        {
            _ws.Shutdown();
            return;
        }

        var message = string.Join(" and ", warnings) + ". Quit anyway?";
        message = char.ToUpper(message[0]) + message[1..];

        if (await ConfirmModal.ShowAsync(_ws, "Quit", message, _mainWindow))
            _ws.Shutdown();
    }
}
