using System; using System.Collections.Generic; using System.Reflection; using System.Text;
class Fake : HidLink { public Func<byte[], byte[]> On; public int Asked; public override byte[] Ask(byte[] c, int t, int g, Predicate<byte[]> m) { Asked++; var r = On(c); return r != null && m(r) ? r : null; }
 // Frames that arrive by themselves, one per call, for devices that are only listened to.
 public Queue<byte[]> Sent = new Queue<byte[]>(); public override byte[] Wait(int ms, Predicate<byte[]> m) { while (Sent.Count > 0) { var r = Sent.Dequeue(); if (m(r)) return r; } return null; } }
static partial class Tests {
 static int bad; static void Eq(string n, object got, object want) { bool ok = Equals(got, want); if (!ok) bad++; Console.WriteLine((ok ? "ok   " : "FAIL ") + n + (ok ? "" : "  got " + got + " want " + want)); }
 static object Call(Type t, string m, params object[] a) { return t.GetMethod(m, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, a); }
 static string Show(object o) { var r = o as Reading; return r == null ? "none" : r == Reading.Off ? "off" : (r.Unknown ? "unknown" : r.Text) + (r.Full ? " full" : r.Charging ? " charging" : ""); }
 static byte[] Pad(int n, params byte[] b) { Array.Resize(ref b, n); return b; }
 static string Logi(int feature, byte[] battery, string name, byte type, Func<byte[], bool> lost = null) {
  var k = new Fake { On = c => { if (lost != null && lost(c)) return null;
    var r = new byte[20]; Array.Copy(c, r, 4); int fn = c[3] >> 4;
    if (c[2] == 0 && fn == 1) { r[4] = 4; return r; }
    if (c[2] == 0) { int f = c[4] << 8 | c[5]; r[4] = (byte)(f == feature ? 6 : f == 5 ? 3 : 0); return r; }
    if (c[2] == 3) { if (fn == 0) r[4] = (byte)name.Length; if (fn == 1) { var p = Encoding.ASCII.GetBytes(name.Substring(c[4], Math.Min(16, name.Length - c[4]))); p.CopyTo(r, 4); } if (fn == 2) r[4] = type; return r; }
    if (c[2] == 6 && fn == (feature == 0x1004 ? 1 : 0)) { battery.CopyTo(r, 4); return r; } return null; } };
  var dev = Call(typeof(LogitechHidpp), "Identify", k, (byte)1, new HidInfo { Product = "USB Receiver" }); if (dev == null) return "not identified";
  var g = dev.GetType(); if ((int)g.GetField("Feature").GetValue(dev) == 0) return "no battery"; return g.GetField("Kind").GetValue(dev) + " " + g.GetField("Name").GetValue(dev) + " " + Show(Call(typeof(LogitechHidpp), "Battery", k, (byte)1, dev, true)); }
 static string M(string method, string via, Func<byte[], byte[]> on) { return Show(Call(typeof(Models), method, new Fake { On = on }, via)); }
 static string Table(string key, params byte[] reply) {
  foreach (var m in (System.Collections.IEnumerable)typeof(Models).GetField("list", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)) { var t = m.GetType(); if ((string)t.GetField("Key").GetValue(m) == key) return Show(((Delegate)t.GetField("Read").GetValue(m)).DynamicInvoke(new Fake { On = c => Pad(65, reply) }, "wireless")); } return "no model"; }
 // Runs the real engine against pretend time and a pretend device, so nothing here waits or touches hardware.
 class World {
  public DateTime Now = new DateTime(2030, 1, 1, 12, 0, 0, DateTimeKind.Utc); public string State = "on"; public int Pct = 50, Asked, Full, Alerts; public bool Plugged = true, Listed = true, Hang, Idle, Unknown, Charging; public Notice Said; public Engine E;
  public World() {
   E = new Engine(a => a(), only => { Asked++; if (only == null) Full++; var l = new List<Found>(); if (Plugged && Listed) l.Add(F()); return l; }, a => { if (!Hang) a(); });
   E.Clock = () => Now; E.Present = usb => Plugged && usb == 7; E.Changed += () => { }; E.Notify += (d, n) => { Alerts++; Said = n; }; }
  Found F() { return new Found { Key = "t", Name = "Test mouse", Kind = Kind.Mouse, Usb = 7, Off = State == "off", R = State == "on" ? new Reading { Percent = Unknown ? 0 : Pct, Unknown = Unknown, Charging = Unknown || Charging, Via = "wireless" } : null }; }
  public Device D { get { foreach (var d in E.Devices) return d; return null; } }
  public void Run(int secs) { for (int i = 0; i < secs; i += 2) { Now = Now.AddSeconds(2); E.Tick(Now, Idle); } } // the app ticks every 2 seconds
  public int Until(Func<bool> done) { for (int i = 0; i < 900; i += 2) { if (done()) return i; Run(2); } return -1; } }
 static void Within(string n, int took, int min, int max) { Eq(n + " (" + took + ", allowed " + min + " to " + max + ")", took >= min && took <= max, true); }
 static void EngineTests() {
  Settings.AppKey = @"Software\GearJuiceTest"; Settings.RunKey = @"Software\GearJuiceTest\Run"; Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(Settings.AppKey, false);
  try {
   var w = new World(); w.Run(2); Eq("device appears", w.D != null && w.D.On, true); int slot = w.D.Slot;
   w.State = "off"; Within("clear off is noticed", w.Until(() => !w.D.On), 2, 36);
   w.State = "on"; Within("back on is noticed", w.Until(() => w.D.On), 2, 14);
   w.Run(32); w.State = "silent"; w.Run(12); w.State = "on"; w.Run(20); Eq("12s dropout is ignored", w.D.On, true);
   w.State = "silent"; Within("silence is noticed", w.Until(() => !w.D.On), 24, 64);
   Eq("still listed when off", w.D.Plugged && w.D.Status.StartsWith("Off or asleep. Last 50%"), true);
   w.State = "on"; w.Run(40); w.Plugged = false; Within("unplugged is noticed", w.Until(() => !w.D.On), 2, 36); Eq("says not connected", w.D.Status.StartsWith("Not connected"), true);
   w.Plugged = true; w.Run(40); Eq("same icon number after reconnecting", w.D.Slot, slot);
   w.Run(60); w.Full = w.Asked = 0; w.Run(600); Within("checks in 10 minutes of use", w.Asked, 19, 21);
   w.Idle = true; w.Run(600); w.Full = w.Asked = 0; w.Run(3600); Within("checks in an hour away from the PC", w.Asked, 11, 13);
   w.State = "off"; w.Run(700); w.Asked = 0; w.Run(3600); Within("the same with the device off", w.Asked, 11, 13);
   w.Idle = false; w.State = "on"; w.Run(2); Eq("catches up at once when someone is back", w.D.On, true);
   w.Run(60); w.Now = w.Now.AddHours(-1); w.Asked = 0; w.Run(600); Within("checks in 10 minutes after the clock goes back", w.Asked, 19, 21);
   w.State = "off"; Within("off is still noticed after that", w.Until(() => !w.D.On), 2, 36); w.State = "on"; w.Run(60);
   w.Listed = false; w.Run(120); Eq("not found but dongle present counts as off, not unplugged", !w.D.On && w.D.Plugged, true); w.Asked = 0; w.Run(120); Eq("and is asked again often", w.Asked >= 9, true); w.Listed = true; Within("so it is quickly back", w.Until(() => w.D.On), 2, 14);
   w.Hang = true; Within("a call that never returns does not leave old numbers", w.Until(() => !w.D.On), 120, 480); w.Hang = false;
   w = new World(); w.Run(60); Settings.Save("Alerts", 1); w.Pct = 29; w.Run(120); Eq("one low alert only", w.Alerts, 1); w.Pct = 80; w.Run(32); w.Pct = 20; w.Run(32); Eq("alerts again after a charge", w.Alerts, 2);
   w.Pct = 14; w.Run(32); Eq("warns again when nearly empty", w.Alerts + " " + w.Said, "3 VeryLow"); w.Pct = 13; w.Run(120); Eq("but only once", w.Alerts, 3);
   w.Charging = true; w.Pct = 99; w.Run(32); w.Pct = 100; w.Run(32); Eq("silent about a full battery unless asked", w.Alerts, 3); w.Pct = 99; w.Run(32); Settings.Save("AlertFull", 1); w.Pct = 100; w.Run(90); Eq("says so once when asked", w.Alerts + " " + w.Said, "4 Full");
   w.Charging = false; w.Pct = 14; w.Run(32); Eq("one warning, not two, when it drops straight to nearly empty", w.Alerts + " " + w.Said, "5 VeryLow"); w.Pct = 20; w.Run(32);
   w.Unknown = true; w.Run(32); Eq("charging without a level keeps the last one", w.D.Status, "20%, charging"); w.Unknown = false; w.Run(32);
   w.E.Rename(w.D, "  My mouse "); Eq("renamed", w.D.Name, "My mouse"); Eq("name survives a restart", new World().D.Name, "My mouse"); Eq("last level survives a restart", new World().D.Last.Text, "20%");
   var again = new World { Listed = false }; again.Run(2); Eq("after a restart, an off device with its dongle in is off, not unplugged", again.D.Status.StartsWith("Off or asleep"), true);
   w.E.Rename(w.D, ""); Eq("empty name restores the original", w.D.Name, "Test mouse");
   w.State = "off"; w.Run(60); w.E.Forget(w.D); w.Run(120); Eq("forgotten while off stays forgotten", w.D, null); again = new World { State = "off" }; again.Run(60); Eq("also after a restart", again.D, null);
   w.State = "on"; w.Run(32); Eq("comes back once switched on, with a new number", w.D != null && w.D.Slot != slot, true); w.State = "off"; w.Run(60); Eq("and is then listed when off", w.D != null, true);
   Settings.Save("LowAt", 900); Settings.Save("Accent", "rubbish"); Eq("silly saved number is limited", Settings.Get("LowAt"), 60); Eq("silly saved colour is ignored", Settings.Text("Accent"), "#FF7A00");
   Settings.RepairStartup(); Eq("startup stays off if it was off", Settings.Startup, false);
   using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(Settings.RunKey)) { k.SetValue("GearJuice", "\"C:\\Old\\GearJuice.exe\""); Settings.RepairStartup(); Eq("startup follows the app when it is moved", k.GetValue("GearJuice"), "\"" + System.Windows.Forms.Application.ExecutablePath + "\" --startup"); }
   var user = Microsoft.Win32.Registry.CurrentUser; string mine = Settings.AppKey; Settings.OldKey = mine + "Old"; string kept = Settings.RunKey; Settings.RunKey = mine + "Run";
   try { Settings.AppKey = mine + "New"; user.DeleteSubKeyTree(Settings.AppKey, false); Settings.Adopt(false); Eq("nothing to take over", user.OpenSubKey(Settings.AppKey), null);
    using (var k = user.CreateSubKey(Settings.OldKey + "\\Devices\\x")) k.SetValue("Alias", "My mouse"); using (var k = user.CreateSubKey(Settings.OldKey)) { k.SetValue("LowAt", 44); k.SetValue("Startup", 1); } using (var k = user.CreateSubKey(Settings.RunKey)) k.SetValue("BatteryTray", "old");
    Settings.Adopt(false); using (var k = user.OpenSubKey(Settings.AppKey)) Eq("settings come over from Battery Tray", k.GetValue("LowAt") + ", " + k.OpenSubKey("Devices\\x").GetValue("Alias"), "44, My mouse"); using (var k = user.OpenSubKey(Settings.RunKey)) Eq("only the new name starts with Windows", string.Join(",", k.GetValueNames()), "GearJuice");
    using (var k = user.CreateSubKey(Settings.OldKey)) k.SetValue("LowAt", 12); Settings.Adopt(false); using (var k = user.OpenSubKey(Settings.AppKey)) Eq("and only once", k.GetValue("LowAt"), 44); using (var k = user.OpenSubKey(Settings.OldKey)) Eq("the old settings are left alone", k.GetValue("LowAt"), 12);
    user.DeleteSubKeyTree(Settings.AppKey); Settings.Adopt(true); using (var k = user.OpenSubKey(Settings.AppKey)) Eq("the Store version still counts as a first run", k.GetValue("Startup") + "|" + k.GetValue("LowAt"), "|12"); }
   finally { foreach (var n in new[] { "New", "Old", "Run" }) user.DeleteSubKeyTree(mine + n, false); Settings.AppKey = mine; Settings.RunKey = kept; }
  } finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(Settings.AppKey, false); } }
 // A pretend Razer device that checks the request like a real one: right number, right checksum, busy at first.
 static string RazerRead(byte wants, int busy, byte level, byte failure) {
  typeof(Razer).GetField("send", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, (Func<HidInfo, byte[], Predicate<byte[]>, byte[]>)((d, q, done) => {
   byte sum = 0; for (int i = 3; i < 89; i++) sum ^= q[i];
   for (int i = 0; i < 4; i++) { var r = (byte[])q.Clone(); r[1] = q[2] != wants || sum != q[89] || q[6] != 2 || q[7] != 7 ? (byte)5 : i < busy ? (byte)1 : failure != 0 ? failure : (byte)2; if (r[1] == 2) r[10] = q[8] == 0x80 ? level : q[8] == 0x84 ? (byte)1 : (byte)99; if (done(r)) return r; } return null; }));
  var hid = new List<HidInfo> { new HidInfo { Vid = 0x1532, Pid = razerPid, Feature = 91, Product = "Razer Test Mouse", Path = "x" } }; foreach (var f in Razer.Read(hid, new HashSet<int>(), null)) return f.Kind + " " + Show(f.R); return "none"; }
 static int razerPid = 1;
 static string Pad5(bool five, bool usb, int at, byte value, byte id) { var b = new byte[usb ? 64 : 78]; b[0] = id; for (int i = 1; i < b.Length; i++) b[i] = 0xF9; b[at] = value; return Show(Call(typeof(PlayStation), "Parse", b, five, usb)); }
 // Feeds in made-up days of use and checks the answers against what was fed in.
 static Reading At(int pct, bool charging = false) { return new Reading { Percent = pct, Charging = charging }; }
 static void Use(string key, ref DateTime t, double hours, double from, double perHour, int step, Power state) {
  for (double h = 0; h <= hours + 1e-9; h += 1 / 60.0) { double p = from + perHour * h; History.Add(key, t.AddHours(h), Math.Max(0, Math.Min(100, (int)(Math.Ceiling(p / step - 1e-6) * step))), state); } t = t.AddHours(hours); }
 static void Near(string n, double? got, double want, double within) { Eq(n + " (" + (got == null ? "nothing" : got.Value.ToString("0.0")) + ", want " + want + ")", got != null && Math.Abs(got.Value - want) <= within, true); }
 static void HistoryTests() {
  string dir = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "GearJuiceHistoryTest"); History.Folder = dir; History.Clear();
  var start = DateTime.UtcNow.AddDays(-12); var t = start;
  Eq("nothing known at first", History.Hours("a", At(80)), null);
  Use("a", ref t, 0.5, 100, -5, 1, Power.Battery); Eq("too little use to say", History.Hours("a", At(98)), null);
  Use("a", ref t, 5.5, 97.5, -5, 1, Power.Battery); Near("steady use of 5% an hour", History.Hours("a", At(70)), 14, 0.7);
  History.Add("a", t, 70, Power.Off); t = t.AddHours(40); Use("a", ref t, 4, 70, -5, 1, Power.Battery); Near("two nights off are not counted as use", History.Hours("a", At(50)), 10, 0.6);
  t = t.AddHours(30); Use("a", ref t, 2, 30, -5, 1, Power.Battery); Near("nor is time with the PC asleep", History.Hours("a", At(20)), 4, 0.3);
  Use("a", ref t, 1.5, 20, 40, 1, Power.Charging); Near("time to full", History.Hours("a", At(80, true)), 0.5, 0.05); Near("charging does not upset time left", History.Hours("a", At(80)), 16, 1);
  Use("b", ref t, 10, 100, -4, 5, Power.Battery); Near("a device that reports in steps of 5", History.Hours("b", At(60)), 15, 2);
  Use("c", ref t, 1.2, 100, -4, 5, Power.Battery); Eq("one step of 5 is not enough to go on", History.Hours("c", At(95)), null);
  Use("d", ref t, 6, 100, -10, 1, Power.Battery); Use("d", ref t, 12, 100, -4, 1, Power.Battery); Near("recent use counts, older use fades", History.Hours("d", At(52)), 13, 1);
  var runs = History.Runs(History.Of("a")); Eq("one charge found", runs.FindAll(r => r.Charging).Count, 1); Eq("it ran from 20 to 80", runs.Find(r => r.Charging).First + "-" + runs.Find(r => r.Charging).Last, "20-80");
  int n = History.Of("a").Count; typeof(History).GetField("all", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null); Eq("survives a restart", History.Of("a").Count, n);
  string file = System.IO.Path.Combine(dir, "history.txt"); System.IO.File.AppendAllText(file, "rubbish\n1\t2\n99999999999999999999\ta\t5\t0\n5\ta\t500\t9\n"); typeof(History).GetField("all", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null); Eq("damaged lines are skipped", History.Of("a").Count, n);
  var gone = DateTime.UtcNow.AddDays(-31); long secs = (long)(gone - new DateTime(1970, 1, 1)).TotalSeconds; System.IO.File.AppendAllText(file, secs + "\ta\t77\t0\n"); typeof(History).GetField("all", BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, null); History.Of("a"); Eq("anything over 30 days leaves the file at start", System.IO.File.ReadAllText(file).Contains(secs + "\ta"), false);
  int before = System.IO.File.ReadAllLines(file).Length; History.Add("b", DateTime.UtcNow.AddDays(29), 50, Power.Battery); Eq("and once a day after that", System.IO.File.ReadAllLines(file).Length < before / 2, true);
  string was = History.OldFolder; History.OldFolder = dir; History.Folder = dir + "3"; History.Adopt(); Eq("history comes over from Battery Tray", System.IO.File.Exists(System.IO.Path.Combine(dir + "3", "history.txt")), true); System.IO.Directory.Delete(dir + "3", true); History.OldFolder = was; History.Folder = dir;
  History.Forget("a"); Eq("forgetting removes it from the file", System.IO.File.ReadAllText(file).Contains("\ta\t"), false); Eq("and leaves the others", History.Of("b").Count > 0, true);
  Eq("rough levels get no estimate", History.Hours("b", new Reading { Percent = 50, Label = "Medium" }), null); Eq("wording", History.Span(0.3) + ", " + History.Span(1.2) + ", " + History.Span(47) + ", " + History.Span(400), "20 min, 1 hour, 45 hours, 200+ hours");
  System.IO.Directory.Delete(dir, true); History.Folder = dir + "2"; History.Clear(); }
 static int Main() {
  Eq("logitech unified", Logi(0x1004, new byte[] { 84, 4, 0 }, "G PRO X SUPERLIGHT 2", 3), "Mouse G PRO X SUPERLIGHT 2 84%");
  Eq("logitech unified, levels only", Logi(0x1004, new byte[] { 0, 2, 0 }, "MX Keys", 0), "Keyboard MX Keys Low");
  Eq("logitech status on battery", Logi(0x1000, new byte[] { 50, 30, 0 }, "M720", 3), "Mouse M720 50%");
  Eq("logitech status charging has no level", Logi(0x1000, new byte[] { 0, 0, 1 }, "M720", 3), "Mouse M720 unknown charging"); Eq("logitech status fully charged", Logi(0x1000, new byte[] { 0, 0, 3 }, "M720", 3), "Mouse M720 100% full");
  Eq("logitech lost name packet is not guessed at", Logi(0x1004, new byte[] { 84, 4, 0 }, "G PRO X SUPERLIGHT 2", 3, c => c[2] == 3 && c[3] >> 4 == 1 && c[4] == 16), "not identified");
  Eq("logitech lost lookup is not guessed at", Logi(0x1004, new byte[] { 84, 4, 0 }, "G PRO X", 3, c => c[2] == 0 && c[5] == 5), "not identified");
  Eq("logitech voltage", Logi(0x1001, new byte[] { 0x0E, 0xEC, 0 }, "G915", 0), "Keyboard G915 about 52%");
  Eq("logitech headset adc charging", Logi(0x1F20, new byte[] { 0x10, 0x5E, 3 }, "G733", 9), "Headset G733 about 100% charging");
  Eq("logitech wired mouse is skipped", Logi(0x9999, new byte[3], "G502", 3), "no battery");
  Eq("steelseries mouse", M("SteelMouse", "wireless", c => Pad(65, 0, 0xD2, 0x0E)), "65%");
  Eq("steelseries mouse charging", M("SteelMouse", "cable", c => Pad(65, 0, 0x92, 0x90)), "75% charging");
  Eq("hyperx keyboard", M("HyperX", "wireless", c => Pad(64, 0x51, 2, 0x61, 0, 0x18, 0, 0xB3, 0x10)), "97%");
  Eq("hyperx nobody behind dongle", M("HyperX", "wireless", c => Pad(64, 0x51, 2, 0, 0, 0, 0, 0, 0)), "off");
  Eq("hyperx cloud 2", M("CloudII", "wireless", c => c[3] == 2 ? Pad(20, 6, 0xFF, 0xBB, 2, 0, 0x0F, 0xA0, 77) : Pad(20, 6, 0xFF, 0xBB, 3, 1)), "77% charging");
  Eq("hyperx cloud 3s", M("CloudIIIS", "wireless", c => Pad(64, 0x0C, 2, 3, 1, 0, c[5], (byte)(c[5] == 2 ? 2 : c[5] == 6 ? 88 : 0))), "88%");
  Eq("corsair, microphone up", M("CorsairVoid", "wireless", c => Pad(64, 0x64, 0, 0x80 | 55, 0, 1)), "55%");
  Eq("logitech pro x 2", M("ProX2", "wireless", c => Pad(64, 0x51, 0x0B, 0, 3, 0x10, 0, 6, 0, 4, 0x0A, 0x44, 0x44, 0)), "68%");
  Eq("nova 7, five levels", Table("1038-2202", 0, 0xB0, 0, 3, 3), "75%"); Eq("nova 7, off", Table("1038-2202", 0, 0xB0, 0, 3, 0), "off");
  Eq("nova 7 gen 2 charging", Table("1038-227e", 0, 0xB0, 0, 41, 1), "41% charging"); Eq("nova 5", Table("1038-2232", 0, 0xB0, 0, 0, 63, 0), "63%");
  Eq("arctis 1", Table("1038-12b3", 6, 0x12, 3, 58), "58%"); Eq("impossible level refused", Table("1038-12b3", 6, 0x12, 3, 200), "none");
  Eq("headset refuses when off", M("ProX2", "wireless", c => Pad(64, 0x51, 5, 0, 0xFF, 3, 0x1A, 0x0B)), "off");
  Eq("nova 7 unanswered model", M("SteelMouse", "wireless", c => null), "none");
  Eq("pro x 2 on its charging cable", M("ProX2", "cable", c => c[3] == 0 ? Pad(64, 0x51, 6, 0, 0, 0x0A, 4, 0, 2) : c[3] == 4 ? Pad(64, 0x51, 6, 0, 4, 0x0A, 80, 80, 2) : null), "80% charging");
  Eq("razer, keyboard number", RazerRead(0x9F, 0, 128, 0), "Mouse 50% charging"); razerPid = 2; Eq("razer, slow to answer", RazerRead(0x1F, 3, 255, 0), "Mouse 100% charging");
  razerPid = 3; Eq("razer, asleep", RazerRead(0x3F, 0, 0, 4), "none"); Eq("razer, found as soon as it wakes", RazerRead(0x3F, 0, 204, 0), "Mouse 80% charging");
  razerPid = 4; Eq("razer, no battery", RazerRead(0x55, 0, 9, 0), "none"); Eq("razer, not asked again for a while", RazerRead(0x1F, 0, 204, 0), "none"); Razer.Rescan(); Eq("razer, asked again on refresh", RazerRead(0x1F, 0, 204, 0), "Mouse 80% charging");
  Eq("ps5 cable", Pad5(true, true, 53, 0x17, 1), "70% charging"); Eq("ps5 bluetooth", Pad5(true, false, 54, 0x08, 0x31), "80%"); Eq("ps4 cable", Pad5(false, true, 30, 0x1B, 1), "100% full"); Eq("ps4 bluetooth", Pad5(false, false, 32, 0x05, 0x11), "50%"); Eq("ps5 short report has no battery", Pad5(true, false, 54, 0x08, 1), "none");
  var bar = new List<Room.Span> { new Room.Span { From = 1300, To = 1900 }, new Room.Span { From = 2500, To = 2900, Tray = true } }; Func<List<Room.Span>, int, int?> put = (t, need) => { int fresh = 0; return Room.Place(t, 0, 3000, 2500, need, need, 10, ref fresh); };
  Eq("a dragged strip shows after a restart, with no search done", Strip.Knows(2950, false, false, 0), true); Eq("one that places itself waits for the search", Strip.Knows(int.MinValue, false, false, 0) + "," + Strip.Knows(int.MinValue, true, true, 0) + "," + Strip.Knows(int.MinValue, true, false, 0) + "," + Strip.Knows(int.MinValue, true, true, 3), "False,False,True,True");
  Eq("strip goes left of the clock icons", put(bar, 300), 2190); Eq("or in the biggest space when that is too small", put(bar, 700), 590); bar[1] = new Room.Span { From = 1950, To = 2400, Tray = true }; Eq("or right of them when they were moved", put(bar, 300), 2440); Eq("nowhere when it is full", put(bar, 1400), null); Eq("trusts Windows when nothing can be read", put(new List<Room.Span>(), 300), 2190);
  var mid = new List<Room.Span> { new Room.Span { From = 1457, To = 2383 }, new Room.Span { From = 2531, To = 2849, Tray = true } }; int side = 0; Func<int, int, int?> go = (need, full) => Room.Place(mid, 0, 3840, 3352, need, full, 9, ref side);
  Eq("strip leaves room for a device that is off", go(114, 171) + " side " + side, "2885 side 2"); Eq("stays there with every device on", go(165, 165), 2885); Eq("and when one goes off again", go(114, 171), 2885);
  mid[0] = new Room.Span { From = 1424, To = 2350 }; mid[1] = new Room.Span { From = 2498, To = 2816, Tray = true }; Eq("moves along with the clock", go(114, 171), 2852);
  side = 1; Eq("on the left it keeps its right edge", go(100, 100) + "," + go(114, 114), "2389,2375"); Eq("and only leaves when it does not fit", go(165, 165) + " side " + side, "2852 side 2"); side = 0; Eq("takes a tight space if nothing holds them all", Room.Place(mid, 1424, 2816, 3352, 114, 5000, 9, ref side) + " side " + side, "2375 side 1");
  DeviceTests(); HistoryTests(); EngineTests(); System.IO.Directory.Delete(History.Folder, true);
  Console.WriteLine(bad == 0 ? "all passed" : bad + " failed"); return bad; } }
