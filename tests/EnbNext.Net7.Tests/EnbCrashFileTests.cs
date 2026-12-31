using System.Diagnostics;
using EnbNext.App;

// The runtime calls this before Main when DOTNET_STARTUP_HOOKS names this assembly: EnbCrashFileTests starts the test program itself that way
// and lets it end. Without the variable it does nothing.
internal static class StartupHook
{
    [System.Runtime.InteropServices.DllImport("kernel32")]
    private static extern uint SetErrorMode(uint mode);

    public static void Initialize()
    {
        if (Environment.GetEnvironmentVariable("ENBNEXT_TEST_END") is not { } how) return;
        if (OperatingSystem.IsWindows()) SetErrorMode(3); // Windows shows no window about this process
        CrashFile.Install(Environment.GetEnvironmentVariable("ENBNEXT_TEST_FOLDER"));
        if (how == "memory") EnbNext.Net7.Tests.EnbTestProcessLimitTests.Take();
        else if (how == "files") EnbNext.Net7.Tests.EnbWholeFileTests.End();
        else if (how == "pictures") EnbNext.Net7.Tests.EnbDamagedPictureTests.LoadThemAll(); // here, for that class shares the globals of the renderer and this one does not
        else if (how == "console") EnbNext.Net7.Tests.EnbHostConsoleTests.End();
        else if (how.StartsWith("six ", StringComparison.Ordinal)) EnbNext.Net7.Tests.NextMultiboxTests.Play(how[4..]);
        else if (how.StartsWith("dump ", StringComparison.Ordinal)) EnbNext.Net7.Tests.EnbHostDumpTests.End(how[5..]);
        else EnbNext.Net7.Tests.EnbCrashFileTests.End(how);
    }
}

