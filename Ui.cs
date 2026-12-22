// VictusPerf - interface.
// Visual: minimo. Um mostrador fino para o modo, um seletor para as ventoinhas, quatro leituras em texto.
// Leveza: nada se move sozinho. O timer de animacao so liga enquanto algo anda (ponteiro, aplicando, dica)
// e desliga depois; escondido na bandeja, os sensores sao liberados e a memoria do processo e devolvida.
using System;
using System.Collections.Generic;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Globalization;
using System.Runtime.InteropServices;
using System.Text.RegularExpressions;
using System.Windows.Forms;

namespace VictusPerf
{
    static class Theme
    {
        public static readonly Color Bg     = Color.FromArgb(0x16, 0x18, 0x1D);
        public static readonly Color Panel  = Color.FromArgb(0x21, 0x24, 0x2B);
        public static readonly Color PanelHi= Color.FromArgb(0x2A, 0x2E, 0x37);
        public static readonly Color Line   = Color.FromArgb(0x2C, 0x30, 0x39);
        public static readonly Color Text   = Color.FromArgb(0xEC, 0xED, 0xEF);
        public static readonly Color Muted  = Color.FromArgb(0x9A, 0xA1, 0xAE);   // ~7:1 sobre o fundo
        public static readonly Color Cold   = Color.FromArgb(0x47, 0xB5, 0xC4);   // Eco
        public static readonly Color Warm   = Color.FromArgb(0xE9, 0xA9, 0x3C);   // Equilibrado
        public static readonly Color Hot    = Color.FromArgb(0xE8, 0x54, 0x3F);   // Desempenho / Maximo
        public static readonly Color Good   = Color.FromArgb(0x6C, 0xC9, 0x8E);

        public const float Pad = 24;
        public const int TooltipDelayMs = 600;

        public static Color ForMode(PerfMode m) { return m == PerfMode.Eco ? Cold : m == PerfMode.Performance ? Hot : Warm; }

        // temperatura -> cor (frio, morno, quente)
        public static Color Thermal(double k)
        {
            k = Math.Max(0, Math.Min(1, k));
            return k < 0.5 ? Mix(Cold, Warm, k * 2) : Mix(Warm, Hot, (k - 0.5) * 2);
        }

        public static Color Mix(Color a, Color b, double k)
        {
            k = Math.Max(0, Math.Min(1, k));
            return Color.FromArgb((int)(a.R + (b.R - a.R) * k), (int)(a.G + (b.G - a.G) * k), (int)(a.B + (b.B - a.B) * k));
        }

        public static GraphicsPath Round(RectangleF r, float rad)
        {
            var p = new GraphicsPath(); float d = Math.Min(rad * 2, Math.Min(r.Width, r.Height));
            p.AddArc(r.X, r.Y, d, d, 180, 90);
            p.AddArc(r.Right - d, r.Y, d, d, 270, 90);
            p.AddArc(r.Right - d, r.Bottom - d, d, d, 0, 90);
            p.AddArc(r.X, r.Bottom - d, d, d, 90, 90);
            p.CloseFigure(); return p;
        }
    }

    class MainForm : Form
    {
        // ---------- estado
        Settings _cfg;
        readonly bool _startHidden;
        bool _exiting, _autostartOn, _toldAboutTray;
        string _hover, _pressed;
        string _status; DateTime _statusUntil;
        readonly Dictionary<string, RectangleF> _hit = new Dictionary<string, RectangleF>();

        double _cpuT = -1, _cpuU = -1, _cpuF = -1, _gpuT = -1, _gpuU = -1, _gpuP = -1, _fanC = -1, _fanG = -1, _ramUsed = -1, _ramTotal = -1, _ramPct = -1;
        int _reading;
        bool _cleaning, _gotFirstRead;
        DateTime _lastAutoClean = DateTime.MinValue;
        string _pending; DateTime _pendSince;
        string _error; Action _retry;
        string _ramFlash; DateTime _ramFlashUntil;
        DateTime _hoverSince; Point _mouse;
        string _updateTag, _updateSetup; bool _updChecked;      // atualizacao disponivel no GitHub
        string _rule; bool _manualOverride; Timer _ruleTimer; bool _hotkeysOk; string _hotkeyFail;   // automacao

        PointF _dialC; float _dialR;
        double _needle = double.NaN;

        NotifyIcon _tray;
        Timer _sensorTimer, _animTimer, _autoCleanTimer;

        static readonly CultureInfo PtBr = new CultureInfo("pt-BR");

        static readonly Dictionary<string, string> Tips = new Dictionary<string, string> {
            { "min", "Minimizar para a bandeja (Esc)" },
            { "close", "Fechar para a bandeja: o app continua aplicando seu modo. Para sair, clique com o botão direito no ícone da bandeja." },
            { "eco", "Atalho 1. Processador sem turbo, GPU sem boost e Windows em eficiência máxima." },
            { "bal", "Atalho 2. Processador limitado a 3,4 GHz e GPU a 65 W: menos calor e barulho." },
            { "perf", "Atalho 3. Processador com turbo total (até 4,6 GHz) e GPU no TGP máximo (75 W)." },
            { "fanauto", "Atalho M. Ventoinhas controladas pela BIOS; o processador baixa o clock quando está parado." },
            { "fanmax", "Atalho M. Esquenta mais e gasta a bateria mais rápido." },
            { "cleanram", "Atalho L. Libera a memória em uso e o cache de baixa prioridade." },
            { "autostart", "Abre minimizado na bandeja ao entrar no Windows e reaplica o modo." },
            { "autoclean", "Confere a cada 15 s; no máximo uma limpeza a cada 2 min." },
            { "autocleanpct", "Clique para digitar o valor ou gire a rodinha do mouse." },
            { "err_retry", "Envia os comandos de novo para a BIOS." },
            { "update", "Baixa e instala a versão nova. Se você usa o .exe solto, abre a página de downloads." },
            { "settings", "Automação: modo por bateria, perfil de jogos e atalhos globais" } };

        readonly Font _fBody, _fBodyStrong, _fLabel, _fValue, _fMode, _fDial, _fDialSel, _fIconSmall;
        const string G_MIN = "\uE921", G_CLOSE = "\uE8BB", G_GEAR = "\uE713";

        const float W = 520, H = 572;

        static string Pick(string want, string fallback)
        {
            using (var f = new Font(want, 10f)) return f.Name == want ? want : fallback;
        }

