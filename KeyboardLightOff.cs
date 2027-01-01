// KeyboardLightOff - turns the keyboard backlight off when a Lenovo laptop starts.
//
// Some Lenovo laptops switch the backlight on at every boot and have no setting to
// stop it. Fn keys are handled by firmware and cannot be simulated, so this asks the
// Lenovo power driver (ACPIVPC, \\.\EnergyDrv) for the same result directly.
//
// Three kinds of keyboard are known:
//   Auto    off / low / high / auto
//   Levels  off / low / high
//   OnOff   off / on
// Nothing is ever written unless the driver reports one of these.
using System;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using Microsoft.Win32.SafeHandles;

public enum Kind { None, OnOff, Levels, Auto }

// Sends one command to the driver. Returns false when the driver is missing or refuses.
public delegate bool Driver(uint ioctl, uint command, out uint result);

public sealed class Backlight
{
    public const uint IoctlKeyboard = 0x83102144;
    public const uint IoctlSettings = 0x831020E8;
    public const int AutoLevel = 3;

    readonly Driver driver;
    public Kind Kind { get; private set; }
    // What the driver answered, for the log and for bug reports.
    public string Raw { get; private set; }

    public Backlight(Driver driver) { this.driver = driver; Raw = "not asked"; }

    public bool Detect()
    {
        uint type, settings;
        bool hasType = driver(IoctlKeyboard, 0x1, out type);
        bool hasSettings = driver(IoctlSettings, 0x2, out settings);
        Raw = "type=" + (hasType ? "0x" + type.ToString("X") : "none") +
              " settings=" + (hasSettings ? "0x" + settings.ToString("X") : "none");

        if (hasType && type == 0x7) Kind = Kind.Auto;
        else if (hasType && type == 0x5) Kind = Kind.Levels;
        else if (hasSettings && (settings & 0x10) != 0) Kind = Kind.OnOff;
        else Kind = Kind.None;
        return Kind != Kind.None;
    }

    // 0 is off. -1 means it could not be read.
    public int Level()
    {
        uint v;
        if (Kind == Kind.OnOff)
            return driver(IoctlSettings, 0x2, out v) ? ((v & 0x20) != 0 ? 1 : 0) : -1;
        if (Kind == Kind.None || !driver(IoctlKeyboard, Prefix | 0x2, out v) || (v & 1) == 0) return -1;
        return (int)((v & 0xFFFF) >> 1);
    }

    public bool TurnOff()
    {
        uint ignored;
        if (Kind == Kind.None) return false;
        bool sent = Kind == Kind.OnOff
            ? driver(IoctlSettings, 0x9, out ignored)
            : driver(IoctlKeyboard, Prefix | 0x3, out ignored);
        return sent && Level() == 0;
    }

    uint Prefix { get { return Kind == Kind.Auto ? 0x30u : 0x20u; } }
}

public static class Runner
{
    public static int Run(Driver driver, Action<int> sleep, Action<string> log)
    {
        var light = new Backlight(driver);

        // Right after boot the driver may not be ready yet: wait up to 30 seconds.
        // The kind is asked again every time, in case an early answer was incomplete.
        int before = -1;
        bool off = false;
        for (int i = 0; i < 60 && !off; i++)
        {
            if (i > 0) sleep(500);
            if (!light.Detect()) continue;
            int now = light.Level();
            if (now < 0) continue;
            if (before < 0) before = now;
            off = now == 0 || light.TurnOff();
        }

        if (light.Kind == Kind.None)
        {
            log("not supported (" + light.Raw + ")");
            return 2;
        }
        log(string.Format("{0}: level {1} -> {2}, {3} ({4})", light.Kind, before, light.Level(), off ? "ok" : "FAILED", light.Raw));
        if (!off) return 1;

        // Lenovo software may bring back "auto", the boot default, a little later.
        // Low and high are left alone because only the user picks them. Keyboards
        // without "auto" give no way to tell the two apart, so they are not watched.
        if (light.Kind != Kind.Auto) return 0;
        int again = 0;
        for (int i = 0; i < 120; i++)
        {
            sleep(1000);
            if (light.Level() == Backlight.AutoLevel && light.TurnOff()) again++;
        }
        if (again > 0) log(string.Format("auto came back, turned off again {0}x, level {1}", again, light.Level()));
        return 0;
    }
}

public static class Program
{
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern SafeFileHandle CreateFile(string name, uint access, uint share, IntPtr sec, uint disposition, uint flags, IntPtr template);

    [DllImport("kernel32.dll", SetLastError = true)]
    static extern bool DeviceIoControl(SafeFileHandle h, uint code, ref uint input, int inSize, out uint output, int outSize, out int returned, IntPtr overlapped);

    public static bool RealDriver(uint ioctl, uint command, out uint result)
    {
        result = 0;
        using (var h = CreateFile(@"\\.\EnergyDrv", 0xC0000000, 3, IntPtr.Zero, 3, 0x80, IntPtr.Zero))
        {
            int n;
            return !h.IsInvalid && DeviceIoControl(h, ioctl, ref command, 4, out result, 4, out n, IntPtr.Zero) && n == 4;
        }
    }

    // --check only reads: it logs what the driver says and returns 0 if supported, 2 if not.
    static int Main(string[] args)
    {
        if (args.Length == 1 && args[0] == "--check")
        {
            var light = new Backlight(RealDriver);
            light.Detect();
            Log("check: " + light.Kind + " (" + light.Raw + ")");
            return light.Kind == Kind.None ? 2 : 0;
        }

        bool first;
        using (new Mutex(true, @"Local\KeyboardLightOff", out first))
            return first ? Runner.Run(RealDriver, Thread.Sleep, Log) : 0;
    }

    // Keeps the last 50 lines.
    static void Log(string text)
    {
        try
        {
            string path = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "log.txt");
            string[] old = File.Exists(path) ? File.ReadAllLines(path, Encoding.UTF8) : new string[0];
            int keep = Math.Min(old.Length, 49);
            var lines = new string[keep + 1];
            Array.Copy(old, old.Length - keep, lines, 0, keep);
            lines[keep] = DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss") + "  " + text;
            File.WriteAllLines(path, lines, new UTF8Encoding(true));
        }
        catch (IOException) { }
        catch (UnauthorizedAccessException) { }
    }
}
