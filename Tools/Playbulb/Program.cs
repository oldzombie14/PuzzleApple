using System;
using System.Collections.Concurrent;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

internal static class Program
{
    static volatile BlockingCollection<string> connectedCommands;
    static volatile bool sentenceReceived;

    static int Main(string[] args)
    {
        int result = 0;
        try
        {
            if (args.Length == 3 && args[0] == "game")
            {
                int fadeMs = Math.Max(1, int.Parse(args[2]));
                Task.Run(() => Game(args[1], fadeMs));
                string line;
                while ((line = Console.ReadLine()) != null)
                {
                    if (line != "on" && line != "off") continue;
                    sentenceReceived = true;
                    var commands = connectedCommands;
                    if (commands != null) commands.Add(line);
                }
                return 0; // Closing Unity's pipe also stops discovery and any active fade.
            }
            if (args.Length > 1 || args.Length == 1 && args[0] != "test" && args[0] != "status")
                throw new ArgumentException("Usage: Playbulb.exe [test|status]");
            Console.WriteLine("Looking for PLAYBULB Sphere...");
            using (var lamp = Sphere.Open())
            {
                var original = lamp.Read();
                Console.WriteLine("Connected: {0}, FFFC WRGB = {1}", lamp.Name, BitConverter.ToString(original));
                if (args.Length == 0 || args[0] == "test") Test(lamp, original);
            }
        }
        catch (Exception error) { Console.Error.WriteLine("PLAYBULB: " + error.Message); result = 1; }
        if (args.Length == 0 && !Console.IsInputRedirected)
        {
            Console.WriteLine("Press Enter to close.");
            Console.ReadLine();
        }
        return result;
    }

    static void Verify(Sphere lamp, byte[] expected)
    {
        var actual = lamp.Read();
        if (!actual.SequenceEqual(expected))
            throw new IOException("Readback mismatch: " + BitConverter.ToString(actual) + ", expected " + BitConverter.ToString(expected));
        Console.WriteLine("Verified WRGB = " + BitConverter.ToString(actual));
    }

    static void Test(Sphere lamp, byte[] original)
    {
        var current = original;
        try
        {
            // Start with a visible change regardless of the initial color.
            var steps = original.Any(b => b != 0) ? new[] { Sphere.Dark, Sphere.White } : new[] { Sphere.White, Sphere.Dark };
            foreach (var end in steps)
            {
                // Match Chapter I's 1.4 s Fade Duration; sample the entire transition continuously.
                var clock = Stopwatch.StartNew();
                int writes = lamp.Fade(current, end, 1400, () => false, clock);
                Console.WriteLine("{0} light: {1} ms, {2} distinct WRGB writes",
                    end.Any(v => v != 0) ? "On" : "Off", clock.ElapsedMilliseconds, writes);
                Verify(lamp, end);
                Thread.Sleep(500);
                current = end;
            }
        }
        finally { lamp.Write(original); Verify(lamp, original); }
        Console.WriteLine("PASS: on, off and original color verified.");
    }

    static void Game(string initial, int fadeMs)
    {
        string lastError = null;
        while (true)
        {
            try
            {
                using (var lamp = Sphere.Open())
                {
                    var commands = new BlockingCollection<string>();
                    connectedCommands = commands;
                    var current = lamp.Read();
                    var lit = current.Any(b => b != 0) ? current : Sphere.White;
                    Console.WriteLine("Connected: " + lamp.Name);
                    if (initial != "none" && !sentenceReceived)
                    {
                        var target = initial == "on" ? lit : Sphere.Dark;
                        if (current.SequenceEqual(target)) Console.WriteLine("Opening room: already " + initial);
                        else lamp.Fade(current, target, fadeMs, () => sentenceReceived);
                    }
                    initial = "none";
                    lastError = null;
                    bool finished = true;
                    while (lamp.Connected)
                    {
                        string command;
                        if (!commands.TryTake(out command, 300)) continue;
                        var clock = Stopwatch.StartNew();
                        current = lamp.Read();
                        if (finished && current.Any(b => b != 0)) lit = current;
                        int writes = lamp.Fade(current, command == "on" ? lit : Sphere.Dark, fadeMs, () => commands.Count > 0, clock);
                        finished = commands.Count == 0;
                        if (finished) Console.WriteLine("Applied {0} light: {1} ms, {2} distinct WRGB writes",
                            command, clock.ElapsedMilliseconds, writes);
                    }
                    throw new IOException("Sphere disconnected.");
                }
            }
            catch (Exception error)
            {
                if (lastError != error.Message) Console.WriteLine("Waiting: " + error.Message);
                lastError = error.Message;
            }
            finally { connectedCommands = null; }
            Thread.Sleep(3000);
        }
    }
}
