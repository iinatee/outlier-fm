using System;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace Outlier.App
{
    static class Program
    {
        [STAThread]
        static void Main()
        {
            bool first;
            using (new Mutex(true, "Outlier.App", out first))
            {
                if (!first) return;
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);
                Application.Run(new Window());
            }
        }

        public static byte[] Resource(string name)
        {
            using (var s = Assembly.GetExecutingAssembly().GetManifestResourceStream(name)) using (var m = new MemoryStream()) { s.CopyTo(m); return m.ToArray(); }
        }
    }

    static class Ink
    {
        public static readonly Color Deep = Color.FromArgb(0x0B, 0x10, 0x16), Raised = Color.FromArgb(0x25, 0x30, 0x3E), Hover = Color.FromArgb(0x2D, 0x3A, 0x4A),
            Text = Color.FromArgb(0xE3, 0xE8, 0xEE), Soft = Color.FromArgb(0xA9, 0xB3, 0xC0), Blue = Color.FromArgb(0x9D, 0xBD, 0xE0), BlueHover = Color.FromArgb(0xB4, 0xCD, 0xE8);
    }

    sealed class FlatButton : Button
    {
        public bool Main, Choice, Picked; bool _over;
        public FlatButton() { SetStyle(ControlStyles.UserPaint | ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer, true); Cursor = Cursors.Hand; }
        protected override void OnMouseEnter(EventArgs e) { _over = true; Invalidate(); base.OnMouseEnter(e); }
        protected override void OnMouseLeave(EventArgs e) { _over = false; Invalidate(); base.OnMouseLeave(e); }
        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.Clear(Parent.BackColor);
            Color fill = Choice ? (Picked ? Ink.Raised : _over ? Ink.Hover : Ink.Deep) : !Enabled ? Ink.Raised : Main ? (_over ? Ink.BlueHover : Ink.Blue) : (_over ? Ink.Hover : Ink.Raised);
            float d = Height / 5f; var r = new RectangleF(0.5f, 0.5f, Width - 1.5f, Height - 1.5f);
            using (var p = new GraphicsPath())
            {
                p.AddArc(r.Left, r.Top, d, d, 180, 90); p.AddArc(r.Right - d, r.Top, d, d, 270, 90);
                p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90); p.AddArc(r.Left, r.Bottom - d, d, d, 90, 90); p.CloseFigure();
                using (var b = new SolidBrush(fill)) g.FillPath(b, p);
                if (Focused && ShowFocusCues) using (var pen = new Pen(Ink.Text, 2)) g.DrawPath(pen, p);
            }
            TextRenderer.DrawText(g, Text, Font, ClientRectangle, !Enabled || Choice && !Picked ? Ink.Soft : Main ? Ink.Deep : Ink.Text, TextFormatFlags.HorizontalCenter | TextFormatFlags.VerticalCenter);
        }
    }

    sealed class Window : Form
    {
        readonly Label _head = new Label(), _more = new Label();
        readonly FlatButton _main = new FlatButton { Main = true }, _remove = new FlatButton { Text = "Uninstall" };
        readonly Label _for = new Label { Text = "Screen shape", AutoSize = true, Visible = false };
        readonly FlatButton _wide = new FlatButton { Text = "21:9", Choice = true, Visible = false }, _tall = new FlatButton { Text = "16:9", Choice = true, Visible = false };
        readonly LinkLabel _bug = new LinkLabel { Text = "Report a bug" };
        readonly System.Windows.Forms.Timer _tick = new System.Windows.Forms.Timer { Interval = 1500 };
        readonly Image _mark; readonly float _s;
        readonly byte[] _payload = Program.Resource("payload.zip");
        Engine _engine; string _game; State _state; string _had, _pick; double _progress = -1; bool _busy, _fm; Action _do;

        int S(float v) { return (int)Math.Round(v * _s); }

        public Window()
        {
            using (var g = CreateGraphics()) _s = g.DpiX / 96f;
            AutoScaleMode = AutoScaleMode.None; Text = "Outlier"; BackColor = Ink.Deep; ForeColor = Ink.Text; DoubleBuffered = true;
            FormBorderStyle = FormBorderStyle.FixedSingle; MaximizeBox = false; StartPosition = FormStartPosition.CenterScreen;
            ClientSize = new Size(S(440), S(316)); Font = new Font("Segoe UI", 14 * _s, FontStyle.Regular, GraphicsUnit.Pixel);
            Icon = new Icon(new MemoryStream(Program.Resource("outlier.ico"))); _mark = Image.FromStream(new MemoryStream(Program.Resource("wordmark.png")));
            _head.SetBounds(S(28), S(92), S(384), S(28)); _head.Font = new Font("Segoe UI Semibold", 18 * _s, FontStyle.Regular, GraphicsUnit.Pixel);
            _more.SetBounds(S(28), S(122), S(384), S(82)); _more.ForeColor = Ink.Soft;
            _main.SetBounds(S(28), S(220), S(384), S(40)); _remove.SetBounds(S(276), S(220), S(136), S(40)); _remove.Visible = false;
            _bug.AutoSize = true; _bug.Location = new Point(S(28), S(276)); _bug.LinkColor = _bug.ActiveLinkColor = Ink.Soft; _bug.LinkBehavior = LinkBehavior.HoverUnderline;
            _wide.SetBounds(S(300), S(273), S(54), S(28)); _tall.SetBounds(S(358), S(273), S(54), S(28)); _for.ForeColor = Ink.Soft;
            _head.UseMnemonic = _more.UseMnemonic = false;
            foreach (Control c in new Control[] { _main, _remove, _bug, _for, _wide, _tall, _head, _more }) Controls.Add(c);
            _bug.LinkClicked += (o, e) => Process.Start("https://github.com/iinatee/outlier-fm/issues/new?template=bug.yml");
            _for.Location = new Point(S(292) - _for.PreferredWidth, S(276));
            foreach (var b in new[] { _wide, _tall }) b.Click += (o, e) => { if (_busy) return; _pick = ((Control)o).Text; Ready(_had); };
            _main.Click += (o, e) => { if (_do != null) _do(); };
            _remove.Click += (o, e) => Work(() => _engine.Uninstall(Say) ?? "FM's own files are back. Your Outlier settings and bookmarks were kept.", "Outlier is uninstalled");
            _tick.Tick += (o, e) => { if (_busy) return; bool now = Places.FmRuns(); if (now != _fm) Look(); };
            Shown += (o, e) => { ActiveControl = _main; _game = Places.FindGame(); Look(); _tick.Start(); };
            FormClosing += (o, e) => { if (_busy) e.Cancel = true; };                         // never halfway through FM's files
            Show("Looking for Football Manager 27", "", null, null, false);
        }

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr w, int what, ref int value, int size);
        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int on = 1; DwmSetWindowAttribute(Handle, 20, ref on, 4); } catch (DllNotFoundException) { } catch (EntryPointNotFoundException) { }
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            using (var b = new SolidBrush(Ink.Blue)) g.FillRectangle(b, S(28), S(30), S(4), S(34));
            g.DrawImage(_mark, S(44), S(32), S(200), S(200f * _mark.Height / _mark.Width));
            if (_progress < 0) return;
            int y = S(207), w = S(384);
            using (var b = new SolidBrush(Ink.Raised)) g.FillRectangle(b, S(28), y, w, S(4));
            using (var b = new SolidBrush(Ink.Blue)) g.FillRectangle(b, S(28), y, (int)(w * _progress), S(4));
        }

        void Show(string head, string more, string button, Action act, bool remove)
        {
            _head.Text = head; _more.Text = more; _do = act;
            _main.Text = button ?? "Install"; _main.Enabled = act != null; _remove.Enabled = _remove.Visible = remove;
            _main.Width = S(remove ? 236 : 384); _for.Visible = _wide.Visible = _tall.Visible = false;
        }

        void Say(string what, double part)
        {
            BeginInvoke((Action)(() => { _head.Text = what; _more.Text = ""; _progress = part; Invalidate(); }));
        }

        async void Look()
        {
            if (_game == null) { Show("Football Manager 27 wasn't found", "Choose the folder FM is installed in, the one with fm.exe.", "Choose folder", Choose, false); return; }
            _fm = Places.FmRuns();
            if (_fm) { Show("Football Manager is open", "Close it to install, update or uninstall Outlier.", null, null, false); return; }
            string had = null; _busy = true;
            try { await Task.Run(() => { _engine = _engine ?? new Engine(_payload, _game, Places.Skins, Places.BepInEx); _state = _engine.Look(out had); }); }
            catch (Exception e) { Show("FM's files can't be read", e.Message, "Try again", Look, false); return; }
            finally { _busy = false; }
            Ready(had);
        }

        void Ready(string had)
        {
            _had = had; string v = _engine.Version, inGame = _engine.InstalledShape, screen = ScreenShape(); bool both = _engine.Shapes.Length > 1;
            if (both) _engine.Shape = _pick ?? inGame ?? screen ?? (Ratio > 2 ? "21:9" : "16:9");
            string shape = _engine.Shape;
            Action put = () => Work(() => { _engine.Install(Say); return had != null ? "Your settings and bookmarks were kept. You can start FM." : "FM's first start can take a few minutes with nothing on the screen, and needs the internet. Then choose Outlier in Preferences."; }, "Outlier " + v + " is installed");
            const string safe = "A copy of FM's own files is kept, so Uninstall can always put them back.";
            if (_state == State.NotInstalled) Show("Ready to install Outlier " + v, Unfit(screen, both) ?? (both ? "For " + shape + " screens. " : "") + safe, "Install", put, false);
            else if (_state == State.Older) Show(had == null ? "An earlier Outlier is installed" : "Outlier " + had + " is installed", "Update to " + v + ". Your settings and bookmarks stay.", "Update", put, true);
            else if (_state == State.Newer) Show("A newer Outlier is installed", "You have " + had + ". This app is for " + v + ".", null, null, true);
            else if (_state == State.Changed) Show("Outlier needs a repair", "Some of its files have changed, for example after Steam checked FM's files.", "Repair", put, true);
            else if (both && shape != inGame) Show("Outlier " + v + " is installed for " + inGame, "Switch it to " + shape + ". Your settings and bookmarks stay.", "Switch to " + shape, put, true);
            else
            {
                bool other = both && screen != null && screen != inGame;
                Show("Outlier " + v + " is installed", other ? "It's set for " + inGame + ", and your screen is " + screen + ". If FM fills your screen, choose " + screen + " below." : "Choose it in FM's Preferences. The skin list is at the bottom.", null, null, true);
                _main.Text = "Up to date";
            }
            _for.Visible = _wide.Visible = _tall.Visible = both; _wide.Picked = shape == "21:9"; _tall.Picked = !_wide.Picked; _wide.Invalidate(); _tall.Invalidate();
        }

        static double Ratio { get { var b = Screen.PrimaryScreen.Bounds; return b.Width / (double)b.Height; } }

        /// <summary>The main screen's shape, or null when it is neither.</summary>
        static string ScreenShape() { double r = Ratio; return r > 2.2 && r < 2.6 ? "21:9" : r > 1.7 && r < 1.85 ? "16:9" : null; }

        static string Unfit(string screen, bool both)
        {
            if (both) return screen == null ? "Outlier is made for 21:9 and 16:9 screens, and yours is another shape." : null;
            return screen != "21:9" ? "This version is made for 21:9 screens, and yours is another shape. A 16:9 version comes later." : null;
        }

        void Choose()
        {
            using (var d = new FolderBrowserDialog { Description = "Choose the Football Manager 27 folder, the one with fm.exe" })
            {
                if (d.ShowDialog(this) != DialogResult.OK) return;
                if (Places.IsGame(d.SelectedPath)) { _game = d.SelectedPath; Look(); } else _more.Text = "That folder has no Football Manager 27 in it. Choose the one with fm.exe.";
            }
        }

        async void Work(Func<string> job, string head)
        {
            if (Places.FmRuns()) { Look(); return; }
            _busy = true; _main.Enabled = _remove.Enabled = _wide.Enabled = _tall.Enabled = false; string more = null; bool failed = false;
            try { more = await Task.Run(job); }
            catch (Stop e) { failed = true; more = e.Message; }
            catch (Exception e) { failed = true; more = "Everything was put back. " + e.Message; }
            string had = null; try { await Task.Run(() => _state = _engine.Look(out had)); } catch (IOException) { }
            _busy = false; _progress = -1; _wide.Enabled = _tall.Enabled = true; if (!failed) _pick = null; Invalidate();
            Ready(had);
            _head.Text = failed ? "That didn't work" : head; _more.Text = more;
        }
    }
}
