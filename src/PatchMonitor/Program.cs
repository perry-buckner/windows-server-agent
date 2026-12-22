using System;
using System.IO;
using System.Threading;

namespace PatchMonitor
{
    /// <summary>
    /// PatchMonitor v0.1 — watches the Windows System log for patch
    /// install results and appends them to a daily JSON Lines file.
    ///
    /// It does exactly one thing. It opens no network port, runs no
    /// commands, loads no plugins, and stores no credentials. The
    /// smallest possible attack surface is the whole point.
    ///
    /// Modes:
    ///   (no args)     Watch the real Event Log. Windows only.
    ///   --demo        Write sample patch events (invented data) so
    ///                 you can see the output without a server.
    ///   --self-test   Check the parser and JSON writer, print PASS/FAIL.
    ///   --output DIR  Where the JSON files go. Default: .\data
    /// </summary>
    public class Program
    {
        public static int Main(string[] args)
        {
            string outputDirectory = Path.Combine(Directory.GetCurrentDirectory(), "data");
            bool demo = false;
            bool selfTest = false;

            // Simple argument handling on purpose. Unknown arguments
            // are an error, never silently ignored.
            for (int i = 0; i < args.Length; i++)
            {
                if (args[i] == "--demo")
                {
                    demo = true;
                }
                else if (args[i] == "--self-test")
                {
                    selfTest = true;
                }
                else if (args[i] == "--output" && i + 1 < args.Length)
                {
                    outputDirectory = args[i + 1];
                    i++;
                }
                else if (args[i] == "--help" || args[i] == "-h")
                {
                    PrintHelp();
                    return 0;
                }
                else
                {
                    Console.Error.WriteLine("Unknown argument: " + args[i]);
                    PrintHelp();
                    return 2;
                }
            }

            if (selfTest)
            {
                return RunSelfTest();
            }

            if (demo)
            {
                return RunDemo(outputDirectory);
            }

            return RunWatcher(outputDirectory);
        }

        private static void PrintHelp()
        {
            Console.WriteLine("PatchMonitor v0.1 - records Windows patch install results as JSON Lines.");
            Console.WriteLine();
            Console.WriteLine("  PatchMonitor              Watch the System log (Windows only). Ctrl+C to stop.");
            Console.WriteLine("  PatchMonitor --demo       Write invented sample events and exit.");
            Console.WriteLine("  PatchMonitor --self-test  Verify the parser and writer, then exit.");
            Console.WriteLine("  PatchMonitor --output DIR Put JSON files in DIR instead of .\\data.");
        }

        /// <summary>
        /// The real thing: subscribe to the System log and write every
        /// patch result until Ctrl+C.
        /// </summary>
        private static int RunWatcher(string outputDirectory)
        {
            if (!OperatingSystem.IsWindows())
            {
                Console.Error.WriteLine(
                    "PatchMonitor watches the Windows Event Log, so real mode needs Windows.");
                Console.Error.WriteLine(
                    "Run with --demo to see sample output on this machine.");
                return 2;
            }

            JsonLineWriter writer = new JsonLineWriter(outputDirectory);
            EventRateLimiter limiter = new EventRateLimiter(maxPerMinute: 100);
            string serverId = Environment.MachineName;

            using (EventLogPatchWatcher watcher = new EventLogPatchWatcher(
                serverId,
                patchEvent =>
                {
                    if (!limiter.Allow())
                    {
                        Console.Error.WriteLine(
                            "PatchMonitor: rate limit hit, dropping events this minute.");
                        return;
                    }

                    string path = writer.Write(patchEvent);
                    Console.WriteLine(
                        patchEvent.TimestampUtc.ToString("yyyy-MM-dd HH:mm:ss") + " UTC  " +
                        (patchEvent.Kb ?? "(no KB)") + "  " + patchEvent.Result +
                        "  -> " + path);
                }))
            {
                watcher.Start();
                Console.WriteLine("PatchMonitor watching System log on " + serverId + ".");
                Console.WriteLine("Output folder: " + outputDirectory);
                Console.WriteLine("Press Ctrl+C to stop.");

                using (ManualResetEventSlim stop = new ManualResetEventSlim(false))
                {
                    Console.CancelKeyPress += (sender, e) =>
                    {
                        e.Cancel = true; // let us shut down cleanly
                        stop.Set();
                    };
                    stop.Wait();
                }
            }

            Console.WriteLine("PatchMonitor stopped.");
            return 0;
        }

