using System.Globalization;

namespace EnbNext.Setup;

/// <summary>Every text of the window. A part between two stars is shown bold, one between two upright lines in the colour of the title: neither can stand in the name of a file or a folder.</summary>
internal static class Words
{
    public const string Title = "EnbNext Setup", Minimize = "Minimize", Close = "Close", Fans = "EnbNext is made by fans. It does not belong to EA or to Net-7.";
    public static readonly string[] Steps = ["Earth & Beyond", "Latest game files", "EnbNext", "Your account", "Play"];

    // ---- above the steps
    public const string Welcome = "Welcome!", WelcomeMore = "We set up everything you need to play Earth & Beyond. Just follow the steps.";
    public const string AllDone = "All done!", AllDoneMore = "Everything is ready. Have fun!";
    public const string Back_ = "Welcome back!", BackMore = "We looked at your PC. Everything you need is already here.";
    public const string Repairs = "Something needs a repair", RepairsMore = "We looked at your PC and found a problem. We can mend it for you.";
    public const string UpdateMore = "We looked at your PC and found something to update.";

    // ---- at the right of a step
    public const string NotHere = "Not on this PC", NotDone = "Not done yet", Downloading = "Downloading…", Ready = "Ready", ReadyModern = "Ready, Modern", UpToDate = "Up to date", CheckAgain = "Check again", NeedsRepair = "Needs a repair", Stopped = "Stopped", PartOne = "Part 1 of 2",
        PartTwo = "Part 2 of 2", Checking = "Checking…", NotAccepted = "Not accepted", NoAnswer = "No answer", Skipped = "Skipped", CheckNow = "Check now", Back = "Back";
    public static string FoundIn(string folder) => "Found in " + folder;
    public static string AccountsFound(int count) => count == 1 ? "1 game account found" : Number(count) + " game accounts found";

    // ---- the game
    public const string GameIntro = "This is the game itself, as it came out in 2002. We download it (about 1.1 GB) and put it on your PC.", GoesHere = "It goes here: ", Change = "Change", InstallGame = "Install the game";
    public static string Space(long needs, long free) => $"You need about {Size(needs)} of free space for everything together. You have {Size(free)}.";
    public const string AgreeIntro = "The game comes from Net-7, the people who keep it online. They ask everyone to agree to this first:", AgreeTitle = "Net-7 Download Agreement", Agree = "I Agree", AgreeStarts = "The download starts when you press “I Agree”.";
    public const string Agreement = "Earth & Beyond is a registered trademark of Electronic Arts, Inc. The above links are provided by Net-7 Entertainment in neutrality and as a service to the community. Those files listed above which originate from, were published by, or are owned by Electronic Arts and/or its subsidiaries are hosted by individuals who are unconnected to Net-7 Entertainment and the Earth &Beyond Emulator team. Net-7 Entertainment accepts no responsibility for the distribution of the aforementioned files, including, but not limited to, the Earth & Beyond client software.";
    public const string GameComes = "We are downloading the game. You can use your PC for something else meanwhile.", Cancel = "Cancel";
    public static string Of(long done, long all) => $"{Size(done)} of {Size(all)}";
    public static string Left(TimeSpan time) => time.TotalMinutes < 1.5 ? "About 1 minute left" : time.TotalMinutes < 90 ? $"About {Math.Round(time.TotalMinutes):F0} minutes left" : $"About {Math.Round(time.TotalHours):F0} hours left";

    public const string StopFine = "You have to stop? No problem. What is downloaded is kept, and next time we go on from there.", Kept = "What is downloaded is kept. We go on from there.";

    // ---- its latest files
    public const string FilesIntro = "Net-7 still works on the game. We get their newest files (about 650 MB) and check them.", FilesLater = "Is something wrong with the game later? Then the same button repairs it.", GetFiles = "Get the latest files", Repair = "Repair";
    public static string Broken(int files) => files == 1 ? "1 file of the game is damaged or missing." : Number(files) + " files of the game are damaged or missing.";
    public static string RepairMore(int files, long bytes) => $"We get {(files == 1 ? "it" : "them")} again from Net-7{(bytes > 0 ? $" (about {Size(bytes)})" : "")}. The rest of the game stays as it is, and so do your characters and your settings.";

    // ---- EnbNext
    public const string NextIntro = "EnbNext is the program you play with (about 250 MB).", NextLook = "How do you want the game to look?", LookStays = "Your settings stay as they are.", Modern = "Modern", ModernMore = "Clear windows, better graphics.", Original = "Original", OriginalMore = "As it was in 2002.", Shortcut = "Put a shortcut on my desktop",
        LookLater = "You can change the look later, in the game.", InstallNext = "Install EnbNext";