        public MainForm(Settings cfg, bool startHidden)
        {
            _cfg = cfg; _startHidden = startHidden;
            string reg = Pick("Bahnschrift", "Segoe UI"), semi = Pick("Bahnschrift SemiBold", "Segoe UI Semibold"),
                   light = Pick("Bahnschrift Light", "Segoe UI Light");
            _fBody = new Font(reg, 9f); _fBodyStrong = new Font(semi, 9f); _fLabel = new Font(reg, 9.5f);
            _fValue = new Font(light, 20f); _fMode = new Font(semi, 22f);
            _fDial = new Font(reg, 10f); _fDialSel = new Font(semi, 10f);
            _fIconSmall = new Font(Pick("Segoe Fluent Icons", "Segoe MDL2 Assets"), 9f);

            Text = "Controle de desempenho";
            FormBorderStyle = FormBorderStyle.None;
            StartPosition = FormStartPosition.CenterScreen;
            BackColor = Theme.Bg;
            DoubleBuffered = true;
            SetStyle(ControlStyles.AllPaintingInWmPaint | ControlStyles.OptimizedDoubleBuffer | ControlStyles.UserPaint | ControlStyles.ResizeRedraw, true);
            Icon = ModeIcon(cfg.Mode);
            ApplyDpiSize();

            try { _autostartOn = Autostart.IsEnabled(); } catch { }

            BuildTray();
            _sensorTimer = new Timer { Interval = 2000 };
            _sensorTimer.Tick += delegate { UpdateSensors(); };
            _animTimer = new Timer { Interval = 33 };
            _animTimer.Tick += delegate { Animate(); };
            _autoCleanTimer = new Timer { Interval = 15000 };
            _autoCleanTimer.Tick += delegate { AutoCleanCheck(); };
            if (_cfg.AutoClean) _autoCleanTimer.Start();

            // automacao: confere jogos abertos e a fonte de energia (so roda se alguma regra estiver ligada)
            _ruleTimer = new Timer { Interval = 5000 };
            _ruleTimer.Tick += delegate { EvaluateRules(); };
            Microsoft.Win32.SystemEvents.PowerModeChanged += delegate
            {
                try { if (IsHandleCreated) BeginInvoke((MethodInvoker)EvaluateRules); } catch { }
            };
            UpdateRuleTimer();

            VisibleChanged += delegate
            {
                if (Visible) { UpdateSensors(); _sensorTimer.Start(); if (!_updChecked) { _updChecked = true; CheckUpdate(false); } }
                else { _sensorTimer.Stop(); _animTimer.Stop(); ReleaseMemory(); }
            };

            if (startHidden)
            {
                // iniciou direto na bandeja: devolve a memoria do arranque depois que o modo foi aplicado
                var once = new Timer { Interval = 20000 };
                once.Tick += delegate { once.Stop(); once.Dispose(); if (!Visible) ReleaseMemory(); };
                once.Start();
            }
        }

        float S { get { return DeviceDpi / 96f; } }
        void ApplyDpiSize() { ClientSize = new Size((int)(W * S), (int)(H * S)); }
        protected override void OnDpiChanged(DpiChangedEventArgs e) { base.OnDpiChanged(e); ApplyDpiSize(); Invalidate(); }

        // ---------- memoria
        [DllImport("kernel32.dll")] static extern bool SetProcessWorkingSetSize(IntPtr h, IntPtr min, IntPtr max);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();

        void ReleaseMemory()
        {
            try { CpuSensors.Release(); } catch { }
            GC.Collect(); GC.WaitForPendingFinalizers(); GC.Collect();
            try { SetProcessWorkingSetSize(GetCurrentProcess(), (IntPtr)(-1), (IntPtr)(-1)); } catch { }
        }

        // ---------- janela
        [DllImport("dwmapi.dll")] static extern int DwmSetWindowAttribute(IntPtr h, int attr, ref int val, int size);
        [DllImport("user32.dll")] static extern bool ReleaseCapture();
        [DllImport("user32.dll")] static extern IntPtr SendMessage(IntPtr h, int msg, IntPtr w, IntPtr l);

        protected override CreateParams CreateParams
        {
            get { var cp = base.CreateParams; cp.ClassStyle |= 0x20000; cp.Style |= 0x20000; return cp; }
        }

        protected override void OnHandleCreated(EventArgs e)
        {
            base.OnHandleCreated(e);
            try { int round = 2; DwmSetWindowAttribute(Handle, 33, ref round, 4); } catch { }
            try { int dark = 1; DwmSetWindowAttribute(Handle, 20, ref dark, 4); } catch { }
            RegisterHotkeys();
        }

        // ---------- atalhos globais (funcionam com o app na bandeja ou dentro de um jogo)
        [DllImport("user32.dll")] static extern bool RegisterHotKey(IntPtr h, int id, uint mods, uint vk);
        [DllImport("user32.dll")] static extern bool UnregisterHotKey(IntPtr h, int id);
        const int HK_MODE = 1, HK_MAX = 2;

        void RegisterHotkeys()
        {
            UnregisterHotKey(Handle, HK_MODE); UnregisterHotKey(Handle, HK_MAX); _hotkeysOk = false; _hotkeyFail = null;
            if (!_cfg.Hotkeys) return;
            const uint mods = 0x0002 | 0x0001 | 0x4000;   // Ctrl + Alt, sem repeticao
            bool p = RegisterHotKey(Handle, HK_MODE, mods, (uint)Keys.P), f = RegisterHotKey(Handle, HK_MAX, mods, (uint)Keys.F);
            _hotkeysOk = p && f;
            _hotkeyFail = !p && !f ? "Ctrl+Alt+P e Ctrl+Alt+F" : !p ? "Ctrl+Alt+P" : !f ? "Ctrl+Alt+F" : null;
        }

        void Notify(string msg)
        {
            if (!Visible && _tray != null) _tray.ShowBalloonTip(2000, "VictusPerf", msg, ToolTipIcon.None);
        }

