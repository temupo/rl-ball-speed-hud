// Ball Speed HUD - a clean, external ball-speed overlay for Rocket League.
// Reads Rocket League's OFFICIAL Stats API (localhost TCP 49123). Nothing is injected into the game.
// Build: run build.ps1 (uses the C# compiler that ships with Windows).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.IO;
using System.Net.Sockets;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Web.Script.Serialization;
using System.Windows.Forms;
using Microsoft.Win32;

[assembly: System.Reflection.AssemblyTitle("Ball Speed HUD")]
[assembly: System.Reflection.AssemblyProduct("Ball Speed HUD")]
[assembly: System.Reflection.AssemblyVersion("1.0.0.0")]

namespace BallSpeedHud
{
    // ------------------------------------------------------------------ settings
    class HudSettings
    {
        public string Anchor = "TopLeft";
        public int OffsetX = 40;
        public int OffsetY = 160;
        public string Monitor = "Main";   // "Main", "Game" (follow Rocket League's window) or a screen's device name
        public bool Peak = false;         // show the fastest speed from the last few seconds
        public int PeakSeconds = 5;
        public bool KeepRate = true;      // put PacketSendRate back to 60 after game updates reset it
        public string Style = "Minimal";
        public string Font = "Classic";
        public int Decimals = 2;
        public string PopupStyle = "Minimal";
        public Color Color = Color.FromArgb(0x00, 0xFF, 0x00);
        public bool Heat = false;
        public int Size = 100;
        public int Opacity = 100;
        public string Units = "kmh";
        public bool GoalPopup = true;
        public int GoalSeconds = 4;
        public string PopupPos = "Under";
        public bool HideIdle = true;
        public bool Hidden = false;
        public string ShowButton = "";
        public string ButtonMode = "Toggle";
        public bool FirstRun = true;

        public static string FilePath
        {
            get { return Path.Combine(Path.GetDirectoryName(Application.ExecutablePath), "BallSpeedHUD.settings"); }
        }

        public static HudSettings Load()
        {
            var s = new HudSettings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var raw in File.ReadAllLines(FilePath))
                {
                    int eq = raw.IndexOf('=');
                    if (eq <= 0) continue;
                    string k = raw.Substring(0, eq).Trim(), v = raw.Substring(eq + 1).Trim();
                    int i; bool b;
                    switch (k)
                    {
                        case "Anchor": s.Anchor = v; break;
                        case "OffsetX": if (int.TryParse(v, out i)) s.OffsetX = i; break;
                        case "OffsetY": if (int.TryParse(v, out i)) s.OffsetY = i; break;
                        // old versions saved a list position, which Windows reshuffles; those all mean the main screen
                        case "Monitor": s.Monitor = (v == "Game" || v.StartsWith(@"\\.\")) ? v : "Main"; break;
                        case "Peak": if (bool.TryParse(v, out b)) s.Peak = b; break;
                        case "KeepRate": if (bool.TryParse(v, out b)) s.KeepRate = b; break;
                        case "PeakSeconds": if (int.TryParse(v, out i) && (i == 3 || i == 5 || i == 7 || i == 10)) s.PeakSeconds = i; break;
                        case "Style": s.Style = v == "Pixel" ? "Minimal" : v; break;
                        case "Font": s.Font = HudFont.Normalize(v); break;
                        case "Decimals": if (int.TryParse(v, out i)) s.Decimals = Math.Max(0, Math.Min(2, i)); break;
                        case "PopupStyle": s.PopupStyle = v; break;
                        case "Color": try { s.Color = ColorTranslator.FromHtml(v); } catch { } break;
                        case "Heat": if (bool.TryParse(v, out b)) s.Heat = b; break;
                        case "Size": if (int.TryParse(v, out i)) s.Size = Math.Max(50, Math.Min(250, i)); break;
                        case "Opacity": if (int.TryParse(v, out i)) s.Opacity = Math.Max(20, Math.Min(100, i)); break;
                        case "Units": s.Units = v; break;
                        case "GoalPopup": if (bool.TryParse(v, out b)) s.GoalPopup = b; break;
                        case "GoalSeconds": if (int.TryParse(v, out i)) s.GoalSeconds = Math.Max(2, Math.Min(10, i)); break;
                        case "PopupPos": s.PopupPos = v; break;
                        case "HideIdle": if (bool.TryParse(v, out b)) s.HideIdle = b; break;
                        case "Hidden": break; // always start visible, so a stray Ctrl+Shift+H can't hide it for good
                        case "ShowButton": s.ShowButton = v; break;
                        case "ButtonMode": s.ButtonMode = v == "Hold" ? "Hold" : "Toggle"; break;
                        case "FirstRun": if (bool.TryParse(v, out b)) s.FirstRun = b; break;
                    }
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                var sb = new StringBuilder();
                sb.AppendLine("Anchor=" + Anchor);
                sb.AppendLine("OffsetX=" + OffsetX);
                sb.AppendLine("OffsetY=" + OffsetY);
                sb.AppendLine("Monitor=" + Monitor);
                sb.AppendLine("Peak=" + Peak);
                sb.AppendLine("PeakSeconds=" + PeakSeconds);
                sb.AppendLine("KeepRate=" + KeepRate);
                sb.AppendLine("Style=" + Style);
                sb.AppendLine("Font=" + Font);
                sb.AppendLine("Decimals=" + Decimals);
                sb.AppendLine("PopupStyle=" + PopupStyle);
                sb.AppendLine("Color=" + string.Format("#{0:X2}{1:X2}{2:X2}", Color.R, Color.G, Color.B));
                sb.AppendLine("Heat=" + Heat);
                sb.AppendLine("Size=" + Size);
                sb.AppendLine("Opacity=" + Opacity);
                sb.AppendLine("Units=" + Units);
                sb.AppendLine("GoalPopup=" + GoalPopup);
                sb.AppendLine("GoalSeconds=" + GoalSeconds);
                sb.AppendLine("PopupPos=" + PopupPos);
                sb.AppendLine("HideIdle=" + HideIdle);
                sb.AppendLine("Hidden=" + Hidden);
                sb.AppendLine("ShowButton=" + ShowButton);
                sb.AppendLine("ButtonMode=" + ButtonMode);
                sb.AppendLine("FirstRun=" + FirstRun);
                File.WriteAllText(FilePath, sb.ToString());
            }
            catch { }
        }
    }

    // ------------------------------------------------------------------ stats api client
    class StatsClient
    {
        public Action<string, Dictionary<string, object>> OnEvent;
        public volatile bool Connected;
        public int Port = 49123;
        volatile bool stop;

        public void Start()
        {
            var t = new Thread(Run);
            t.IsBackground = true;
            t.Start();
        }

        public void Stop() { stop = true; }

        void Run()
        {
            var ser = new JavaScriptSerializer();
            ser.MaxJsonLength = int.MaxValue;
            ser.RecursionLimit = 512;
            while (!stop)
            {
                try
                {
                    using (var c = new TcpClient())
                    {
                        c.Connect("127.0.0.1", Port);
                        Connected = true;
                        var s = c.GetStream();
                        var dec = Encoding.UTF8.GetDecoder();
                        var buf = new byte[65536];
                        var chars = new char[65536 + 16];
                        var sb = new StringBuilder();
                        int depth = 0; bool inStr = false, esc = false;
                        while (!stop)
                        {
                            int n = s.Read(buf, 0, buf.Length);
                            if (n <= 0) break;
                            int cn = dec.GetChars(buf, 0, n, chars, 0);
                            // Messages arrive back-to-back with no separator: split on balanced braces.
                            for (int i = 0; i < cn; i++)
                            {
                                char ch = chars[i];
                                if (depth == 0)
                                {
                                    if (ch == '{') { depth = 1; inStr = false; esc = false; sb.Length = 0; sb.Append(ch); }
                                    continue;
                                }
                                sb.Append(ch);
                                if (inStr)
                                {
                                    if (esc) esc = false;
                                    else if (ch == '\\') esc = true;
                                    else if (ch == '"') inStr = false;
                                    continue;
                                }
                                if (ch == '"') inStr = true;
                                else if (ch == '{') depth++;
                                else if (ch == '}')
                                {
                                    depth--;
                                    if (depth == 0) Dispatch(ser, sb.ToString());
                                }
                                if (sb.Length > 16000000) depth = 0; // garbage guard
                            }
                        }
                    }
                }
                catch { }
                Connected = false;
                if (!stop) Thread.Sleep(1500);
            }
        }

        void Dispatch(JavaScriptSerializer ser, string json)
        {
            try
            {
                var o = ser.DeserializeObject(json) as Dictionary<string, object>;
                if (o == null) return;
                object ev, data;
                o.TryGetValue("Event", out ev);
                o.TryGetValue("Data", out data);
                // The game sends Data as a JSON *string*; accept an object too in case that changes.
                var ds = data as string;
                if (ds != null) { try { data = ser.DeserializeObject(ds); } catch { data = null; } }
                var d = data as Dictionary<string, object> ?? new Dictionary<string, object>();
                var cb = OnEvent;
                if (cb != null) cb((ev as string) ?? "", d);
            }
            catch { }
        }

        public static object Get(object o, params string[] path)
        {
            foreach (var k in path)
            {
                var d = o as Dictionary<string, object>;
                if (d == null || !d.TryGetValue(k, out o)) return null;
            }
            return o;
        }

        public static double Num(object o, double def)
        {
            if (o == null) return def;
            try { return Convert.ToDouble(o, CultureInfo.InvariantCulture); } catch { return def; }
        }
    }

    // ------------------------------------------------------------------ game config (PacketSendRate)
    static class GameConfig
    {
        public static string UserIni()
        {
            string docs = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            string p = Path.Combine(docs, @"My Games\Rocket League\TAGame\Config\TAStatsAPI.ini");
            if (File.Exists(p)) return p;
            string p2 = Path.Combine(Environment.GetEnvironmentVariable("USERPROFILE") ?? "", @"Documents\My Games\Rocket League\TAGame\Config\TAStatsAPI.ini");
            if (File.Exists(p2)) return p2;
            return null;
        }

        public static double ReadRate(string path)
        {
            try
            {
                foreach (var l in File.ReadAllLines(path))
                {
                    var m = Regex.Match(l, @"^\s*PacketSendRate\s*=\s*([0-9.]+)");
                    if (m.Success) return double.Parse(m.Groups[1].Value, CultureInfo.InvariantCulture);
                }
            }
            catch { }
            return -1;
        }

        public static bool WriteRate(string path, int rate, out string err)
        {
            err = null;
            try
            {
                var lines = new List<string>(File.ReadAllLines(path));
                bool done = false;
                for (int i = 0; i < lines.Count; i++)
                {
                    if (Regex.IsMatch(lines[i], @"^\s*PacketSendRate\s*=")) { lines[i] = "PacketSendRate=" + rate; done = true; }
                }
                if (!done)
                {
                    int idx = lines.FindIndex(x => x.Trim() == "[TAGame.MatchStatsExporter_TA]");
                    if (idx < 0) { lines.Insert(0, "[TAGame.MatchStatsExporter_TA]"); idx = 0; }
                    lines.Insert(idx + 1, "PacketSendRate=" + rate);
                }
                File.Copy(path, path + ".bak", true);
                File.WriteAllLines(path, lines.ToArray());
                return true;
            }
            catch (Exception ex) { err = ex.Message; return false; }
        }
    }

    // ------------------------------------------------------------------ show/hide button (keyboard, mouse or controller)
    // Only *reads* button state (like any app watching for a hotkey). It never blocks or changes input,
    // so the game still gets the press.
    static class InputWatch
    {
        [DllImport("user32.dll")] static extern short GetAsyncKeyState(int vk);

        [StructLayout(LayoutKind.Sequential)]
        struct XGamepad { public ushort Buttons; public byte LT, RT; public short LX, LY, RX, RY; }
        [StructLayout(LayoutKind.Sequential)]
        struct XState { public uint Packet; public XGamepad Pad; }
        [DllImport("xinput1_4.dll", EntryPoint = "XInputGetState")] static extern int XGet14(int i, out XState s);
        [DllImport("xinput9_1_0.dll", EntryPoint = "XInputGetState")] static extern int XGet91(int i, out XState s);
        static int xapi = 0; // 0 = try 1.4, 1 = try 9.1.0, 2 = none
        static int[] skip = new int[4];

        public static bool Key(int vk) { return (GetAsyncKeyState(vk) & 0x8000) != 0; }

        // Controller buttons from all connected pads; triggers count as buttons 0x10000 (LT) / 0x20000 (RT).
        public static int Pad()
        {
            int all = 0;
            for (int i = 0; i < 4; i++)
            {
                if (skip[i] > 0) { skip[i]--; continue; }
                XState s; int r = -1;
                try
                {
                    if (xapi == 0) r = XGet14(i, out s);
                    else if (xapi == 1) r = XGet91(i, out s);
                    else return 0;
                }
                catch (DllNotFoundException) { xapi++; i--; continue; }
                catch (EntryPointNotFoundException) { xapi++; i--; continue; }
                if (r != 0) { skip[i] = 120; continue; }
                all |= s.Pad.Buttons;
                if (s.Pad.LT > 100) all |= 0x10000;
                if (s.Pad.RT > 100) all |= 0x20000;
            }
            return all;
        }

        // Binding format: "K:vk+vk" (keys / mouse buttons) or "P:mask" (controller buttons).
        public static bool IsDown(string b)
        {
            if (string.IsNullOrEmpty(b) || b.Length < 3) return false;
            if (b.StartsWith("P:"))
            {
                int m; if (!int.TryParse(b.Substring(2), out m) || m == 0) return false;
                return (Pad() & m) == m;
            }
            if (b.StartsWith("K:"))
            {
                foreach (var part in b.Substring(2).Split('+'))
                {
                    int vk; if (!int.TryParse(part, out vk) || !Key(vk)) return false;
                }
                return true;
            }
            return false;
        }

