// VictusPerf - janela de Automacao (perfil de jogos, bateria e atalhos globais).
// Toda desenhada a mao, no mesmo estilo da janela principal: nada de controles cinza do Windows.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.InteropServices;
using System.Windows.Forms;

namespace VictusPerf
{
    // Base com o que as duas janelas desenhadas compartilham: escala, pintura suave, hit-test e cantos arredondados.
    class PaintedForm : Form
    {
        protected readonly float S;
        protected readonly Dictionary<string, RectangleF> Hit = new Dictionary<string, RectangleF>();
        protected string Hover, Pressed;
        protected static readonly Font FIcon = new Font("Segoe MDL2 Assets", 10f), FIconSm = new Font("Segoe MDL2 Assets", 8f), FIconBig = new Font("Segoe MDL2 Assets", 18f);

        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int v, int size);

        public PaintedForm(float scale)
        {
            S = scale;
            FormBorderStyle = FormBorderStyle.None; ShowInTaskbar = false; BackColor = Theme.Bg;
            AutoScaleMode = AutoScaleMode.None;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }   // cantos arredondados no Windows 11
            try { int dark = 1; DwmSetWindowAttribute(Handle, 20, ref dark, 4); } catch { }
        }

        protected RectangleF R(float x, float y, float w, float h) { return new RectangleF(x * S, y * S, w * S, h * S); }

        protected void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = Theme.Round(r, rad * S)) using (var b = new SolidBrush(c)) g.FillPath(b, p);
        }

        protected void Stroke(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var p = Theme.Round(r, rad * S)) using (var pen = new Pen(c, Math.Max(1f, S))) g.DrawPath(pen, p);
        }

        protected static void Txt(Graphics g, string t, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v)
        {
            var hint = g.TextRenderingHint;
            if (f.Name == "Segoe MDL2 Assets") g.TextRenderingHint = TextRenderingHint.AntiAliasGridFit;
            TxtCore(g, t, f, c, r, h, v);
            g.TextRenderingHint = hint;
        }

        static void TxtCore(Graphics g, string t, Font f, Color c, RectangleF r, StringAlignment h, StringAlignment v)
        {
            using (var b = new SolidBrush(c)) using (var sf = new StringFormat { Alignment = h, LineAlignment = v, Trimming = StringTrimming.EllipsisCharacter, FormatFlags = r.Height < 30 * g.DpiY / 96f ? StringFormatFlags.NoWrap : 0 })
                g.DrawString(t, f, b, r, sf);
        }

        protected string HitAt(Point p)
        {
            string found = null;
            foreach (var kv in Hit) if (kv.Value.Contains(p)) found = kv.Key;   // o ultimo registrado fica por cima
            return found;
        }

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics; g.SmoothingMode = SmoothingMode.AntiAlias; g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            Hit.Clear(); Draw(g);
            using (var pen = new Pen(Theme.Line)) g.DrawRectangle(pen, 0, 0, ClientSize.Width - 1, ClientSize.Height - 1);
        }

        protected virtual void Draw(Graphics g) { }
        protected virtual void Clicked(string id) { }

        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            var h = HitAt(e.Location);
            if (h != Hover) { Hover = h; Cursor = h != null && h != "drag" ? Cursors.Hand : Cursors.Default; Invalidate(); }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); if (Hover != null) { Hover = null; Invalidate(); } }

        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int m, IntPtr w, IntPtr l);

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            var h = HitAt(e.Location);
            if (h == "drag") { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); return; }   // arrastar pela barra de titulo
            Pressed = h; Invalidate();
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            var h = HitAt(e.Location); var p = Pressed; Pressed = null; Invalidate();
            if (e.Button == MouseButtons.Left && h != null && h == p) Clicked(h);
        }

        // interruptor igual ao do rodape da janela principal
        protected void Switch(Graphics g, string id, RectangleF sw, bool on)
        {
            bool hov = Hover == id;
            Fill(g, sw, 9, on ? Theme.Text : hov ? Theme.PanelHi : Theme.Panel);
            float knob = 12 * S, kx = on ? sw.Right - knob - 3 * S : sw.X + 3 * S;
            using (var b = new SolidBrush(on ? Theme.Bg : Theme.Muted)) g.FillEllipse(b, kx, sw.Y + 3 * S, knob, knob);
        }

        // botao arredondado: "primary" preenchido em branco, os outros em painel
        protected void Button(Graphics g, string id, RectangleF r, string glyph, string label, Font f, bool primary)
        {
            bool hov = Hover == id, down = Pressed == id && hov;
            Color bg = primary ? (down ? Theme.Mix(Theme.Text, Theme.Bg, 0.25) : hov ? Color.White : Theme.Text)
                               : (down ? Theme.Line : hov ? Theme.PanelHi : Theme.Panel);
            Color fg = primary ? Theme.Bg : Theme.Text;
            Fill(g, r, r.Height / 2 / S, bg);
            if (glyph == null) { Txt(g, label, f, fg, r, StringAlignment.Center, StringAlignment.Center); Hit[id] = r; return; }
            var lsz = g.MeasureString(label, f); float gw = 18 * S, total = gw + lsz.Width;
            float x = r.X + (r.Width - total) / 2;
            Txt(g, glyph, FIcon, fg, new RectangleF(x, r.Y, gw, r.Height), StringAlignment.Near, StringAlignment.Center);
            Txt(g, label, f, fg, new RectangleF(x + gw, r.Y, lsz.Width + 2, r.Height), StringAlignment.Near, StringAlignment.Center);
            Hit[id] = r;
        }
    }

    // ---------------------------------------------------------------- janela principal de automacao
    class AutomationForm : PaintedForm
    {
        public bool AutoPower, Hotkeys;
        public readonly List<string> Games;
        readonly string _hotkeyFail;
        readonly Dictionary<string, Bitmap> _icons = new Dictionary<string, Bitmap>(StringComparer.OrdinalIgnoreCase);
        int _scroll;   // primeira linha visivel da lista de jogos
        const int W = 440, H = 648, Rows = 4, RowH = 40;

        readonly Font _fTitle, _fStrong, _fBody, _fKey;

        public AutomationForm(bool autoPower, bool hotkeys, List<string> games, string hotkeyFail, float scale) : base(scale)
        {
            AutoPower = autoPower; Hotkeys = hotkeys; Games = new List<string>(games); _hotkeyFail = hotkeyFail;
            StartPosition = FormStartPosition.CenterParent; KeyPreview = true; Text = "Automação";
            var fam = new FontFamily("Bahnschrift");
            _fTitle = new Font(fam, 14f, FontStyle.Bold); _fStrong = new Font("Bahnschrift SemiBold", 10f); _fBody = new Font(fam, 9f);
            _fKey = new Font("Bahnschrift SemiBold", 8f);
            ClientSize = new Size((int)(W * S), (int)(H * S));
            foreach (var g in Games) LoadIcon(g, null);
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                foreach (var b in _icons.Values) if (b != null) b.Dispose();
                _fTitle.Dispose(); _fStrong.Dispose(); _fBody.Dispose(); _fKey.Dispose();
            }
            base.Dispose(disposing);
        }

        // icone do programa: pelo caminho, ou pelo processo aberto com esse nome
        void LoadIcon(string exe, string path)
        {
            if (_icons.ContainsKey(exe) && _icons[exe] != null) return;
            Bitmap bmp = null;
            try
            {
                if (path == null)
                {
                    var name = exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase) ? exe.Substring(0, exe.Length - 4) : exe;
                    foreach (var p in System.Diagnostics.Process.GetProcessesByName(name))
                        using (p) { if (path == null) try { path = p.MainModule.FileName; } catch { } }
                }
                if (path != null) bmp = IconBitmap(path, (int)(20 * S));
            }
            catch { }
            _icons[exe] = bmp;
        }

        public static Bitmap IconBitmap(string path, int size)
        {
            try
            {
                using (var ico = Icon.ExtractAssociatedIcon(path))
                {
                    if (ico == null) return null;
                    var bmp = new Bitmap(size, size);
                    using (var g = Graphics.FromImage(bmp)) { g.InterpolationMode = InterpolationMode.HighQualityBicubic; g.DrawIcon(ico, new Rectangle(0, 0, size, size)); }
                    return bmp;
                }
            }
            catch { return null; }
        }

        float ListY { get { return 226; } }

        protected override void Draw(Graphics g)
        {
            float pad = 24, cw = W - pad * 2;

            // titulo
            Hit["drag"] = R(0, 0, W - 56, 56);
            Txt(g, "Automação", _fTitle, Theme.Text, R(pad, 14, 300, 32), StringAlignment.Near, StringAlignment.Center);
            var close = R(W - 52, 12, 36, 32);
            if (Hover == "close") Fill(g, close, 6, Theme.Hot);
            Txt(g, "\uE8BB", FIconSm, Hover == "close" ? Color.White : Theme.Muted, close, StringAlignment.Center, StringAlignment.Center);
            Hit["close"] = close;

            // bateria
            Row(g, "power", 64, "Modo Eco na bateria", "Ao ligar na tomada, volta para o seu modo.", AutoPower);
            Line(g, 128);

            // jogos
            Txt(g, "Jogos", _fStrong, Theme.Text, R(pad, 144, cw, 22), StringAlignment.Near, StringAlignment.Center);
            Txt(g, "Ao abrir um deles: Desempenho com ventoinhas no máximo. Ao fechar, volta ao modo anterior.", _fBody, Theme.Muted,
                 R(pad, 166, cw, 40), StringAlignment.Near, StringAlignment.Near);

            float ly = ListY, lh = Rows * RowH - 4;
            if (Games.Count == 0)
            {
                var box = R(pad, ly, cw, lh);
                using (var p = Theme.Round(box, 10 * S)) using (var pen = new Pen(Theme.Line, Math.Max(1f, S)) { DashStyle = DashStyle.Dash }) g.DrawPath(pen, p);
                Txt(g, "\uE7FC", FIconBig, Theme.Muted, R(pad, ly + 28, cw, 40), StringAlignment.Center, StringAlignment.Center);
                Txt(g, "Nenhum jogo na lista", _fStrong, Theme.Muted, R(pad, ly + 74, cw, 22), StringAlignment.Center, StringAlignment.Center);
                Txt(g, "Abra o jogo e clique em Adicionar jogo.", _fBody, Theme.Muted, R(pad, ly + 96, cw, 20), StringAlignment.Center, StringAlignment.Center);
            }
            else
            {
                _scroll = Math.Max(0, Math.Min(_scroll, Games.Count - Rows));
                var state = g.Save();
                g.SetClip(R(pad, ly, cw, lh));
                for (int i = _scroll; i < Math.Min(Games.Count, _scroll + Rows); i++)
                {
                    var exe = Games[i]; var row = R(pad, ly + (i - _scroll) * RowH, cw, RowH - 4);
                    string rid = "row:" + i, xid = "del:" + i;
                    bool hov = Hover == rid || Hover == xid;
                    Fill(g, row, 10, hov ? Theme.PanelHi : Theme.Panel);
                    Hit[rid] = row;
                    Bitmap ic; _icons.TryGetValue(exe, out ic);
                    var icr = new RectangleF(row.X + 12 * S, row.Y + (row.Height - 20 * S) / 2, 20 * S, 20 * S);
                    if (ic != null) g.DrawImage(ic, icr);
                    else Txt(g, "\uE7FC", FIcon, Theme.Muted, icr, StringAlignment.Center, StringAlignment.Center);
                    Txt(g, exe, _fBody, Theme.Text, new RectangleF(row.X + 42 * S, row.Y, row.Width - 90 * S, row.Height), StringAlignment.Near, StringAlignment.Center);
                    var del = new RectangleF(row.Right - 38 * S, row.Y + (row.Height - 28 * S) / 2, 28 * S, 28 * S);
                    if (Hover == xid) Fill(g, del, 14, Theme.Mix(Theme.Hot, Theme.Panel, 0.55));
                    Txt(g, "\uE711", FIcon, Hover == xid ? Color.White : hov ? Theme.Text : Theme.Muted, del, StringAlignment.Center, StringAlignment.Center);
                    Hit[xid] = del;
                }
                g.Restore(state);
                if (Games.Count > Rows)   // barrinha de rolagem discreta
                {
                    float th = Math.Max(24, lh * Rows / Games.Count), ty = ly + (lh - th) * _scroll / (Games.Count - Rows);
                    Fill(g, R(W - pad + 6, ty, 3, th), 1.5f, Theme.PanelHi);
                }
            }

            Button(g, "add", R(pad, ly + lh + 12, 170, 36), "\uE710", "Adicionar jogo", _fBody, false);
            Line(g, ly + lh + 66);

            // atalhos
            float hy = ly + lh + 82;
            Txt(g, "Atalhos globais", _fStrong, Theme.Text, R(pad, hy, 260, 22), StringAlignment.Near, StringAlignment.Center);
            Switch(g, "hotkeys", R(W - pad - 36, hy + 2, 36, 18), Hotkeys); Hit["hotkeys"] = R(pad, hy - 4, cw, 30);
            Color kc = Hotkeys ? Theme.Text : Theme.Muted;
            KeyLine(g, hy + 32, "P", "troca o modo", kc);
            KeyLine(g, hy + 62, "F", "liga e desliga o Máximo", kc);
            bool warn = Hotkeys && _hotkeyFail != null;
            Txt(g, warn ? "Outro programa já usa " + _hotkeyFail + "." : "Funcionam com o app na bandeja e dentro dos jogos.", _fBody,
                 warn ? Theme.Warm : Theme.Muted, R(pad, hy + 92, cw, 20), StringAlignment.Near, StringAlignment.Center);

            // rodape
            float fy = H - 24 - 38;
            Button(g, "save", R(W - pad - 120, fy, 120, 38), null, "Salvar", _fStrong, true);
            Button(g, "cancel", R(W - pad - 120 - 10 - 110, fy, 110, 38), null, "Cancelar", _fBody, false);
        }

        void Row(Graphics g, string id, float y, string title, string sub, bool on)
        {
            float pad = 24;
            Txt(g, title, _fStrong, Theme.Text, R(pad, y, 300, 22), StringAlignment.Near, StringAlignment.Center);
            Txt(g, sub, _fBody, Theme.Muted, R(pad, y + 22, 320, 20), StringAlignment.Near, StringAlignment.Center);
            Switch(g, id, R(W - pad - 36, y + 12, 36, 18), on);
            Hit[id] = R(pad, y - 4, W - pad * 2, 50);
        }

        void KeyLine(Graphics g, float y, string key, string what, Color c)
        {
            float x = 24;
            foreach (var k in new[] { "Ctrl", "Alt", key })
            {
                float kw = Math.Max(26, g.MeasureString(k, _fKey).Width / S + 14);
                var r = R(x, y, kw, 22);
                Fill(g, r, 5, Theme.Panel); Stroke(g, r, 5, Theme.Line);
                Txt(g, k, _fKey, c, r, StringAlignment.Center, StringAlignment.Center);
                x += kw + 4;
            }
            Txt(g, what, _fBody, Theme.Muted, R(x + 6, y, 260, 22), StringAlignment.Near, StringAlignment.Center);
        }

        void Line(Graphics g, float y)
        {
            using (var p = new Pen(Theme.Line, Math.Max(1f, S))) g.DrawLine(p, 24 * S, y * S, (W - 24) * S, y * S);
        }

        protected override void Clicked(string id)
        {
            if (id == "close" || id == "cancel") { DialogResult = DialogResult.Cancel; return; }
            if (id == "save") { DialogResult = DialogResult.OK; return; }
            if (id == "power") AutoPower = !AutoPower;
            else if (id == "hotkeys") Hotkeys = !Hotkeys;
            else if (id == "add") OpenPicker();
            else if (id.StartsWith("del:")) { int i = int.Parse(id.Substring(4)); if (i < Games.Count) Games.RemoveAt(i); Hover = null; }
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (Games.Count <= Rows) return;
            _scroll = Math.Max(0, Math.Min(Games.Count - Rows, _scroll - Math.Sign(e.Delta)));
            Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.Escape) { DialogResult = DialogResult.Cancel; return true; }
            if (k == Keys.Enter) { DialogResult = DialogResult.OK; return true; }
            return base.ProcessCmdKey(ref msg, k);
        }

        void AddGame(string exe, string path)
        {
            exe = System.IO.Path.GetFileName(exe ?? "").Trim();
            if (exe.Length == 0) return;
            if (!exe.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) exe += ".exe";
            foreach (var g in Games) if (string.Equals(g, exe, StringComparison.OrdinalIgnoreCase)) return;
            Games.Add(exe); LoadIcon(exe, path);
            _scroll = Math.Max(0, Games.Count - Rows);   // mostra o que acabou de entrar
            Invalidate();
        }

        void OpenPicker()
        {
            // programas com janela aberta agora, sem os do proprio Windows
            var skip = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ApplicationFrameHost", "explorer", "TextInputHost", "SystemSettings",
                "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "LockApp", "VictusPerf", "msedgewebview2", "WindowsTerminal", "Taskmgr" };
            foreach (var g in Games) skip.Add(g.Substring(0, g.Length - 4));
            var items = new List<PickerPopup.Item>();
            foreach (var p in System.Diagnostics.Process.GetProcesses())
                using (p)
                {
                    try
                    {
                        if (p.MainWindowHandle == IntPtr.Zero || !skip.Add(p.ProcessName)) continue;
                        string path = null; try { path = p.MainModule.FileName; } catch { }
                        string title = p.MainWindowTitle;
                        items.Add(new PickerPopup.Item { Exe = p.ProcessName + ".exe", Path = path, Title = string.IsNullOrEmpty(title) ? null : title,
                                                         Icon = path != null ? IconBitmap(path, (int)(20 * S)) : null });
                    }
                    catch { }
                }
            items.Sort((a, b) => string.Compare(a.Exe, b.Exe, StringComparison.OrdinalIgnoreCase));

            var anchor = Hit["add"];
            var popup = new PickerPopup(items, S);
            popup.Picked += it =>
            {
                if (it == null)   // "Procurar .exe..."
                    BeginInvoke((MethodInvoker)delegate
                    {
                        using (var ofd = new OpenFileDialog { Filter = "Programas (*.exe)|*.exe", Title = "Escolha o executável do jogo" })
                            if (ofd.ShowDialog(this) == DialogResult.OK) AddGame(ofd.FileName, ofd.FileName);
                    });
                else AddGame(it.Exe, it.Path);
            };
            var pt = PointToScreen(new Point((int)anchor.X, (int)(anchor.Bottom + 6 * S)));
            var wa = Screen.FromControl(this).WorkingArea;
            if (pt.Y + popup.Height > wa.Bottom) pt.Y = PointToScreen(new Point(0, (int)(anchor.Y - 6 * S))).Y - popup.Height;
            popup.Location = pt;
            popup.Show(this);
        }
    }

    // ---------------------------------------------------------------- menu escuro de programas abertos
    class PickerPopup : PaintedForm
    {
        public class Item { public string Exe, Path, Title; public Bitmap Icon; }
        public event Action<Item> Picked;

        readonly List<Item> _items;
        int _scroll; const int W = 340, RowH = 46, MaxRows = 6, Head = 34, Foot = 46;
        readonly Font _fName, _fSub, _fHead;
        bool _done;

        public PickerPopup(List<Item> items, float scale) : base(scale)
        {
            _items = items; StartPosition = FormStartPosition.Manual; BackColor = Theme.Panel; KeyPreview = true;
            _fName = new Font("Bahnschrift SemiBold", 9.5f); _fSub = new Font("Bahnschrift", 8.5f); _fHead = new Font("Bahnschrift", 8.5f);
            int rows = Math.Max(1, Math.Min(MaxRows, items.Count));
            ClientSize = new Size((int)(W * S), (int)((Head + rows * RowH + Foot + 8) * S));
        }

        protected override bool ShowWithoutActivation { get { return false; } }

        protected override void Dispose(bool disposing)
        {
            if (disposing) { foreach (var it in _items) if (it.Icon != null) it.Icon.Dispose(); _fName.Dispose(); _fSub.Dispose(); _fHead.Dispose(); }
            base.Dispose(disposing);
        }

        protected override void OnDeactivate(EventArgs e) { base.OnDeactivate(e); if (!_done) { _done = true; BeginInvoke((MethodInvoker)Close); } }

        protected override void Draw(Graphics g)
        {
            using (var b = new SolidBrush(Theme.Panel)) g.FillRectangle(b, ClientRectangle);
            Txt(g, "Programas abertos agora", _fHead, Theme.Muted, R(16, 6, W - 32, Head - 6), StringAlignment.Near, StringAlignment.Center);
            int rows = Math.Max(1, Math.Min(MaxRows, _items.Count));
            if (_items.Count == 0)
                Txt(g, "Nenhum programa com janela aberta. Abra o jogo ou procure o .exe.", _fSub, Theme.Muted, R(16, Head, W - 32, RowH), StringAlignment.Near, StringAlignment.Center);
            var state = g.Save(); g.SetClip(R(0, Head, W, rows * RowH));
            for (int i = _scroll; i < Math.Min(_items.Count, _scroll + rows); i++)
            {
                var it = _items[i]; var r = R(6, Head + (i - _scroll) * RowH, W - 12, RowH - 2); string id = "it:" + i;
                if (Hover == id) Fill(g, r, 8, Theme.PanelHi);
                var icr = new RectangleF(r.X + 10 * S, r.Y + (r.Height - 20 * S) / 2, 20 * S, 20 * S);
                if (it.Icon != null) g.DrawImage(it.Icon, icr); else Txt(g, "\uE737", FIcon, Theme.Muted, icr, StringAlignment.Center, StringAlignment.Center);
                float tx = r.X + 42 * S, tw = r.Width - 52 * S;
                if (it.Title != null)
                {
                    Txt(g, it.Title, _fName, Theme.Text, new RectangleF(tx, r.Y + 5 * S, tw, 20 * S), StringAlignment.Near, StringAlignment.Center);
                    Txt(g, it.Exe, _fSub, Theme.Muted, new RectangleF(tx, r.Y + 23 * S, tw, 18 * S), StringAlignment.Near, StringAlignment.Center);
                }
                else Txt(g, it.Exe, _fName, Theme.Text, new RectangleF(tx, r.Y, tw, r.Height), StringAlignment.Near, StringAlignment.Center);
                Hit[id] = r;
            }
            g.Restore(state);
            if (_items.Count > rows)
            {
                float lh = rows * RowH, th = Math.Max(20, lh * rows / _items.Count), ty = Head + (lh - th) * _scroll / (_items.Count - rows);
                Fill(g, R(W - 5, ty, 3, th), 1.5f, Theme.Line);
            }
            float fy = Head + rows * RowH + 4;
            using (var p = new Pen(Theme.Line, Math.Max(1f, S))) g.DrawLine(p, 12 * S, fy * S, (W - 12) * S, fy * S);
            var br = R(6, fy + 4, W - 12, Foot - 6);
            if (Hover == "browse") Fill(g, br, 8, Theme.PanelHi);
            Txt(g, "\uE838", FIcon, Theme.Text, new RectangleF(br.X + 10 * S, br.Y, 20 * S, br.Height), StringAlignment.Center, StringAlignment.Center);
            Txt(g, "Procurar o .exe no computador…", _fName, Theme.Text, new RectangleF(br.X + 42 * S, br.Y, br.Width - 50 * S, br.Height), StringAlignment.Near, StringAlignment.Center);
            Hit["browse"] = br;
        }

        protected override void Clicked(string id)
        {
            Item pick = null;
            if (id.StartsWith("it:")) pick = _items[int.Parse(id.Substring(3))];
            else if (id != "browse") return;
            _done = true;
            if (pick != null) { _items.Remove(pick); }   // o icone passa para quem recebeu
            var h = Picked; Close();
            if (h != null)
            {
                if (pick != null && pick.Icon != null) { pick.Icon.Dispose(); pick.Icon = null; }
                h(pick);
            }
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (_items.Count <= MaxRows) return;
            _scroll = Math.Max(0, Math.Min(_items.Count - MaxRows, _scroll - Math.Sign(e.Delta))); Invalidate();
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys k)
        {
            if (k == Keys.Escape) { _done = true; Close(); return true; }
            return base.ProcessCmdKey(ref msg, k);
        }
    }
}