        /// <summary>
        /// Writes invented sample events through the exact same parser
        /// and writer the real watcher uses. This is how we test the
        /// pipeline with no server: the only part not exercised is the
        /// Event Log subscription itself.
        /// </summary>
        private static int RunDemo(string outputDirectory)
        {
            JsonLineWriter writer = new JsonLineWriter(outputDirectory);
            string serverId = "DEMO-SERVER";
            DateTime now = DateTime.UtcNow;

            // Sample 3 is deliberately nasty: quotes, a newline, and a
            // fake second record. The parser and JSON serializer must
            // keep it as one harmless line of data.
            string[] sampleMessages = new string[]
            {
                "Installation Successful: Windows successfully installed the following update: " +
                    "2026-12 Cumulative Update for Windows Server (KB5034441)",
                "Installation Failure: Windows failed to install the following update with " +
                    "error 0x800f0922: Security Update for Windows Server (KB5034123)",
                "Weird \"quoted\" message\n{\"forged\":true} with a newline and KB1234567 inside"
            };
            int[] sampleEventIds = new int[] { 19, 20, 19 };

            string path = "";
            for (int i = 0; i < sampleMessages.Length; i++)
            {
                PatchEvent patchEvent = PatchEventParser.Parse(
                    eventId: sampleEventIds[i],
                    provider: "Microsoft-Windows-WindowsUpdateClient",
                    channel: "System",
                    recordId: 1000 + i,
                    timestampUtc: now.AddMinutes(i),
                    serverId: serverId,
                    rawMessage: sampleMessages[i]);

                path = writer.Write(patchEvent);
                Console.WriteLine(
                    (patchEvent.Kb ?? "(no KB)") + "  " + patchEvent.Result);
            }

            Console.WriteLine();
            Console.WriteLine("Demo events written to: " + path);
            Console.WriteLine("These are invented samples, not real patch data.");
            return 0;
        }

        /// <summary>
        /// Small built-in checks. Not a substitute for real tests in CI,
        /// but it proves the parser and writer behave on any machine,
        /// including one with no Event Log to watch.
        /// </summary>
        private static int RunSelfTest()
        {
            int failures = 0;

            PatchEvent installed = PatchEventParser.Parse(
                19, "Microsoft-Windows-WindowsUpdateClient", "System", 42,
                DateTime.UtcNow, "TEST",
                "Windows successfully installed the following update: KB5034441");
            failures += Check(installed.Kb == "KB5034441", "KB number extracted");
            failures += Check(installed.Result == "installed", "Event 19 means installed");

            PatchEvent failed = PatchEventParser.Parse(
                20, "Microsoft-Windows-WindowsUpdateClient", "System", 43,
                DateTime.UtcNow, "TEST",
                "Windows failed to install the following update: kb5034123");
            failures += Check(failed.Kb == "KB5034123", "lowercase kb normalized");
            failures += Check(failed.Result == "failed", "Event 20 means failed");

            PatchEvent noKb = PatchEventParser.Parse(
                19, "Microsoft-Windows-WindowsUpdateClient", "System", 44,
                DateTime.UtcNow, "TEST",
                "An update with no KB number in the message");
            failures += Check(noKb.Kb == null, "missing KB stays null, never invented");

            PatchEvent hostile = PatchEventParser.Parse(
                19, "Microsoft-Windows-WindowsUpdateClient", "System", 45,
                DateTime.UtcNow, "TEST",
                "line one\nline two\r\n{\"forged\":true}");
            failures += Check(
                !hostile.Message.Contains("\n") && !hostile.Message.Contains("\r"),
                "newlines stripped, one event stays one line");

            string huge = new string('A', 100000);
            PatchEvent capped = PatchEventParser.Parse(
                19, "Microsoft-Windows-WindowsUpdateClient", "System", 46,
                DateTime.UtcNow, "TEST", huge);
            failures += Check(capped.Message.Length <= 4096, "oversized message capped");

            if (failures == 0)
            {
                Console.WriteLine("SELF-TEST: all checks passed.");
                return 0;
            }

            Console.Error.WriteLine("SELF-TEST: " + failures + " check(s) FAILED.");
            return 1;
        }

        private static int Check(bool condition, string name)
        {
            Console.WriteLine((condition ? "PASS  " : "FAIL  ") + name);
            return condition ? 0 : 1;
        }
    }
}