        static readonly int[] padBits = { 0x0001, 0x0002, 0x0004, 0x0008, 0x0010, 0x0020, 0x0040, 0x0080, 0x0100, 0x0200, 0x1000, 0x2000, 0x4000, 0x8000, 0x10000, 0x20000 };
        static readonly string[] padNames = { "D-pad Up", "D-pad Down", "D-pad Left", "D-pad Right", "Start", "Back", "Left stick click", "Right stick click", "LB", "RB", "A", "B", "X", "Y", "LT", "RT" };

        public static string Describe(string b)
        {
            if (string.IsNullOrEmpty(b)) return "None";
            var names = new List<string>();
            if (b.StartsWith("P:"))
            {
                int m; int.TryParse(b.Substring(2), out m);
                for (int i = 0; i < padBits.Length; i++) if ((m & padBits[i]) != 0) names.Add(padNames[i]);
                return "Controller: " + string.Join(" + ", names.ToArray());
            }
            foreach (var part in b.Substring(2).Split('+'))
            {
                int vk; if (!int.TryParse(part, out vk)) continue;
                string n;
                switch (vk)
                {
                    case 0x04: n = "Middle mouse"; break;
                    case 0x05: n = "Mouse 4"; break;
                    case 0x06: n = "Mouse 5"; break;
                    case 0xA0: case 0xA1: n = "Shift"; break;
                    case 0xA2: case 0xA3: n = "Ctrl"; break;
                    case 0xA4: case 0xA5: n = "Alt"; break;
                    default: n = ((Keys)vk).ToString(); break;
                }
                names.Add(n);
            }
            return string.Join(" + ", names.ToArray());
        }

        // Keys a capture may record: mouse middle/side buttons and the keyboard, minus generic modifiers
        // (the left/right versions are used instead), Esc (cancels) and left/right click.
        public static List<int> KeysDown()
        {
            var l = new List<int>();
            for (int vk = 0x04; vk <= 0xFE; vk++)
            {
                if (vk == 0x07 || vk == 0x10 || vk == 0x11 || vk == 0x12 || vk == 0x1B) continue;
                if (Key(vk)) l.Add(vk);
            }
            return l;
        }
    }

    // ------------------------------------------------------------------ native
    static class Native
    {
        public const int WS_EX_LAYERED = 0x80000, WS_EX_TRANSPARENT = 0x20, WS_EX_TOOLWINDOW = 0x80,
            WS_EX_TOPMOST = 0x8, WS_EX_NOACTIVATE = 0x8000000, GWL_EXSTYLE = -20, WM_HOTKEY = 0x0312;

        [StructLayout(LayoutKind.Sequential)] public struct POINT { public int X, Y; public POINT(int x, int y) { X = x; Y = y; } }
        [StructLayout(LayoutKind.Sequential)] public struct SIZE { public int cx, cy; public SIZE(int x, int y) { cx = x; cy = y; } }
        [StructLayout(LayoutKind.Sequential, Pack = 1)] public struct BLENDFUNCTION { public byte BlendOp, BlendFlags, SourceConstantAlpha, AlphaFormat; }

        [DllImport("user32.dll")] public static extern bool UpdateLayeredWindow(IntPtr hwnd, IntPtr hdcDst, ref POINT pptDst, ref SIZE psize, IntPtr hdcSrc, ref POINT pprSrc, int crKey, ref BLENDFUNCTION pblend, int dwFlags);
        [DllImport("user32.dll")] public static extern IntPtr GetDC(IntPtr hWnd);
        [DllImport("user32.dll")] public static extern int ReleaseDC(IntPtr hWnd, IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern IntPtr CreateCompatibleDC(IntPtr hDC);
        [DllImport("gdi32.dll")] public static extern bool DeleteDC(IntPtr hdc);
        [DllImport("gdi32.dll")] public static extern IntPtr SelectObject(IntPtr hDC, IntPtr hObject);
        [DllImport("gdi32.dll")] public static extern bool DeleteObject(IntPtr hObject);
        [DllImport("user32.dll")] public static extern int GetWindowLong(IntPtr hWnd, int nIndex);
        [DllImport("user32.dll")] public static extern int SetWindowLong(IntPtr hWnd, int nIndex, int dwNewLong);
        [DllImport("user32.dll")] public static extern bool SetWindowPos(IntPtr hWnd, IntPtr after, int x, int y, int cx, int cy, uint flags);
        [DllImport("user32.dll")] public static extern bool RegisterHotKey(IntPtr hWnd, int id, uint mods, uint vk);
        [DllImport("user32.dll")] public static extern bool UnregisterHotKey(IntPtr hWnd, int id);
        [DllImport("user32.dll")] public static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] public static extern bool DestroyIcon(IntPtr h);
    }

    // ------------------------------------------------------------------ per-pixel-alpha click-through window
    class LayeredWindow : Form
    {
        bool clickThrough = true;
        public LayeredWindow()
        {
            FormBorderStyle = FormBorderStyle.None;
            ShowInTaskbar = false;
            StartPosition = FormStartPosition.Manual;
            TopMost = true;
            Text = "Ball Speed HUD overlay";
        }

        protected override CreateParams CreateParams
        {
            get
            {
                var cp = base.CreateParams;
                cp.ExStyle |= Native.WS_EX_LAYERED | Native.WS_EX_TOOLWINDOW | Native.WS_EX_TOPMOST | Native.WS_EX_NOACTIVATE;
                if (clickThrough) cp.ExStyle |= Native.WS_EX_TRANSPARENT;
                return cp;
            }
        }

        protected override bool ShowWithoutActivation { get { return true; } }

        public void SetClickThrough(bool on)
        {
            clickThrough = on;
            if (!IsHandleCreated) return;
            int ex = Native.GetWindowLong(Handle, Native.GWL_EXSTYLE);
            ex = on ? (ex | Native.WS_EX_TRANSPARENT) : (ex & ~Native.WS_EX_TRANSPARENT);
            Native.SetWindowLong(Handle, Native.GWL_EXSTYLE, ex);
        }

        public void KeepOnTop()
        {
            if (IsHandleCreated) Native.SetWindowPos(Handle, new IntPtr(-1), 0, 0, 0, 0, 0x0001 | 0x0002 | 0x0010);
        }

        public void Push(Bitmap bmp, int x, int y, byte alpha)
        {
            if (!IsHandleCreated) return;
            IntPtr screenDc = Native.GetDC(IntPtr.Zero);
            IntPtr memDc = Native.CreateCompatibleDC(screenDc);
            IntPtr hBmp = bmp.GetHbitmap(Color.FromArgb(0));
            IntPtr old = Native.SelectObject(memDc, hBmp);
            var size = new Native.SIZE(bmp.Width, bmp.Height);
            var src = new Native.POINT(0, 0);
            var dst = new Native.POINT(x, y);
            var bf = new Native.BLENDFUNCTION { BlendOp = 0, BlendFlags = 0, SourceConstantAlpha = alpha, AlphaFormat = 1 };
            Native.UpdateLayeredWindow(Handle, screenDc, ref dst, ref size, memDc, ref src, 0, ref bf, 2);
            Native.SelectObject(memDc, old);
            Native.DeleteObject(hBmp);
            Native.DeleteDC(memDc);
            Native.ReleaseDC(IntPtr.Zero, screenDc);
        }
    }

    // ------------------------------------------------------------------ drawing
    static class Draw
    {
        static FontFamily numFam, labelFam;
        public static float Dpi = 1f;

        public static FontFamily NumFamily
        {
            get
            {
                if (numFam == null) numFam = Pick("Bahnschrift SemiBold", "Bahnschrift", "Segoe UI Semibold", "Segoe UI", "Arial");
                return numFam;
            }
        }
        public static FontFamily LabelFamily
        {
            get
            {
                if (labelFam == null) labelFam = Pick("Bahnschrift SemiBold SemiConden", "Bahnschrift SemiCondensed", "Bahnschrift", "Segoe UI Semibold", "Arial");
                return labelFam;
            }
        }

        public static FontFamily Pick(params string[] names)
        {
            return TryPick(names) ?? FontFamily.GenericSansSerif;
        }

        public static FontFamily TryPick(params string[] names)
        {
            using (var ifc = new InstalledFontCollection())
            {
                foreach (var n in names)
                    foreach (var f in ifc.Families)
                        if (string.Equals(f.Name, n, StringComparison.OrdinalIgnoreCase)) return new FontFamily(f.Name);
            }
            return null;
        }

        public struct Seg { public string Text; public Color Color; public float GapEm; public string FixedRef; }

        // One line of plain text with a light drop shadow. No outline, no box.
        // FixedRef: right-align that segment inside the width of this text so numbers never jiggle.
        // ---- Classic: the in-game canvas font, rebuilt pixel-for-pixel from the owner's plugin screenshots.
        // 12 rows per glyph (row 9 = baseline, rows 10-11 = descender). Each glyph's rows are as wide as its
        // advance (left bearing + ink + gap). 1 2 4 5 6 7 9 . k m / h are exact copies; the rest are drawn
        // to match. Rendered tiny, shadow 1px down-right, enlarged with hard edges, then softened half a pixel.
        class Glyph { public int Adv; public string[] Rows; }
        static Dictionary<char, Glyph> font;

        static void G(char c, int adv, params string[] rows)
        {
            var r = new string[12];
            for (int i = 0; i < 12; i++) r[i] = (i < rows.Length ? rows[i] : "").PadRight(adv);
            font[c] = new Glyph { Adv = adv, Rows = r };
        }

        static void BuildFont()
        {
            if (font != null) return;
            font = new Dictionary<char, Glyph>();
            const string _ = "";
            // digits: 8 wide cells (6px ink + 2px gap; '1' has 1px bearing; '4' is 7px ink)
            G('0', 8, _, " #### ", "#    #", "#    #", "#    #", "#    #", "#    #", "#    #", "#    #", " #### ");
            G('1', 8, _, "   #  ", " ###  ", "   #  ", "   #  ", "   #  ", "   #  ", "   #  ", "   #  ", " #####");
            G('2', 8, _, " #### ", "#    #", "#    #", "     #", "    # ", "  ##  ", " #    ", "#     ", "######");
            G('3', 8, _, " #### ", "#    #", "     #", "     #", "  ### ", "     #", "     #", "#    #", " #### ");
            G('4', 8, _, "    #  ", "   ##  ", "  # #  ", " #  #  ", "#   #  ", "#######", "    #  ", "    #  ", "    #  ");
            G('5', 8, _, " #####", " #    ", " #    ", " #    ", " #### ", "     #", "     #", "#    #", " #### ");
            G('6', 8, _, "  ### ", " #    ", "#     ", "##### ", "#    #", "#    #", "#    #", "#    #", " #### ");
            G('7', 8, _, "######", "     #", "    # ", "    # ", "   #  ", "   #  ", "  #   ", "  #   ", "  #   ");
            G('8', 8, _, " #### ", "#    #", "#    #", "#    #", " #### ", "#    #", "#    #", "#    #", " #### ");
            G('9', 8, _, " #### ", "#    #", "#    #", "#    #", "#    #", " #####", "     #", "    # ", " ###  ");
            G('.', 5, _, _, _, _, _, _, _, _, " #", " #");
            G('-', 8, _, _, _, _, _, " #### ");
            G(' ', 5);
            G(':', 4, _, _, _, _, " #", " #", _, _, " #", " #");
            // lowercase: x-height starts at row 3
            G('k', 7, "#    ", "#    ", "#    ", "#   #", "#  # ", "# #  ", "##   ", "# #  ", "#  # ", "#   #");
            G('m', 10, _, _, _, "# ##  ## ", "##  ##  #", "#   #   #", "#   #   #", "#   #   #", "#   #   #", "#   #   #");
            G('/', 7, "     #", "     #", "    # ", "    # ", "   #  ", "   #  ", "  #   ", "  #   ", " #    ", " #    ", "#     ", "#     ");
            G('h', 7, "#     ", "#     ", "#     ", "# ### ", "##   #", "#    #", "#    #", "#    #", "#    #", "#    #");
            G('p', 7, _, _, _, "# ### ", "##   #", "#    #", "#    #", "#    #", "##   #", "# ### ", "#     ", "#     ");
            G('b', 7, "#     ", "#     ", "#     ", "# ### ", "##   #", "#    #", "#    #", "#    #", "##   #", "# ### ");
            G('o', 7, _, _, _, " #### ", "#    #", "#    #", "#    #", "#    #", "#    #", " #### ");
            G('a', 7, _, _, _, " #### ", "     #", " #####", "#    #", "#    #", "#   ##", " ### #");
            G('e', 7, _, _, _, " #### ", "#    #", "#    #", "######", "#     ", "#    #", " #### ");
            G('s', 7, _, _, _, " #### ", "#    #", "#     ", " #### ", "     #", "#    #", " #### ");
            G('t', 6, _, " #   ", " #   ", "#### ", " #   ", " #   ", " #   ", " #   ", " #   ", "  ## ");
            G('l', 3, "#", "#", "#", "#", "#", "#", "#", "#", "#", "#");
            G('G', 8, _, " #### ", "#    #", "#     ", "#     ", "#  ###", "#    #", "#    #", "#   ##", " ### #");
            G('(', 5, "  # ", " #  ", " #  ", "#   ", "#   ", "#   ", "#   ", "#   ", "#   ", " #  ", " #  ", "  # ");
            G(')', 5, "#   ", " #  ", " #  ", "  # ", "  # ", "  # ", "  # ", "  # ", "  # ", " #  ", " #  ", "#   ");
        }

        static int TextWidth(string s)
        {
            int w = 0;
            foreach (char ch in s) { Glyph g; if (font.TryGetValue(ch, out g)) w += g.Adv; else w += 8; }
            return w;
        }

