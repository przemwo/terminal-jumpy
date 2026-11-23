# Terminal Jumpy

Jump to any word in Windows Terminal with two letters, then go on with Windows Terminal's own mark mode.

Inspired by [vscode-jumpy](https://github.com/wmaurer/vscode-jumpy), which does the same in VS Code.

## Use

1. In Windows Terminal, press **Ctrl+Shift+Enter**. Every visible word gets a yellow two-letter label.
2. Type the label of the word you want.
3. The labels go away. Windows Terminal is now in mark mode, and the cursor sits on the first character of that word. Nothing is selected.
4. Continue with the Windows Terminal keys: **Shift+Arrows** to select, **Enter** to copy, **Esc** to leave mark mode.

| Keys | Does |
| --- | --- |
| Ctrl+Shift+Enter | Start; press again to cancel |
| Two letters | Jump to that word |
| Backspace | Undo a letter |
| Hold Space | Fade the labels to read the text under them |
| Esc, a click elsewhere | Cancel |

## Requirements

- Windows with Windows Terminal (checked on Windows Terminal 1.25)
- [.NET 10 SDK](https://dotnet.microsoft.com/download)

## Run

Clone the repo and run the install script from its folder:

```
git clone https://github.com/przemwo/terminal-jumpy.git
cd terminal-jumpy
.\install.ps1
```

The script publishes a Release build to `%LOCALAPPDATA%\Programs\TerminalJumpy`, adds a **Terminal Jumpy** shortcut to the Start Menu and the Desktop, and starts the app. Later, start it from the Start Menu. Run the script again after changes; it stops the running copy first.

The app lives in the tray. A toast says when it starts, or that it is already running. Right-click the tray icon and choose **Exit** to stop it.

To uninstall, exit the app, then delete the `%LOCALAPPDATA%\Programs\TerminalJumpy` folder and the two **Terminal Jumpy** shortcuts.

For development: `dotnet run --project src/TerminalJumpy`.

## How it works

- The app registers Ctrl+Shift+Enter with Windows (`RegisterHotKey`) only while Windows Terminal is the active window. It sees no other keys, and other apps keep Ctrl+Shift+Enter.
- On the hotkey, it reads the visible text of the active pane through UI Automation, the same interface screen readers use. It takes the position of the first cell and the cell size, and works out every word's position from its column.
- A see-through, always-on-top window draws the labels over the words and takes the label letters.
- After the second letter, the overlay closes and Windows Terminal gets the focus back. The app waits until you have let go of all keys, so held keys do not mix with the keys it sends.
- Through UI Automation it selects the first character of the word. It checks that this character is the one it expected.
- It then sends **Ctrl+Shift+M**. Windows Terminal enters mark mode and puts the cursor at the start of the selection. It selects first because Ctrl+Shift+M toggles mark mode: if you were already in mark mode, the selection step takes Windows Terminal out of it, so the key enters it again (checked on Windows Terminal 1.25 with and without a selection).
- Then it sends **Right** and **Left**, which clear the selection and leave the cursor on the character.
- If the word starts in the last column of a row, it sends **Shift+Left** instead, because **Right** may not move there.
- No network and no files. Text stays in memory. A log is written only if you start the app with `--log <file>`; it then appends to that file.

## Limits

- Only Windows Terminal, and only the visible part of the active pane.
- It assumes the default Windows Terminal key for mark mode, Ctrl+Shift+M. If you changed that binding, the jump will not work.
- At most 676 labels (26 × 26).
- If the screen changes between the hotkey and the second letter, the jump may stop with a toast.
- Wide characters other than emoji and East Asian text can shift labels on the same row by a cell.
- It cannot read Windows Terminal running as administrator, unless the app runs as administrator too.

## Test

```
dotnet test
```

`TerminalJumpy.exe --selftest report.txt` (the installed copy is in `%LOCALAPPDATA%\Programs\TerminalJumpy`) opens its own Windows Terminal window, jumps to a few words, checks the result, closes the window and writes the result to `report.txt`. It sends keys, so do not type while it runs.
