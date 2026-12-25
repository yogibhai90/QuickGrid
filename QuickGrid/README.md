QuickGrid
=========

Native Windows WPF shortcut launcher.

Default global hotkey: Ctrl + Alt + Space
Escape: hide launcher
Arrow keys: move selection
Enter: open selected shortcut
Right-click a tile: edit or delete

The application stores settings in:
%APPDATA%\QuickGrid\settings.json

Diagnostic log:
%LOCALAPPDATA%\QuickGrid\QuickGrid.log

Build locally (optional):
dotnet publish QuickGrid.csproj -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true

For a no-local-build route, use the GitHub Actions workflow at:
.github/workflows/build-windows.yml
