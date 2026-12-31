// Remembers battery levels for 30 days and works out how long each device has left. Kept in one small file on this PC.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;

enum Power { Battery, Charging, Full, Off }

struct Sample { public DateTime At; public int Percent; public Power State; }

static class History
{
    public static string Folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "GearJuice"); // tests point this somewhere else
    public static string OldFolder = Path.Combine(Path.GetDirectoryName(Folder), "BatteryTray"); // the app's name before it was GearJuice
    static string FilePath { get { return Path.Combine(Folder, "history.txt"); } }

    static readonly TimeSpan Keep = TimeSpan.FromDays(30), Still = TimeSpan.FromMinutes(15);
    // Longer than this between two samples means the PC was asleep or the app was closed, so nothing is known about that time.
    public static readonly TimeSpan Gap = TimeSpan.FromMinutes(25);
    static readonly DateTime Epoch = new DateTime(1970, 1, 1, 0, 0, 0, DateTimeKind.Utc);

    static Dictionary<string, List<Sample>> all; static DateTime tidied;

    public static void Adopt()
    {
        string old = Path.Combine(OldFolder, "history.txt"); if (File.Exists(FilePath) || !File.Exists(old)) return;
        Directory.CreateDirectory(Folder); File.Copy(old, FilePath);
    }

    // Each line is: seconds since 1970, device, percent, state.
    static Dictionary<string, List<Sample>> All()
    {
        if (all != null) return all;
        all = new Dictionary<string, List<Sample>>();
        try
        {
            if (!File.Exists(FilePath)) return all;
            var oldest = DateTime.UtcNow - Keep; int lines = 0, kept = 0;
            foreach (var line in File.ReadLines(FilePath))
            {
                lines++; var p = line.Split('\t'); long at; int pct, state;
                if (p.Length != 4 || !long.TryParse(p[0], NumberStyles.None, CultureInfo.InvariantCulture, out at) || at > 99999999999 || !int.TryParse(p[2], out pct) || pct < 0 || pct > 100 || !int.TryParse(p[3], out state) || state < 0 || state > 3) continue;
                var s = new Sample { At = Epoch.AddSeconds(at), Percent = pct, State = (Power)state };
                if (s.At < oldest) continue;
                List(p[1]).Add(s); kept++;
            }
            foreach (var l in all.Values) l.Sort((a, b) => a.At.CompareTo(b.At));
            tidied = DateTime.UtcNow; if (lines > kept) Rewrite();
        }
        catch (IOException e) { Report.Error(e); }
        catch (UnauthorizedAccessException e) { Report.Error(e); }
        return all;
    }

    static List<Sample> List(string key)
    {
        List<Sample> l; if (!all.TryGetValue(key, out l)) all[key] = l = new List<Sample>(); return l;
    }

    static string Line(string key, Sample s) { return (long)(s.At - Epoch).TotalSeconds + "\t" + key + "\t" + s.Percent + "\t" + (int)s.State; }

    static void Rewrite()
    {
        try
        {
            Directory.CreateDirectory(Folder); string next = FilePath + ".new";
            File.WriteAllLines(next, all.SelectMany(d => d.Value.Select(s => Line(d.Key, s))), new UTF8Encoding(false));
            if (File.Exists(FilePath)) File.Replace(next, FilePath, null); else File.Move(next, FilePath);
        }
        catch (IOException e) { Report.Error(e); }
        catch (UnauthorizedAccessException e) { Report.Error(e); }
    }

    // Saves only what is new, or a reminder that nothing changed every 15 minutes.
    public static void Add(string key, DateTime now, int percent, Power state)
    {
        All(); var l = List(key);
        if (l.Count > 0)
        {
            var last = l[l.Count - 1];
            if (now < last.At) { if (last.At - now < TimeSpan.FromHours(3)) return; l.RemoveAll(s => s.At > now); } // the clock was put back
            else if (last.Percent == percent && last.State == state && (state == Power.Off || now - last.At < Still)) return;
        }
        else if (state == Power.Off) return;
        var add = new Sample { At = now, Percent = percent, State = state }; l.Add(add);
        if (l[0].At < now - Keep) l.RemoveAll(s => s.At < now - Keep);
        if (now - tidied > TimeSpan.FromDays(1)) { tidied = now; foreach (var d in all.Values) d.RemoveAll(s => s.At < now - Keep); Rewrite(); return; } // old lines leave the file too, not only the chart
        try { Directory.CreateDirectory(Folder); File.AppendAllText(FilePath, Line(key, add) + "\n"); }
        catch (IOException e) { Report.Error(e); }
        catch (UnauthorizedAccessException e) { Report.Error(e); }
    }

    public static IList<Sample> Of(string key) { All(); List<Sample> l; return all.TryGetValue(key, out l) ? l : new List<Sample>(); }

    public static void Forget(string key) { if (All().Remove(key)) Rewrite(); }
    public static void Clear() { All().Clear(); Rewrite(); }

    // ---- Working things out

    // A stretch of use, or of charging, with no unknown time in it.
    public class Run { public bool Charging; public DateTime From, To; public int First, Last; public double Hours { get { return (To - From).TotalHours; } } }

    public static List<Run> Runs(IList<Sample> l)
    {
        var res = new List<Run>(); Run run = null;
        for (int i = 0; i < l.Count; i++)
        {
            var s = l[i]; bool charging = s.State == Power.Charging || s.State == Power.Full;
            if (run != null && s.At - run.To > Gap) run = null;
            if (run != null && (s.State == Power.Off || charging != run.Charging)) { run.To = s.At; run = null; } // the old state held until now
            if (s.State == Power.Off) continue;
            if (run != null && !charging && s.Percent > run.Last + 5) run = null; // charged somewhere this app could not see
            if (run == null) res.Add(run = new Run { Charging = charging, From = s.At, First = s.Percent });
            run.To = s.At; run.Last = s.Percent;
        }
        return res;
    }

    // Percent an hour, from the newest use back, or 0 while there is too little to go on.
    static double Rate(IList<Sample> l, bool charging)
    {
        int step = 100;
        for (int i = 1; i < l.Count; i++) if (l[i].Percent != l[i - 1].Percent) step = Math.Min(step, Math.Abs(l[i].Percent - l[i - 1].Percent));
        double hours = 0, moved = 0;
        foreach (var r in Runs(l).Where(r => r.Charging == charging).Reverse())
        {
            hours += r.Hours; moved += charging ? r.Last - r.First : r.First - r.Last;
            if (moved >= 40) break;
        }
        // Some devices only report in steps of 5 or more, so wait for two of those.
        return moved >= Math.Max(3, step * 2) && hours >= (charging ? 0.1 : 0.5) ? moved / hours : 0;
    }

    // Hours of use left, or hours until full while charging. Null while still learning.
    public static double? Hours(string key, Reading now)
    {
        if (now == null || now.Label != null || now.Unknown || now.Full) return null;
        double rate = Rate(Of(key), now.Charging);
        return rate <= 0 ? (double?)null : (now.Charging ? 100 - now.Percent : now.Percent) / rate;
    }

    public static double? FullLife(string key) { double rate = Rate(Of(key), false); return rate <= 0 ? (double?)null : 100 / rate; }

    public static string Span(double hours)
    {
        if (hours < 0.75) return Math.Max(5, (int)Math.Round(hours * 12) * 5) + " min";
        int h = hours < 20 ? (int)Math.Round(hours) : hours < 200 ? (int)Math.Round(hours / 5) * 5 : 200;
        return h + (hours >= 200 ? "+" : "") + (h == 1 ? " hour" : " hours");
    }

    // For tight spaces, such as 14h or 40m.
    public static string Short(double hours) { return hours < 0.75 ? Math.Max(5, (int)Math.Round(hours * 12) * 5) + "m" : hours >= 200 ? "200h+" : (int)Math.Round(hours) + "h"; }

    // A time on the clock means more than a number of hours, but only when it is not too far off.
    public static string Until(Device d, DateTime now)
    {
        var h = Hours(d.Key, d.Last); if (!d.On || h == null || h > 12) return null;
        var t = now.AddHours(h.Value).ToLocalTime(); t = t.AddMinutes(-(t.Minute % 5)); string at = t.ToString("HH:mm") + (t.Date > now.ToLocalTime().Date ? " tomorrow" : "");
        return d.Last.Charging ? "Full at about " + at + "." : "Lasts until about " + at + " if you keep going.";
    }

    // Such as "about 14 hours left", or empty when there is nothing to say yet.
    public static string Left(Device d)
    {
        if (!d.On || d.Last == null) return "";
        var h = Hours(d.Key, d.Last); if (h == null) return "";
        return "about " + Span(h.Value) + (d.Last.Charging ? " to full" : " left");
    }
}
