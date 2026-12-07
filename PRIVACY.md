# Privacy

Season Unlock **collects no data and never connects to the internet**. It contains no analytics, telemetry, crash reporting, ads or update checks, and it never sends anything anywhere.

## What it stores on your PC

Everything stays on your PC, under your Windows user account:

| What | Where | Why |
|---|---|---|
| Your settings (theme, mode, sliders, toggles) | `%LOCALAPPDATA%\SeasonUnlock\settings.ini` | To remember your choices |
| The program file | The folder you choose when installing (default `%LOCALAPPDATA%\Programs\SeasonUnlock`) | To run the effect |
| A scheduled task named `SeasonUnlock` | Windows Task Scheduler | To play the effect when you unlock, and at sign-in if you turned that on |
| Shortcuts, if you chose them | Your Start Menu and desktop | To open the settings window |
| An entry in the installed apps list | `HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\SeasonUnlock` | So you can uninstall it from Windows Settings |

Season Unlock only reads one thing about you: your Windows user name, so the scheduled task runs for your account. It isn't stored anywhere except in that task.

## Removing it

**Uninstall** in the app, or in **Settings › Apps › Installed apps**, removes the task, shortcuts, installed apps entry and settings file. The program file stays in its folder, and you can delete that folder yourself.

## Questions

Open an issue in this repository.
