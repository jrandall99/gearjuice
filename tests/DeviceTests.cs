// Simulated devices for the families that have a file of their own. Each pretend device only answers the exact documented
// question, so these also check what is sent. Every family is tried with a good reply, a short or wrong one, off, charging,
// and with something unrelated that must be left alone.
using System; using System.Collections.Generic; using System.Linq; using System.Reflection;
static partial class Tests {
 static string who; static bool remember; // who answered in the last lookup, and whether the next one still knows what earlier ones learnt
 static readonly List<string> touched = new List<string>(), sent = new List<string>();
 static byte[] H(string hex, int length = 0) { var b = hex.Split(' ').Select(x => Convert.ToByte(x, 16)).ToArray(); if (length > 0) Array.Resize(ref b, length); return b; }
 static string Hex(byte[] b) { return BitConverter.ToString(b).Replace('-', ' ').ToLowerInvariant(); }
 static HidInfo Hid1(int vid, int pid, int mi, int page, int size, string product = "", int feature = 0) { return new HidInfo { Vid = vid, Pid = pid, Mi = mi, Page = page, Usage = 1, In = size, Out = size, Feature = feature, Product = product, Path = vid.ToString("x4") + pid.ToString("x4") + mi + page.ToString("x4") }; }
 static void Swap(Type t, string field, object value) { t.GetField(field, BindingFlags.NonPublic | BindingFlags.Static).SetValue(null, value); }
 static string Say(IEnumerable<Found> all) { var l = all.Select(f => (f.R != null ? Show(f.R) : f.Off ? "off" : f.Readable ? "none" : "unreadable")).ToList(); return l.Count == 0 ? "not listed" : string.Join(", ", l); }
 // Runs the real lookup, with a pretend device that answers with whatever starts the same as the question sent.
 static string Dev(HidInfo d, string only, params string[] talk) { return Dev(new[] { d }, only, talk); }
 static string Dev(HidInfo[] all, string only, params string[] talk) {
  touched.Clear(); sent.Clear(); var turn = new Dictionary<string, int>();
  if (!remember) foreach (string memory in new[] { "behind", "pairs" }) ((System.Collections.IDictionary)typeof(Models).GetField(memory, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)).Clear();
  Swap(typeof(Models), "open", (Func<HidInfo, HidLink>)(d => { touched.Add(d.Path); return new Fake { On = c => { sent.Add(Hex(c)); string said = Hex(c);
   var mine = Enumerable.Range(0, talk.Length / 2).Where(i => said == talk[i * 2] || talk[i * 2].EndsWith("..") && said.StartsWith(talk[i * 2].TrimEnd('.', ' '))).Select(i => talk[i * 2 + 1]).ToList(); if (mine.Count == 0) return null;
   int n; turn.TryGetValue(said, out n); turn[said] = n + 1; var a = mine[Math.Min(n, mine.Count - 1)]; return a.StartsWith("short ") ? H(a.Substring(6)) : H(a, d.In); } }; }));
  var found = Models.Read(all.ToList(), new HashSet<int>(), only == null ? null : new[] { only }).ToList(); who = string.Join(", ", found.Select(f => f.Key + " " + f.Name + " " + f.Kind)); return Say(found); }
 static void Alone(string name, params HidInfo[] d) { string got = Dev(d, null); Eq(name + " is left alone", got.Replace("none", "not listed") + ", opened " + touched.Count, "not listed, opened 0"); }

 static void DeviceTests() {
  var keep = new[] { Tuple.Create(typeof(Models), "open"), Tuple.Create(typeof(PageMice), "send"), Tuple.Create(typeof(AttackShark), "open"), Tuple.Create(typeof(Nintendo), "open") }.Select(t => Tuple.Create(t.Item1, t.Item2, t.Item1.GetField(t.Item2, BindingFlags.NonPublic | BindingFlags.Static).GetValue(null))).ToList();
  try { TableTests(); CorsairTests(); CorsairNameTests(); AsusTests(); AsusPairTests(); CompxTests(); HyperXTests(); SteelTests(); RazerHeadsetTests(); PageTests(); SharkTests(); SwitchTests(); }
  finally { foreach (var k in keep) Swap(k.Item1, k.Item2, k.Item3); } }