        static Bitmap ClassicText(List<Seg> segs, HudFont f, float scale, int frame)
        {
            BuildFont();
            int n = Math.Max(1, (int)Math.Round(scale * HudFont.CLASSIC_SCALE));   // whole numbers only = crisp
            // lay out in font pixels
            var xs = new List<int>();
            int x = 0;
            foreach (var sg in segs)
            {
                if (sg.GapEm > 0) x += 5;                     // any gap = one space, like the game
                int w = TextWidth(sg.Text);
                int box = sg.FixedRef != null ? Math.Max(w, TextWidth(sg.FixedRef)) : w;
                xs.Add(x + box - w);
                x += box;
            }
            int sw = x + 3, sh = 12 + 2;
            using (var small = new Bitmap(sw, sh, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                var shadow = Color.FromArgb(f.ShadowAlpha, 0, 0, 0);
                for (int pass = 0; pass < 2; pass++)
                    for (int i = 0; i < segs.Count; i++)
                    {
                        var col = pass == 0 ? shadow : Color.FromArgb(255, segs[i].Color);
                        int o = pass == 0 ? 2 : 1;                   // 1px pad + 1px shadow offset
                        int cx = xs[i];
                        foreach (char ch in segs[i].Text)
                        {
                            Glyph g;
                            if (!font.TryGetValue(ch, out g)) { cx += 8; continue; }
                            for (int ry = 0; ry < 12; ry++)
                                for (int rx = 0; rx < g.Rows[ry].Length; rx++)
                                    if (g.Rows[ry][rx] == '#') small.SetPixel(cx + rx + o, ry + o, col);
                            cx += g.Adv;
                        }
                    }
                // Whole-number enlargement, copied pixel for pixel: every font pixel becomes an exact
                // n x n block. No smoothing anywhere, so edges stay perfectly sharp.
                int bw = sw * n, bh = sh * n;
                var bmp = new Bitmap(bw + frame * 2, bh + frame * 2, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                var srcData = small.LockBits(new Rectangle(0, 0, sw, sh), System.Drawing.Imaging.ImageLockMode.ReadOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                var dstData = bmp.LockBits(new Rectangle(0, 0, bmp.Width, bmp.Height), System.Drawing.Imaging.ImageLockMode.WriteOnly, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
                try
                {
                    var src = new int[sw * sh];
                    for (int yy = 0; yy < sh; yy++) Marshal.Copy(srcData.Scan0 + yy * srcData.Stride, src, yy * sw, sw);
                    var row = new int[bmp.Width];
                    for (int yy = 0; yy < bmp.Height; yy++)
                    {
                        int sy = (yy - frame) / n;
                        Array.Clear(row, 0, row.Length);
                        if (yy >= frame && sy < sh)
                            for (int xx = 0; xx < bw; xx++) row[xx + frame] = src[sy * sw + xx / n];
                        Marshal.Copy(row, 0, dstData.Scan0 + yy * dstData.Stride, row.Length);
                    }
                }
                finally { small.UnlockBits(srcData); bmp.UnlockBits(dstData); }
                return bmp;
            }
        }

        public static Bitmap TextLine(List<Seg> segs, HudFont f, float scale, int frame)
        {
            if (f.Classic) return ClassicText(segs, f, scale, frame);
            float em = 13f * scale;
            var paths = new List<GraphicsPath>();
            float x = 0, top = float.MaxValue, bottom = float.MinValue;
            foreach (var s in segs)
            {
                x += s.GapEm * em;
                var p = f.Path(s.Text, em);
                var b = p.GetBounds();
                float boxW = b.Width, dx = x - b.Left;
                if (s.FixedRef != null)
                {
                    var rb = f.Bounds(s.FixedRef, em);
                    boxW = Math.Max(rb.Width, b.Width);
                    dx = x + boxW - b.Right;
                    top = Math.Min(top, rb.Top); bottom = Math.Max(bottom, rb.Bottom);
                }
                using (var m = new Matrix()) { m.Translate(dx, 0); p.Transform(m); }
                if (b.Height > 0) { top = Math.Min(top, b.Top); bottom = Math.Max(bottom, b.Bottom); }
                paths.Add(p);
                x += boxW;
            }
            if (top == float.MaxValue) { top = 0; bottom = em; }
            float bold = 0f;
            float sd = Math.Max(1.5f, em * f.ShadowOffset);
            float pad = sd * 2 + 2 + bold;
            int W = (int)Math.Ceiling(x + pad * 2) + frame * 2, H = (int)Math.Ceiling(bottom - top + pad * 2) + frame * 2;
            var bmp = new Bitmap(Math.Max(1, W), Math.Max(1, H), System.Drawing.Imaging.PixelFormat.Format32bppArgb);
            using (var g = Graphics.FromImage(bmp))
            {
                Prep(g);
                using (var m = new Matrix()) { m.Translate(frame + pad, frame + pad - top); foreach (var p in paths) p.Transform(m); }
                using (var shB = new SolidBrush(Color.FromArgb(f.ShadowAlpha, 0, 0, 0)))
                using (var shP = new Pen(Color.FromArgb(f.ShadowAlpha, 0, 0, 0), Math.Max(0.01f, bold)) { LineJoin = LineJoin.Round })
                using (var soft = new Pen(Color.FromArgb(45, 0, 0, 0), sd + bold) { LineJoin = LineJoin.Round })
                using (var m = new Matrix())
                {
                    m.Translate(sd, sd);
                    foreach (var p in paths)
                        using (var c = (GraphicsPath)p.Clone())
                        {
                            c.Transform(m);
                            if (f.SoftShadow) g.DrawPath(soft, c);
                            g.FillPath(shB, c);
                            if (bold > 0) g.DrawPath(shP, c);
                        }
                }
                for (int i = 0; i < paths.Count; i++)
                {
                    var col = Color.FromArgb(255, segs[i].Color);
                    using (var b = new SolidBrush(col)) g.FillPath(b, paths[i]);
                    if (bold > 0) using (var pen = new Pen(col, bold) { LineJoin = LineJoin.Round }) g.DrawPath(pen, paths[i]);
                }
            }
            foreach (var p in paths) p.Dispose();
            return bmp;
        }

        public static GraphicsPath TextPath(string text, FontFamily fam, float emPx)
        {
            var p = new GraphicsPath();
            var fs = FontStyle.Regular;
            if (!fam.IsStyleAvailable(fs)) fs = FontStyle.Bold;
            p.AddString(text, fam, (int)fs, emPx, new PointF(0, 0), StringFormat.GenericTypographic);
            return p;
        }

        public static RectangleF Bounds(string text, FontFamily fam, float emPx)
        {
            using (var p = TextPath(text, fam, emPx)) return p.GetBounds();
        }

        public static GraphicsPath RoundRect(RectangleF r, float rad)
        {
            var p = new GraphicsPath();
            rad = Math.Min(rad, Math.Min(r.Width, r.Height) / 2f);
            float d = rad * 2;
            if (d <= 0.5f) { p.AddRectangle(r); return p; }
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure();
            return p;
        }

        public static Color Heat(double f)
        {
            f = Math.Max(0, Math.Min(1, f));
            double[] st = { 0, 0.3, 0.55, 0.75, 1 };
            Color[] cs = { Color.FromArgb(90, 190, 255), Color.FromArgb(70, 235, 150), Color.FromArgb(255, 225, 70), Color.FromArgb(255, 145, 45), Color.FromArgb(255, 60, 75) };
            for (int i = 1; i < st.Length; i++)
            {
                if (f <= st[i])
                {
                    double t = (f - st[i - 1]) / (st[i] - st[i - 1]);
                    return Lerp(cs[i - 1], cs[i], t);
                }
            }
            return cs[cs.Length - 1];
        }

        public static Color Lerp(Color a, Color b, double t)
        {
            return Color.FromArgb((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));
        }

        public static Color WithA(Color c, int a) { return Color.FromArgb(Math.Max(0, Math.Min(255, a)), c.R, c.G, c.B); }

        public static void Prep(Graphics g)
        {
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.CompositingQuality = CompositingQuality.HighQuality;
            g.TextRenderingHint = TextRenderingHint.AntiAlias;
            g.Clear(Color.Transparent);
        }

        // Soft shadow: stacked, slightly expanded strokes with low alpha.
        public static void Shadow(Graphics g, GraphicsPath p, float k, int alpha)
        {
            for (int i = 4; i >= 1; i--)
            {
                using (var pen = new Pen(Color.FromArgb(alpha / (i + 1), 0, 0, 0), i * 2.2f * k) { LineJoin = LineJoin.Round })
                using (var m = new Matrix())
                {
                    m.Translate(0, 2f * k);
                    using (var c = (GraphicsPath)p.Clone()) { c.Transform(m); g.DrawPath(pen, c); }
                }
            }
        }
    }

    class HudFont
    {
        public FontFamily Fam;
        public FontStyle Style;
        public float ShadowOffset = 0.075f;
        public int ShadowAlpha = 120;
        public bool SoftShadow = true;
        static readonly Dictionary<string, HudFont> cache = new Dictionary<string, HudFont>();
        public bool Classic;
        public float Soften;              // Classic only: half-pixel blend that softens the hard pixel edges
        public static float CLASSIC_SCALE = 1.07f;
        public static int CLASSIC_ALPHA = 255;
        public static float CLASSIC_SOFTEN = 0f;

        // "Classic" recreates the old plugin readout; the other ten are plain fonts that ship with Windows.
        public static readonly string[] Choices = { "Classic", "Consolas", "Cascadia Mono", "Lucida Console", "Courier New", "Bahnschrift", "Segoe UI", "Verdana", "Tahoma", "Trebuchet MS", "Arial" };
        public static readonly string[] Labels = { "Classic", "Consolas", "Cascadia", "Lucida", "Courier", "Bahnschrift", "Segoe", "Verdana", "Tahoma", "Trebuchet", "Arial" };

        public static string Normalize(string key)
        {
            if (string.IsNullOrEmpty(key) || key == "Pixel") return "Classic";
            if (key == "Mono") return "Consolas";
            if (key == "Game" || key == "Clean") return "Bahnschrift";
            return key;
        }

        public static HudFont Get(string key)
        {
            key = Normalize(key);
            HudFont f;
            if (cache.TryGetValue(key, out f)) return f;
            f = new HudFont();
            if (key == "Classic")
            {
                f.Fam = Draw.Pick("Consolas", "Lucida Console");
                f.Classic = true;
                f.Soften = CLASSIC_SOFTEN;
                f.ShadowAlpha = CLASSIC_ALPHA;
            }
            else f.Fam = Draw.Pick(key, "Consolas", "Arial");
            f.Style = FontStyle.Regular;
            if (!f.Fam.IsStyleAvailable(f.Style)) f.Style = FontStyle.Bold;
            cache[key] = f;
            return f;
        }

        public GraphicsPath Path(string text, float em)
        {
            var p = new GraphicsPath();
            p.AddString(text, Fam, (int)Style, em, PointF.Empty, StringFormat.GenericTypographic);
            return p;
        }

        public RectangleF Bounds(string text, float em) { using (var p = Path(text, em)) return p.GetBounds(); }
    }

    static class Units
    {
        // The Stats API reports ball speed in km/h.
        public static double Convert(double kmh, string u) { return u == "mph" ? kmh * 0.621371 : kmh; }
        public static string Label(string u) { return u == "mph" ? "MPH" : "KM/H"; }
        public static string Short(string u) { return u == "mph" ? "mph" : "km/h"; }
        public const double MaxKmh = 216; // ball's max speed (6000 uu/s)
    }

    // ------------------------------------------------------------------ which screen
    // Saved by identity (main screen / a screen's device name / "follow the game"), never by list position,
    // because Windows reorders its screen list between restarts.
    static class Monitors
    {
        static DateTime lastLook = DateTime.MinValue;
        static Rectangle gameScreen = Rectangle.Empty;

        public static Rectangle Bounds(string m)
        {
            if (m == "Game")
            {
                if ((DateTime.UtcNow - lastLook).TotalSeconds > 1)
                {
                    lastLook = DateTime.UtcNow;
                    gameScreen = Rectangle.Empty;
                    try
                    {
                        foreach (var p in Process.GetProcessesByName("RocketLeague"))
                        {
                            if (p.MainWindowHandle != IntPtr.Zero) gameScreen = Screen.FromHandle(p.MainWindowHandle).Bounds;
                            p.Dispose();
                        }
                    }
                    catch { }
                }
                return gameScreen.IsEmpty ? Screen.PrimaryScreen.Bounds : gameScreen;
            }
            if (!string.IsNullOrEmpty(m) && m != "Main")
                foreach (var s in Screen.AllScreens) if (s.DeviceName == m) return s.Bounds;
            return Screen.PrimaryScreen.Bounds;
        }

        // Menu choices: main screen first, then the others left to right, then "follow the game".
        public static void Choices(out string[] labels, out string[] values)
        {
            var main = Screen.PrimaryScreen;
            var others = new List<Screen>();
            foreach (var s in Screen.AllScreens) if (!s.Primary) others.Add(s);
            others.Sort((a, b) => a.Bounds.X.CompareTo(b.Bounds.X));
            var l = new List<string> { "Main screen" }; var v = new List<string> { "Main" };
            int left = 0, right = 0;
            foreach (var s in others)
            {
                bool isLeft = s.Bounds.X < main.Bounds.X;
                int n = isLeft ? ++left : ++right;
                l.Add((isLeft ? "Left" : "Right") + " screen" + (n > 1 ? " " + n : ""));
                v.Add(s.DeviceName);
            }
            l.Add("Follow game"); v.Add("Game");
            labels = l.ToArray(); values = v.ToArray();
        }
    }

    // ------------------------------------------------------------------ live speed HUD
    class HudOverlay : LayeredWindow
    {
        public HudSettings S;
        public bool HoldDown;
        public double Target;          // latest km/h
        public double ShownKmh;        // smoothed km/h
        public bool Live;              // receiving match data
        public bool MoveMode;
        public bool Demo;
        public Action OpenSettings;
        public Action ToggleHidden;
        public Action Moved;
        float fade = 0;
        string lastKey = "";
        Point dragStart; int dragOX, dragOY; bool dragging;
        Rectangle lastRect;

        public HudOverlay(HudSettings s) { S = s; }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            Native.RegisterHotKey(Handle, 1, 0x2 | 0x4 | 0x4000, (uint)Keys.B); // Ctrl+Shift+B
            Native.RegisterHotKey(Handle, 2, 0x2 | 0x4 | 0x4000, (uint)Keys.H); // Ctrl+Shift+H
        }

        protected override void OnHandleDestroyed(EventArgs e)
        {
            Native.UnregisterHotKey(Handle, 1);
            Native.UnregisterHotKey(Handle, 2);
            base.OnHandleDestroyed(e);
        }

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == Native.WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();
                if (id == 1 && OpenSettings != null) OpenSettings();
                if (id == 2 && ToggleHidden != null) ToggleHidden();
            }
            base.WndProc(ref m);
        }

        public void Invalidate2() { lastKey = ""; }

        public void Tick(float dt)
        {
            ShownKmh += (Target - ShownKmh) * Math.Min(1.0, dt * 14.0);
            if (Math.Abs(Target - ShownKmh) < 0.05) ShownKmh = Target;
            bool shown = (S.ButtonMode == "Hold" && !string.IsNullOrEmpty(S.ShowButton)) ? (HoldDown || MoveMode) : !S.Hidden;
            bool visible = shown && (MoveMode || Demo || Live || !S.HideIdle);
            float goal = visible ? 1f : 0f;
            fade += (goal - fade) * Math.Min(1f, dt * 10f);
            if (Math.Abs(goal - fade) < 0.01f) fade = goal;

            TrackPeak();
            double v = Units.Convert(ShownKmh, S.Units);
            string key = string.Join("|", PeakText() ?? "", ScreenBounds().ToString(),v.ToString(S.Style == "Minimal" ? "F" + S.Decimals : "F0", CultureInfo.InvariantCulture), S.Font, S.Decimals, S.Style == "Meter" ? ((int)(ShownKmh * 2)).ToString() : "",
                (int)(fade * 255), S.Style, S.Color.ToArgb(), S.Heat && Target > 0 ? ((int)(ShownKmh / 2)).ToString() : "", S.Size, S.Opacity, S.Units,
                S.Anchor, S.OffsetX, S.OffsetY, S.Monitor, MoveMode, Live || Demo);
            if (key == lastKey) return;
            lastKey = key;
            Render(v);
        }

        Rectangle ScreenBounds() { return Monitors.Bounds(S.Monitor); }

        // ---- recent top speed: rolling max of the raw speed over the last PeakSeconds
        readonly Stopwatch clock = Stopwatch.StartNew();
        readonly List<KeyValuePair<double, double>> samples = new List<KeyValuePair<double, double>>();
        public double PeakKmh;

        void TrackPeak()
        {
            double now = clock.Elapsed.TotalSeconds;
            if (!(Live || Demo)) { samples.Clear(); PeakKmh = 0; return; }
            samples.Add(new KeyValuePair<double, double>(now, Target));
            int drop = 0;
            while (drop < samples.Count && now - samples[drop].Key > S.PeakSeconds) drop++;
            if (drop > 0) samples.RemoveRange(0, drop);
            double m = 0;
            foreach (var p in samples) if (p.Value > m) m = p.Value;
            PeakKmh = m;
        }

        string PeakText()
        {
            if (!S.Peak || !(Live || Demo) || PeakKmh < 1) return null;
            int dec = S.Style == "Minimal" ? S.Decimals : 0;
            return Units.Convert(PeakKmh, S.Units).ToString("F" + dec, CultureInfo.InvariantCulture);
        }

        Bitmap PeakBitmap(float k)
        {
            string txt = PeakText();
            if (txt == null) return null;
            Color c = S.Heat ? Draw.Heat(PeakKmh / Units.MaxKmh) : S.Color;
            var segs = new List<Draw.Seg>
            {
                new Draw.Seg { Text = "top", Color = c },
                new Draw.Seg { Text = txt, Color = c, GapEm = 0.45f }
            };
            return Draw.TextLine(segs, HudFont.Get(S.Font), 2f * k, 0);
        }

        void Render(double value)
        {
            if (S.Style == "Minimal") { RenderMinimal(value); return; }
            var hf = HudFont.Get(S.Font);
            float k = S.Size / 100f * Draw.Dpi;
            Color accent = S.Heat ? Draw.Heat(ShownKmh / Units.MaxKmh) : S.Color;
            bool hasData = Live || Demo;
            string num = hasData ? ((int)Math.Round(value)).ToString() : "--";
            string unit = Units.Label(S.Units);

            float numEm = 48 * k, unitEm = 14 * k;
            if (S.Style == "Arcade") numEm = 54 * k;
            RectangleF ref888 = hf.Bounds("888", numEm);
            RectangleF unitB = Draw.Bounds(unit, Draw.LabelFamily, unitEm);
            float numW = ref888.Width, numH = ref888.Height;

            float padX, padY, gap = 7 * k, barH = 0, barGap = 0;
            bool panel = S.Style == "Pill" || S.Style == "Meter";
            if (panel) { padX = 20 * k; padY = 12 * k; } else { padX = 12 * k; padY = 10 * k; }
            if (S.Style == "Meter") { barH = 5 * k; barGap = 9 * k; }

            float contentW = numW + gap + unitB.Width;
            float contentH = numH + barGap + barH;
            int W = (int)Math.Ceiling(contentW + padX * 2), H = (int)Math.Ceiling(contentH + padY * 2);
            if (MoveMode) { W += (int)(8 * k); H += (int)(8 * k); }
            float ox = MoveMode ? 4 * k : 0, oy = MoveMode ? 4 * k : 0;

            using (var bmp = new Bitmap(Math.Max(W, 1), Math.Max(H, 1), System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    Draw.Prep(g);
                    var box = new RectangleF(ox, oy, contentW + padX * 2, contentH + padY * 2);

                    if (MoveMode)
                    {
                        using (var b = new SolidBrush(Color.FromArgb(90, 20, 22, 30))) using (var rr = Draw.RoundRect(new RectangleF(1, 1, W - 2, H - 2), 10 * k)) g.FillPath(b, rr);
                        using (var pen = new Pen(Color.FromArgb(230, accent), 2 * Draw.Dpi) { DashStyle = DashStyle.Dash })
                        using (var rr = Draw.RoundRect(new RectangleF(1, 1, W - 2, H - 2), 10 * k)) g.DrawPath(pen, rr);
                    }

                    if (panel)
                    {
                        using (var rr = Draw.RoundRect(box, box.Height / 2f))
                        {
                            using (var b = new LinearGradientBrush(box, Color.FromArgb(205, 16, 18, 26), Color.FromArgb(205, 8, 9, 14), 90f)) g.FillPath(b, rr);
                            using (var pen = new Pen(Draw.WithA(accent, 110), 1.5f * k)) g.DrawPath(pen, rr);
                        }
                    }

                    float nx = box.X + padX, ny = box.Y + padY;
                    // number, right-aligned inside the fixed "888" box so it never jitters
                    using (var np = hf.Path(num, numEm))
                    {
                        var nb = np.GetBounds();
                        using (var m = new Matrix())
                        {
                            m.Translate(nx + numW - nb.Right, ny - ref888.Top);
                            if (S.Style == "Arcade") m.Shear(-0.14f, 0);
                            np.Transform(m);
                        }
                        if (S.Style == "Clean")
                        {
                            Draw.Shadow(g, np, k, 150);
                            using (var b = new SolidBrush(accent)) g.FillPath(b, np);
                        }
                        else if (S.Style == "Arcade")
                        {
                            Draw.Shadow(g, np, k, 170);
                            using (var pen = new Pen(Color.FromArgb(235, 10, 10, 16), 9 * k) { LineJoin = LineJoin.Round }) g.DrawPath(pen, np);
                            using (var pen = new Pen(accent, 5 * k) { LineJoin = LineJoin.Round }) g.DrawPath(pen, np);
                            using (var b = new SolidBrush(Color.White)) g.FillPath(b, np);
                        }
                        else
                        {
                            using (var b = new SolidBrush(Color.FromArgb(250, 248, 250, 255))) g.FillPath(b, np);
                        }
                    }

                    // unit label, bottom-aligned with the number
                    using (var up = Draw.TextPath(unit, Draw.LabelFamily, unitEm))
                    {
                        using (var m = new Matrix())
                        {
                            m.Translate(nx + numW + gap - unitB.Left, ny + numH - unitB.Bottom);
                            up.Transform(m);
                        }
                        Color uc = panel ? accent : Color.FromArgb(225, 235, 240, 250);
                        if (!panel) Draw.Shadow(g, up, k * 0.6f, 120);
                        using (var b = new SolidBrush(uc)) g.FillPath(b, up);
                    }

                    if (S.Style == "Meter")
                    {
                        var track = new RectangleF(nx, ny + numH + barGap, contentW, barH);
                        using (var rr = Draw.RoundRect(track, barH / 2)) using (var b = new SolidBrush(Color.FromArgb(55, 255, 255, 255))) g.FillPath(b, rr);
                        float f = (float)Math.Max(0, Math.Min(1, ShownKmh / Units.MaxKmh));
                        if (f > 0.005f)
                        {
                            var fill = new RectangleF(track.X, track.Y, Math.Max(barH, track.Width * f), barH);
                            using (var rr = Draw.RoundRect(fill, barH / 2)) using (var b = new SolidBrush(accent)) g.FillPath(b, rr);
                        }
                    }
                }

                Place(bmp);
            }
        }

        public Rectangle LastRect { get { return fade > 0.05f ? lastRect : Rectangle.Empty; } }
        public int AnchorCol { get { return S.Anchor.EndsWith("Left") ? 0 : S.Anchor.EndsWith("Right") ? 2 : 1; } }
        public int AnchorRow { get { return S.Anchor.StartsWith("Top") ? 0 : S.Anchor.StartsWith("Bottom") ? 2 : 1; } }

        // Adds the "top" line under the speed (above it when the HUD sits at the bottom of the screen).
        void Place(Bitmap bmp)
        {
            float k = S.Size / 100f * Draw.Dpi;
            using (var pb = PeakBitmap(k))
            {
                if (pb == null) { PlaceRaw(bmp); return; }
                int gap = (int)Math.Round(2 * k);
                int W = Math.Max(bmp.Width, pb.Width), H = bmp.Height + gap + pb.Height;
                int col = AnchorCol; bool above = AnchorRow == 2;
                using (var c = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
                {
                    using (var g = Graphics.FromImage(c))
                    {
                        g.Clear(Color.Transparent);
                        g.InterpolationMode = InterpolationMode.NearestNeighbor;
                        g.PixelOffsetMode = PixelOffsetMode.Half;
                        int mx = col == 0 ? 0 : col == 1 ? (W - bmp.Width) / 2 : W - bmp.Width;
                        int px = col == 0 ? 0 : col == 1 ? (W - pb.Width) / 2 : W - pb.Width;
                        g.DrawImage(bmp, new Rectangle(mx, above ? pb.Height + gap : 0, bmp.Width, bmp.Height));
                        g.DrawImage(pb, new Rectangle(px, above ? 0 : bmp.Height + gap, pb.Width, pb.Height));
                    }
                    PlaceRaw(c);
                }
            }
        }

        void PlaceRaw(Bitmap bmp)
        {
            int W = bmp.Width, H = bmp.Height;
            var sb = ScreenBounds();
            int col = AnchorCol, row = AnchorRow;
            int x = col == 0 ? sb.X : col == 1 ? sb.X + (sb.Width - W) / 2 : sb.Right - W;
            int y = row == 0 ? sb.Y : row == 1 ? sb.Y + (sb.Height - H) / 2 : sb.Bottom - H;
            x += (int)(S.OffsetX * Draw.Dpi) * (col == 2 ? -1 : 1);
            y += (int)(S.OffsetY * Draw.Dpi) * (row == 2 ? -1 : 1);
            x = Math.Max(sb.X, Math.Min(sb.Right - W, x));
            y = Math.Max(sb.Y, Math.Min(sb.Bottom - H, y));
            lastRect = new Rectangle(x, y, W, H);
            Push(bmp, x, y, (byte)(fade * S.Opacity / 100f * 255));
        }

        // Minimal: just "17.64 km/h" with a light shadow.
        void RenderMinimal(double value)
        {
            float k = S.Size / 100f * Draw.Dpi;
            Color accent = S.Heat ? Draw.Heat(ShownKmh / Units.MaxKmh) : S.Color;
            bool hasData = Live || Demo;
            string num = hasData ? value.ToString("F" + S.Decimals, CultureInfo.InvariantCulture) : "--";
            string refStr = "888" + (S.Decimals > 0 ? "." + new string('8', S.Decimals) : "");
            var segs = new List<Draw.Seg>
            {
                // left-side spots start the text at the edge like the plugin; others keep a fixed box so it never jiggles
                new Draw.Seg { Text = num, Color = accent, FixedRef = AnchorCol == 0 ? null : refStr },
                new Draw.Seg { Text = Units.Short(S.Units), Color = accent, GapEm = 0.45f }
            };
            int fr = MoveMode ? (int)(6 * k) : 0;
            using (var bmp = Draw.TextLine(segs, HudFont.Get(S.Font), 3f * k, fr))
            {
                if (MoveMode) using (var g = Graphics.FromImage(bmp)) { g.SmoothingMode = SmoothingMode.AntiAlias; DrawMoveFrameOver(g, bmp.Width, bmp.Height, accent, k); }
                Place(bmp);
            }
        }

        // drawn after the text (Pixel font), so only the dashed border, behind-ish tint kept light
        static void DrawMoveFrameOver(Graphics g, int W, int H, Color accent, float k)
        {
            using (var rr = Draw.RoundRect(new RectangleF(1, 1, W - 2, H - 2), 10 * k))
            {
                using (var b = new SolidBrush(Color.FromArgb(40, 20, 22, 30))) g.FillPath(b, rr);
                using (var pen = new Pen(Color.FromArgb(230, accent), 2 * Draw.Dpi) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, rr);
            }
        }

        static void DrawMoveFrame(Graphics g, int W, int H, Color accent, float k)
        {
            using (var rr = Draw.RoundRect(new RectangleF(1, 1, W - 2, H - 2), 10 * k))
            {
                using (var b = new SolidBrush(Color.FromArgb(90, 20, 22, 30))) g.FillPath(b, rr);
                using (var pen = new Pen(Color.FromArgb(230, accent), 2 * Draw.Dpi) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, rr);
            }
        }

        // drag-to-move (only when Move mode is on and the window is not click-through)
        protected override void OnMouseDown(MouseEventArgs e)
        {
            if (!MoveMode || e.Button != MouseButtons.Left) return;
            dragging = true; dragStart = Cursor.Position; dragOX = S.OffsetX; dragOY = S.OffsetY;
        }
        protected override void OnMouseMove(MouseEventArgs e)
        {
            if (!dragging) return;
            int col = S.Anchor.EndsWith("Left") ? 0 : S.Anchor.EndsWith("Right") ? 2 : 1;
            int row = S.Anchor.StartsWith("Top") ? 0 : S.Anchor.StartsWith("Bottom") ? 2 : 1;
            var p = Cursor.Position;
            int dx = (int)((p.X - dragStart.X) / Draw.Dpi), dy = (int)((p.Y - dragStart.Y) / Draw.Dpi);
            S.OffsetX = dragOX + (col == 2 ? -dx : dx);
            S.OffsetY = dragOY + (row == 2 ? -dy : dy);
            lastKey = "";
        }
        protected override void OnMouseUp(MouseEventArgs e)
        {
            if (dragging) { dragging = false; if (Moved != null) Moved(); }
        }
    }

    // ------------------------------------------------------------------ private goal popup
    class GoalPopup : LayeredWindow
    {
        public HudSettings S;
        double kmh; string scorer = ""; Color team; bool best;
        float t = -1; // seconds since ShownKmh, -1 = inactive

        public HudOverlay Hud;
        public GoalPopup(HudSettings s, HudOverlay hud) { S = s; Hud = hud; }

        Rectangle Screen0() { return Monitors.Bounds(S.Monitor); }

        // Where the goal message goes: under the speed, in the chat area, or top/middle of the screen.
        Point Where(int W, int H, float k, float slide, bool minimal)
        {
            var sb = Screen0();
            int x = sb.X + (sb.Width - W) / 2, y;
            var hr = Hud != null ? Hud.LastRect : Rectangle.Empty;
            if (S.PopupPos == "Under" && !hr.IsEmpty)
            {
                int col = Hud.AnchorCol;
                x = col == 0 ? hr.X : col == 2 ? hr.Right - W : hr.X + (hr.Width - W) / 2;
                y = Hud.AnchorRow == 2 ? hr.Y - H - (int)(4 * k) : hr.Bottom + (int)(4 * k);
            }
            else if (S.PopupPos == "Chat")
            {
                x = sb.X + (int)(sb.Width * 0.012);
                y = sb.Y + (int)(sb.Height * 0.62);
            }
            else if (S.PopupPos == "Middle") y = sb.Y + (int)(sb.Height * 0.30) - H / 2;
            else y = sb.Y + (int)(sb.Height * 0.12);
            y += (int)(-10 * k * slide);
            x = Math.Max(sb.X, Math.Min(sb.Right - W, x));
            y = Math.Max(sb.Y, Math.Min(sb.Bottom - H, y));
            return new Point(x, y);
        }

        void RenderMinimal(float alpha, float slide)
        {
            float k = Draw.Dpi * S.Size / 100f;
            Color accent = S.Heat ? Draw.Heat(kmh / Units.MaxKmh) : S.Color;
            string speed = Units.Convert(kmh, S.Units).ToString("F" + Math.Max(1, S.Decimals), CultureInfo.InvariantCulture);
            string line = "Goal: " + speed + " " + Units.Short(S.Units) + (best ? " (best)" : "");
            var segs = new List<Draw.Seg> { new Draw.Seg { Text = line, Color = accent } };
            using (var bmp = Draw.TextLine(segs, HudFont.Get(S.Font), 2.4f * k, 0))
            {
                var p = Where(bmp.Width, bmp.Height, k, slide, true);
                Push(bmp, p.X, p.Y, (byte)Math.Max(0, Math.Min(255, alpha * 255)));
            }
        }

        public void Show(double goalKmh, string scorerName, int teamNum, bool sessionBest)
        {
            kmh = goalKmh; scorer = ""; best = sessionBest; // scorer name intentionally not shown
            team = teamNum == 1 ? Color.FromArgb(255, 160, 50) : teamNum == 0 ? Color.FromArgb(70, 160, 255) : Color.White;
            t = 0;
        }

        public void Tick(float dt)
        {
            if (t < 0) return;
            t += dt;
            float hold = S.GoalSeconds;
            float a, slide;
            if (t < 0.18f) { a = t / 0.18f; slide = 1 - a; }
            else if (t < 0.18f + hold) { a = 1; slide = 0; }
            else if (t < 0.18f + hold + 0.45f) { a = 1 - (t - 0.18f - hold) / 0.45f; slide = 0; }
            else { a = 0; slide = 0; t = -1; }
            Render(a, slide);
        }

        void Render(float alpha, float slide)
        {
            if (S.PopupStyle == "Minimal") { RenderMinimal(alpha, slide); return; }
            float k = Draw.Dpi * Math.Max(0.8f, S.Size / 100f);
            Color accent = S.Heat ? Draw.Heat(kmh / Units.MaxKmh) : S.Color;
            double v = Units.Convert(kmh, S.Units);
            string big = v.ToString("0.0", CultureInfo.InvariantCulture);
            string unit = Units.Short(S.Units);
            string label = best ? "GOAL SPEED  ·  SESSION BEST" : "GOAL SPEED";

            float bigEm = 40 * k, unitEm = 18 * k, lblEm = 12.5f * k, nameEm = 14 * k;
            var bigB = Draw.Bounds(big, Draw.NumFamily, bigEm);
            var bigRef = Draw.Bounds("8", Draw.NumFamily, bigEm);
            var unitB = Draw.Bounds(unit, Draw.LabelFamily, unitEm);
            var lblB = Draw.Bounds(label, Draw.LabelFamily, lblEm);
            string who = scorer.Length > 0 ? scorer : "";
            var whoB = who.Length > 0 ? Draw.Bounds(who, Draw.LabelFamily, nameEm) : RectangleF.Empty;
            var capRef = Draw.Bounds("H", Draw.LabelFamily, lblEm);
            var nameRef = Draw.Bounds("H", Draw.LabelFamily, nameEm);

            float padX = 24 * k, padY = 15 * k, g1 = 9 * k, g2 = 10 * k, gapU = 7 * k, dot = 8 * k;
            float row2W = bigB.Width + gapU + unitB.Width;
            float row3W = who.Length > 0 ? dot + 8 * k + whoB.Width : 0;
            float cw = Math.Max(Math.Max(lblB.Width, row2W), row3W);
            float ch = capRef.Height + g1 + bigRef.Height + (who.Length > 0 ? g2 + nameRef.Height : 0);
            int W = (int)Math.Ceiling(cw + padX * 2) + 4, H = (int)Math.Ceiling(ch + padY * 2) + 4;

            using (var bmp = new Bitmap(W, H, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    Draw.Prep(g);
                    var box = new RectangleF(2, 2, W - 4, H - 4);
                    using (var rr = Draw.RoundRect(box, 14 * k))
                    {
                        using (var b = new LinearGradientBrush(box, Color.FromArgb(225, 18, 20, 29), Color.FromArgb(225, 9, 10, 15), 90f)) g.FillPath(b, rr);
                        using (var pen = new Pen(Draw.WithA(accent, 150), 1.5f * k)) g.DrawPath(pen, rr);
                    }
                    // accent strip on top
                    using (var strip = Draw.RoundRect(new RectangleF(box.X + box.Width * 0.3f, box.Y, box.Width * 0.4f, 3 * k), 1.5f * k))
                    using (var b = new SolidBrush(accent)) g.FillPath(b, strip);

                    float cx = box.X + box.Width / 2f, y = box.Y + padY;
                    using (var p = Draw.TextPath(label, Draw.LabelFamily, lblEm))
                    {
                        using (var m = new Matrix()) { m.Translate(cx - lblB.Width / 2 - lblB.Left, y - capRef.Top); p.Transform(m); }
                        using (var b = new SolidBrush(Draw.WithA(accent, 235))) g.FillPath(b, p);
                    }
                    y += capRef.Height + g1;
                    float rx = cx - row2W / 2;
                    using (var p = Draw.TextPath(big, Draw.NumFamily, bigEm))
                    {
                        using (var m = new Matrix()) { m.Translate(rx - bigB.Left, y - bigRef.Top); p.Transform(m); }
                        using (var b = new SolidBrush(Color.White)) g.FillPath(b, p);
                    }
                    using (var p = Draw.TextPath(unit, Draw.LabelFamily, unitEm))
                    {
                        using (var m = new Matrix()) { m.Translate(rx + bigB.Width + gapU - unitB.Left, y + bigRef.Height - unitB.Bottom); p.Transform(m); }
                        using (var b = new SolidBrush(Color.FromArgb(200, 225, 230, 240))) g.FillPath(b, p);
                    }
                    y += bigRef.Height;
                    if (who.Length > 0)
                    {
                        y += g2;
                        float wx = cx - row3W / 2;
                        using (var b = new SolidBrush(team)) g.FillEllipse(b, wx, y + nameRef.Height / 2 - dot / 2, dot, dot);
                        using (var p = Draw.TextPath(who, Draw.LabelFamily, nameEm))
                        {
                            using (var m = new Matrix()) { m.Translate(wx + dot + 8 * k - whoB.Left, y - nameRef.Top); p.Transform(m); }
                            using (var b = new SolidBrush(Color.FromArgb(215, 220, 225, 235))) g.FillPath(b, p);
                        }
                    }
                }

                var pt = Where(W, H, k, slide, false);
                Push(bmp, pt.X, pt.Y, (byte)Math.Max(0, Math.Min(255, alpha * 255)));
            }
        }
    }

    // ------------------------------------------------------------------ settings UI widgets (dark, flat)
    static class Theme
    {
        public static Color Bg = Color.FromArgb(15, 17, 23);
        public static Color Card = Color.FromArgb(24, 27, 36);
        public static Color Line = Color.FromArgb(42, 46, 60);
        public static Color Text = Color.FromArgb(232, 235, 242);
        public static Color Dim = Color.FromArgb(140, 147, 165);
        public static Color Btn = Color.FromArgb(34, 38, 50);
        public static Color BtnHot = Color.FromArgb(46, 51, 66);
        public static int Px(float v) { return (int)Math.Round(v * Draw.Dpi); }
    }

    class FlatButton : Control
    {
        public bool Selected;
        public Color Accent = Color.FromArgb(0x35, 0xD7, 0xFF);
        public Color? Swatch;
        bool hot;
        public FlatButton(string text)
        {
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            Cursor = Cursors.Hand;
            Font = new Font("Segoe UI Semibold", 9f);
            ForeColor = Theme.Text;
            BackColor = Color.Transparent;
        }
        protected override void OnMouseEnter(EventArgs e) { hot = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { hot = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            float rad = Theme.Px(7);
            using (var p = Draw.RoundRect(r, rad))
            {
                if (Swatch.HasValue)
                {
                    using (var b = new SolidBrush(Swatch.Value)) g.FillPath(b, p);
                    if (Selected) using (var pen = new Pen(Color.White, Theme.Px(2.5f))) g.DrawPath(pen, p);
                    else if (hot) using (var pen = new Pen(Color.FromArgb(150, 255, 255, 255), Theme.Px(1.5f))) g.DrawPath(pen, p);
                    return;
                }
                Color bg = Selected ? Draw.WithA(Accent, 46) : hot ? Theme.BtnHot : Theme.Btn;
                using (var b = new SolidBrush(bg)) g.FillPath(b, p);
                using (var pen = new Pen(Selected ? Accent : Theme.Line, Selected ? Theme.Px(1.5f) : 1f)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, Width, Height), Selected ? Color.White : ForeColor,
                TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter | TextFormatFlags.EndEllipsis);
        }
    }

    class FlatSlider : Control
    {
        public int Min = 0, Max = 100, Value = 50;
        public Color Accent = Color.FromArgb(0x35, 0xD7, 0xFF);
        public event EventHandler ValueChanged;
        bool drag;
        public FlatSlider()
        {
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent;
            Cursor = Cursors.Hand;
        }
        float Knob { get { return Theme.Px(8); } }
        void SetFromX(int x)
        {
            float k = Knob;
            float f = (x - k) / Math.Max(1f, Width - 2 * k);
            int v = (int)Math.Round(Min + Math.Max(0, Math.Min(1, f)) * (Max - Min));
            if (v != Value) { Value = v; Invalidate(); if (ValueChanged != null) ValueChanged(this, EventArgs.Empty); }
        }
        protected override void OnMouseDown(MouseEventArgs e) { drag = true; SetFromX(e.X); }
        protected override void OnMouseMove(MouseEventArgs e) { if (drag) SetFromX(e.X); }
        protected override void OnMouseUp(MouseEventArgs e) { drag = false; }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            float k = Knob, cy = Height / 2f, th = Theme.Px(4);
            float f = (Value - Min) / (float)Math.Max(1, Max - Min);
            float x = k + f * (Width - 2 * k);
            using (var p = Draw.RoundRect(new RectangleF(k, cy - th / 2, Width - 2 * k, th), th / 2)) using (var b = new SolidBrush(Theme.Line)) g.FillPath(b, p);
            using (var p = Draw.RoundRect(new RectangleF(k, cy - th / 2, Math.Max(th, x - k), th), th / 2)) using (var b = new SolidBrush(Accent)) g.FillPath(b, p);
            using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, x - k, cy - k, 2 * k, 2 * k);
        }
    }