    // ---- the account
    public const string HaveForum = "Do you have a Net-7 forum account?", HaveForumMore = "Then we look up your game accounts for you.", ForumName = "Forum name", ForumPassword = "Forum password", Check = "Check", KnowMine = "I know my game account. Skip this", NewHere = "New here?",
        NewHereMore = "You need an account to play. We show you how to make one, step by step.", HelpMe = "No, help me make one", AskingNet7 = "Asking Net-7…";
    public const string Password = "Your password goes only to Net-7, to look up your game accounts. We do not keep it. We keep only the names of your game accounts and characters, on this PC.";
    public const string Found = "We found your game accounts.", NoCharacters = "No characters yet", FoundMore = "They will stand ready in the login screen of EnbNext. There you choose one and type in |the password of that game account|.", FoundPassword = "That is not the password of the forum. We do not know it, and Net-7 does not tell us.",
        Continue = "Continue", OtherForum = "Use another forum account";
    public const string Refused = "Net-7 did not accept this name and password.", RefusedForum = "Is it the name and password of the *forum*? Those of the game do not work here.", RefusedNew = "Is your forum account new? Then first press the button in the e-mail from Net-7.", HelpAccount = "Help me make an account";
    public const string ForumIntro = "*First you need a forum account.* Press the button, and do this in your browser:", OpenForum = "Open the forum", ForumDone = "*Done?* Fill in your new name and password. They go only to Net-7, we keep no password.";
    public static readonly string[] ForumPoints = ["Fill in the form and send it.", "You get an e-mail. Press the button in it. (No e-mail? Look in your spam folder.)", "A page says that you are almost there. Press the button on that page too.", "Choose a race, any race. Leave the rest empty and press Next."];
    public const string ForumWorks = "*Your forum account works.* You have no game account yet, so we make one now.", GameIntro_ = "*Make your game account.* Press the button, and do this in your browser:", OpenNet7 = "Open Net-7", Remember = "|Remember them|: you play with them.",
        GameDone = "Done? Press “Check”. Then we see if it worked.", SkipThis = "Skip this", NoneYet = "*We see no game account yet.* Did you do all three steps? Then check again in a minute.";
    public static readonly string[] GamePoints = ["Press *Login* on the left. Use the name and password of your |forum account|.", "Press *Add game account* on the left.", "Think of a name and a password for the game: letters and numbers only, 20 at most."];
    public const string WellDone = "Well done, that was the hardest part!", NewAccount = "Your new game account. No characters yet, you make them in the game.", ForGame = "Game account", ForGameMore = "For the game. |With this one you log in when you play.|", ForForum = "Forum account",
        ForForumMore = "For the websites of Net-7. It does not work in the game.";
    public const string Silent = "Net-7 does not answer.", SilentMore = "That is not your fault. Their website may be busy or switched off for a while.", SilentThen = "Try again in a few minutes. Or skip this: if you already have a game account, you do not need the check to play.", Skip = "Skip";

    // ---- play
    public const string Play = "Play", Starting = "EnbNext is starting…", LogInWith = "Log in with your |game account|, not with your forum account.", NextTime = "Next time you can start the game with the shortcut “EnbNext” on your desktop.", NotWorking = "Is something not working?", CheckAll = "Check and repair everything";

    // ---- what goes wrong
    public const string NoLine = "There is no internet connection.", NoLineMore = "Check your connection, then press “Try again”.", TryAgain = "Try again", Waiting = "Waiting";
    public const string Full = "Your disk is full.", FullThen = "Empty your Recycle Bin or remove something you no longer need. Then press “Try again”.", FullElse = " Or put the game on another drive.", OtherPlace = "Choose another place";
    public static string FullMore(string drive, long bytes) => $"There is not enough room on drive {drive}." + (bytes > 0 ? $" We need {Size(bytes)} more." : "");