namespace EnbNext.Net7.Tests
{
    /// <summary>A crash leaves one small file, also without --logs; nothing else does, and nothing of a session is in it. Every file here
    /// goes into a folder of the test, never into the user's.</summary>
    public sealed class EnbCrashFileTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), "enbnext-crash-" + Guid.NewGuid().ToString("N"));

        public void Dispose() { if (Directory.Exists(_folder)) Directory.Delete(_folder, true); }

        private sealed class Loud(string text) : Exception(text);
        private sealed class Derived(string text) : NullReferenceException(text);

        private sealed class Last { ~Last() => throw new InvalidOperationException("made-up-secret"); }

        [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.NoInlining)]
        private static void Leave() => _ = new Last();

        internal static void End(string how)
        {
            static void Throw() => throw new InvalidOperationException("made-up-secret", new NullReferenceException());
            switch (how)
            {
                case "main": Throw(); break;
                case "thread": new Thread(Throw) { Name = "a thread" }.Start(); Thread.Sleep(20000); break;
                case "pool": ThreadPool.UnsafeQueueUserWorkItem(_ => Throw(), null); Thread.Sleep(20000); break;
                case "timer": using (new Timer(_ => Throw(), null, 1, 0)) Thread.Sleep(20000); break;
                case "finalizer": Leave(); GC.Collect(); GC.WaitForPendingFinalizers(); Thread.Sleep(20000); break;
                case "caught": try { Throw(); } catch (InvalidOperationException) { } break;
            }
        }

        internal static (int Exit, string[] Files) Run(string how, string folder, Action<string>? line = null, Action<string>? error = null, Action<ProcessStartInfo>? change = null)
        {
            string program = typeof(EnbCrashFileTests).Assembly.Location;
            var start = new ProcessStartInfo("dotnet") { UseShellExecute = false, CreateNoWindow = true, RedirectStandardError = true, RedirectStandardOutput = true };
            start.ArgumentList.Add(program);
            start.Environment["DOTNET_STARTUP_HOOKS"] = program;
            start.Environment["ENBNEXT_TEST_END"] = how;
            start.Environment["ENBNEXT_TEST_FOLDER"] = folder;
            start.Environment["DOTNET_DbgEnableMiniDump"] = "0";
            start.Environment["DOTNET_logFatalError"] = "0"; // the runtime ends it as ever, but writes no entry into the event log of Windows
            change?.Invoke(start);
            using var process = Process.Start(start)!;
            process.OutputDataReceived += (_, e) => { if (e.Data is { } text) line?.Invoke(text); };
            process.ErrorDataReceived += (_, e) => { if (e.Data is { } text) error?.Invoke(text); };
            process.BeginOutputReadLine();
            process.BeginErrorReadLine();
            if (!process.WaitForExit(60000)) { process.Kill(true); Assert.Fail(how + " did not end"); }
            process.WaitForExit(); // and what it wrote has come
            return (process.ExitCode, Directory.Exists(folder) ? Directory.GetFiles(folder) : []);
        }

        [Theory]
        [InlineData("main")]
        [InlineData("thread")]
        [InlineData("pool")]
        [InlineData("timer")]
        [InlineData("finalizer")]
        public void A_process_that_ends_by_an_exception_leaves_one_file(string how)
        {
            var (exit, files) = Run(how, _folder);
            Assert.NotEqual(0, exit);
            string text = File.ReadAllText(Assert.Single(files));
            Assert.Contains("System.InvalidOperationException", text);
            Assert.Contains(nameof(EnbCrashFileTests), text);
            Assert.DoesNotContain("made-up-secret", text);
            if (how != "finalizer") Assert.Contains("Inner exception: System.NullReferenceException", text);
            if (how == "thread") Assert.Contains("a thread", text);
            if (how is "pool" or "timer") Assert.Contains(", of the pool", text);
        }

        [Theory]
        [InlineData("nothing")]
        [InlineData("caught")]
        public void An_ordinary_end_leaves_none(string how)
        {
            var (exit, files) = Run(how, _folder);
            Assert.Equal(0, exit);
            Assert.Empty(files);
            Assert.False(Directory.Exists(_folder));
        }

        [Fact]
        public void Without_a_folder_the_process_ends_as_before()
        {
            var (exit, files) = Run("main", "no\\\\such<>|folder");
            Assert.NotEqual(0, exit);
            Assert.Empty(files);
        }

        [Fact]
        public void The_file_says_what_the_chunk_asks_and_nothing_of_a_session()
        {
            string own = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            CrashFile.Card = "a card, driver 1.2 in " + own + Path.DirectorySeparatorChar + "driver\nof " + Environment.UserName + " on " + Environment.MachineName;
            try
            {
                Exception fault;
                try { throw new AggregateException("secret-1", new Loud("secret-2"), new Derived("secret-3"), new ArgumentOutOfRangeException("x", "secret-4", "secret-5"), new KeyNotFoundException("secret-6"), new IndexOutOfRangeException("secret-10"), new DivideByZeroException()); }
                catch (AggregateException e) { fault = e; }
                fault.Data["secret-7"] = "secret-8";
                string text = File.ReadAllText(CrashFile.Write("a test", fault, _folder)!);
                Assert.DoesNotContain("secret", text);
                Assert.Contains("EnbNext ended by a test", text);
                Assert.Matches(@"Time: \d{4}-\d\d-\d\d \d\d:\d\d:\d\d\.\d{3} UTC", text);
                Assert.Matches(@"Version: \d", text);
                Assert.Contains("System: " + System.Runtime.InteropServices.RuntimeInformation.OSDescription, text);
                Assert.Contains("Graphics: a card, driver 1.2 in driver\nof <user> on <computer>" + Environment.NewLine, text);
                Assert.Contains("Thread: " + Environment.CurrentManagedThreadId, text);
                foreach (string type in new[] { "System.AggregateException", nameof(Loud), nameof(Derived), "System.ArgumentOutOfRangeException", "System.Collections.Generic.KeyNotFoundException" }) Assert.Contains(type, text);
                Assert.Contains(new DivideByZeroException().Message, text);
                Assert.Contains(nameof(The_file_says_what_the_chunk_asks_and_nothing_of_a_session), text); // the stack
                Assert.Matches(@" in EnbCrashFileTests\.cs:line \d+", text);
                Assert.DoesNotContain(own, text, StringComparison.OrdinalIgnoreCase);
                foreach (string name in new[] { Environment.UserName, Environment.MachineName }) Assert.DoesNotMatch(@"(?i)(?<!\w)" + System.Text.RegularExpressions.Regex.Escape(name) + @"(?!\w)", text);
                // Something thrown that is no exception: its type alone.
                Assert.DoesNotContain("secret", File.ReadAllText(CrashFile.Write("a test", "secret-9", _folder)!));
            }
            finally { CrashFile.Card = null; }
        }

        [Fact]
        public void An_exception_without_end_makes_a_small_file()
        {
            Exception e = new Loud("x");
            for (int i = 0; i < 100000; i++) e = new Loud2(e);
            Assert.True(new FileInfo(CrashFile.Write("a test", e, _folder)!).Length < 80_000);
        }

        private sealed class Broken : Exception { public override string StackTrace => throw new NotSupportedException(); }
        private sealed class Loud2(Exception inner) : Exception("", inner) { public override string StackTrace => new('s', 5000); }

        [Theory]
        [InlineData(@"   at A.B(String s) in C:\The games of Jan Smit\x\y.cs:line 3", "   at A.B(String s) in y.cs:line 3")]
        [InlineData(@"no 'C:\Jan's games\a b.dll' or one", "no 'a b.dll' or one")]
        [InlineData("c:/homes/other/z", "z")]
        [InlineData(@"C:\\Homes\\JANSMI~1\\AppData", "AppData")]
        [InlineData(@"x \\nas\Users\jan\x\a.cs y", "x a.cs y")]
        [InlineData(@"\\\\nas\\homes\\jan\\x", "x")]
        [InlineData(@"\\?\C:\Homes\jan\x", "x")]
        [InlineData(@"DLL 'jan smit\x\a.dll' is", "DLL 'a.dll' is")]
        [InlineData(@"in jan\a.cs:line 1", "in a.cs:line 1")]
        [InlineData("in /home/jan/x.cs:line 1\r\nand /srv/jan/y", "in x.cs:line 1\r\nand y")]
        [InlineData("file:///home/jan/x", "file:x")]
        [InlineData(@"\\nas\Users\jan", "<user>")]
        [InlineData("at /home/jan smit\r\nb", "at <user>\r\nb")]
        [InlineData(@"the file 'D:\Documents and Settings\jan's' is bad", "the file '<user>' is bad")]
        [InlineData("RTX 4080/PCIe/SSE2, a / b, and/or", "RTX 4080/PCIe/SSE2, a / b, and/or")]
        public void Of_a_path_only_the_files_name_stays(string text, string expected) => Assert.Equal(expected, CrashFile.WithoutFolders(text));

        [Fact]
        public void The_user_and_the_computer_are_not_named()
            => Assert.Equal("<user>'s <computer>: <user>, janitor, trojan, <user>.dll", CrashFile.WithoutNames("Jan's JAN-PC: jan smit, janitor, trojan, JAN.dll", ("jan", "<user>"), (null, "x"), ("", "x"), ("Jan Smit", "<user>"), ("jan-pc", "<computer>")));

        /// <summary>What the runtime itself says about libraries by their full path.</summary>
        [Fact]
        public void A_library_that_does_not_load_names_no_folder()
        {
            static Exception Of(Action a) { try { a(); } catch (Exception e) { return e; } throw new InvalidOperationException("nothing thrown"); }
            string folder = Path.Combine(_folder, "Games of Pietje Puk");
            Directory.CreateDirectory(folder);
            string broken = Path.Combine(folder, "broken.dll");
            File.WriteAllBytes(broken, new byte[5000]);
            (string File, Exception Fault)[] kinds =
            [
                ("Mss32.dll", Of(() => System.Runtime.InteropServices.NativeLibrary.Load(Path.Combine(folder, "Mss32.dll")))),
                ("", Of(() => System.Runtime.InteropServices.NativeLibrary.Load(broken))),
                ("broken.dll", Of(() => System.Reflection.Assembly.LoadFrom(broken))),
                ("", Of(() => { object x = "Pietje Puk"; _ = (int[])x; })),
                ("", Of(() => int.Parse("99999999999999"))),
                ("", Of(() => _ = new Dictionary<string, int>()["Pietje"])),
            ];
            foreach (var (file, fault) in kinds)
            {
                string text = CrashFile.Describe("a test", fault, DateTime.UtcNow);
                Assert.DoesNotContain("Pietje", text);
                Assert.Contains(file, text);
                Assert.Contains(fault.GetType().FullName!, text);
            }
            Assert.IsType<DllNotFoundException>(kinds[0].Fault);
            Assert.IsType<BadImageFormatException>(kinds[2].Fault);
        }

        [Fact]
        public void Nothing_in_our_source_gives_a_kind_of_the_runtime_a_text()
        {
            string? root = AppContext.BaseDirectory;
            while (root is not null && !File.Exists(Path.Combine(root, "EnbNext.slnx"))) root = Path.GetDirectoryName(root);
            Assert.NotNull(root);
            string kinds = string.Join('|', CrashFile.OfTheRuntime.Select(t => t.Name));
            var made = new System.Text.RegularExpressions.Regex(@"\bnew\s+([\w.]+\.)?(" + kinds + @")\s*(\(\s*[^)\s]|\{)|\b(" + kinds + @")\s+\w+\s*(\([^)]*\)\s*)?=>?\s*new\s*\(\s*[^)\s]");
            foreach (string sample in new[] { "throw new DllNotFoundException(name)", "new System.OverflowException( \"x\")", "OverflowException No(string s) => new(s)", "OverflowException e = new(\"x\")" }) Assert.Matches(made, sample);
            Assert.DoesNotMatch(made, "throw new OutOfMemoryException()");
            int files = 0;
            var wrong = new List<string>();
            foreach (string file in Directory.EnumerateFiles(Path.Combine(root, "src"), "*.cs", SearchOption.AllDirectories))
            {
                files++;
                if (made.Match(File.ReadAllText(file)) is { Success: true } m) wrong.Add(Path.GetFileName(file) + ": " + m.Value);
            }
            Assert.True(files > 500, files + " files");
            Assert.True(wrong.Count == 0, string.Join("\n", wrong));
        }

        [Fact]
        public void Many_at_once_each_write_their_own()
        {
            int told = 0;
            var threads = Enumerable.Range(0, 50).Select(_ => new Thread(() => { if (CrashFile.Write("a test", new NullReferenceException(), _folder, limit: 30000) is not null) Interlocked.Increment(ref told); })).ToArray();
            foreach (var t in threads) t.Start();
            foreach (var t in threads) t.Join();
            Assert.Equal(50, told);
            var files = Directory.GetFiles(_folder);
            Assert.InRange(files.Length, 1, 10);
            Assert.All(files, f => Assert.Contains("System.NullReferenceException", File.ReadAllText(f)));
        }

        [Fact]
        public void A_file_that_is_there_is_not_touched()
        {
            Directory.CreateDirectory(_folder);
            string path = Path.Combine(_folder, "crash-1.txt");
            File.WriteAllText(path, "of another");
            Assert.Throws<IOException>(() => CrashFile.Store(path, "x"));
            Assert.Equal("of another", File.ReadAllText(path));
        }

        [Fact]
        public void A_part_that_cannot_be_read_leaves_the_others()
        {
            string text = File.ReadAllText(CrashFile.Write("a test", new AggregateException(new Broken(), new DivideByZeroException()), _folder)!);
            Assert.Contains("Broken (0x", text);
            Assert.Contains("(could not be read)", text);
            foreach (string part in new[] { "Time: 2", "Version: ", "Graphics: ", "Thread: ", "System.DivideByZeroException" }) Assert.Contains(part, text);
        }

        [Fact]
        public void The_newest_ten_stay()
        {
            Directory.CreateDirectory(_folder);
            for (int i = 0; i < 14; i++) File.WriteAllText(Path.Combine(_folder, $"crash-20200101-0000{i:00}-000-1.txt"), "");
            File.WriteAllText(Path.Combine(_folder, "mine.txt"), "");
            // One of a clock that ran ahead: the new one stays all the same.
            File.WriteAllText(Path.Combine(_folder, "crash-29990101-000000-000-1.txt"), "");
            string path = CrashFile.Write("a test", new Loud("x"), _folder)!;
            var left = Directory.GetFiles(_folder).Select(Path.GetFileName).Order(StringComparer.Ordinal).ToArray();
            Assert.Equal(11, left.Length);
            Assert.Contains(Path.GetFileName(path), left);
            Assert.Contains("mine.txt", left);
            Assert.Contains("crash-29990101-000000-000-1.txt", left);
            Assert.Equal("crash-20200101-000006-000-1.txt", left[0]);
        }

        [Fact]
        public void A_disk_that_fails_or_does_not_answer_holds_nothing_up()
        {
            Assert.Null(CrashFile.Write("a test", new Loud("x"), null));
            Assert.Null(CrashFile.Write("a test", new Loud("x"), "no\0folder"));
            Assert.Null(CrashFile.Write("a test", new Loud("x"), _folder, (_, _) => throw new IOException("full")));
            using var never = new ManualResetEvent(false);
            Assert.Null(CrashFile.Write("a test", new Loud("x"), _folder, (_, _) => never.WaitOne(), limit: 50));
            never.Set();
            // A file where the folder should be.
            File.WriteAllText(_folder, "");
            try { Assert.Null(CrashFile.Write("a test", new Loud("x"), _folder)); }
            finally { File.Delete(_folder); }
        }
    }
}