    class FlatToggle : Control
    {
        public bool Checked;
        public Color Accent = Color.FromArgb(0x35, 0xD7, 0xFF);
        public event EventHandler CheckedChanged;
        public FlatToggle(string text)
        {
            Text = text;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw | ControlStyles.SupportsTransparentBackColor, true);
            BackColor = Color.Transparent; ForeColor = Theme.Text; Cursor = Cursors.Hand;
            Font = new Font("Segoe UI", 9.5f);
        }
        protected override void OnClick(EventArgs e) { Checked = !Checked; Invalidate(); if (CheckedChanged != null) CheckedChanged(this, e); base.OnClick(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias;
            float h = Theme.Px(20), w = Theme.Px(36), y = (Height - h) / 2f, x = Width - w - 1;
            using (var p = Draw.RoundRect(new RectangleF(x, y, w, h), h / 2))
            using (var b = new SolidBrush(Checked ? Accent : Theme.Line)) g.FillPath(b, p);
            float kd = h - Theme.Px(6);
            float kx = Checked ? x + w - kd - Theme.Px(3) : x + Theme.Px(3);
            using (var b = new SolidBrush(Checked ? Color.FromArgb(15, 17, 23) : Color.FromArgb(200, 205, 215))) g.FillEllipse(b, kx, y + Theme.Px(3), kd, kd);
            TextRenderer.DrawText(g, Text, Font, new Rectangle(0, 0, (int)x - Theme.Px(8), Height), ForeColor, TextFormatFlags.Left | TextFormatFlags.VerticalCenter);
        }
    }