 // Mistakes in the tables themselves: a key used twice, or a USB ID claimed by two entries.
 static void TableTests() {
  var keys = new List<string>(); var ids = new List<string>();
  Func<object, string, object> field = (o, n) => o.GetType().GetField(n).GetValue(o);
  foreach (object m in (System.Collections.IEnumerable)typeof(Models).GetField("list", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)) { if (field(m, "Paired") == null || (int)field(m, "Dongle") != 0x1ACE || (string)field(m, "Key") == "0b05-1ace") keys.Add((string)field(m, "Key")); // the rest are the same devices again, behind a receiver
   foreach (string n in new[] { "Cable", "Dongle" }) if ((int)field(m, n) != 0 && !(bool)field(m, "Shared")) ids.Add(((int)field(m, "Vid")).ToString("x4") + ":" + ((int)field(m, n)).ToString("x4")); }
  foreach (object m in (System.Collections.IEnumerable)typeof(PageMice).GetField("list", BindingFlags.NonPublic | BindingFlags.Static).GetValue(null)) { keys.Add((string)field(m, "Key"));
   foreach (int p in ((int[])field(m, "Dongles")).Concat(new[] { (int)field(m, "Cable") }).Where(p => p != 0)) ids.Add(((int)field(m, "Vid")).ToString("x4") + ":" + p.ToString("x4")); }
  Eq("every key is used once", string.Join(" ", keys.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key)), "");
  Eq("every USB ID belongs to one device", string.Join(" ", ids.GroupBy(k => k).Where(g => g.Count() > 1).Select(g => g.Key)), ""); }

 static void CorsairTests() {
  var dongle = Hid1(0x1B1C, 0x1B7F, 1, 0xFF42, 65); var cable = Hid1(0x1B1C, 0x1B7E, 1, 0xFF42, 65); var any = Hid1(0x1B1C, 0x1BDC, 1, 0xFF42, 65);
  const string link = "00 08 02 36", level = "00 09 02 0f", power = "00 09 02 10", refused = "00 01 02 05";
  Eq("corsair mouse", Dev(dongle, null, link, "00 00 02 00 02", level, "00 01 02 00 ac 03", power, "00 01 02 00 02"), "94%");
  Eq("corsair, only reads are sent", sent.All(s => s.Split(' ')[2] == "02"), true);
  Eq("corsair charging", Dev(dongle, null, link, "00 00 02 00 02", level, "00 01 02 00 26 02", power, "00 01 02 00 01"), "55% charging");
  Eq("corsair full", Dev(cable, null, "00 08 02 0f", "00 00 02 00 e8 03", "00 08 02 10", "00 00 02 00 03"), "100% full");
  Eq("corsair, a stuck 100% on the cable is not believed", Dev(cable, null, "00 08 02 0f", "00 00 02 00 e8 03", "00 08 02 10", "00 00 02 00 01"), "unknown charging");
  Eq("corsair with replaceable batteries", Dev(dongle, null, link, "00 00 02 00 02", level, "00 01 02 00 f4 01", power, refused), "50%");
  Eq("corsair off", Dev(dongle, null, link, "00 00 02 00 00"), "off"); Eq("corsair silent", Dev(dongle, null), "none");
  Eq("corsair, someone else's answer in between", Dev(dongle, null, level, "00 01 02 00 02", level, "00 01 02 00 ac 03", level, "00 01 02 00 b0 03"), "94%");
  Eq("corsair, levels that never agree", Dev(dongle, null, level, "00 01 02 00 ac 03", level, "00 01 02 00 64 00", level, "00 01 02 00 2c 01", level, "00 01 02 00 58 02"), "none");
  Eq("corsair short reply", Dev(dongle, null, level, "short 00 01 02 00"), "none"); Eq("corsair refusal with old bytes behind it", Dev(dongle, null, level, "00 01 02 05 ac 03"), "none"); Eq("corsair, a power state is not a level", Dev(dongle, null, level, "00 01 02 00 02"), "none"); Eq("corsair impossible level", Dev(dongle, null, level, "00 01 02 00 ff ff"), "none");
  Eq("corsair shared dongle, second place", Dev(any, null, link, "00 00 02 00 04", "00 0a 02 0f", "00 02 02 00 bc 02", "00 0a 02 10", "00 02 02 00 02"), "70%");
  Eq("corsair, empty places are not asked for a level", string.Join(" ", sent.Where(s => s.EndsWith("0f")).Distinct()), "00 09 02 0f 00 0a 02 0f"); Eq("corsair shared dongle with nothing on", Dev(any, null, link, "00 00 02 00 00"), "not listed"); Eq("but a known one is off", Dev(any, "1b1c-1bdc-1", link, "00 00 02 00 00"), "off");
  var hs = Hid1(0x1B1C, 0x0A6B, 3, 0xFF42, 64);
  Eq("corsair headset", Dev(hs, null, "02 09 02 0f", "01 01 02 00 ca 03", "02 09 02 10", "01 01 02 00 02"), "97%"); Eq("corsair headset, volume wheel is not an answer", Dev(hs, null, "02 09 02 0f", "0e 01 02 00 ca 03"), "none");
  Eq("corsair headset charging on its cable", Dev(Hid1(0x1B1C, 0x0A62, 3, 0xFF42, 64), null, "02 08 02 0f", "01 00 02 00 84 03", "02 08 02 10", "01 00 02 00 01"), "90% charging");
  Eq("corsair headset that only answers as if behind a dongle", Dev(Hid1(0x1B1C, 0x0A3D, 3, 0xFF42, 64), null, "02 08 02 0f", "01 00 02 05", "02 09 02 0f", "01 01 02 00 84 03", "02 09 02 10", "01 01 02 00 02"), "90%");
  Alone("a wired corsair keyboard", Hid1(0x1B1C, 0x1B2D, 1, 0xFF42, 65)); Alone("another channel of the same corsair dongle", Hid1(0x1B1C, 0x1BDC, 2, 0xFF42, 65)); }

 static void CorsairNameTests() {
  var any = Hid1(0x1B1C, 0x1BDC, 1, 0xFF42, 65); const string link = "00 08 02 36", level = "00 09 02 0f", power = "00 09 02 10", product = "00 09 02 12";
  Func<string[], string[]> on = more => new[] { link, "00 00 02 00 02", level, "00 01 02 00 ac 03", power, "00 01 02 00 02" }.Concat(more).ToArray();
  Eq("corsair shared dongle, level with a name", Dev(any, null, on(new[] { product, "00 01 02 00 f1 1b" })), "94%"); Eq("corsair shared dongle, the name", who, "1b1c-1bf1 Corsair M75 Wireless Mouse");
  Eq("corsair names, only these are asked", string.Join("|", sent.Distinct()), string.Join("|", link, level, power, product));
  Dev(any, null, on(new[] { product, "00 01 02 00 ab 1b" })); Eq("corsair keyboard on a shared dongle", who, "1b1c-1bab Corsair K100 Air Wireless Keyboard");
  Dev(any, null, on(new[] { product, "00 01 02 00 08 2b" })); Eq("corsair, second number of the same mouse", who, "1b1c-1bf1 Corsair M75 Wireless Mouse");
  Dev(any, null, on(new[] { product, "00 01 02 00 fb 1b" })); Eq("corsair, a mouse only known by its number", who, "1b1c-1bfb Corsair M55 Wireless Mouse");
  const string plain = "1b1c-1bdc-1 Corsair wireless device Other";
  Eq("corsair, unknown number still has a level", Dev(any, null, on(new[] { product, "00 01 02 00 99 2b" })), "94%"); Eq("corsair, unknown number has no name", who, plain);
  Eq("corsair, no such property still has a level", Dev(any, null, on(new[] { product, "00 01 02 05 f1 1b" })), "94%"); Eq("corsair, a refusal is not a name", who, plain);
  Dev(any, null, on(new string[0])); Eq("corsair, silence is not a name", who, plain); Dev(any, null, on(new[] { product, "short 00 01 02 00" })); Eq("corsair, a short name reply", who, plain);
  Dev(any, null, on(new[] { product, "00 01 02 00 ac 03", product, "00 01 02 00 f1 1b" })); Eq("corsair, someone else's answer before the name", who, "1b1c-1bf1 Corsair M75 Wireless Mouse");
  Dev(any, null, on(new[] { product, "00 02 02 00 f1 1b" })); Eq("corsair, another place's name", who, plain);
  Eq("corsair two on one dongle", Dev(any, null, link, "00 00 02 00 06", level, "00 01 02 00 ac 03", product, "00 01 02 00 f1 1b", "00 0a 02 0f", "00 02 02 00 f4 01", "00 0a 02 12", "00 02 02 00 ab 1b"), "94%, 50%"); Eq("corsair two on one dongle, names", who, "1b1c-1bf1 Corsair M75 Wireless Mouse, 1b1c-1bab Corsair K100 Air Wireless Keyboard");
  Eq("corsair, known by name after a restart", Dev(any, "1b1c-1bf1", on(new[] { product, "00 01 02 00 f1 1b" })).Split(',')[0], "94%"); Eq("corsair, found under its own key", who.StartsWith("1b1c-1bf1 "), true);
  remember = true; try {
   Eq("corsair, switched off later", Dev(any, "1b1c-1bf1", link, "00 00 02 00 00").Split(',')[0], "off"); Eq("corsair, still named when off", who.StartsWith("1b1c-1bf1 Corsair M75 Wireless Mouse"), true);
   Dev(any, null, on(new string[0])); Eq("corsair, keeps its name when it does not say", who, "1b1c-1bf1 Corsair M75 Wireless Mouse");
   Dev(any, null, on(new[] { product, "00 01 02 00 b2 1b" })); Eq("corsair, another mouse in the same place", who, "1b1c-1bb2 Corsair Darkstar Wireless Mouse");
   Dev(any, null, on(new[] { product, "00 01 02 00 99 2b" })); Eq("corsair, an unknown one in the same place", who, plain);
   Dev(any, null, on(new[] { product, "00 01 02 00 f1 1b" })); Dev(any, null, on(new[] { product, "00 01 02 05" })); Eq("corsair, one that will not say in the same place", who, plain); }
  finally { remember = false; }
  Dev(Hid1(0x1B1C, 0x1B7F, 1, 0xFF42, 65), null, on(new[] { product, "00 01 02 00 f1 1b" })); Eq("corsair, a mouse with its own dongle is not asked who it is", sent.Contains(product), false); }

 static HidInfo Part(int col, int page, string receiver = "8&2a1b3c&0") { var d = Hid1(0x0B05, 0x1ACE, 2, page, 64); d.Path = "\\\\?\\hid#vid_0b05&pid_1ace&mi_02&col0" + col + "#" + receiver + "&000" + col + "#{x}"; return d; }
 static HidInfo[] Omni(string receiver = "8&2a1b3c&0") { return new[] { Part(1, 0xFF02, receiver), Part(2, 0xFF00, receiver), Part(3, 0xFF01, receiver) }; }
 static void AsusPairTests() {
  const string list = "01 a0 00", mouse = "03 12 07", key = "02 12 01", falchion = "01 a0 00 01 00 06 1b 02 04", both = "01 a0 00 02 00 85 1a 02 04 18 1b 03 04";
  Eq("asus keyboard on the shared receiver", Dev(Omni(), null, list, falchion, key, "02 12 01 00 00 00 08 00 00 00 00 50"), "80%"); Eq("asus keyboard on the shared receiver, the name", who, "0b05-1b04 ASUS ROG Falchion RX Low Profile Keyboard"); Eq("asus receiver without a mouse, the mouse is not asked", sent.Contains(mouse), false);
  Eq("asus receiver with both", Dev(Omni(), null, list, both, key, "02 12 01 00 00 00 40 00 00 01", mouse, "03 12 07 00 00 32"), "50%, 64% charging"); Eq("asus receiver with both, names", who, "0b05-1b16 ASUS ROG Keris II Ace Mouse, 0b05-1a85 ASUS ROG Azoth Keyboard");
  Eq("asus receiver, nothing else is sent", string.Join("|", sent.OrderBy(x => x)), string.Join("|", list, key, mouse));
  Eq("asus receiver, both asleep", Dev(Omni(), null, list, both, key, "02 ff aa", mouse, "03 ff aa"), "not listed"); Eq("asus receiver, a known keyboard asleep", Dev(Omni(), "0b05-1a85", list, both, key, "02 ff aa"), "none"); Eq("asus receiver, only the keyboard was asked", sent.Contains(mouse), false);
  Eq("asus keyboard, short reply", Dev(Omni(), null, list, both, key, "short 02 12 01 00 00 00 40"), "not listed"); Eq("asus keyboard, impossible level", Dev(Omni(), null, list, both, key, "02 12 01 00 00 00 c8"), "not listed");
  Eq("asus receiver, unknown keyboard", Dev(Omni(), null, list, "01 a0 00 01 00 99 1f 02 04", key, "02 12 01 00 00 00 40"), "not listed"); Eq("asus receiver, an unknown keyboard is not asked", sent.Contains(key), false);
  Eq("asus receiver, unknown mouse", Dev(Omni(), null, list, "01 a0 00 01 00 99 1f 03 04", mouse, "03 12 07 00 00 32"), "50%"); Eq("asus receiver, unknown mouse has no name", who, "0b05-1ace ASUS ROG mouse Mouse");
  foreach (var no in new[] { Tuple.Create("refused", "01 ff aa"), Tuple.Create("short", "short 01 a0 00 01 00"), Tuple.Create("wrong", "01 a1 00 01 00 85 1a 02 04"), Tuple.Create("empty", "01 a0 00 00 00") }) {
   Eq("asus list " + no.Item1 + ", the mouse still has a level", Dev(Omni(), null, list, no.Item2, mouse, "03 12 07 00 00 32", key, "02 12 01 00 00 00 40"), "50%"); Eq("asus list " + no.Item1 + ", no name and no keyboard", who + sent.Contains(key), "0b05-1ace ASUS ROG mouse MouseFalse"); }
  // Two receivers, one with each device: the mouse is only asked on the one that lists it.
  Eq("asus, two receivers", Dev(Omni().Concat(Omni("8&77aa11&0")).ToArray(), null, list, falchion, list, "01 a0 00 01 00 18 1b 03 04", mouse, "03 12 07 00 00 32", key, "02 12 01 00 00 00 08 00 00 00 00 50"), "50%, 80%"); Eq("asus, two receivers, each part is matched to its own list", string.Join(" ", touched.Select(t => t.Split('#')[1].Substring(24) + "/" + t.Split('#')[2].Substring(2, 6))), "col01/2a1b3c col01/77aa11 col03/77aa11 col02/2a1b3c");
  remember = true; try { Eq("asus list, busy later", Dev(Omni(), null, key, "02 12 01 00 00 00 08 00 00 00 00 50"), "80%"); Eq("asus list, busy later, same name", who, "0b05-1b04 ASUS ROG Falchion RX Low Profile Keyboard"); Eq("asus list, refused later", Dev(Omni(), null, list, "01 ff aa", key, "02 12 01 00 00 00 08 00 00 00 00 50"), "80%"); Eq("asus list, cut short later", Dev(Omni(), null, list, "short 01 a0 00 01 00", key, "02 12 01 00 00 00 08 00 00 00 00 50"), "80%"); } finally { remember = false; }
  var cable = Hid1(0x0B05, 0x1B16, 0, 0xFF01, 65); Eq("asus, the same mouse on its cable", Dev(cable, null, "00 12 07", "00 12 07 00 00 4c 00 00 65 00 01"), "76% charging"); Eq("asus, the same key on its cable", who, "0b05-1b16 ASUS ROG Keris II Ace Mouse"); }

 static void AsusTests() {
  var mouse = Hid1(0x0B05, 0x1A94, 0, 0xFF01, 65); const string ask = "00 12 07", key = "00 12 01";
  Eq("asus mouse", Dev(mouse, null, ask, "00 12 07 00 00 4c 00 00 55 00 00"), "76%"); Eq("asus asks nothing else", string.Join("|", sent.Distinct()), ask);
  Eq("asus mouse charging", Dev(mouse, null, ask, "00 12 07 00 00 4c 00 00 65 00 01"), "76% charging");
  Eq("asus older mouse, quarters", Dev(Hid1(0x0B05, 0x1960, 0, 0xFF01, 65), null, ask, "00 12 07 00 00 03"), "about 75%"); Eq("asus older mouse, impossible quarter", Dev(Hid1(0x0B05, 0x1960, 0, 0xFF01, 65), null, ask, "00 12 07 00 00 37"), "none");
  Eq("asus asleep", Dev(mouse, null, ask, "00 ff aa"), "none"); Eq("asus zero means asleep", Dev(mouse, null, ask, "00 12 07 00 00 00"), "none");
  Eq("asus short reply", Dev(mouse, null, ask, "short 00 12 07 00 00 4c"), "none"); Eq("asus reply to something else", Dev(mouse, null, ask, "00 12 00 00 00 4c"), "none"); Eq("asus impossible level", Dev(mouse, null, ask, "00 12 07 00 00 c8"), "none");
  Eq("asus keyboard", Dev(Hid1(0x0B05, 0x1A85, 1, 0xFF00, 65), null, key, "00 12 01 00 00 00 40"), "64%"); Eq("asus keyboard charging", Dev(Hid1(0x0B05, 0x1A85, 1, 0xFF00, 65), null, key, "00 12 01 00 00 00 40 00 00 01"), "64% charging");
  Eq("asus falchion", Dev(Hid1(0x0B05, 0x193E, 1, 0xFF00, 65), null, key, "00 12 01 00 00 00 08 00 00 00 00 50"), "80%");
  var omni = Hid1(0x0B05, 0x1ACE, 2, 0xFF01, 64); Eq("asus shared receiver", Dev(omni, null, "03 12 07", "03 12 07 00 00 32"), "50%"); Eq("asus shared receiver without a mouse", Dev(omni, null, "03 12 07", "03 ff aa"), "not listed"); Eq("but a known one is asleep", Dev(omni, "0b05-1ace", "03 12 07", "03 ff aa"), "none");
  Alone("a wired asus mouse", Hid1(0x0B05, 0x195C, 0, 0xFF01, 65)); Alone("asus motherboard lighting", Hid1(0x0B05, 0x19AF, 2, 0xFF72, 65)); Alone("the keyboard side of the shared receiver", Hid1(0x0B05, 0x1ACE, 2, 0xFF00, 64)); }

 static void CompxTests() {
  var d = Hid1(0x3554, 0xF508, 1, 0xFF02, 17); const string link = "08 03 00 00 00 00 00 00 00 00 00 00 00 00 00 00 4a", ask = "08 04 00 00 00 00 00 00 00 00 00 00 00 00 00 00 49", there = "08 03 00 00 00 01 01 00 00 00 00 00 00 00 00 00 48";
  Eq("compx mouse", Dev(d, null, link, there, ask, "08 04 00 00 00 02 2d 00 0e 67 00 00 00 00 00 00 a5"), "45%"); Eq("compx asks for the link, then the level", string.Join("|", sent), link + "|" + ask);
  Eq("compx charging", Dev(d, null, link, there, ask, "08 04 00 00 00 02 2d 01 0e 67 00 00 00 00 00 00 a4"), "45% charging"); Eq("compx full", Dev(d, null, ask, "08 04 00 00 00 02 64 02 10 04 00 00 00 00 00 00 cd"), "100% full");
  Eq("compx off, though the dongle remembers a level", Dev(d, null, link, "08 03 00 00 00 01 00 00 00 00 00 00 00 00 00 00 49", ask, "08 04 00 00 00 02 2d 00 0e 67 00 00 00 00 00 00 a5"), "off"); Eq("compx asleep", Dev(d, null), "none");
  Eq("compx bad check byte", Dev(d, null, ask, "08 04 00 00 00 02 2d 00 0e 67 00 00 00 00 00 00 a6"), "none"); Eq("compx short reply", Dev(d, null, ask, "short 08 04 00 00 00 02 2d"), "none"); Eq("compx refusal", Dev(d, null, ask, "08 04 01 00 00 00 2d 00 00 00 00 00 00 00 00 00 1b"), "none"); Eq("compx impossible level", Dev(d, null, ask, "08 04 00 00 00 02 c8 00 00 00 00 00 00 00 00 00 7f"), "none");
  Alone("the 20 byte channel next to it", Hid1(0x3554, 0xF508, 1, 0xFF02, 20)); Alone("a compx keyboard", Hid1(0x3554, 0xFA09, 1, 0xFF02, 20)); }

 static void HyperXTests() {
  var c3 = Hid1(0x03F0, 0x05B7, 3, 0xFF13, 62);
  Eq("cloud 3", Dev(c3, null, "66 82", "66 82 01", "66 89", "66 89 0e d7 30", "66 8a", "66 8a 00"), "48%"); Eq("cloud 3 charging, told unasked", Dev(c3, null, "66 82", "66 0b 01", "66 89", "66 0d 0e d7 30", "66 8a", "66 0c 01"), "48% charging");
  Eq("cloud 3 off", Dev(c3, null, "66 82", "66 82 00"), "off"); Eq("cloud 3 silent", Dev(c3, null), "none"); Eq("cloud 3 without a level yet", Dev(c3, null, "66 82", "66 82 01", "66 89", "66 89 00 00 30"), "none"); Eq("cloud 3 short reply", Dev(c3, null, "66 82", "short 66 82 01"), "none");
  var c2 = Hid1(0x0951, 0x1718, 0, 0xFF13, 62); const string pre = "06 00 02 00 9a 00 00 68 4a 8e 0a 00 00 00 bb ";
  Eq("first cloud 2", Dev(c2, null, pre + "02", "0b 00 bb 02 00 0f a0 4d", pre + "03", "0b 00 bb 03 00"), "77%"); Eq("first cloud 2 charging", Dev(c2, null, pre + "02", "0b 00 bb 02 00 0f a0 4d", pre + "03", "0b 00 bb 03 01"), "77% charging"); Eq("first cloud 2 off", Dev(c2, null), "none"); Eq("first cloud 2, mute button is not an answer", Dev(c2, null, pre + "02", "0b 00 bb 08 01 00 00 4d"), "none");
  var fl = Hid1(0x0951, 0x1723, 3, 0xFFA0, 20); Eq("cloud flight", Dev(fl, null, "21 ff 05", "21 ff 05 0e ec"), "about 52%"); Eq("cloud flight charging", Dev(fl, null, "21 ff 05", "21 ff 05 10 40"), "unknown charging"); Eq("cloud flight off", Dev(fl, null, "21 ff 05", "21 ff 05 00 00"), "none");
  Eq("cloud 3s, other dongle", Dev(Hid1(0x03F0, 0x06BE, 3, 0x01C0, 64), null, "0c 02 03 01 00 02", "0c 02 03 01 00 02 02", "0c 02 03 01 00 06", "0c 02 03 01 00 06 27", "0c 02 03 01 00 48", "0c 02 03 01 00 48 01"), "39% charging");
  Eq("cloud stinger 2", Dev(Hid1(0x03F0, 0x0D93, 0, 0xFF90, 20), null, "06 ff bb 02", "06 ff bb 02 00 0f a0 3c", "06 ff bb 03", "06 ff bb 03 00"), "60%");
  var h2 = Hid1(0x03F0, 0x0F98, 2, 0xFF00, 64); Eq("haste 2", Dev(h2, null, "52 01", "53 01 01", "50 02", "51 02 36 00 1a 00 00 0f"), "54%"); Eq("haste 2 full", Dev(h2, null, "52 01", "53 01 01", "50 02", "51 02 64 02 1a 00 60 10"), "100% full"); Eq("haste 2 asleep", Dev(h2, null, "52 01", "53 01 00"), "off"); Eq("and is not asked further", sent.Contains("50 02"), false);
  Eq("haste 2 acknowledgement is not an answer", Dev(h2, null, "52 01", "ff 52 01", "50 02", "ff 50 02"), "none");
  var h1 = Hid1(0x03F0, 0x028E, 2, 0xFF00, 65); Eq("haste", Dev(h1, null, "00 46", "00 46 00 00 01 01", "00 51", "00 51 00 00 02 4b 00"), "75%"); Eq("haste asleep", Dev(h1, null, "00 46", "00 46 00 00 01 00"), "off"); Eq("haste on its cable", Dev(Hid1(0x03F0, 0x048E, 2, 0xFF00, 65), null, "00 51", "00 51 00 00 02 ff 00"), "unknown charging"); Eq("haste charging", Dev(Hid1(0x03F0, 0x048E, 2, 0xFF00, 65), null, "00 51", "00 51 00 00 02 4b 01"), "75% charging"); Eq("haste short reply", Dev(h1, null, "00 46", "short 00 46 00"), "none");
  Alone("a wired hyperx headset", Hid1(0x0951, 0x16A4, 3, 0xFF13, 62)); Alone("an hp printer", Hid1(0x03F0, 0x1234, 2, 0xFF00, 64)); }

 static void SteelTests() {
  var a = Hid1(0x1038, 0x1890, 3, 0xFFC0, 65);
  Eq("aerox 3 gen 2", Dev(a, null, "00 d2", "00 d2 00 4b"), "75%"); Eq("aerox 3 gen 2 charging", Dev(Hid1(0x1038, 0x1892, 3, 0xFFC0, 65), null, "00 92", "00 92 01 4b"), "75% charging"); Eq("aerox 3 gen 2, level not known yet", Dev(a, null, "00 d2", "00 d2 01 ff"), "unknown charging"); Eq("aerox 3 gen 2, not known and not charging", Dev(a, null, "00 d2", "00 d2 00 ff"), "none");
  Eq("aerox 3 gen 2 off", Dev(a, null, "00 d2", "00 40 ff"), "off"); Eq("aerox 3 gen 2 silent", Dev(a, null), "none"); Eq("aerox 3 gen 2 short reply", Dev(a, null, "00 d2", "short 00 d2"), "none");
  var k = Hid1(0x1038, 0x1644, 3, 0xFFC0, 65); Eq("apex pro", Dev(k, null, "00 d2", "00 d2 0e"), "65%"); Eq("apex pro charging", Dev(k, null, "00 d2", "00 d2 90"), "75% charging"); Eq("apex pro off", Dev(k, null), "none");
  var g = Hid1(0x1038, 0x230A, 3, 0xFFC0, 65); Eq("gamebuds, the emptier one", Dev(g, null, "00 b0", "00 b0 00 00 03 03 50 3c"), "60%"); Eq("gamebuds, one in the case", Dev(g, null, "00 b0", "00 b0 00 00 02 03 00 3c"), "60%"); Eq("gamebuds, both in the case", Dev(g, null, "00 b0", "00 b0 00 00 02 02 00 00"), "off"); Eq("gamebuds short reply", Dev(g, null, "00 b0", "short 00 b0 00 00 03"), "none");
  var e = Hid1(0x1038, 0x2244, 3, 0xFFC0, 64); Eq("nova elite", Dev(e, null, "01 b0", "01 b0 00 00 00 00 1f 00 00 00 00 00 00 00 08 08"), "31%"); Eq("nova elite charging", Dev(e, null, "01 b0", "01 b0 00 00 00 00 1f 00 00 00 00 00 00 00 02 02"), "31% charging"); Eq("nova elite off", Dev(e, null, "01 b0", "01 b0 00 00 00 00 1f 00 00 00 00 00 00 00 01 01"), "off"); Eq("nova elite off, shown as empty", Dev(e, null, "01 b0", "01 b0 00 00 00 00 00 00 00 00 00 00 00 00 08 08"), "off");
  var p = Hid1(0x1038, 0x225D, 4, 0xFFC0, 64); Eq("nova pro, newer base", Dev(p, null, "06 b0", "06 b0 00 00 00 00 04 00 00 00 00 00 00 00 00 08"), "50%"); Eq("nova pro, newer base, off", Dev(p, null, "06 b0", "06 b0 00 00 00 00 04 00 00 00 00 00 00 00 00 01"), "off");
  Alone("a wired steelseries mouse", Hid1(0x1038, 0x1836, 3, 0xFFC0, 65)); Alone("another channel of the gamebuds", Hid1(0x1038, 0x230A, 4, 0xFFC0, 65)); }

 static string Checked(string start, int from, bool spoil = false) { var b = H(start, 64); byte x = 0; for (int i = from; i < 62; i++) x ^= b[i]; b[62] = spoil ? (byte)(x ^ 0x55) : x; return Hex(b); }
 static void RazerHeadsetTests() {
  var d = Hid1(0x1532, 0x0565, 3, 0xFF14, 64); string level = Checked("02 00 60 00 00 00 04 00 00 80 21", 0), power = Checked("02 00 60 00 00 00 04 00 00 80 2a", 0);
  Func<string, string, string> says = (what, v) => Checked("02 02 60 00 00 00 05 00 80 80 " + what + " 01 01 " + v, 0);
  Eq("razer headset", Dev(d, null, level, says("21", "57"), power, says("2a", "00")), "87%"); Eq("razer headset charging", Dev(d, null, level, says("21", "57"), power, says("2a", "01")), "87% charging"); Eq("razer headset, the other way of checking", Dev(d, null, level, Checked("02 02 60 00 00 00 05 00 80 80 21 01 01 57", 1)), "87%");
  Eq("razer headset off", Dev(d, null, level, says("21", "ff")), "off"); Eq("razer headset silent", Dev(d, null), "none"); Eq("razer headset, damaged reply", Dev(d, null, level, Checked("02 02 60 00 00 00 05 00 80 80 21 01 01 57", 0, true)), "none"); Eq("razer headset, news is not an answer", Dev(d, null, level, Checked("02 02 60 00 00 00 05 00 80 80 21 02 01 57", 0)), "none"); Eq("razer headset short reply", Dev(d, null, level, "short 02 02 60 00 00 00 05 00 80 80 21 01 01 57"), "none");
  Eq("razer headset on its cable", Dev(Hid1(0x1532, 0x056E, 3, 0xFF14, 64), null, Checked("02 00 60 00 00 00 04 00 00 00 21", 0), Checked("02 02 60 00 00 00 05 00 80 00 21 01 01 32", 0)), "50%");
  Alone("the blackshark v3, which drops out when asked", Hid1(0x1532, 0x057A, 3, 0xFF14, 64)); Alone("a razer mouse", Hid1(0x1532, 0x00B6, 0, 1, 0, "", 91)); }

 static string Page(HidInfo[] all, params string[] answers) {
  touched.Clear(); sent.Clear();
  Swap(typeof(PageMice), "send", (Func<HidInfo, byte[], Predicate<byte[]>, byte[]>)((d, q, done) => { touched.Add(d.Path); sent.Add(Hex(q)); foreach (var a in answers) { var r = a.StartsWith("short ") ? H(a.Substring(6)) : H(a, 65); if (done(r)) return r; } return null; }));
  return Say(PageMice.Read(all.ToList(), new HashSet<int>(), null)); }
 static void PageTests() {
  var o = new[] { Hid1(0x258A, 0x2022, 2, 0xFFFF, 0, "", 65) }; const string echo = "00 00 00 02 02 00 83";
  Eq("glorious", Page(o, echo, "00 a0 00 02 02 00 83", "00 a1 00 02 02 00 83 00 40"), "64%"); Eq("glorious asks the documented question", string.Join("|", sent), Hex(H(echo, 65)));
  Eq("glorious charging", Page(o, "00 a1 00 02 02 00 83 01 2a"), "42% charging"); Eq("glorious on its cable without saying so", Page(new[] { Hid1(0x258A, 0x2011, 2, 0xFFFF, 0, "", 65) }, "00 a1 00 02 02 00 83 00 2a"), "42% charging"); Eq("glorious full on its cable", Page(new[] { Hid1(0x258A, 0x2011, 2, 0xFFFF, 0, "", 65) }, "00 a1 00 02 02 00 83 00 64"), "100% full");
  Eq("glorious off", Page(o, echo, "00 a4 00 02 02 00 83"), "off"); Eq("glorious silent", Page(o, echo), "none"); Eq("glorious zero is waited out", Page(o, "00 a1 00 02 02 00 83 00 00", "00 a1 00 02 02 00 83 00 63"), "99%");
  Eq("glorious short reply", Page(o, "short 00 a1 00 02 02"), "none"); Eq("glorious reply about something else", Page(o, "00 a1 00 02 06 00 81 00 40"), "none"); Eq("glorious impossible level", Page(o, "00 a1 00 02 02 00 83 00 ff"), "none");
  Eq("lamzu", Page(new[] { Hid1(0x37B0, 0x0001, 2, 0xFFFF, 0, "", 65) }, "00 a1 00 02 02 00 83 00 58"), "88%");
  Eq("cable and dongle are one mouse", Page(new[] { o[0], Hid1(0x258A, 0x2011, 2, 0xFFFF, 0, "", 65) }, "00 a1 00 02 02 00 83 01 2a"), "42% charging");
  Eq("a keyboard with the same chip maker is left alone", Page(new[] { Hid1(0x258A, 0x002A, 2, 0xFFFF, 0, "", 65) }) + touched.Count, "not listed0"); Eq("other channels too", Page(new[] { Hid1(0x258A, 0x2022, 1, 0xFFFF, 0, "", 65), Hid1(0x258A, 0x2022, 2, 0xFFA0, 65) }) + touched.Count, "not listed0"); }

 static Fake Hears(params string[] frames) { return new Fake { On = c => { throw new Exception("this device must never be sent anything"); }, Sent = new Queue<byte[]>(frames.Select(f => H(f))) }; }
 static string Shark(HidInfo d, bool known, params string[] frames) { touched.Clear(); Swap(typeof(AttackShark), "open", (Func<HidInfo, HidLink>)(x => { touched.Add(x.Path); return Hears(frames); })); return Say(AttackShark.Read(new List<HidInfo> { d }, new HashSet<int>(), known ? new[] { "shark-1d57" } : null)); }
 static void SharkTests() {
  var d = Hid1(0x1D57, 0xFA60, 2, 0x0A, 5); d.Out = 0;
  Eq("attack shark", Shark(d, false, "03 55 01 00 00", "03 55 40 01 55"), "85%"); Eq("attack shark, false 100% on connecting", Shark(d, false, "03 55 40 01 64", "03 55 40 01 48"), "72%"); Eq("attack shark, really 100%", Shark(d, false, "03 55 40 01 64", "03 55 40 01 64"), "100%"); Eq("attack shark, only a doubtful 100%", Shark(d, false, "03 55 40 01 64"), "not listed");
  Eq("attack shark charging on its dock", Shark(d, false, "03 55 40 03 5c"), "unknown charging"); Eq("attack shark on its cable", Shark(Hid1(0x1D57, 0xFA55, 2, 0x0A, 5), false), "unknown charging"); Eq("without opening it", touched.Count, 0); Eq("attack shark that counts in tens", Shark(d, false, "03 10 40 02 07"), "70%");
  Eq("attack shark off", Shark(d, false), "not listed"); Eq("a known one is silent", Shark(d, true), "none"); Eq("attack shark short reply", Shark(d, false, "03 55 40"), "not listed"); Eq("attack shark impossible level", Shark(d, false, "03 55 40 01 c8"), "not listed");
  Eq("another brand on the same dongle is left alone", Shark(d, false, "03 c2 40 01 32"), "not listed"); Eq("an unrelated device too", Shark(Hid1(0x1D57, 0xAD03, 2, 0x0A, 5), false, "03 55 40 01 32") + touched.Count, "not listed0"); }

 static string Switch(HidInfo d, params string[] frames) { touched.Clear(); Swap(typeof(Nintendo), "open", (Func<HidInfo, HidLink>)(x => { touched.Add(x.Path); return Hears(frames); })); return Say(Nintendo.Read(new List<HidInfo> { d }, new HashSet<int>(), null)); }
 static void SwitchTests() {
  var d = Hid1(0x057E, 0x2009, -1, 1, 362); d.Usage = 5; string rest = " 00 00 00 00 00 00 00 00 00 00 00"; // Windows fills every report up to the longest one
  Eq("switch pro", Switch(d, "30 07 60" + rest), "Medium"); Eq("switch pro charging", Switch(d, "30 07 50" + rest), "Low charging"); Eq("switch pro full on the charger", Switch(d, "31 07 90" + rest), "Full full");
  Eq("switch pro short reports", Switch(d, "3f 00 60 08 00 80 00 80 00 80 00 80 00 00 00 00"), "unreadable"); Eq("switch pro cut short", Switch(d, "30 07 60"), "unreadable"); Eq("switch pro impossible level", Switch(d, "30 07 f0" + rest), "unreadable"); Eq("switch pro silent", Switch(d), "unreadable");
  var other = Hid1(0x057E, 0x0306, -1, 1, 22); other.Usage = 5; Eq("an older nintendo remote is left alone", Switch(other, "30 07 60" + rest) + touched.Count, "not listed0"); }
}