    // ---- while something is done, and what else goes wrong
    public const string Looking = "We are looking at your PC…", GamePlaced = "Putting the game on your PC…", FilesChecked = "Checking the files…", FilesCome = "We are getting the newest files. You can use your PC for something else meanwhile.", NextComes = "We are downloading EnbNext.",
        NextPlaced = "Putting EnbNext on your PC…", Busy = "Busy…";
    public const string Net7Silent = "Net-7 does not answer.", Net7SilentMore = "That is not your fault. Try again later.", GitHubSilent = "GitHub does not answer.", GitHubSilentMore = "EnbNext comes from there. Try again later.", StillPlay = "You can still play.";
    public static string WrongFile(string name) => $"Net-7 has a file that is not right: {name}.";
    public const string WrongFileMore = "That is not your fault. Nothing was changed. Try again later.";
    public const string Another = "EnbNext Setup is already open.", AnotherMore = "Look for its other window, or wait a moment. Then press “Try again”.", Runs = "The game is running.", RunsMore = "Close it first, then press “Try again”.", Held = "Another program is using a file of the game.", HeldMore = "Close your other programs, then press “Try again”.";
    public const string NoRights = "We cannot write in this folder.", NotEmpty = "There is something else in this folder.", NotEmptyMore = "Choose an empty folder, or a new one.", NoPlace = "We cannot use this folder.", HasGame = "The game is already in this folder. We use it and bring it up to date.",
        UseGame = "Use this game";
    public static string NoRightsMore(string example) => $"Choose another place, for example {example}.";
    public const string Damaged = "The download did not arrive in one piece.", DamagedMore = "Press “Try again”. We get it once more.", OtherFile = "Net-7 has a newer download than this installer knows.", OtherFileMore = "We did not use it. Look for a newer EnbNext Setup.", OtherNext = "The download is not the file it should be.", OtherNextMore = "We did not use it. Press “Try again”. We get it once more.", TooNew = "Net-7 has files that need a newer EnbNext.",
        TooNewUpdate = "Update EnbNext first.", TooNewMore = "Look for a newer EnbNext Setup, or try again later.", GetSetup = "Get the newest Setup", NoBrowser = "We could not open your browser. Go to this page yourself:", Address = "Address of the page", OwnFault = "Something went wrong, and it is our fault.", OwnFaultMore = "Press “Try again”. If it does not help, send us this file:";
    public const string FromMore = "Windows does not let us keep it up to date there. So we put a second one here, with your options and keys. The old one stays as it is.", CopyGame = "Put the game here";
    public static string From(string folder) => "We found the game in " + folder + ".";
    public const string UpdateThere = "Update", UpdateIntro = "*A new version of EnbNext is there.* Your settings, your accounts and the game stay as they are.", UpdateDo = "Update EnbNext", NotNow = "Not now";
    public static string UpdateVersions(string has, string offers, long bytes) => $"You have version {has}. The new one is {offers}{(bytes > 0 ? $" (about {Size(bytes)})" : "")}.";
    public const string Remove = "Remove EnbNext", RemoveIntro = "This takes EnbNext off your PC. Your characters are safe: they are at Net-7.", RemoveGame = "Remove the game too", RemoveGameNot = "The game was not put here by us, so it stays.", RemoveKeep = "Keep my settings and saved accounts", RemoveKeepAll = "Keep my settings, saved accounts, keys and screenshots",
        RemoveKeepMore = "Your saved passwords too. Without the tick all of this is deleted for good.", RemoveStays = "Your texture packs, recordings and chat logs always stay.", RemoveGameStays = " The game stays too, with its keys and screenshots.", RemoveDo = "Remove", Removing = "Removing…", Removed = "EnbNext is gone from your PC.", RemovedMore = "Thank you for playing. You are always welcome back.", RemovedStays = "These folders were left, because they hold files of yours:";
    public static string RemoveGameMore(long bytes, string folder) => $"That frees {Size(bytes)} in {folder}.";

    public const string Licences = "Licences", LicencesMore = "EnbNext Setup has the work of other people in it. These are their licences.";
    public const string NoStart = "EnbNext Setup cannot start. Is your disk full? Make some room, then try again.";
    public const string NoTrial = "TRIAL: put EnbNext-…-win-x64.zip beside this program.";
    public static string Trial(string package) => "TRIAL. EnbNext comes from " + package;

    // ---- for a screen reader
    public static string Step(int number, string name, string state) => $"Step {number} of 5, {name}" + (state.Length > 0 ? ": " + state : "");

    /// <summary>As people say it: 412 MB, 1.1 GB, 212 GB.</summary>
    public static string Size(long bytes) => bytes < 1L << 30 ? Number(Math.Max(1, (long)Math.Round(bytes / 1048576.0))) + " MB" : (bytes / 1073741824.0) is var gb && gb < 99.95 && Math.Round(gb, 1) is var one && one != Math.Floor(one) ? one.ToString("0.0", CultureInfo.InvariantCulture) + " GB" : Number((long)Math.Round(bytes / 1073741824.0)) + " GB";
    private static string Number(long value) => value.ToString(CultureInfo.InvariantCulture);
}