    // ------------------------------------------------------------------ settings window
    class SettingsForm : Form, IMessageFilter
    {
        readonly App app;
        HudSettings S { get { return app.S; } }
        Label statusDot, statusText, liveNum, feedText;
        FlatButton feedFix;
        ListBox goals;
        readonly List<Action> refreshers = new List<Action>();
        readonly List<Control> accented = new List<Control>();
        FlowLayoutPanel body;
        int innerW;

        public SettingsForm(App a)
        {
            app = a;
            Text = "Ball Speed HUD";
            BackColor = Theme.Bg;
            ForeColor = Theme.Text;
            Font = new Font("Segoe UI", 9.5f);
            FormBorderStyle = FormBorderStyle.FixedSingle;
            MaximizeBox = false;
            StartPosition = FormStartPosition.CenterScreen;
            ShowIcon = true;
            Icon = a.AppIcon;
            innerW = Theme.Px(440);
            int barW = Theme.Px(12);
            ClientSize = new Size(innerW + Theme.Px(40) + barW, Math.Min(Theme.Px(820), Screen.PrimaryScreen.WorkingArea.Height - Theme.Px(60)));

            // Scrolling: a fixed viewport with the whole page inside it, moved up/down smoothly.
            // Vertical only, always reaches the very bottom, slim custom scrollbar on the right.
            bar = new ScrollBarStrip { Dock = DockStyle.Right, Width = barW, BackColor = Theme.Bg };
            view = new BufferedPanel { Dock = DockStyle.Fill, BackColor = Theme.Bg };
            body = new FlowLayoutPanel
            {
                FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink,
                Padding = new Padding(Theme.Px(20), Theme.Px(16), Theme.Px(20), Theme.Px(28)), BackColor = Theme.Bg, Location = new Point(0, 0)
            };
            view.Controls.Add(body);
            Controls.Add(view);
            Controls.Add(bar);
            Build();
            RefreshAll();

            bar.Paint += PaintBar;
            bar.MouseDown += BarDown;
            bar.MouseMove += BarMove;
            bar.MouseUp += (s, e) => { dragging = false; bar.Invalidate(); };
            bar.MouseEnter += (s, e) => { barHot = true; bar.Invalidate(); };
            bar.MouseLeave += (s, e) => { barHot = false; bar.Invalidate(); };
            view.Resize += (s, e) => ScrollTo(scrollTarget, true);
            body.SizeChanged += (s, e) => ScrollTo(scrollTarget, true);
            scrollTimer = new System.Windows.Forms.Timer { Interval = 15 };
            scrollTimer.Tick += (s, e) =>
            {
                scrollPos += (scrollTarget - scrollPos) * 0.35f;
                if (Math.Abs(scrollTarget - scrollPos) < 0.5f) { scrollPos = scrollTarget; scrollTimer.Stop(); }
                ApplyScroll();
            };
            Application.AddMessageFilter(this);
        }