        // ---------- automacao (jogo aberto > bateria > escolha do usuario)
        HashSet<string> GameSet()
        {
            var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (var g in (_cfg.Games ?? "").Split(';'))
            {
                var n = g.Trim(); if (n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n = n.Substring(0, n.Length - 4);
                if (n.Length > 0) set.Add(n);
            }
            return set;
        }

        string RunningGame()
        {
            var set = GameSet(); if (set.Count == 0) return null;
            string found = null;
            foreach (var p in System.Diagnostics.Process.GetProcesses())
                using (p) { if (found == null && set.Contains(p.ProcessName)) found = p.ProcessName; }
            return found;
        }

        void UpdateRuleTimer()
        {
            if (_cfg.AutoPower || GameSet().Count > 0) _ruleTimer.Start(); else _ruleTimer.Stop();
        }

        void EvaluateRules()
        {
            if (_pending != null) return;   // tenta de novo no proximo ciclo
            string game = RunningGame();
            string desired = game != null ? "jogo" : (_cfg.AutoPower && SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline) ? "bateria" : null;

            if (desired == null)
            {
                if (_rule == null && string.IsNullOrEmpty(_cfg.RuleSaved)) return;
                // fim das regras: volta para a escolha do usuario, a menos que ele tenha mudado na mao
                string saved = _cfg.RuleSaved; _cfg.RuleSaved = null; _rule = null;
                if (!_manualOverride && saved != null)
                {
                    var p = saved.Split(','); PerfMode m;
                    if (p.Length == 2 && Enum.TryParse(p[0], out m)) { ApplyRule(m, p[1] == "1", "Voltou para o modo " + ModeName(m)); }
                    else _cfg.Save();
                }
                else _cfg.Save();
                _manualOverride = false; Invalidate();
                return;
            }
            if (desired == _rule) return;
            if (string.IsNullOrEmpty(_cfg.RuleSaved)) _cfg.RuleSaved = _cfg.Mode + "," + (_cfg.MaxFan ? "1" : "0");
            _rule = desired; _manualOverride = false;
            if (desired == "jogo") ApplyRule(PerfMode.Performance, true, "Jogo aberto (" + game + "): Desempenho e ventoinhas no máximo");
            else ApplyRule(PerfMode.Eco, false, "Na bateria: modo Eco");
        }

        void ApplyRule(PerfMode m, bool max, string msg)
        {
            _cfg.Mode = m; _cfg.MaxFan = max; _cfg.Save();
            RunApply(ModeId(m), () => ApplyAll(_cfg), msg, null);
            Notify(msg);
        }

        // ---------- janela de automacao
        void EditAutomation()
        {
            float s = S;
            Func<float, int> P = v => (int)(v * s);
            using (var dlg = new Form())
            {
                dlg.FormBorderStyle = FormBorderStyle.None; dlg.ShowInTaskbar = false; dlg.StartPosition = FormStartPosition.CenterParent;
                dlg.BackColor = Theme.Panel; dlg.ClientSize = new Size(P(380), P(468)); dlg.Font = _fBody; dlg.ForeColor = Theme.Text;
                dlg.Paint += (o, pe) => { using (var p = new Pen(Theme.Line)) pe.Graphics.DrawRectangle(p, 0, 0, dlg.ClientSize.Width - 1, dlg.ClientSize.Height - 1); };
                Func<string, Font, Color, int, int, int, int, Label> L = (t, f, c, x, y, w, h) =>
                    new Label { Text = t, Font = f, ForeColor = c, Location = new Point(P(x), P(y)), Size = new Size(P(w), P(h)) };

                var title = L("Automação", _fMode, Theme.Text, 16, 10, 340, 40); title.Font = new Font(_fLabel.FontFamily, 14f, FontStyle.Bold);
                var power = new CheckBox { Text = "Na bateria, usar Eco (volta ao seu modo na tomada)", Checked = _cfg.AutoPower, ForeColor = Theme.Text,
                                           FlatStyle = FlatStyle.Flat, Location = new Point(P(18), P(56)), Size = new Size(P(350), P(24)) };
                var gl = L("Jogos: ao abrir, liga Desempenho com ventoinhas no máximo; ao fechar, volta ao modo anterior.", _fBody, Theme.Muted, 18, 92, 344, 34);
                var list = new ListBox { BackColor = Theme.Bg, ForeColor = Theme.Text, BorderStyle = BorderStyle.FixedSingle,
                                         Location = new Point(P(18), P(130)), Size = new Size(P(344), P(110)), IntegralHeight = false };
                foreach (var g in GameSet()) list.Items.Add(g + ".exe");
                var open = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, BackColor = Theme.Bg, ForeColor = Theme.Text, FlatStyle = FlatStyle.Flat,
                                          Location = new Point(P(18), P(250)), Size = new Size(P(250), P(26)) };
                var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase) { "ApplicationFrameHost", "explorer", "TextInputHost", "SystemSettings", "ShellExperienceHost", "StartMenuExperienceHost", "SearchHost", "LockApp" };
                var found = new List<string>();
                foreach (var p in System.Diagnostics.Process.GetProcesses())
                    using (p)
                    {
                        try
                        {
                            if (p.MainWindowHandle != IntPtr.Zero && p.Id != System.Diagnostics.Process.GetCurrentProcess().Id && seen.Add(p.ProcessName))
                                found.Add(p.ProcessName + ".exe");
                        }
                        catch { }
                    }
                found.Sort(StringComparer.OrdinalIgnoreCase); foreach (var n in found) open.Items.Add(n);
                if (open.Items.Count > 0) open.SelectedIndex = 0;
                Func<string, int, int, int, Button> B = (t, x, y, w) =>
                {
                    var b = new Button { Text = t, FlatStyle = FlatStyle.Flat, BackColor = Theme.Panel, ForeColor = Theme.Text,
                                         Location = new Point(P(x), P(y)), Size = new Size(P(w), P(28)) };
                    b.FlatAppearance.BorderColor = Theme.Line; return b;
                };
                var add = B("Adicionar", 274, 249, 88);
                var browse = B("Procurar .exe…", 18, 284, 130);
                var remove = B("Remover", 154, 284, 90);
                Action<string> addName = n =>
                {
                    n = System.IO.Path.GetFileName(n ?? "").Trim();
                    if (n.Length == 0) return;
                    if (!n.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)) n += ".exe";
                    foreach (var it in list.Items) if (string.Equals((string)it, n, StringComparison.OrdinalIgnoreCase)) return;
                    list.Items.Add(n);
                };
                add.Click += delegate { if (open.SelectedItem != null) addName((string)open.SelectedItem); };
                browse.Click += delegate
                {
                    using (var ofd = new OpenFileDialog { Filter = "Programas (*.exe)|*.exe", Title = "Escolha o executável do jogo" })
                        if (ofd.ShowDialog(dlg) == DialogResult.OK) addName(ofd.FileName);
                };
                remove.Click += delegate { if (list.SelectedIndex >= 0) list.Items.RemoveAt(list.SelectedIndex); };

                var hk = new CheckBox { Text = "Atalhos globais: Ctrl+Alt+P troca o modo, Ctrl+Alt+F liga/desliga o Máximo", Checked = _cfg.Hotkeys,
                                        ForeColor = Theme.Text, FlatStyle = FlatStyle.Flat, Location = new Point(P(18), P(328)), Size = new Size(P(350), P(40)) };
                var hkWarn = L(_cfg.Hotkeys && !_hotkeysOk ? "Outro programa já usa " + _hotkeyFail + "." : "Funcionam com o app na bandeja e dentro dos jogos.",
                               _fBody, _cfg.Hotkeys && !_hotkeysOk ? Theme.Warm : Theme.Muted, 34, 368, 330, 20);

                var ok = new Button { Text = "Salvar", FlatStyle = FlatStyle.Flat, BackColor = Theme.Text, ForeColor = Theme.Bg, Font = _fBodyStrong,
                                      Location = new Point(P(262), P(424)), Size = new Size(P(100), P(30)), DialogResult = DialogResult.OK };
                var cancel = B("Cancelar", 154, 424, 100); cancel.DialogResult = DialogResult.Cancel; cancel.ForeColor = Theme.Muted;
                ok.FlatAppearance.BorderSize = 0;
                dlg.Controls.AddRange(new Control[] { title, power, gl, list, open, add, browse, remove, hk, hkWarn, ok, cancel });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;

