// SPDX-License-Identifier: MIT

namespace OpenAccountLauncher;

/// <summary>
/// Every piece of text the app shows, in English. To add a language, give these fields other
/// values at start-up; no other file holds wording.
/// </summary>
public static class Strings
{
    public static string AppTitle = "Flawless OSRS Launcher";

    public static string NotAffiliated = "Free from Flawless. Not affiliated with Jagex.";

    public static string HowTo = "How to start\n\n1.  Press \"Add account\" and sign in on the official Jagex page.\n     Your password goes to Jagex only. This app never sees it.\n\n2.  Pick your character in the list.\n\n3.  Press Play. RuneLite opens already logged in.\n\nAdd as many accounts as you like and run as many as your PC can handle.\nRuneLite not found? Install it, then press \"Clients...\".";

    public static string PickTitle = "Pick characters to add";
    public static string PickHelp = "Tick the characters you want in your list.";
    public static string SelectAll = "Select all";
    public static string PickCancelled = "Nothing was added.";

    public static string DiscordLink = "";
    public static string UpdatesPage = "https://github.com/flawlessRS/flawless-osrs-launcher/releases";
    public static string UpdatesButton = "Check for updates";
    public static string UpdatesTitle = "Check for updates";
    public static string UpdatesVersion = "You have version {0}.";
    public static string UpdatesWhere = "New versions are posted on the page where you downloaded this app.";
    public static string OpenDownload = "Open download page";
    public static string UninstallButton = "Uninstall...";
    public static string UninstallQuestion = "Remove Flawless OSRS Launcher from this PC?\n\nThis deletes the app, its shortcuts and everything it saved here: your saved sign-ins, game clients and notes. Your game client and your Jagex account are not touched.";
    public static string Yes = "Yes";
    public static string No = "No";
    public static string Ok = "OK";
    public static string ReportButton = "Report a problem";
    public static string ReportTitle = "Report a problem";
    public static string ReportNothingSent = "This app sends nothing by itself. You copy the report and paste it yourself.";
    public static string ReportHowTo = "Copy this report and send it to us.";
    public static string ReportHappened = "What happened:";
    public static string ReportExpected = "What you expected:";
    public static string ReportSteps = "Steps to make it happen again:";
    public static string ReportCopy = "Copy report";
    public static string ReportCopied = "Copied.";
    public static string OpenDiscord = "Open Discord";
    public static string ReportApp = "App version: {0}";
    public static string ReportWindows = "Windows: {0}";
    public static string ReportClient = "Client: {0}";
    public static string ReportNoClient = "none";
    public static string ReportRecent = "Last messages from this run:";
    public static string ReportNoMessages = "(none)";

    public static string AddAccount = "Add account";
    public static string Play = "Play";
    public static string RemoveAccount = "Remove account";
    public static string ChooseClient = "Clients...";
    public static string ClientBoxLabel = "Client:";

    public static string ColumnCharacter = "Character";
    public static string ColumnAccount = "Account";
    public static string ColumnNotes = "Notes";
    public static string DetailsTitle = "Name and notes";
    public static string MenuDetails = "Name and notes...";
    public static string FieldAccountName = "Name (shown in the Account column)";
    public static string FieldNotes = "Notes";
    public static string DetailsSaved = "Name and notes saved.";
    public static string PickOneAccount = "Pick one account first (all selected rows must be the same account).";
    public static string ColumnSignedIn = "Signed in";
    public static string AccountNumber = "Account {0}";
    public static string UnnamedCharacter = "Character {0} (no name yet)";

    public static string NoAccounts = "No accounts yet. Press \"Add account\" to sign in on the official page.";
    public static string Ready = "Ready. Pick a character and press Play.";
    public static string SelectCharacter = "Pick a character in the list first.";
    public static string StoreUnreadable = "Cannot read saved accounts. Check file access and restart.";
    public static string SaveFailed = "Could not save changes. Check disk space and file access.";
    public static string RefreshFailed = "Started the game, but could not save the updated list.";
    public static string AlreadyOpen = "Flawless OSRS Launcher is already open.";