        // ---- scrolling
        class BufferedPanel : Panel { public BufferedPanel() { DoubleBuffered = true; } }
        class ScrollBarStrip : Control { public ScrollBarStrip() { SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true); } }
        Panel view; ScrollBarStrip bar; System.Windows.Forms.Timer scrollTimer;
        float scrollPos, scrollTarget; bool dragging, barHot; int dragY; float dragStart;

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ExStyle |= 0x02000000; return cp; } // WS_EX_COMPOSITED: no flicker while scrolling
        }

        int MaxScroll { get { return Math.Max(0, body.Height - view.ClientSize.Height); } }

        void ScrollTo(float y, bool instant)
        {
            scrollTarget = Math.Max(0, Math.Min(MaxScroll, y));
            if (instant) { scrollPos = scrollTarget; ApplyScroll(); }
            else if (!scrollTimer.Enabled) scrollTimer.Start();
        }

        void ApplyScroll()
        {
            int y = -(int)Math.Round(scrollPos);
            if (body.Top != y) body.Top = y;
            bar.Invalidate();
        }

        Rectangle Thumb()
        {
            int vh = view.ClientSize.Height, ch = Math.Max(1, body.Height);
            if (ch <= vh) return Rectangle.Empty;
            int h = Math.Max(Theme.Px(36), vh * vh / ch);
            int y = (int)((vh - h) * (scrollPos / Math.Max(1, MaxScroll)));
            return new Rectangle(Theme.Px(3), y, bar.Width - Theme.Px(6), h);
        }

        void PaintBar(object s, PaintEventArgs e)
        {
            var t = Thumb(); if (t.IsEmpty) return;
            e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
            var c = dragging || barHot ? Theme.Dim : Theme.Line;
            using (var b = new SolidBrush(c)) using (var p = Draw.RoundRect(new RectangleF(t.X, t.Y + 2, t.Width, t.Height - 4), t.Width / 2f)) e.Graphics.FillPath(b, p);
        }

        void BarDown(object s, MouseEventArgs e)
        {
            var t = Thumb(); if (t.IsEmpty) return;
            if (e.Y >= t.Top && e.Y <= t.Bottom) { dragging = true; dragY = e.Y; dragStart = scrollPos; }
            else ScrollTo(scrollTarget + (e.Y < t.Top ? -1 : 1) * view.ClientSize.Height * 0.9f, false);
        }

        void BarMove(object s, MouseEventArgs e)
        {
            if (!dragging) return;
            var t = Thumb(); int track = view.ClientSize.Height - t.Height;
            if (track > 0) ScrollTo(dragStart + (e.Y - dragY) * (MaxScroll / (float)track), true);
        }

        // Mouse wheel anywhere over the window scrolls the page (not whatever control happens to have focus).
        public bool PreFilterMessage(ref Message m)
        {
            if (m.Msg != 0x020A || !Visible || IsDisposed) return false;
            if (!RectangleToScreen(ClientRectangle).Contains(Cursor.Position)) return false;
            var hit = FindControlAt(Cursor.Position);
            if (hit is ListBox && ((ListBox)hit).Items.Count * ((ListBox)hit).ItemHeight > hit.Height) return false;
            int delta = (short)((long)m.WParam >> 16);
            ScrollTo(scrollTarget - delta / 120f * Theme.Px(90), false);
            return true;
        }