                if (dlg.ShowDialog(this) == DialogResult.OK)
                {
                    var names = new List<string>(); foreach (var it in list.Items) names.Add((string)it);
                    _cfg.AutoPower = power.Checked; _cfg.Hotkeys = hk.Checked; _cfg.Games = string.Join(";", names.ToArray()); _cfg.Save();
                    RegisterHotkeys(); UpdateRuleTimer(); EvaluateRules();
                    SetStatus(_cfg.Hotkeys && !_hotkeysOk ? "Salvo, mas " + _hotkeyFail + " já está em uso por outro programa" : "Automação salva");
                }
            }
            Invalidate();
        }

        protected override void SetVisibleCore(bool value)
        {
            if (_startHidden && !IsHandleCreated) { CreateHandle(); value = false; }
            base.SetVisibleCore(value);
        }

        protected override void OnResize(EventArgs e)
        {
            base.OnResize(e);
            if (WindowState == FormWindowState.Minimized) MinimizeToTray();
        }

        void MinimizeToTray()
        {
            Hide();
            WindowState = FormWindowState.Normal;
            if (!_toldAboutTray && _tray != null)
            {
                _toldAboutTray = true;
                _tray.ShowBalloonTip(2500, "Continua rodando", "O painel foi para a bandeja, perto do relógio. Clique no ícone para abrir.", ToolTipIcon.None);
            }
        }

        void ShowPanel() { Show(); WindowState = FormWindowState.Normal; Activate(); }

        public static readonly int WM_SHOWME = RegisterWindowMessage("VictusPerf.ShowPanel");
        [DllImport("user32.dll", CharSet = CharSet.Unicode)] static extern int RegisterWindowMessage(string s);

        protected override void WndProc(ref Message m)
        {
            if (m.Msg == WM_SHOWME) { ShowPanel(); return; }
            if (m.Msg == 0x0312)   // WM_HOTKEY
            {
                if ((int)m.WParam == HK_MODE)
                {
                    var next = _cfg.Mode == PerfMode.Eco ? PerfMode.Balanced : _cfg.Mode == PerfMode.Balanced ? PerfMode.Performance : PerfMode.Eco;
                    if (_pending == null) { ChangeMode(next); Notify("Modo " + ModeName(next)); }
                }
                else if ((int)m.WParam == HK_MAX && _pending == null)
                {
                    bool on = !_cfg.MaxFan; ChangeMaxFan(on); Notify(on ? "Ventoinhas e processador no máximo" : "Ventoinhas no automático");
                }
                return;
            }
            base.WndProc(ref m);
        }

        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            if (!_exiting && e.CloseReason == CloseReason.UserClosing) { e.Cancel = true; MinimizeToTray(); return; }
            base.OnFormClosing(e);
        }

        // ---------- bandeja
        void BuildTray()
        {
            var menu = new ContextMenuStrip { ShowImageMargin = false };
            menu.Items.Add("Abrir painel", null, delegate { ShowPanel(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Eco", null, delegate { ChangeMode(PerfMode.Eco); });
            menu.Items.Add("Equilibrado", null, delegate { ChangeMode(PerfMode.Balanced); });
            menu.Items.Add("Desempenho", null, delegate { ChangeMode(PerfMode.Performance); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Máximo: ventoinhas e CPU (liga/desliga)", null, delegate { ChangeMaxFan(!_cfg.MaxFan); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Sair", null, delegate { _exiting = true; _tray.Visible = false; Application.Exit(); });
            menu.Items.Add(new ToolStripSeparator());
            menu.Items.Add("Automação…", null, delegate { ShowPanel(); EditAutomation(); });
            menu.Items.Add("Procurar atualização", null, delegate { CheckUpdate(true); });
            menu.Items.Add(new ToolStripMenuItem("VictusPerf " + AppInfo.Version + ", por BG053") { Enabled = false });
            _tray = new NotifyIcon { ContextMenuStrip = menu, Visible = true, Icon = Icon };
            _tray.MouseClick += (s, e) => { if (e.Button == MouseButtons.Left) { if (Visible) MinimizeToTray(); else ShowPanel(); } };
            UpdateTrayText();
        }

        void UpdateTrayText()
        {
            var ic = ModeIcon(_cfg.Mode);
            Icon = ic;
            if (_tray != null)
            {
                _tray.Icon = ic;
                _tray.Text = "Desempenho: " + ModeName(_cfg.Mode) + (_cfg.MaxFan ? " + máximo" : "");
            }
        }

        // ---------- acoes
        public static string ModeName(PerfMode m) { return m == PerfMode.Eco ? "Eco" : m == PerfMode.Performance ? "Desempenho" : "Equilibrado"; }
        static string ModeId(PerfMode m) { return m == PerfMode.Eco ? "eco" : m == PerfMode.Performance ? "perf" : "bal"; }

        static string ModeDescription(PerfMode m)
        {
            return m == PerfMode.Eco ? "Processador sem turbo e GPU a 60 W"
                 : m == PerfMode.Performance ? "Turbo total no processador e GPU a 75 W"
                 : "Processador até 3,4 GHz e GPU a 65 W";
        }

        public static string ApplyAll(Settings cfg)
        {
            var errs = new List<string>();
            try
            {
                if (!HpBios.SetFanMode(cfg.Mode)) errs.Add("modo térmico");
                bool tgp = cfg.Mode == PerfMode.Performance;
                bool ppab = cfg.Mode != PerfMode.Eco;
                if (!HpBios.SetGpuPower(tgp, ppab)) errs.Add("energia da GPU");
                if (!HpBios.SetMaxFan(cfg.MaxFan)) errs.Add("ventoinha");
            }
            catch (Exception ex) { return "Erro: " + ex.Message; }
            try { CpuPlan.Apply(cfg); } catch { errs.Add("plano de energia"); }
            WinPowerMode.Apply(cfg.Mode);
            return errs.Count == 0 ? null : "A BIOS recusou: " + string.Join(", ", errs.ToArray());
        }

        void RunApply(string id, Func<string> work, string okMsg, Action retry)
        {
            _pending = id; _pendSince = DateTime.Now; _error = null; Kick(); Invalidate();
            System.Threading.Tasks.Task.Run(() =>
            {
                string err;
                try { err = work(); } catch (Exception ex) { err = "Erro: " + ex.Message; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _pending = null; UpdateTrayText();
                        if (err != null) { _error = err; _retry = retry; } else SetStatus(okMsg);
                        Invalidate();
                    });
                }
                catch { }
            });
        }

        void ChangeMode(PerfMode m)
        {
            if (_pending != null) return;
            if (_rule != null) _manualOverride = true;   // escolha manual vence a regra ate ela acabar
            _cfg.Mode = m; _cfg.Save();
            RunApply(ModeId(m), () => ApplyAll(_cfg), "Modo " + ModeName(m) + " aplicado", () => ChangeMode(m));
        }

        void ChangeMaxFan(bool on)
        {
            if (_pending != null) return;
            if (_rule != null) _manualOverride = true;
            _cfg.MaxFan = on; _cfg.Save();
            RunApply(on ? "fanmax" : "fanauto", () =>
            {
                string err = null;
                try { if (!HpBios.SetMaxFan(on)) err = "A BIOS recusou o comando da ventoinha"; } catch (Exception ex) { err = "Erro: " + ex.Message; }
                try { CpuPlan.Apply(_cfg); } catch { err = err ?? "Não foi possível ajustar o plano de energia"; }
                return err;
            }, on ? "Ventoinhas e processador no máximo" : "Ventoinhas e processador no automático", () => ChangeMaxFan(on));
        }

        protected override bool ProcessCmdKey(ref Message msg, Keys keyData)
        {
            switch (keyData)
            {
                case Keys.D1: case Keys.NumPad1: ChangeMode(PerfMode.Eco); return true;
                case Keys.D2: case Keys.NumPad2: ChangeMode(PerfMode.Balanced); return true;
                case Keys.D3: case Keys.NumPad3: ChangeMode(PerfMode.Performance); return true;
                case Keys.M: ChangeMaxFan(!_cfg.MaxFan); return true;
                case Keys.L: CleanRam(); return true;
                case Keys.Escape: MinimizeToTray(); return true;
            }
            return base.ProcessCmdKey(ref msg, keyData);
        }

        void ToggleAutostart()
        {
            bool want = !_autostartOn;
            bool ok = want ? Autostart.Enable() : Autostart.Disable();
            if (ok) { _autostartOn = want; SetStatus(want ? "Vai iniciar junto com o Windows" : "Início automático desligado"); }
            else { _error = "Não foi possível alterar o início automático"; _retry = ToggleAutostart; }
            Invalidate();
        }

        void AutoCleanCheck()
        {
            if (!_cfg.AutoClean || _cleaning || (DateTime.Now - _lastAutoClean).TotalMinutes < 2) return;
            var st = RamCleaner.Status();
            if (st[2] >= _cfg.AutoCleanPct) { _lastAutoClean = DateTime.Now; CleanRam(); }
        }

        void SetAutoCleanPct(int v)
        {
            v = Math.Max(50, Math.Min(98, v));
            if (v == _cfg.AutoCleanPct) return;
            _cfg.AutoCleanPct = v; _cfg.Save();
            SetStatus("Limpar a RAM acima de " + v + "%");
        }

        void EditAutoCleanPct()
        {
            RectangleF pill; _hit.TryGetValue("autocleanpct", out pill);
            using (var dlg = new Form())
            {
                float s = S;
                dlg.FormBorderStyle = FormBorderStyle.None; dlg.ShowInTaskbar = false; dlg.StartPosition = FormStartPosition.Manual;
                dlg.BackColor = Theme.Panel; dlg.ClientSize = new Size((int)(250 * s), (int)(112 * s));
                dlg.Location = PointToScreen(new Point((int)(pill.Right - 250 * s), (int)(pill.Y - 120 * s)));
                dlg.Paint += (o, pe) => { using (var p = new Pen(Theme.Line)) pe.Graphics.DrawRectangle(p, 0, 0, dlg.ClientSize.Width - 1, dlg.ClientSize.Height - 1); };
                var lbl = new Label { Text = "Limpar quando o uso da RAM passar de:", ForeColor = Theme.Muted, Font = _fBody, AutoSize = false,
                                      Location = new Point((int)(14 * s), (int)(12 * s)), Size = new Size((int)(226 * s), (int)(18 * s)) };
                var num = new NumericUpDown { Minimum = 50, Maximum = 98, Value = _cfg.AutoCleanPct, Font = _fLabel, BackColor = Theme.Bg, ForeColor = Theme.Text,
                                              BorderStyle = BorderStyle.FixedSingle, TextAlign = HorizontalAlignment.Center,
                                              Location = new Point((int)(14 * s), (int)(38 * s)), Size = new Size((int)(90 * s), (int)(30 * s)) };
                var pctl = new Label { Text = "%", ForeColor = Theme.Muted, Font = _fLabel, AutoSize = true, Location = new Point((int)(108 * s), (int)(42 * s)) };
                var hint = new Label { Text = "de 50 a 98", ForeColor = Theme.Muted, Font = _fBody, AutoSize = true, Location = new Point((int)(136 * s), (int)(45 * s)) };
                var ok = new Button { Text = "Salvar", FlatStyle = FlatStyle.Flat, BackColor = Theme.Text, ForeColor = Theme.Bg, Font = _fBodyStrong,
                                      Location = new Point((int)(146 * s), (int)(76 * s)), Size = new Size((int)(90 * s), (int)(26 * s)), DialogResult = DialogResult.OK };
                var cancel = new Button { Text = "Cancelar", FlatStyle = FlatStyle.Flat, BackColor = Theme.Panel, ForeColor = Theme.Muted, Font = _fBody,
                                          Location = new Point((int)(50 * s), (int)(76 * s)), Size = new Size((int)(90 * s), (int)(26 * s)), DialogResult = DialogResult.Cancel };
                ok.FlatAppearance.BorderSize = 0; cancel.FlatAppearance.BorderColor = Theme.Line;
                dlg.Controls.AddRange(new Control[] { lbl, num, pctl, hint, ok, cancel });
                dlg.AcceptButton = ok; dlg.CancelButton = cancel;
                dlg.Shown += delegate { dlg.Activate(); num.Select(); num.Select(0, num.Text.Length); };
                if (dlg.ShowDialog(this) == DialogResult.OK) SetAutoCleanPct((int)num.Value);
            }
            Invalidate();
        }

        protected override void OnMouseWheel(MouseEventArgs e)
        {
            base.OnMouseWheel(e);
            if (HitTest(e.Location) == "autocleanpct") SetAutoCleanPct(_cfg.AutoCleanPct + (e.Delta > 0 ? 1 : -1));
        }

        void ToggleAutoClean()
        {
            _cfg.AutoClean = !_cfg.AutoClean; _cfg.Save();
            if (_cfg.AutoClean) _autoCleanTimer.Start(); else _autoCleanTimer.Stop();   // desligado = nenhum timer
            SetStatus(_cfg.AutoClean ? "A RAM será limpa sozinha acima de " + _cfg.AutoCleanPct + "%" : "Limpeza automática desligada");
            if (_cfg.AutoClean) AutoCleanCheck();
        }

        void CleanRam()
        {
            if (_cleaning) return;
            _cleaning = true; Invalidate();
            System.Threading.Tasks.Task.Run(() =>
            {
                double mb;
                try { mb = RamCleaner.Clean(); } catch { mb = -1; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _cleaning = false;
                        if (mb < 0) { _error = "Não foi possível limpar a memória"; _retry = CleanRam; }
                        else { _ramFlash = mb < 1 ? "Já estava limpa" : mb.ToString("#,0", PtBr) + " MB liberados"; _ramFlashUntil = DateTime.Now.AddSeconds(5); }
                        if (Visible) UpdateSensors();
                        Invalidate();
                    });
                }
                catch { }
            });
        }

        // ---------- atualizacao (consulta a ultima release publica do GitHub)
        void CheckUpdate(bool manual)
        {
            System.Threading.Tasks.Task.Run(() =>
            {
                string tag = null, setup = null; bool fail = false;
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                    var req = (System.Net.HttpWebRequest)System.Net.WebRequest.Create("https://api.github.com/repos/" + AppInfo.Repo + "/releases/latest");
                    req.UserAgent = "VictusPerf"; req.Timeout = 8000;
                    string json;
                    using (var resp = req.GetResponse()) using (var sr = new System.IO.StreamReader(resp.GetResponseStream())) json = sr.ReadToEnd();
                    var m = Regex.Match(json, "\"tag_name\"\\s*:\\s*\"v?([0-9]+(\\.[0-9]+){1,3})\"");
                    if (m.Success && new Version(m.Groups[1].Value) > new Version(AppInfo.Version))
                    {
                        tag = m.Groups[1].Value;
                        var u = Regex.Match(json, "\"browser_download_url\"\\s*:\\s*\"([^\"]*Setup[^\"]*\\.exe)\"");
                        if (u.Success) setup = u.Groups[1].Value;
                    }
                }
                catch { fail = true; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (tag != null) { _updateTag = tag; _updateSetup = setup; if (manual) ShowPanel(); Invalidate(); }
                        else if (manual) SetStatus(fail ? "Não foi possível verificar agora" : "Você já tem a versão mais nova");
                    });
                }
                catch { }
            });
        }

        void DoUpdate()
        {
            string pf = Environment.GetFolderPath(Environment.SpecialFolder.ProgramFiles);
            bool installed = Application.ExecutablePath.StartsWith(pf, StringComparison.OrdinalIgnoreCase);
            if (!installed || _updateSetup == null)
            {
                try { System.Diagnostics.Process.Start("https://github.com/" + AppInfo.Repo + "/releases/latest"); } catch { }
                return;
            }
            SetStatus("Baixando a versão " + _updateTag + "…");
            string url = _updateSetup, file = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "VictusPerf-Setup.exe");
            System.Threading.Tasks.Task.Run(() =>
            {
                bool ok;
                try
                {
                    System.Net.ServicePointManager.SecurityProtocol |= System.Net.SecurityProtocolType.Tls12;
                    using (var wc = new System.Net.WebClient()) { wc.Headers.Add("User-Agent", "VictusPerf"); wc.DownloadFile(url, file); }
                    ok = true;
                }
                catch { ok = false; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        if (!ok) { _error = "Não foi possível baixar a atualização"; _retry = DoUpdate; Invalidate(); return; }
                        // o instalador fecha este app, substitui os arquivos e abre a versao nova
                        System.Diagnostics.Process.Start(file, "/SILENT /SUPPRESSMSGBOXES /NORESTART");
                        _exiting = true; _tray.Visible = false; Application.Exit();
                    });
                }
                catch { }
            });
        }

        void SetStatus(string s) { _status = s; _statusUntil = DateTime.Now.AddSeconds(4); Invalidate(); }

        // ---------- sensores (a cada 2 s, so com a janela aberta)
        void UpdateSensors()
        {
            if (_status != null && DateTime.Now > _statusUntil) _status = null;
            if (_ramFlash != null && DateTime.Now > _ramFlashUntil) _ramFlash = null;
            if (System.Threading.Interlocked.Exchange(ref _reading, 1) == 1) return;
            System.Threading.Tasks.Task.Run(() =>
            {
                double cpuT = CpuSensors.Temp(), cpuU = CpuSensors.Usage();
                var cpuF = CpuSensors.FrequencyGhz();
                var ram = RamCleaner.Status();
                var gpu = Nvml.Read();
                int[] fans;
                try { fans = HpBios.GetFanRpm(); } catch { fans = new[] { -1, -1 }; }
                try
                {
                    BeginInvoke((MethodInvoker)delegate
                    {
                        _cpuT = cpuT; _cpuU = cpuU; _cpuF = cpuF[1];
                        _ramUsed = ram[0]; _ramTotal = ram[1]; _ramPct = ram[2];
                        _gpuT = gpu[0]; _gpuU = gpu[1]; _gpuP = gpu[2];
                        _fanC = fans[0]; _fanG = fans[1];
                        _gotFirstRead = true;
                        if (Visible) Invalidate();
                    });
                }
                catch { }
                finally { _reading = 0; }
            });
        }

        // ---------- animacao sob demanda
        void Kick() { if (Visible && !_animTimer.Enabled) _animTimer.Start(); }

        static double ModeAngle(PerfMode m) { return m == PerfMode.Eco ? 210 : m == PerfMode.Performance ? 330 : 270; }

        void Animate()
        {
            bool more = false, dirty = false;
            double target = ModeAngle(_cfg.Mode);
            if (double.IsNaN(_needle)) _needle = target;
            if (Math.Abs(target - _needle) > 0.3) { _needle += (target - _needle) * 0.22; dirty = more = true; }
            else if (_needle != target) { _needle = target; dirty = true; }
            if (_pending != null) dirty = more = true;
            if (_hover != null && Tips.ContainsKey(_hover))
            {
                double ms = (DateTime.Now - _hoverSince).TotalMilliseconds;
                if (ms < Theme.TooltipDelayMs) more = true; else dirty = true;   // mostra a dica e para
            }
            if (dirty) Invalidate();
            if (!more) _animTimer.Stop();
        }

        // ---------- mouse
        protected override void OnMouseMove(MouseEventArgs e)
        {
            base.OnMouseMove(e);
            _mouse = e.Location;
            string h = HitTest(e.Location);
            if (h != _hover)
            {
                _hover = h; _hoverSince = DateTime.Now;
                Cursor = h != null && h != "drag" ? Cursors.Hand : Cursors.Default;
                if (h != null && Tips.ContainsKey(h)) Kick();
                Invalidate();
            }
        }

        protected override void OnMouseLeave(EventArgs e) { base.OnMouseLeave(e); _hover = null; Invalidate(); }

        protected override void OnMouseDown(MouseEventArgs e)
        {
            base.OnMouseDown(e);
            if (e.Button != MouseButtons.Left) return;
            string h = HitTest(e.Location);
            if (h == "drag") { ReleaseCapture(); SendMessage(Handle, 0xA1, (IntPtr)2, IntPtr.Zero); return; }
            _pressed = h;
        }

        protected override void OnMouseUp(MouseEventArgs e)
        {
            base.OnMouseUp(e);
            string h = HitTest(e.Location);
            string p = _pressed; _pressed = null;
            if (h == null || h != p) return;
            switch (h)
            {
                case "min": case "close": MinimizeToTray(); break;
                case "eco": ChangeMode(PerfMode.Eco); break;
                case "bal": ChangeMode(PerfMode.Balanced); break;
                case "perf": ChangeMode(PerfMode.Performance); break;
                case "fanauto": ChangeMaxFan(false); break;
                case "fanmax": ChangeMaxFan(true); break;
                case "autostart": ToggleAutostart(); break;
                case "cleanram": CleanRam(); break;
                case "autoclean": ToggleAutoClean(); break;
                case "autocleanpct": EditAutoCleanPct(); break;
                case "err_retry": { var a = _retry; _error = null; if (a != null) a(); Invalidate(); break; }
                case "err_close": _error = null; Invalidate(); break;
                case "update": DoUpdate(); break;
                case "settings": EditAutomation(); break;
            }
        }

        string HitTest(Point p)
        {
            foreach (var kv in _hit) if (kv.Key != "drag" && kv.Value.Contains(p)) return kv.Key;
            if (_dialR > 0 && _error == null)
            {
                double dx = p.X - _dialC.X, dy = p.Y - _dialC.Y, dist = Math.Sqrt(dx * dx + dy * dy);
                double ang = Math.Atan2(dy, dx) * 180 / Math.PI; if (ang < 0) ang += 360;
                if (dist > _dialR - 34 * S && dist < _dialR + 46 * S && ang >= 180)
                    return ang < 240 ? "eco" : ang < 300 ? "bal" : "perf";
            }
            RectangleF d; if (_hit.TryGetValue("drag", out d) && d.Contains(p)) return "drag";
            return null;
        }

        // ---------- desenho
        RectangleF R(float x, float y, float w, float h) { float s = S; return new RectangleF(x * s, y * s, w * s, h * s); }
        string Nd() { return _gotFirstRead ? "N/D" : "…"; }

        const float DialCy = 204, DialRad = 120, CoolY = 316, StatY = 392, FootY = 530;

        protected override void OnPaint(PaintEventArgs e)
        {
            var g = e.Graphics;
            g.SmoothingMode = SmoothingMode.AntiAlias;
            g.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;

            _hit.Clear();
            DrawTitleBar(g);
            DrawDial(g);
            DrawCooling(g, CoolY);
            DrawStats(g, StatY);
            DrawFooter(g, FootY);
            DrawStatus(g);
            DrawTooltip(g);
        }

        void Txt(Graphics g, string t, Font f, Color c, float x, float y)
        {
            using (var b = new SolidBrush(c)) g.DrawString(t, f, b, x * S, y * S);
        }

        static void Center(Graphics g, string t, Font f, Color c, RectangleF r)
        {
            using (var b = new SolidBrush(c))
            using (var sf = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center })
                g.DrawString(t, f, b, r, sf);
        }

        void Fill(Graphics g, RectangleF r, float rad, Color c)
        {
            using (var path = Theme.Round(r, rad * S)) using (var b = new SolidBrush(c)) g.FillPath(b, path);
        }

        void DrawTitleBar(Graphics g)
        {
            _hit["drag"] = R(0, 0, W - 134, 48);
            Txt(g, "Controle de desempenho", _fLabel, Theme.Muted, Theme.Pad, 17);
            if (_updateTag != null)
            {
                string ut = "Nova versão " + _updateTag;
                var us = g.MeasureString(ut, _fBodyStrong);
                float ux = Theme.Pad * S + g.MeasureString("Controle de desempenho", _fLabel).Width + 10 * S;
                var ur = new RectangleF(ux, 13 * S, us.Width + 20 * S, 24 * S);
                _hit["update"] = ur;
                Fill(g, ur, 12, _hover == "update" ? Theme.Good : Theme.Mix(Theme.Bg, Theme.Good, 0.22));
                Center(g, ut, _fBodyStrong, _hover == "update" ? Theme.Bg : Theme.Good, ur);
            }
            ChromeButton(g, "settings", G_GEAR, R(W - 130, 8, 40, 32), Theme.PanelHi);
            ChromeButton(g, "min", G_MIN, R(W - 88, 8, 40, 32), Theme.PanelHi);
            ChromeButton(g, "close", G_CLOSE, R(W - 46, 8, 40, 32), Color.FromArgb(196, 43, 28));
        }

        void ChromeButton(Graphics g, string id, string glyph, RectangleF r, Color hoverBg)
        {
            _hit[id] = r;
            bool hov = _hover == id;
            if (hov) Fill(g, r, 6, hoverBg);
            Center(g, glyph, _fIconSmall, hov ? Color.White : Theme.Muted, r);
        }

        // ---- mostrador: arco fino em tres partes e um ponteiro
        void DrawDial(Graphics g)
        {
            float cx = W / 2, cy = DialCy, rad = DialRad;
            _dialC = new PointF(cx * S, cy * S); _dialR = rad * S;
            if (_error != null) { DrawErrorPanel(g); return; }
            if (double.IsNaN(_needle)) _needle = ModeAngle(_cfg.Mode);

            var modes = new[] { PerfMode.Eco, PerfMode.Balanced, PerfMode.Performance };
            var ids = new[] { "eco", "bal", "perf" };
            float thick = 6 * S;
            var box = new RectangleF(_dialC.X - _dialR, _dialC.Y - _dialR, 2 * _dialR, 2 * _dialR);
            for (int i = 0; i < 3; i++)
            {
                bool sel = _cfg.Mode == modes[i], hov = _hover == ids[i];
                Color c = Theme.ForMode(modes[i]);
                Color col = sel ? c : hov ? Theme.Mix(Theme.Line, c, 0.5) : Theme.Line;
                if (_pending == ids[i])
                {
                    double t = (DateTime.Now - _pendSince).TotalMilliseconds / 300.0;
                    col = Theme.Mix(Theme.Line, c, 0.55 + 0.45 * Math.Sin(t * Math.PI));
                }
                using (var p = new Pen(col, thick) { StartCap = LineCap.Round, EndCap = LineCap.Round })
                    g.DrawArc(p, box, 183 + i * 60, 54);

                double mid = (210 + i * 60) * Math.PI / 180;
                float lr = (rad + 22) * S;
                var f = sel ? _fDialSel : _fDial;
                string name = ModeName(modes[i]);
                var sz = g.MeasureString(name, f);
                float px = (float)(_dialC.X + Math.Cos(mid) * lr), py = (float)(_dialC.Y + Math.Sin(mid) * lr);
                // laterais ancoradas para fora do arco, o do meio centralizado
                float lx = i == 0 ? px - sz.Width + 8 * S : i == 2 ? px - 8 * S : px - sz.Width / 2;
                using (var b = new SolidBrush(sel ? c : hov ? Theme.Text : Theme.Muted))
                    g.DrawString(name, f, b, lx, py - sz.Height / 2);
            }

            // ponteiro
            double na = _needle * Math.PI / 180;
            float nl = (rad - 24) * S;
            var tip = new PointF((float)(_dialC.X + Math.Cos(na) * nl), (float)(_dialC.Y + Math.Sin(na) * nl));
            using (var p = new Pen(Theme.Text, 2f * S) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawLine(p, _dialC, tip);
            using (var b = new SolidBrush(Theme.ForMode(_cfg.Mode))) g.FillEllipse(b, _dialC.X - 5 * S, _dialC.Y - 5 * S, 10 * S, 10 * S);

            Center(g, ModeName(_cfg.Mode), _fMode, Theme.Text, R(0, cy + 14, W, 40));
            bool onBattery = SystemInformation.PowerStatus.PowerLineStatus == PowerLineStatus.Offline;
            if (_rule != null && !_manualOverride)
                Center(g, _rule == "jogo" ? "Ligado sozinho: jogo aberto" : "Ligado sozinho: notebook na bateria", _fBody, Theme.Good, R(0, cy + 54, W, 20));
            else if (_cfg.MaxFan && onBattery)
                Center(g, "Na bateria, o Máximo esquenta mais e descarrega mais rápido", _fBody, Theme.Warm, R(0, cy + 54, W, 20));
            else
                Center(g, ModeDescription(_cfg.Mode), _fBody, Theme.Muted, R(0, cy + 54, W, 20));
        }

        void DrawErrorPanel(Graphics g)
        {
            var r = R(Theme.Pad, 60, W - 2 * Theme.Pad, 228);
            Fill(g, r, 14, Theme.Mix(Theme.Bg, Theme.Hot, 0.10));
            Center(g, "Não deu certo", _fMode, Theme.Text, R(Theme.Pad, 98, W - 2 * Theme.Pad, 40));
            Center(g, _error, _fLabel, Theme.Muted, R(Theme.Pad + 20, 142, W - 2 * Theme.Pad - 40, 44));
            var retry = R(W / 2 - 128, 204, 136, 34); var close = R(W / 2 + 16, 204, 112, 34);
            _hit["err_retry"] = retry; _hit["err_close"] = close;
            Fill(g, retry, 17, _hover == "err_retry" ? Theme.Text : Theme.Hot);
            Center(g, "Tentar de novo", _fBodyStrong, Theme.Bg, retry);
            Fill(g, close, 17, _hover == "err_close" ? Theme.PanelHi : Theme.Panel);
            Center(g, "Dispensar", _fBody, Theme.Text, close);
        }

        // ---- ventoinhas e processador
        void DrawCooling(Graphics g, float y)
        {
            Txt(g, "Ventoinhas e processador", _fLabel, Theme.Text, Theme.Pad, y + 2);
            Txt(g, _cfg.MaxFan ? "~5.500 rpm e CPU no turbo" : "Conforme o uso", _fBody, Theme.Muted, Theme.Pad, y + 23);

            float segW = 200, x0 = W - Theme.Pad - segW;
            Fill(g, R(x0, y, segW, 40), 20, Theme.Panel);
            string[] ids = { "fanauto", "fanmax" }; string[] labels = { "Automático", "Máximo" };
            for (int i = 0; i < 2; i++)
            {
                bool sel = (i == 1) == _cfg.MaxFan, hov = _hover == ids[i];
                var r = R(x0 + 4 + i * (segW / 2 - 4), y + 4, segW / 2 - 4, 32);
                _hit[ids[i]] = r;
                if (sel) Fill(g, r, 16, i == 1 ? Theme.Hot : Theme.Text);
                else if (hov) Fill(g, r, 16, Theme.PanelHi);
                Center(g, _pending == ids[i] ? "Aplicando…" : labels[i], sel ? _fBodyStrong : _fBody,
                       sel ? Theme.Bg : (hov ? Theme.Text : Theme.Muted), r);
            }
        }

        // ---- quatro leituras em texto, sem caixas
        void DrawStats(Graphics g, float y)
        {
            float colW = (W - 2 * Theme.Pad) / 4f;
            Stat(g, 0, y, colW, "Processador", _cpuT < 0 ? Nd() : _cpuT.ToString("0") + "°", _cpuT < 0 ? Theme.Muted : Theme.Thermal((_cpuT - 35) / 60.0),
                 _cpuF < 0 ? Nd() : _cpuF.ToString("0.00", PtBr) + " GHz", Theme.Muted);
            Stat(g, 1, y, colW, "Placa de vídeo", _gpuT < 0 ? Nd() : _gpuT.ToString("0") + "°", _gpuT < 0 ? Theme.Muted : Theme.Thermal((_gpuT - 35) / 50.0),
                 _gpuP < 0 ? Nd() : _gpuP.ToString("0") + " W", Theme.Muted);
            Stat(g, 2, y, colW, "Ventoinhas", _fanC < 0 ? Nd() : (Math.Round(_fanC / 100) * 100).ToString("#,0", PtBr), Theme.Text,
                 _fanG < 0 ? "rpm" : "e " + (Math.Round(_fanG / 100) * 100).ToString("#,0", PtBr) + " rpm", Theme.Muted);
            Stat(g, 3, y, colW, "Memória", _ramUsed < 0 ? Nd() : _ramUsed.ToString("0.0", PtBr) + " GB", Theme.Text,
                 _ramFlash ?? (_ramTotal < 0 ? Nd() : "de " + _ramTotal.ToString("0.0", PtBr) + " GB"), _ramFlash != null ? Theme.Good : Theme.Muted);

            // limpar memoria: botao de texto embaixo da leitura
            float x = Theme.Pad + 3 * colW;
            string bt = _cleaning ? "Limpando…" : "Limpar";
            var bs = g.MeasureString(bt, _fBodyStrong);
            var br = new RectangleF(x * S - 2 * S, (y + 76) * S, bs.Width + 26 * S, 28 * S);
            _hit["cleanram"] = br;
            bool hov = _hover == "cleanram" && !_cleaning;
            Fill(g, br, 14, hov ? Theme.Text : Theme.Panel);
            Center(g, bt, _fBodyStrong, hov ? Theme.Bg : Theme.Text, br);
        }

        void Stat(Graphics g, int col, float y, float colW, string label, string value, Color valueColor, string sub, Color subColor)
        {
            float x = Theme.Pad + col * colW;
            Txt(g, label, _fBody, Theme.Muted, x, y);
            Txt(g, value, _fValue, valueColor, x - 3, y + 15);
            Txt(g, sub, _fBody, subColor, x, y + 51);
        }

        // ---- rodape
        void DrawFooter(Graphics g, float y)
        {
            using (var p = new Pen(Theme.Line)) g.DrawLine(p, Theme.Pad * S, (y - 18) * S, (W - Theme.Pad) * S, (y - 18) * S);
            Toggle(g, "autostart", Theme.Pad, y, _autostartOn, "Iniciar com o Windows");
            float x2 = 236;
            Toggle(g, "autoclean", x2, y, _cfg.AutoClean, "Limpar a RAM acima de");
            string pct = _cfg.AutoCleanPct + "%";
            var ps = g.MeasureString(pct, _fBodyStrong);
            float lx = (x2 + 44) * S + g.MeasureString("Limpar a RAM acima de ", _fBody).Width;
            var pr = new RectangleF(lx, (y + 1) * S, ps.Width + 26 * S, 24 * S);
            _hit["autocleanpct"] = pr;
            Fill(g, pr, 12, _hover == "autocleanpct" ? Theme.PanelHi : Theme.Panel);
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(pct, _fBodyStrong, b, pr.X + 7 * S, pr.Y + (pr.Height - ps.Height) / 2);
            float ax = pr.Right - 11 * S, ay = pr.Y + pr.Height / 2;
            using (var p = new Pen(Theme.Muted, 1.3f * S)) { g.DrawLine(p, ax - 3 * S, ay - 1.5f * S, ax, ay + 1.5f * S); g.DrawLine(p, ax, ay + 1.5f * S, ax + 3 * S, ay - 1.5f * S); }
        }

        void Toggle(Graphics g, string id, float x, float y, bool on, string label)
        {
            var sw = R(x, y + 4, 34, 18);
            var lsz = g.MeasureString(label, _fBody);
            _hit[id] = new RectangleF((x - 4) * S, (y - 3) * S, 48 * S + lsz.Width, 30 * S);
            Fill(g, sw, 9, on ? Theme.Text : Theme.Panel);
            float knob = 12 * S, kx = on ? sw.Right - knob - 3 * S : sw.X + 3 * S;
            using (var b = new SolidBrush(on ? Theme.Bg : Theme.Muted)) g.FillEllipse(b, kx, sw.Y + 3 * S, knob, knob);
            Txt(g, label, _fBody, _hover == id || on ? Theme.Text : Theme.Muted, x + 44, y + 5);
        }

        void DrawStatus(Graphics g)
        {
            if (_status == null) return;
            var sz = g.MeasureString(_status, _fBody);
            var pr = new RectangleF((W - 138) * S - sz.Width - 26 * S, 12 * S, sz.Width + 26 * S, 24 * S);
            Fill(g, pr, 12, Theme.Panel);
            using (var b = new SolidBrush(Theme.Good)) g.FillEllipse(b, pr.X + 10 * S, pr.Y + pr.Height / 2 - 3 * S, 6 * S, 6 * S);
            using (var b = new SolidBrush(Theme.Text)) g.DrawString(_status, _fBody, b, pr.X + 20 * S, pr.Y + (pr.Height - sz.Height) / 2);
        }

        void DrawTooltip(Graphics g)
        {
            string tip;
            if (_hover == null || !Tips.TryGetValue(_hover, out tip)) return;
            if ((DateTime.Now - _hoverSince).TotalMilliseconds < Theme.TooltipDelayMs) return;
            var sz = g.MeasureString(tip, _fBody, (int)(250 * S));
            float w = sz.Width + 20 * S, h = sz.Height + 14 * S;
            float x = Math.Min(_mouse.X + 12 * S, ClientSize.Width - w - 8 * S);
            float y = _mouse.Y + 22 * S; if (y + h > ClientSize.Height - 4 * S) y = _mouse.Y - h - 8 * S;
            var rr = new RectangleF(x, y, w, h);
            using (var path = Theme.Round(rr, 6 * S)) using (var b = new SolidBrush(Theme.Text)) g.FillPath(b, path);
            using (var b = new SolidBrush(Theme.Bg)) g.DrawString(tip, _fBody, b, new RectangleF(x + 10 * S, y + 7 * S, sz.Width + 2, sz.Height + 2));
        }

        // ---------- icones: criados uma vez por modo e reaproveitados (antes vazava um icone a cada troca)
        static readonly Dictionary<PerfMode, Icon> _icons = new Dictionary<PerfMode, Icon>();
        static Icon ModeIcon(PerfMode m)
        {
            Icon ic;
            if (!_icons.TryGetValue(m, out ic)) { ic = MakeIcon(Theme.ForMode(m)); _icons[m] = ic; }
            return ic;
        }

        public static Icon MakeIcon(Color c)
        {
            using (var bmp = new Bitmap(32, 32))
            {
                using (var g = Graphics.FromImage(bmp))
                {
                    g.SmoothingMode = SmoothingMode.AntiAlias;
                    g.Clear(Color.Transparent);
                    using (var b = new SolidBrush(Theme.Bg)) g.FillEllipse(b, 1, 1, 30, 30);
                    using (var p = new Pen(c, 4f) { StartCap = LineCap.Round, EndCap = LineCap.Round }) g.DrawArc(p, 6, 7, 20, 20, 185, 170);
                    using (var p = new Pen(Theme.Text, 2.6f) { EndCap = LineCap.Round, StartCap = LineCap.Round }) g.DrawLine(p, 16, 18, 22, 12);
                }
                return Icon.FromHandle(bmp.GetHicon());
            }
        }
    }
}