    public static string ClientLine = "Game client: {0}";
    public static string ClientNotFound = "not found yet - press \"Clients...\" and pick RuneLite.exe";
    public static string ClientMissing = "The game client was not found. Press \"Clients...\" and fix where it is.";
    public static string ClientPickerTitle = "Where is your game client?";
    public static string ClientsTitle = "Your game clients";
    public static string ClientEditTitle = "Game client";
    public static string ClientsHelp = "A client is the game program Play opens for you. Most players only need RuneLite.\n\nRuneLite is usually here:\n{0}\nAppData is a hidden folder. In Browse..., paste that path into the address bar if you cannot see it.\n\nTo add one: press Add, give it a name, press Browse... and pick the .exe, then Save. Then pick it in the Client list before you press Play.\n\nLaunch arguments are optional. Leave them empty unless you know you need them (for example a proxy, if your client supports it).\n\nYour sign-in is passed to the client privately, never in the arguments.";
    public static string ColumnClientName = "Name";
    public static string ColumnClientPath = "Program";
    public static string ColumnClientArguments = "Launch arguments";
    public static string FieldName = "Name";
    public static string FieldPath = "Program (.exe)";
    public static string FieldArguments = "Launch arguments";
    public static string Add = "Add";
    public static string Edit = "Edit";
    public static string Remove = "Remove";
    public static string Close = "Close";
    public static string Save = "Save";
    public static string Cancel = "Cancel";
    public static string Browse = "Browse...";
    public static string ClientNameEmpty = "Give the client a name.";
    public static string ClientNameTaken = "Another client already has that name.";
    public static string ClientPathMissing = "That program file was not found. Use Browse... to pick the .exe.";
    public static string ClientRemoveQuestion = "Remove this client from the list?\n\n{0}\n\nThe program itself is not deleted.";
    public static string NothingStarted = "Nothing was started.";
    public static string ClientNotExe = "Pick a program file that ends in .exe. Shortcuts and scripts are not allowed.";
    public static string OtherClient = "This program will receive your game session.\n\n{0}\n\nOnly continue if you trust it as your game client. Start it? You are asked once for each program and launch arguments you use.";
    public static string ClientPickerFilter = "Programs (*.exe)|*.exe";
    public static string CouldNotStart = "The game client could not be started. Check Clients... and Windows Security.";

    public static string CheckingSession = "Checking the sign-in for {0}...";
    public static string Started = "Started the game for {0}.";
    public static string SessionExpired = "The sign-in for this account has expired. Press Play to sign in again.";
    public static string ExpiredQuestion = "The sign-in for {0} has expired.\n\nSign in again now on the official page?";
    public static string CharacterGone = "That character is no longer on this account.";
    public static string DifferentAccount = "You signed in to a different account. Nothing was saved.";

    public static string AccountSaved = "Signed in. Characters found: {0}. Pick one and press Play.";
    public static string NoCharactersYet = "This account has no characters to play yet. Nothing was saved.";
    public static string RemoveQuestion = "Remove this account from this PC?\n\n{0}\n\nIts saved sign-in is deleted from this PC. You can add it again later.";
    public static string Removed = "Account removed from this PC.";

    public static string SignInTitle = "Sign in on the official Jagex page";
    public static string SignInOpening = "Opening the official sign-in page...";
    public static string SignInHere = "Sign in on this page. This app does not read what you type here.";
    public static string SignInChecking = "Checking the sign-in...";
    public static string SignInConfirm = "Confirm access on this page to finish.";
    public static string SignInCharacters = "Getting your characters...";
    public static string SignInAddress = "Page: {0}";
    public static string SignInBlockedPage = "That link was not opened ({0}). This window only shows the official sign-in pages.";
    public static string SignInBlockedWindow = "That link was not opened. This window only shows the official sign-in pages.";
    public static string SignInCancelled = "Sign-in was closed before it finished. Nothing was saved.";
    public static string SignInRefused = "The sign-in page reported a problem. Nothing was saved.";
    public static string SignInMismatch = "The sign-in answer did not match this window. Nothing was saved. Please try again.";
    public static string SignInIncomplete = "The sign-in did not finish. Nothing was saved. Please try again.";
    public static string SignInFailed = "The sign-in window ran into a problem. Nothing was saved.";
    public static string NotJagexAccount = "This login is not a Jagex account. This app only works with Jagex accounts. Nothing was saved.";
    public static string BrowserMissing = "Install or update Microsoft Edge WebView2 Runtime and retry.";

    public static string NoConnection = "Could not reach the sign-in service. Check your internet connection and try again.";
    public static string ServerRefused = "The sign-in service answered with error {0}. Please try again later.";
    public static string UnexpectedAnswer = "The sign-in service sent an answer this app does not understand.";
}