        Control FindControlAt(Point screen)
        {
            Control c = this;
            while (true)
            {
                var child = c.GetChildAtPoint(c.PointToClient(screen), GetChildAtPointSkip.Invisible);
                if (child == null) return c;
                c = child;
            }
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; app.SetMoveMode(false); Hide(); return; }
            base.OnFormClosing(e);
        }

        Label L(string text, float size, Color c, bool bold = false)
        {
            return new Label
            {
                Text = text, AutoSize = true, ForeColor = c, BackColor = Color.Transparent,
                Font = new Font(bold ? "Segoe UI Semibold" : "Segoe UI", size), Margin = new Padding(0)
            };
        }

        Panel Section(string title)
        {
            var h = L(title.ToUpperInvariant(), 8.5f, Theme.Dim, true);
            h.Margin = new Padding(Theme.Px(2), Theme.Px(14), 0, Theme.Px(6));
            body.Controls.Add(h);
            var card = new Panel { BackColor = Theme.Card, Width = innerW, Margin = new Padding(0), Padding = new Padding(Theme.Px(14)) };
            card.Paint += (s, e) =>
            {
                e.Graphics.SmoothingMode = SmoothingMode.AntiAlias;
                using (var pen = new Pen(Theme.Line)) using (var p = Draw.RoundRect(new RectangleF(0, 0, card.Width - 1, card.Height - 1), Theme.Px(10))) e.Graphics.DrawPath(pen, p);
            };
            body.Controls.Add(card);
            return card;
        }

        // simple vertical stacker inside a card
        class Stack { public Panel P; public int Y; public int W; }
        Stack Begin(Panel card) { return new Stack { P = card, Y = Theme.Px(14), W = innerW - Theme.Px(28) }; }
        void Add(Stack st, Control c, int h, int gapAfter = 10)
        {
            c.Location = new Point(Theme.Px(14), st.Y);
            c.Size = new Size(st.W, h);
            st.P.Controls.Add(c);
            st.Y += h + Theme.Px(gapAfter);
        }
        void End(Stack st) { st.P.Height = st.Y + Theme.Px(4); }

        Panel Row(Stack st, int h) { var p = new Panel { BackColor = Color.Transparent }; Add(st, p, h); return p; }

        void Segmented(Stack st, string[] labels, string[] values, Func<string> get, Action<string> set)
        {
            var row = Row(st, Theme.Px(32));
            int n = labels.Length, gap = Theme.Px(6), w = (st.W - gap * (n - 1)) / n;
            var btns = new List<FlatButton>();
            for (int i = 0; i < n; i++)
            {
                var b = new FlatButton(labels[i]) { Location = new Point(i * (w + gap), 0), Size = new Size(w, Theme.Px(32)) };
                string v = values[i];
                b.Click += (s, e) => { set(v); app.Changed(); RefreshAll(); };
                row.Controls.Add(b); btns.Add(b); accented.Add(b);
            }
            refreshers.Add(() => { for (int i = 0; i < n; i++) btns[i].Selected = get() == values[i]; foreach (var b in btns) b.Invalidate(); });
        }

        void Caption(Stack st, string text)
        {
            var l = L(text, 8.5f, Theme.Dim, true);
            l.AutoSize = false;
            Add(st, l, Theme.Px(18), 3);
        }

        void SliderRow(Stack st, string label, int min, int max, Func<int> get, Action<int> set, Func<int, string> fmt)
        {
            var row = Row(st, Theme.Px(28));
            var l = L(label, 9.5f, Theme.Text); l.Location = new Point(0, Theme.Px(4)); row.Controls.Add(l);
            var val = L("", 9.5f, Theme.Dim); val.AutoSize = false; val.TextAlign = ContentAlignment.MiddleRight;
            val.Size = new Size(Theme.Px(70), Theme.Px(28)); val.Location = new Point(st.W - Theme.Px(70), 0); row.Controls.Add(val);
            var sl = new FlatSlider { Min = min, Max = max, Location = new Point(Theme.Px(110), 0), Size = new Size(st.W - Theme.Px(110) - Theme.Px(76), Theme.Px(28)) };
            sl.ValueChanged += (s, e) => { set(sl.Value); val.Text = fmt(sl.Value); app.Changed(); };
            row.Controls.Add(sl); accented.Add(sl);
            refreshers.Add(() => { sl.Value = get(); val.Text = fmt(sl.Value); sl.Invalidate(); });
        }

        void Toggle(Stack st, string label, Func<bool> get, Action<bool> set)
        {
            var t = new FlatToggle(label);
            t.CheckedChanged += (s, e) => { set(t.Checked); app.Changed(); RefreshAll(); };
            Add(st, t, Theme.Px(28), 6);
            accented.Add(t);
            refreshers.Add(() => { t.Checked = get(); t.Invalidate(); });
        }

        void Build()
        {
            // ---- header / status
            var head = new Panel { Width = innerW, Height = Theme.Px(92), BackColor = Color.Transparent, Margin = new Padding(0) };
            var title = L("Ball Speed HUD", 17f, Theme.Text, true); title.Location = new Point(0, 0); head.Controls.Add(title);
            statusDot = L("●", 10f, Theme.Dim); statusDot.Location = new Point(Theme.Px(2), Theme.Px(42)); head.Controls.Add(statusDot);
            statusText = L("", 9.5f, Theme.Dim); statusText.Location = new Point(Theme.Px(20), Theme.Px(42)); head.Controls.Add(statusText);
            var sub = L("Ctrl+Shift+B opens this menu   ·   Ctrl+Shift+H hides the HUD", 8.5f, Theme.Dim);
            sub.Location = new Point(Theme.Px(2), Theme.Px(66)); head.Controls.Add(sub);
            liveNum = L("--", 22f, Theme.Text, true); liveNum.AutoSize = false; liveNum.TextAlign = ContentAlignment.MiddleRight;
            liveNum.Size = new Size(Theme.Px(150), Theme.Px(44)); liveNum.Location = new Point(innerW - Theme.Px(150), 0); head.Controls.Add(liveNum);
            body.Controls.Add(head);

            // ---- game feed
            var cf = Section("Game connection");
            var sf = Begin(cf);
            feedText = L("", 9f, Theme.Dim); feedText.AutoSize = false;
            Add(sf, feedText, Theme.Px(38), 6);
            feedFix = new FlatButton("Set live updates to 60 / sec");
            feedFix.Click += (s, e) => FixFeed();
            Add(sf, feedFix, Theme.Px(32), 4);
            accented.Add(feedFix);
            Toggle(sf, "Keep it at 60 automatically (game updates reset it)", () => S.KeepRate, v => { S.KeepRate = v; if (v) app.AutoRate(); RefreshFeed(); });
            End(sf);

            // ---- style
            var cs = Section("Style");
            var ss = Begin(cs);
            Segmented(ss, new[] { "Minimal", "Pill", "Meter", "Clean", "Arcade" }, new[] { "Minimal", "Pill", "Meter", "Clean", "Arcade" }, () => S.Style, v => S.Style = v);
            Caption(ss, "Font");
            var fontGrid = Row(ss, Theme.Px(32 * 3 + 12));
            var fBtns = new List<FlatButton>();
            int fgap = Theme.Px(6), fw = (ss.W - fgap * 3) / 4;
            for (int i = 0; i < HudFont.Choices.Length; i++)
            {
                string name = HudFont.Choices[i];
                var b = new FlatButton(HudFont.Labels[i]) { Tag = name, Location = new Point((i % 4) * (fw + fgap), (i / 4) * (Theme.Px(32) + fgap)), Size = new Size(fw, Theme.Px(32)) };
                try { b.Font = new Font(HudFont.Get(name).Fam, 8.5f); } catch { }
                b.Click += (s, e) => { S.Font = name; app.Changed(); RefreshAll(); };
                fontGrid.Controls.Add(b); fBtns.Add(b); accented.Add(b);
            }
            refreshers.Add(() => { foreach (var b in fBtns) { b.Selected = HudFont.Normalize(S.Font) == (string)b.Tag; b.Invalidate(); } });
            Caption(ss, "Units");
            Segmented(ss, new[] { "km/h", "mph" }, new[] { "kmh", "mph" }, () => S.Units, v => S.Units = v);
            Caption(ss, "Decimals (Minimal)");
            Segmented(ss, new[] { "17", "17.6", "17.64" }, new[] { "0", "1", "2" }, () => S.Decimals.ToString(), v => S.Decimals = int.Parse(v));
            SliderRow(ss, "Size", 50, 250, () => S.Size, v => S.Size = v, v => v + "%");
            SliderRow(ss, "Opacity", 20, 100, () => S.Opacity, v => S.Opacity = v, v => v + "%");
            End(ss);

            // ---- color
            var cpk = Section("Recent top speed");
            var spk = Begin(cpk);
            Toggle(spk, "Show the fastest hit from the last few seconds", () => S.Peak, v => S.Peak = v);
            Caption(spk, "Look back");
            Segmented(spk, new[] { "3 sec", "5 sec", "7 sec", "10 sec" }, new[] { "3", "5", "7", "10" }, () => S.PeakSeconds.ToString(), v => S.PeakSeconds = int.Parse(v));
            End(spk);

            var cc = Section("Color");
            var sc = Begin(cc);
            var sw = Row(sc, Theme.Px(30));
            Color[] presets = {
                Color.FromArgb(0x35,0xD7,0xFF), Color.FromArgb(0x2F,0x7C,0xFF), Color.FromArgb(0xA7,0x6B,0xFF), Color.FromArgb(0xFF,0x4F,0xB0),
                Color.FromArgb(0xFF,0x5A,0x4E), Color.FromArgb(0xFF,0x9A,0x2E), Color.FromArgb(0xFF,0xD7,0x3A), Color.FromArgb(0x00,0xFF,0x00),
                Color.FromArgb(0xF2,0xF4,0xF8) };
            int sg = Theme.Px(7), swW = Theme.Px(30);
            var swBtns = new List<FlatButton>();
            for (int i = 0; i < presets.Length; i++)
            {
                var c = presets[i];
                var b = new FlatButton("") { Swatch = c, Location = new Point(i * (swW + sg), 0), Size = new Size(swW, swW) };
                b.Click += (s, e) => { S.Color = c; S.Heat = false; app.Changed(); RefreshAll(); };
                sw.Controls.Add(b); swBtns.Add(b);
            }
            var custom = new FlatButton("Custom…") { Location = new Point(presets.Length * (swW + sg), 0), Size = new Size(sc.W - presets.Length * (swW + sg), swW) };
            custom.Click += (s, e) =>
            {
                using (var cd = new ColorDialog { Color = S.Color, FullOpen = true })
                    if (cd.ShowDialog(this) == DialogResult.OK) { S.Color = cd.Color; S.Heat = false; app.Changed(); RefreshAll(); }
            };
            sw.Controls.Add(custom); accented.Add(custom);
            refreshers.Add(() =>
            {
                bool any = false;
                for (int i = 0; i < presets.Length; i++) { swBtns[i].Selected = !S.Heat && presets[i].ToArgb() == S.Color.ToArgb(); any |= swBtns[i].Selected; swBtns[i].Invalidate(); }
                custom.Selected = !S.Heat && !any; custom.Invalidate();
            });
            Toggle(sc, "Heat mode — color changes with ball speed", () => S.Heat, v => S.Heat = v);
            End(sc);

            // ---- position
            var cpn = Section("Position");
            var sp = Begin(cpn);
            var gridRow = Row(sp, Theme.Px(3 * 30 + 2 * 6));
            string[] anchors = { "TopLeft", "TopCenter", "TopRight", "MiddleLeft", "MiddleCenter", "MiddleRight", "BottomLeft", "BottomCenter", "BottomRight" };
            var aBtns = new List<FlatButton>();
            int cellW = Theme.Px(52), cellH = Theme.Px(30), cg = Theme.Px(6);
            for (int i = 0; i < 9; i++)
            {
                string an = anchors[i];
                var b = new FlatButton("") { Location = new Point((i % 3) * (cellW + cg), (i / 3) * (cellH + cg)), Size = new Size(cellW, cellH) };
                b.Click += (s, e) => { S.Anchor = an; S.OffsetX = 0; S.OffsetY = an.StartsWith("Middle") ? 0 : 24; app.Changed(); RefreshAll(); };
                gridRow.Controls.Add(b); aBtns.Add(b); accented.Add(b);
            }
            var posHint = L("Pick a corner, then fine-tune by dragging.", 9f, Theme.Dim);
            posHint.AutoSize = false; posHint.Size = new Size(sp.W - Theme.Px(190), Theme.Px(40));
            posHint.Location = new Point(Theme.Px(190), 0); gridRow.Controls.Add(posHint);
            var moveBtn = new FlatButton("Drag to move") { Location = new Point(Theme.Px(190), Theme.Px(42)), Size = new Size(sp.W - Theme.Px(190), Theme.Px(30)) };
            moveBtn.Click += (s, e) => { app.SetMoveMode(!app.Hud.MoveMode); RefreshAll(); };
            gridRow.Controls.Add(moveBtn); accented.Add(moveBtn);
            refreshers.Add(() =>
            {
                for (int i = 0; i < 9; i++) { aBtns[i].Selected = S.Anchor == anchors[i]; aBtns[i].Invalidate(); }
                moveBtn.Selected = app.Hud.MoveMode; moveBtn.Text = app.Hud.MoveMode ? "Done moving" : "Drag to move"; moveBtn.Invalidate();
            });
            if (Screen.AllScreens.Length > 1)
            {
                string[] labels, vals;
                Monitors.Choices(out labels, out vals);
                Segmented(sp, labels, vals, () => S.Monitor, v => S.Monitor = v);
            }
            Toggle(sp, "Only show during matches", () => S.HideIdle, v => S.HideIdle = v);
            End(sp);

            // ---- goals
            var cg2 = Section("Goal speed (only you can see it)");
            var sgl = Begin(cg2);
            Toggle(sgl, "Show goal speed when someone scores", () => S.GoalPopup, v => S.GoalPopup = v);
            Caption(sgl, "Look");
            Segmented(sgl, new[] { "Minimal line", "Card" }, new[] { "Minimal", "Card" }, () => S.PopupStyle, v => S.PopupStyle = v);
            Caption(sgl, "Where");
            Segmented(sgl, new[] { "Under speed", "Chat area", "Top", "Middle" }, new[] { "Under", "Chat", "Top", "Middle" }, () => S.PopupPos, v => S.PopupPos = v);
            SliderRow(sgl, "Show for", 2, 10, () => S.GoalSeconds, v => S.GoalSeconds = v, v => v + " sec");
            var test = new FlatButton("Preview goal popup");
            test.Click += (s, e) => app.Popup.Show(112.37, "You", 0, false);
            Add(sgl, test, Theme.Px(32));
            accented.Add(test);
            var gl = L("This session", 8.5f, Theme.Dim, true);
            Add(sgl, gl, Theme.Px(18), 4);
            goals = new ListBox { BorderStyle = BorderStyle.None, BackColor = Theme.Card, ForeColor = Theme.Text, Font = new Font("Segoe UI", 9.5f), IntegralHeight = false, SelectionMode = SelectionMode.None };
            Add(sgl, goals, Theme.Px(96), 4);
            End(sgl);

            // ---- extra
            var cx = Section("Extras");
            var sx = Begin(cx);
            Toggle(sx, "Demo mode — fake ball speed to preview styles", () => app.Hud.Demo, v => app.Hud.Demo = v);
            Toggle(sx, "Start with Windows", () => App.Autostart, v => App.Autostart = v);
            Caption(sx, "Show/hide button (works in-game: key, mouse side button or controller)");
            var brow = Row(sx, Theme.Px(32));
            var bset = new FlatButton("Set button") { Location = new Point(0, 0), Size = new Size(sx.W - Theme.Px(86), Theme.Px(32)) };
            bset.Click += (s, e) => { app.StartCapture(); RefreshAll(); };
            var bclr = new FlatButton("Clear") { Location = new Point(sx.W - Theme.Px(80), 0), Size = new Size(Theme.Px(80), Theme.Px(32)) };
            bclr.Click += (s, e) => { S.ShowButton = ""; app.Hud.HoldDown = false; app.Changed(); RefreshAll(); };
            brow.Controls.Add(bset); brow.Controls.Add(bclr); accented.Add(bset);
            refreshers.Add(() => {
                bset.Text = app.Capturing ? "Press your button now…  (Esc = cancel)" : (string.IsNullOrEmpty(S.ShowButton) ? "Set button" : "Button: " + InputWatch.Describe(S.ShowButton) + "   (click to change)");
                bset.Selected = app.Capturing; bset.Invalidate();
            });
            Segmented(sx, new[] { "Press to show/hide", "Hold to show" }, new[] { "Toggle", "Hold" }, () => S.ButtonMode, v => { S.ButtonMode = v; app.Hud.HoldDown = false; });
            var row = Row(sx, Theme.Px(32));
            var hide = new FlatButton("Hide HUD") { Location = new Point(0, 0), Size = new Size((sx.W - Theme.Px(6)) / 2, Theme.Px(32)) };
            hide.Click += (s, e) => { app.ToggleHidden(); RefreshAll(); };
            var quit = new FlatButton("Quit Ball Speed HUD") { Location = new Point((sx.W + Theme.Px(6)) / 2, 0), Size = new Size((sx.W - Theme.Px(6)) / 2, Theme.Px(32)) };
            quit.Click += (s, e) => app.Quit();
            row.Controls.Add(hide); row.Controls.Add(quit); accented.Add(hide);
            refreshers.Add(() => { hide.Text = S.Hidden ? "Show HUD" : "Hide HUD"; hide.Selected = S.Hidden; hide.Invalidate(); });
            End(sx);
        }

        void FixFeed()
        {
            var ini = GameConfig.UserIni();
            if (ini == null) { MessageBox.Show(this, "Couldn't find Rocket League's TAStatsAPI.ini.\nLaunch Rocket League once, then try again.", "Ball Speed HUD"); return; }
            bool running = Process.GetProcessesByName("RocketLeague").Length > 0;
            string err;
            if (GameConfig.WriteRate(ini, 60, out err))
                MessageBox.Show(this, running ? "Done. Restart Rocket League once so it picks up the change." : "Done. It'll be smooth next time you start Rocket League.", "Ball Speed HUD");
            else
                MessageBox.Show(this, "Couldn't change the setting:\n" + err, "Ball Speed HUD");
            RefreshFeed();
        }

        void RefreshFeed()
        {
            var ini = GameConfig.UserIni();
            double rate = ini == null ? -1 : GameConfig.ReadRate(ini);
            if (ini == null) { feedText.Text = "Rocket League's config wasn't found. Launch the game once."; feedFix.Visible = false; }
            else if (rate < 20)
            {
                feedText.Text = "The game sends only " + (rate < 0 ? "?" : rate.ToString(CultureInfo.InvariantCulture)) + " update(s) per second, so the HUD would lag. Fix it with one click:";
                feedText.ForeColor = Color.FromArgb(255, 200, 90);
                feedFix.Visible = true;
            }
            else
            {
                feedText.Text = "Live updates: " + rate.ToString(CultureInfo.InvariantCulture) + " per second. Uses Rocket League's official Stats API; nothing touches the game.";
                feedText.ForeColor = Theme.Dim;
                feedFix.Visible = false;
            }
        }

        public void RefreshAll()
        {
            foreach (var c in accented)
            {
                var fb = c as FlatButton; if (fb != null) fb.Accent = S.Color;
                var fs = c as FlatSlider; if (fs != null) fs.Accent = S.Color;
                var ft = c as FlatToggle; if (ft != null) ft.Accent = S.Color;
            }
            foreach (var r in refreshers) r();
            RefreshFeed();
            RefreshGoals();
            Tick();
        }

        public void RefreshGoals()
        {
            goals.BeginUpdate();
            goals.Items.Clear();
            if (app.Goals.Count == 0) goals.Items.Add("  No goals yet");
            for (int i = app.Goals.Count - 1; i >= 0; i--) goals.Items.Add("  " + app.Goals[i]);
            goals.EndUpdate();
        }

        public void Tick()
        {
            bool conn = app.Client.Connected;
            bool live = app.Hud.Live;
            statusDot.ForeColor = live ? Color.FromArgb(80, 230, 140) : conn ? Color.FromArgb(255, 200, 90) : Color.FromArgb(120, 125, 140);
            statusText.Text = live ? "In a match — live" : conn ? "Connected to Rocket League — waiting for a match" : "Waiting for Rocket League…";
            double v = Units.Convert(app.Hud.ShownKmh, S.Units);
            liveNum.Text = (live || app.Hud.Demo) ? ((int)Math.Round(v)) + " " + Units.Short(S.Units) : "--";
        }
    }

    // ------------------------------------------------------------------ app
    class App : ApplicationContext
    {
        public HudSettings S;
        public HudOverlay Hud;
        public GoalPopup Popup;
        public StatsClient Client;
        public Icon AppIcon;
        public List<string> Goals = new List<string>();
        NotifyIcon tray;
        SettingsForm settings;
        System.Windows.Forms.Timer timer;
        Stopwatch sw = Stopwatch.StartNew();
        double lastT;
        DateTime lastUpdate = DateTime.MinValue;
        bool inReplay;
        double bestGoal;
        DateTime lastGoal = DateTime.MinValue;
        int topCounter;
        double demoPhase;

        public App()
        {
            S = HudSettings.Load();
            AppIcon = MakeIcon();

            Hud = new HudOverlay(S);
            Hud.OpenSettings = ShowSettings;
            Hud.ToggleHidden = ToggleHidden;
            Hud.Moved = () => S.Save();
            Hud.Show();
            Popup = new GoalPopup(S, Hud);
            Popup.Show();

            tray = new NotifyIcon { Icon = AppIcon, Text = "Ball Speed HUD", Visible = true };
            var menu = new ContextMenuStrip();
            menu.Items.Add("Settings  (Ctrl+Shift+B)", null, (s, e) => ShowSettings());
            menu.Items.Add("Show / hide HUD  (Ctrl+Shift+H)", null, (s, e) => ToggleHidden());
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Quit", null, (s, e) => Quit());
            tray.ContextMenuStrip = menu;
            tray.DoubleClick += (s, e) => ShowSettings();

            Client = new StatsClient();
            var args = Environment.GetCommandLineArgs();
            for (int i = 1; i < args.Length - 1; i++)
                if (args[i] == "--port") { int p; if (int.TryParse(args[i + 1], out p)) Client.Port = p; }
            Client.OnEvent = (ev, d) => { try { Hud.BeginInvoke(new Action(() => Handle(ev, d))); } catch { } };
            Client.Start();

            timer = new System.Windows.Forms.Timer { Interval = 15 };
            timer.Tick += (s, e) => Frame();
            timer.Start();

            if (S.FirstRun)
            {
                S.FirstRun = false; S.Save();
                ShowSettings();
            }
            else
            {
                tray.ShowBalloonTip(2500, "Ball Speed HUD is running", "Press Ctrl+Shift+B for settings.", ToolTipIcon.None);
            }
        }

        void Handle(string ev, Dictionary<string, object> d)
        {
            switch (ev)
            {
                case "UpdateState":
                    {
                        lastUpdate = DateTime.UtcNow;
                        var rep = StatsClient.Get(d, "Game", "bReplay");
                        if (rep is bool) inReplay = (bool)rep;
                        if (!Hud.Demo) Hud.Target = StatsClient.Num(StatsClient.Get(d, "Game", "Ball", "Speed"), 0);
                        break;
                    }
                case "GoalReplayStart": inReplay = true; break;
                case "GoalReplayEnd": inReplay = false; break;
                case "MatchDestroyed":
                case "MatchEnded":
                    lastUpdate = DateTime.MinValue; inReplay = false; break;
                case "GoalScored":
                    {
                        if (inReplay) break;                                         // replays re-fire GoalScored
                        if ((DateTime.UtcNow - lastGoal).TotalSeconds < 3) break;    // de-dupe
                        lastGoal = DateTime.UtcNow;
                        double kmh = StatsClient.Num(StatsClient.Get(d, "GoalSpeed"), 0);
                        string who = StatsClient.Get(d, "Scorer", "Name") as string ?? "";
                        int team = (int)StatsClient.Num(StatsClient.Get(d, "Scorer", "TeamNum"), -1);
                        bool best = kmh > bestGoal && Goals.Count > 0;
                        bestGoal = Math.Max(bestGoal, kmh);
                        string line = Units.Convert(kmh, S.Units).ToString("0.0", CultureInfo.InvariantCulture) + " " + Units.Short(S.Units);
                        Goals.Add(line);
                        if (Goals.Count > 50) Goals.RemoveAt(0);
                        if (S.GoalPopup) Popup.Show(kmh, who, team, best);
                        if (settings != null && settings.Visible) settings.RefreshGoals();
                        break;
                    }
            }
        }

        void Frame()
        {
            double now = sw.Elapsed.TotalSeconds;
            float dt = (float)Math.Min(0.1, now - lastT);
            lastT = now;
            Hud.Live = (DateTime.UtcNow - lastUpdate).TotalSeconds < 3;
            if (Hud.Demo)
            {
                demoPhase += dt;
                double w = 0.5 + 0.5 * Math.Sin(demoPhase * 0.7) * Math.Sin(demoPhase * 0.23 + 1);
                Hud.Target = Math.Max(0, Math.Min(Units.MaxKmh, 15 + w * 150 + 25 * Math.Sin(demoPhase * 2.3)));
            }
            else if (!Hud.Live) Hud.Target = 0;
            PollButton();
            Hud.Tick(dt);
            Popup.Tick(dt);
            if (++topCounter % 120 == 0) { Hud.KeepOnTop(); Popup.KeepOnTop(); }
            if (topCounter % 200 == 1) AutoRate();   // about every 3 seconds
            if (settings != null && settings.Visible && topCounter % 6 == 0) settings.Tick();
        }

        public void Changed() { S.Save(); Hud.Invalidate2(); }

        // Every Rocket League update replaces DefaultStatsAPI.ini, and the game then rebuilds the user's
        // TAStatsAPI.ini from it, putting PacketSendRate back to 1. Put it back to 60 whenever that happens.
        // Only the PacketSendRate line is changed, so the new [IniVersion] stamp stays and the game keeps it.
        public void AutoRate()
        {
            if (!S.KeepRate) return;
            var ini = GameConfig.UserIni();
            if (ini == null) return;
            double r = GameConfig.ReadRate(ini);
            if (r >= 60) return;
            string err;
            if (!GameConfig.WriteRate(ini, 60, out err)) return;
            if (Process.GetProcessesByName("RocketLeague").Length > 0)
            {
                try { tray.ShowBalloonTip(4000, "Live updates fixed", "A Rocket League update set the speed feed back to 1 per second. It's fixed; restart the game once for smooth speed.", ToolTipIcon.None); } catch { }
            }
            if (settings != null && !settings.IsDisposed && settings.Visible) settings.RefreshAll();
        }

        public void SetMoveMode(bool on)
        {
            Hud.MoveMode = on;
            Hud.SetClickThrough(!on);
            Hud.Invalidate2();
            if (!on) S.Save();
        }

        // ---- in-game show/hide button
        bool wasDown;
        public bool Capturing;
        bool capWaitRelease;
        List<int> capKeys = new List<int>();
        int capPad;

        public void StartCapture() { Capturing = true; capWaitRelease = true; capKeys.Clear(); capPad = 0; }

        void PollButton()
        {
            if (Capturing)
            {
                if (InputWatch.Key(0x1B)) { Capturing = false; wasDown = true; RefreshSettings(); return; }
                var keys = InputWatch.KeysDown(); int pad = InputWatch.Pad();
                if (capWaitRelease) { if (keys.Count == 0 && pad == 0) capWaitRelease = false; return; }
                foreach (int k in keys) if (!capKeys.Contains(k)) capKeys.Add(k);
                if (capKeys.Count == 0) capPad |= pad;
                bool any = capKeys.Count > 0 || capPad != 0;
                if (any && keys.Count == 0 && pad == 0)
                {
                    if (capKeys.Count > 0)
                    {
                        capKeys.Sort((x, y) => { bool mx = x >= 0xA0 && x <= 0xA5, my = y >= 0xA0 && y <= 0xA5; return mx != my ? (mx ? -1 : 1) : x.CompareTo(y); });
                        var parts = new List<string>(); foreach (int k in capKeys) parts.Add(k.ToString());
                        S.ShowButton = "K:" + string.Join("+", parts.ToArray());
                    }
                    else S.ShowButton = "P:" + capPad;
                    Capturing = false; wasDown = true;
                    if (S.ButtonMode == "Toggle") S.Hidden = false;
                    S.Save(); Hud.Invalidate2(); RefreshSettings();
                }
                return;
            }
            if (string.IsNullOrEmpty(S.ShowButton)) { wasDown = false; return; }
            bool down = InputWatch.IsDown(S.ShowButton);
            if (S.ButtonMode == "Hold")
            {
                if (down != Hud.HoldDown) { Hud.HoldDown = down; Hud.Invalidate2(); }
            }
            else if (down && !wasDown) ToggleHidden();
            wasDown = down;
        }

        void RefreshSettings() { if (settings != null && !settings.IsDisposed && settings.Visible) settings.RefreshAll(); }

        public void ToggleHidden()
        {
            S.Hidden = !S.Hidden; S.Save(); Hud.Invalidate2();
            if (S.Hidden && !(settings != null && settings.Visible))
            {
                string how = string.IsNullOrEmpty(S.ShowButton) ? "Ctrl+Shift+H" : InputWatch.Describe(S.ShowButton) + " or Ctrl+Shift+H";
                try { tray.ShowBalloonTip(2500, "Ball Speed HUD hidden", "Press " + how + " to show it again.", ToolTipIcon.None); } catch { }
            }
            if (settings != null && settings.Visible) settings.RefreshAll();
        }

        public void ShowSettings()
        {
            if (settings == null || settings.IsDisposed) settings = new SettingsForm(this);
            settings.RefreshAll();
            settings.Show();
            if (settings.WindowState == FormWindowState.Minimized) settings.WindowState = FormWindowState.Normal;
            settings.TopMost = true;
            settings.Activate();
            settings.TopMost = false;
        }

        public void Quit()
        {
            S.Save();
            Client.Stop();
            timer.Stop();
            tray.Visible = false;
            tray.Dispose();
            ExitThread();
        }

        public static bool Autostart
        {
            get
            {
                try
                {
                    using (var k = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                        return k != null && k.GetValue("BallSpeedHUD") != null;
                }
                catch { return false; }
            }
            set
            {
                try
                {
                    using (var k = Registry.CurrentUser.CreateSubKey(@"Software\Microsoft\Windows\CurrentVersion\Run"))
                    {
                        if (value) k.SetValue("BallSpeedHUD", "\"" + Application.ExecutablePath + "\"");
                        else k.DeleteValue("BallSpeedHUD", false);
                    }
                }
                catch { }
            }
        }

        static Icon MakeIcon()
        {
            using (var bmp = new Bitmap(64, 64, System.Drawing.Imaging.PixelFormat.Format32bppArgb))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var pen = new Pen(Color.FromArgb(0x35, 0xD7, 0xFF), 6) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    {
                        g.DrawLine(pen, 4, 22, 18, 22);
                        g.DrawLine(pen, 2, 34, 16, 34);
                        g.DrawLine(pen, 6, 46, 18, 46);
                    }
                    using (var b = new SolidBrush(Color.White)) g.FillEllipse(b, 20, 10, 42, 42);
                    using (var pen = new Pen(Color.FromArgb(30, 34, 46), 4)) g.DrawEllipse(pen, 20, 10, 42, 42);
                }
                IntPtr h = bmp.GetHicon();
                var ic = (Icon)Icon.FromHandle(h).Clone();
                Native.DestroyIcon(h);
                return ic;
            }
        }
    }

    static class Program
    {
        [STAThread]
        static void Main()
        {
            var a = Environment.GetCommandLineArgs();
            bool created;
            using (var mx = new Mutex(true, "BallSpeedHUD_SingleInstance" + (Array.IndexOf(a, "--port") > 0 ? "_test" : ""), out created))
            {
                if (!created)
                {
                    MessageBox.Show("Ball Speed HUD is already running.\nPress Ctrl+Shift+B to open its settings.", "Ball Speed HUD");
                    return;
                }
                try { Native.SetProcessDPIAware(); } catch { }
                using (var g = Graphics.FromHwnd(IntPtr.Zero)) Draw.Dpi = g.DpiX / 96f;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new App());
            }
        }
    }
}
