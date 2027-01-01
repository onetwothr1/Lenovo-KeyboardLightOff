// Runs the real logic against simulated keyboards. "--hardware" also lights
// this laptop's keyboard (Auto and Levels kinds only) and turns it off for real.
using System;
using System.Collections.Generic;
using System.Threading;

class Fake
{
    public uint Type, Settings;          // 0 = the driver refuses that query
    public int Level, NotReady, Stuck;   // calls to refuse first; writes to ignore first
    public int TypeLate;                 // type queries to refuse first
    public bool IgnoresOnOff;            // like real Auto keyboards, which ignore 0x9
    public List<string> Writes = new List<string>();

    public bool Call(uint ioctl, uint cmd, out uint r)
    {
        r = 0;
        if (NotReady > 0) { NotReady--; return false; }
        if (ioctl == Backlight.IoctlSettings)
        {
            if (cmd == 0x2) { r = Settings | (Level > 0 ? 0x20u : 0); return Settings != 0; }
            Writes.Add("S" + cmd.ToString("X"));
            if (cmd == 0x9 && !IgnoresOnOff) Level = 0;
            return true;
        }
        if (Type == 0) return false;
        uint prefix = (Type & ~1u) << 3;
        if (cmd == 0x1) { if (TypeLate-- > 0) return false; r = Type; return true; }
        if (cmd == (prefix | 2)) { r = 0x10000u | (uint)Level << 1 | 1; return true; }
        Writes.Add("K" + cmd.ToString("X"));
        if ((cmd & 0xFFFF) == (prefix | 3) && Stuck-- <= 0) Level = (int)(cmd >> 16);
        return true;
    }
}

static class Tests
{
    static int failed;

    static void Check(string name, Fake f, int exit, int level, string writes, Action<Fake, int> onSecond = null)
    {
        int seconds = 0;
        string log = "";
        int code = Runner.Run(f.Call, ms => { if (ms == 1000 && onSecond != null) onSecond(f, ++seconds); }, s => log += s + " | ");
        string got = string.Join(",", f.Writes);
        bool ok = code == exit && f.Level == level && got == writes;
        if (!ok) failed++;
        Console.WriteLine("{0}  {1}: exit={2} level={3} writes=[{4}]  {5}", ok ? "ok  " : "FAIL", name, code, f.Level, got, log);
    }

    static int Main(string[] args)
    {
        Check("auto keyboard", new Fake { Type = 7, Level = 3 }, 0, 0, "K33");
        Check("auto keyboard, also has on/off", new Fake { Type = 7, Settings = 0xCFD0, Level = 3 }, 0, 0, "K33");
        Check("levels keyboard, high", new Fake { Type = 5, Level = 2 }, 0, 0, "K23");
        Check("levels keyboard, low", new Fake { Type = 5, Level = 1 }, 0, 0, "K23");
        Check("on/off keyboard", new Fake { Settings = 0x10, Level = 1 }, 0, 0, "S9");
        Check("already off", new Fake { Type = 7 }, 0, 0, "");
        Check("driver late", new Fake { Type = 7, Level = 3, NotReady = 20 }, 0, 0, "K33");
        Check("type known late", new Fake { Type = 7, Settings = 0xCFD0, Level = 3, TypeLate = 2, IgnoresOnOff = true }, 0, 0, "S9,S9,K33");
        Check("first write ignored", new Fake { Type = 7, Level = 3, Stuck = 1 }, 0, 0, "K33,K33");
        Check("no driver", new Fake { Level = 3, NotReady = 9999 }, 2, 3, "");
        Check("no backlight", new Fake { Settings = 0xCFC0 }, 2, 0, "");
        Check("unknown type is never written", new Fake { Type = 9, Level = 2 }, 2, 2, "");
        Check("auto comes back", new Fake { Type = 7, Level = 3 }, 0, 0, "K33,K33", (f, s) => { if (s == 40) f.Level = 3; });
        Check("user picks low", new Fake { Type = 7, Level = 3 }, 0, 1, "K33", (f, s) => { if (s == 40) f.Level = 1; });

        if (args.Length == 1 && args[0] == "--hardware")
        {
            uint x;
            var real = new Backlight(Program.RealDriver);
            real.Detect();
            Program.RealDriver(Backlight.IoctlKeyboard, real.Kind == Kind.Auto ? 0x30033u : 0x20023u, out x);
            Thread.Sleep(700);
            bool wasOn = real.Level() > 0;
            int code = Runner.Run(Program.RealDriver, ms => { if (ms != 1000) Thread.Sleep(ms); }, s => Console.WriteLine("hardware log: " + s));
            Thread.Sleep(700);
            bool ok = wasOn && code == 0 && real.Level() == 0;
            if (!ok) failed++;
            Console.WriteLine((ok ? "ok    " : "FAIL  ") + "hardware, " + real.Kind + " keyboard");
        }
        Console.WriteLine(failed == 0 ? "ALL PASSED" : failed + " FAILED");
        return failed;
    }
}
