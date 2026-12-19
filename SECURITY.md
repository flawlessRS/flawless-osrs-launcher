# Security

Flawless OSRS Launcher. Last updated 2026-12-19.

## What is stored, and where

Everything the app keeps is in one folder: `%LOCALAPPDATA%\FlawlessOSRSLauncher\`

| File | Contents | Protection |
| --- | --- | --- |
| `accounts.bin` | per account: one game session value, character ids and names, which characters you chose to show, the name and notes you gave it, sign-in date | sealed with Windows DPAPI for the current Windows user |
| `clients.json` | your saved game clients: name, program path, launch arguments | plain text; not a secret, so do not put passwords in launch arguments |
| `columns.json` | the order and width of the list columns | plain text |
| `settings.json` | the single game-client path from earlier versions; read once when `clients.json` is first created, never written by the app | plain text |
| `signin-*` folders | the embedded browser's working folder | private browsing mode with best-effort cleanup on close and next start |
| `FlawlessOSRSLauncher.exe` | the installed copy of the app | the app itself |

The launcher does not save passwords, email addresses, verification codes or the access,
refresh and identity tokens in any of these files. It uses a temporary sealed
`accounts.bin.new` during writes. An interrupted save may leave that file behind.
Treat the whole folder and any private sign-in window as sensitive.

The app writes no log file and prints nothing. Error messages show a plain sentence and at most
an HTTP status number; they never contain a server answer or a saved value.

## Where the session goes

- To the official endpoint `https://auth.jagex.com/game-session/v1/accounts`, as a bearer
  value, to list characters and check the session is still accepted.
- To the game client you start, in the environment variables `JX_SESSION_ID`,
  `JX_CHARACTER_ID` and `JX_DISPLAY_NAME`. Never on a command line.

Nowhere else.

## Which programs get the session

Play starts the client you picked in the **Client** list. A client must be an `.exe` file; shortcuts
and scripts (`.lnk`, `.bat`, `.cmd`, `.ps1`, `.vbs`) are refused. The standard RuneLite
(`%LOCALAPPDATA%\RuneLite\RuneLite.exe`, matched by its full path, not its file name) starts without
a question. For any other program, the first Play shows a question that says this program will
receive your game session, and nothing starts or contacts the network unless you answer Yes. Your
answer is remembered in `clients.json` as a hash of the exact path and launch arguments, so changing
either one asks again. Launch arguments are saved as plain text. The session is never put in them.

## Install and uninstall

On first run the app copies itself to `%LOCALAPPDATA%\FlawlessOSRSLauncher\` (only when it is a single-file
build and not older than an installed copy), adds desktop and Start menu shortcuts and one entry under
`HKEY_CURRENT_USER\Software\Microsoft\Windows\CurrentVersion\Uninstall\FlawlessOSRSLauncher` for Windows
Settings > Apps. Nothing is written for other users or the whole machine. **Uninstall...** (or `--uninstall`)
removes those and schedules the deletion of the folder with a short `cmd` command after the app exits.

## How to wipe it

- One account: select one of its characters and press **Remove account**.
- Everything: press **Uninstall...** in the **Check for updates** window (or Windows Settings > Apps), or close the app and delete the folder `%LOCALAPPDATA%\FlawlessOSRSLauncher\`.

Removing an account deletes the saved values from this PC. It does not end the session on the
service's side. To do that, use the security options on your account's own settings page.

## Limits you should know

- DPAPI protects the file from other Windows users and from being copied to another PC. It does
  not protect against a program already running as you: such a program can ask Windows to open
  the file the same way this app does. Keep your PC clean.
- The game client you start receives the session in its environment. Child processes may
  inherit it. Only start a client you trust. The launcher asks before starting any program
  other than the standard RuneLite (see above). It does not verify the publisher.
- The app reads the claims inside the identity token (to match the answer to your sign-in
  window) but does not verify the token's signature itself. It makes no trust decision from
  those claims; the official session endpoint verifies the token before it issues a session.
- The embedded sign-in window is a real browser view. The app does not script or read the page,
  which you can confirm in `src/OpenAccountLauncher/SignInForm.cs`.
- That browser view is Microsoft's Edge WebView2 runtime. It belongs to Windows, not to this
  app, and can make its own calls to Microsoft, for example to update itself. The launcher
  requests that the runtime disable its address reputation check for this window. System
  policy can override this. The launcher cannot switch off other runtime background traffic.

## Reporting a problem

Press **Report a problem** in the app. It shows a report you can read: your own words, the app
and Windows version, the name of the selected client and the last ten status messages. Session
values, character names, account names and notes, and your Windows user name are removed when
you copy it. Nothing is sent by the app. You copy it and send it to us. Never attach account files, browser addresses, screenshots of sign-in or session data.
