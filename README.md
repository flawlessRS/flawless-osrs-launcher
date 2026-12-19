# Flawless OSRS Launcher

A free Windows app for players with more than one Jagex account. It keeps each of your
accounts signed in on your own PC and opens your own game client for the character you pick.
Run as many accounts as your PC can handle.

**Not affiliated with or endorsed by Jagex.**

## Install (2 minutes)

1. **[Download FlawlessOSRSLauncher.exe](https://github.com/flawlessRS/flawless-osrs-launcher/releases/latest/download/FlawlessOSRSLauncher.exe)**
2. Double-click it.
   - If Windows says *"Windows protected your PC"*, click **More info**, then **Run anyway**.
     (This shows because the app is new and not signed. It is safe if you downloaded it from this page.)
3. That's it. It installs itself and puts a **Flawless OSRS Launcher** icon on your desktop.
   Use that icon from now on. You can delete the file you downloaded.

You need Windows 10 or 11 and RuneLite installed. No admin rights needed.

## How to use it

1. Open **Flawless OSRS Launcher** from your desktop.
2. Click **Add account**. Jagex's own sign-in page opens. Sign in like normal.
3. Tick the characters you want, then click **Add**.
4. Click a character, then click **Play**. RuneLite opens already logged in.

Repeat step 2 for each of your accounts. Then just pick a character and press Play any time.

## All the buttons

- **Add account**: sign in on the official Jagex page that opens inside the app. If the account has
  two or more characters, tick the ones you want in your list.
- **Play**: pick one character and press Play. Your game client opens already signed in. If the
  saved sign-in has expired, the app tells you and offers to sign in again.
- **Name and notes**: right-click a row (or press F2) to give the account a name and notes.
- **Remove account**: select one or more rows and press Remove account. It is removed from this PC only.
- **Clients...**: add another game client, or launch options like a proxy if your client supports
  them. Each saved client has a name, the program (it must be an .exe) and optional launch
  arguments. Choose which one Play uses in the **Client** list. RuneLite is added for you. The first
  time you press Play with anything other than the standard RuneLite, the app asks you to confirm,
  because that program receives your game session. It asks again if the program or its arguments change.
- **Report a problem**: copies a report you can read first and send to us. The app sends nothing itself.
- **Check for updates**: shows your version and opens the Releases page. It does not check by itself.
  This window also has **Uninstall...**.

## What it never does

- It never sees your password or sign-in code. You type those on the official Jagex page only.
- It sends nothing to us. No servers of ours, no telemetry, no ads, no update checks, no log files.
- It has no bots, scripts or plugins, and it never changes your game client.
- It does not create or check accounts and does not change how your PC connects to the internet.
- It talks only to the official Jagex sign-in addresses, and your game session goes only to
  Jagex's session service and to the game client you start. It is passed to the client privately,
  never in the launch arguments.

## Uninstall

Open **Check for updates** and press **Uninstall...**, or use Windows **Settings > Apps** and pick
Flawless OSRS Launcher. After you confirm, the app removes its desktop and Start menu icons, its
Apps entry and its whole folder, including your saved sign-ins, clients and notes. It does not touch
RuneLite or your Jagex account. Nothing needs administrator rights.

## Where your data is

Everything is in `%LOCALAPPDATA%\FlawlessOSRSLauncher\`. Your sign-ins are sealed with Windows for
your Windows user, so another user or another PC cannot open them. To remove everything, close the
app and delete that folder. Details and limits are in [SECURITY.md](SECURITY.md).

## If something goes wrong

- Game did not open: check **Clients...** points at your real `RuneLite.exe`, or try opening
  RuneLite on its own.
- Sign-in page blocked or stuck: close the window, check your connection and try again.
- Anything else: press **Report a problem**. Never share sign-in pages, codes or the files in your data folder.

## Build it yourself

With the .NET 10 SDK on Windows:

```
dotnet build -c Release
dotnet test -c Release
dotnet publish src/OpenAccountLauncher -c Release -o publish
```

The publish step makes one self-contained file, `publish/FlawlessOSRSLauncher.exe`. The source is in
`src/OpenAccountLauncher` (the code keeps its original folder name). The tests use a stand-in for the
network and never start a game client.

## License

MIT. See [LICENSE](LICENSE).
