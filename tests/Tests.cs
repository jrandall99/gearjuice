using System; using System.Collections.Generic; using System.Reflection; using System.Text;
class Fake : HidLink { public Func<byte[], byte[]> On; public int Asked; public override byte[] Ask(byte[] c, int t, int g, Predicate<byte[]> m) { Asked++; var r = On(c); return r != null && m(r) ? r : null; } }
static class Tests {
 static int bad; static void Eq(string n, object got, object want) { bool ok = Equals(got, want); if (!ok) bad++; Console.WriteLine((ok ? "ok   " : "FAIL ") + n + (ok ? "" : "  got " + got + " want " + want)); }
 static object Call(Type t, string m, params object[] a) { return t.GetMethod(m, BindingFlags.NonPublic | BindingFlags.Static).Invoke(null, a); }
 static string Show(object o) { var r = o as Reading; return r == null ? "none" : r == Reading.Off ? "off" : r.Text + (r.Full ? " full" : r.Charging ? " charging" : ""); }
 static byte[] Pad(int n, params byte[] b) { Array.Resize(ref b, n); return b; }
 static string Logi(int feature, byte[] battery, string name, byte type) {
  var k = new Fake { On = c => {
    var r = new byte[20]; Array.Copy(c, r, 4); int fn = c[3] >> 4;
    if (c[2] == 0 && fn == 1) { r[4] = 4; return r; }
    if (c[2] == 0) { int f = c[4] << 8 | c[5]; r[4] = (byte)(f == feature ? 6 : f == 5 ? 3 : 0); return r; }
    if (c[2] == 3) { if (fn == 0) r[4] = (byte)name.Length; if (fn == 1) { var p = Encoding.ASCII.GetBytes(name.Substring(c[4], Math.Min(16, name.Length - c[4]))); p.CopyTo(r, 4); } if (fn == 2) r[4] = type; return r; }
    if (c[2] == 6 && fn == (feature == 0x1004 ? 1 : 0)) { battery.CopyTo(r, 4); return r; } return null; } };
  var dev = Call(typeof(LogitechHidpp), "Identify", k, (byte)1, new HidInfo { Product = "USB Receiver" }); if (dev == null) return "not identified";
  var g = dev.GetType(); return g.GetField("Kind").GetValue(dev) + " " + g.GetField("Name").GetValue(dev) + " " + Show(Call(typeof(LogitechHidpp), "Battery", k, (byte)1, dev, true)); }
 static string M(string method, string via, Func<byte[], byte[]> on) { return Show(Call(typeof(Models), method, new Fake { On = on }, via)); }
 static string Table(string key, params byte[] reply) {
  foreach (var m in (System.Collections.IEnumerable)typeof(Models).GetField("list", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)) { var t = m.GetType(); if ((string)t.GetField("Key").GetValue(m) == key) return Show(((Delegate)t.GetField("Read").GetValue(m)).DynamicInvoke(new Fake { On = c => Pad(65, reply) }, "wireless")); } return "no model"; }
 static Found F(string state, int pct = 50) { return new Found { Key = "t", Name = "Test mouse", Kind = Kind.Mouse, Off = state == "off", R = state == "on" ? new Reading { Percent = pct, Via = "wireless" } : null }; }
 // Runs the engine against pretend time, so nothing here waits or touches real devices.
 static void EngineTests() {
  Settings.AppKey = @"Software\BatteryTrayTest"; Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(Settings.AppKey, false);
  try {
   var t = DateTime.Now; string state = "on"; int pct = 50, asked = 0, alerts = 0; bool plugged = true; var none = new List<Found>();
   var e = new Engine(a => { }, o => none); e.Changed += () => { }; e.Low += d => alerts++; e.Dispose();
   Func<Device> dev = () => { foreach (var d in e.Devices) return d; return null; };
   Action<ICollection<string>> check = only => { asked++; e.Apply(plugged ? new List<Found> { F(state, pct) } : new List<Found>(), only, t); };
   // Moves time on, answering as the engine would ask: a full round every 30s, and early checks when it wants them.
   DateTime round = t; Action<int> run = secs => { for (int i = 0; i < secs; i++) { t = t.AddSeconds(1); var d = dev(); if (t >= round) { round = t.AddSeconds(30); check(null); } else if (d != null && d.Plugged && d.Next != DateTime.MinValue && t >= d.Next) check(new[] { "t" }); } };
   Func<Func<bool>, int> until = done => { for (int i = 0; i < 400; i++) { if (done()) return i; run(1); } return -1; };
   run(1); Eq("device appears", dev() != null && dev().On, true);
   int slot = dev().Slot;
   state = "off"; int s1 = until(() => !dev().On); Eq("clear off is noticed within 35s (took " + s1 + ")", s1 >= 0 && s1 <= 35, true);
   state = "on"; int s2 = until(() => dev().On); Eq("back on is noticed within 13s (took " + s2 + ")", s2 >= 0 && s2 <= 13, true);
   run(31); state = "silent"; run(12); state = "on"; run(20); Eq("12s dropout is ignored", dev().On, true);
   state = "silent"; int s3 = until(() => !dev().On); Eq("silence is noticed within 60s (took " + s3 + ")", s3 >= 20 && s3 <= 60, true);
   Eq("still listed when off", dev().Plugged && dev().Status.StartsWith("Off or asleep. Last 50%"), true);
   state = "on"; run(40); plugged = false; int s4 = until(() => !dev().On); Eq("unplugged is noticed within 35s (took " + s4 + ")", s4 >= 0 && s4 <= 35, true); Eq("says not connected", dev().Status.StartsWith("Not connected"), true);
   plugged = true; run(40); Eq("same icon number after reconnecting", dev().Slot, slot);
   Settings.Save("Alerts", 1); pct = 29; run(61); Eq("one low alert only", alerts, 1); pct = 80; run(31); pct = 20; run(31); Eq("alerts again after a charge", alerts, 2);
   e.Rename(dev(), "  My mouse "); Eq("renamed", dev().Name, "My mouse"); Eq("name survives a restart", Restart("Name"), "My mouse"); Eq("last level survives a restart", Restart("Last"), "20%");
   e.Rename(dev(), ""); Eq("empty name restores the original", dev().Name, "Test mouse");
   e.Forget(dev()); Eq("forgotten", dev(), null); run(31); Eq("comes back when seen, with a new number", dev() != null && dev().Slot != slot, true);
   Settings.Save("LowAt", 900); Settings.Save("Accent", "rubbish"); Eq("silly saved number is limited", Settings.Get("LowAt"), 60); Eq("silly saved colour is ignored", Settings.Text("Accent"), "#3A6BF0");
  } finally { Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(Settings.AppKey, false); } }
 static string Restart(string what) { foreach (var d in DeviceStore.All()) return what == "Name" ? d.Name : d.Last.Text; return null; }
 static int Main() {
  Eq("logitech unified", Logi(0x1004, new byte[] { 84, 4, 0 }, "G PRO X SUPERLIGHT 2", 3), "Mouse G PRO X SUPERLIGHT 2 84%");
  Eq("logitech unified, levels only", Logi(0x1004, new byte[] { 0, 2, 0 }, "MX Keys", 0), "Keyboard MX Keys Low");
  Eq("logitech status charging", Logi(0x1000, new byte[] { 50, 30, 1 }, "M720", 3), "Mouse M720 50% charging");
  Eq("logitech voltage", Logi(0x1001, new byte[] { 0x0E, 0xEC, 0 }, "G915", 0), "Keyboard G915 about 52%");
  Eq("logitech headset adc charging", Logi(0x1F20, new byte[] { 0x10, 0x5E, 3 }, "G733", 9), "Headset G733 about 100% charging");
  Eq("logitech wired mouse is skipped", Logi(0x9999, new byte[3], "G502", 3), "not identified");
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
  EngineTests();
  Console.WriteLine(bad == 0 ? "all passed" : bad + " failed"); return bad; } }
