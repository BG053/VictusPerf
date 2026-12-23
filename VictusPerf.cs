// VictusPerf - painel leve de controle de desempenho para HP Victus 15-fa1xxx (placa 8BC8).
// Usa a mesma interface de BIOS (WMI root\wmi hpqBIntM) que o OMEN Gaming Hub usa.
// Compilar com build.cmd (csc do .NET Framework 4.x, C# 5).
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Drawing;
using System.Drawing.Drawing2D;
using System.IO;
using System.Management;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows.Forms;

namespace VictusPerf
{
    public enum PerfMode { Eco = 0, Balanced = 1, Performance = 2 }

    // ---------------------------------------------------------------- BIOS
    public static class HpBios
    {
        const uint CMD = 0x20008;
        public const int T_SET_FAN_MODE = 0x1A;  // [0xFF, modo, biosFanCtl, 0]
        public const int T_GET_GPU      = 0x21;  // -> [cTGP, PPAB, DState, gps]
        public const int T_SET_GPU      = 0x22;
        public const int T_GET_MAX_FAN  = 0x26;
        public const int T_SET_MAX_FAN  = 0x27;
        public const int T_GET_SYSTEM   = 0x28;
        public const int T_GET_FAN_LVL  = 0x2D;  // -> [cpu*100rpm, gpu*100rpm]

        static ManagementObject _intM;
        static readonly object _lock = new object();

        public static byte[] Call(int type, byte[] input, int outSize, out int rc)
        {
            lock (_lock)
            {
                if (_intM == null)
                {
                    var s = new ManagementObjectSearcher("root\\wmi", "SELECT * FROM hpqBIntM");
                    foreach (ManagementObject o in s.Get()) { _intM = o; break; }
                    if (_intM == null) throw new InvalidOperationException("Interface de BIOS da HP (hpqBIntM) não encontrada.");
                }
                var inCls = new ManagementClass("root\\wmi", "hpqBDataIn", null);
                var inData = inCls.CreateInstance();
                inData["Sign"] = new byte[] { 0x53, 0x45, 0x43, 0x55 }; // "SECU"
                inData["Command"] = CMD;
                inData["CommandType"] = (uint)type;
                inData["Size"] = (uint)input.Length;
                inData["hpqBData"] = input;

                string method = outSize == 0 ? "hpqBIOSInt0" : outSize == 4 ? "hpqBIOSInt4" : "hpqBIOSInt128";
                var p = _intM.GetMethodParameters(method);
                p["InData"] = inData;
                var res = _intM.InvokeMethod(method, p, null);
                var outData = (ManagementBaseObject)res["OutData"];
                rc = Convert.ToInt32(outData["rwReturnCode"]);
                if (outSize == 0) return new byte[0];
                return (byte[])outData["Data"];
            }
        }

        public static bool Set(int type, byte[] input)
        {
            int rc; Call(type, input, 0, out rc); return rc == 0;
        }

        public static byte[] Get(int type, int outSize)
        {
            int rc; var d = Call(type, new byte[] { 0, 0, 0, 0 }, outSize, out rc);
            return rc == 0 ? d : null;
        }

        public static int ThermalPolicyVersion()
        {
            var d = Get(T_GET_SYSTEM, 128);
            return (d != null && d.Length > 3) ? d[3] : 0;
        }

        public static bool SetFanMode(PerfMode m)
        {
            // Politica termica V0: 0x00 "padrao", 0x01 "desempenho". V1: 0x30 / 0x31.
            // Neste Victus o 0x01 medido deixa a CPU MAIS LENTA que o 0x00, entao a pedido do usuario
            // os dois foram trocados: Desempenho usa 0x00 e Equilibrado usa 0x01. Eco continua 0x00.
            bool v1 = ThermalPolicyVersion() == 1;
            byte code;
            if (m == PerfMode.Balanced) code = (byte)(v1 ? 0x31 : 0x01);
            else code = (byte)(v1 ? 0x30 : 0x00);
            return Set(T_SET_FAN_MODE, new byte[] { 0xFF, code, 0x01, 0x00 });
        }

        public static bool SetGpuPower(bool customTgp, bool ppab)
        {
            return Set(T_SET_GPU, new byte[] { (byte)(customTgp ? 1 : 0), (byte)(ppab ? 1 : 0), 0x01, 0x57 });
        }

        public static bool SetMaxFan(bool on) { return Set(T_SET_MAX_FAN, new byte[] { (byte)(on ? 1 : 0) }); }

        public static bool GetMaxFan()
        {
            var d = Get(T_GET_MAX_FAN, 4); return d != null && d[0] == 1;
        }

        public static int[] GetFanRpm()
        {
            var d = Get(T_GET_FAN_LVL, 128);
            if (d == null) return new[] { -1, -1 };
            return new[] { d[0] * 100, d[1] * 100 };
        }
    }

    // ------------------------------------------------- Modo de energia do Windows
    public static class WinPowerMode
    {
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveOverlayScheme(ref Guid g);
        static readonly Guid BestEfficiency = new Guid("961cc777-2547-4f9d-8174-7d86181b8a7a");
        static readonly Guid Balanced = Guid.Empty;
        static readonly Guid BestPerformance = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");

        public static void Apply(PerfMode m)
        {
            try
            {
                // Medido neste Victus: o overlay "Melhor desempenho" DERRUBA o clock (pico 3,5 vs 4,47 GHz;
                // carga 2,3 vs 3,1 GHz), porque joga o trabalho nos nucleos E. Em Desempenho quem acelera e
                // a BIOS; o Windows fica em Equilibrado.
                Guid g = m == PerfMode.Eco ? BestEfficiency : Balanced;
                PowerSetActiveOverlayScheme(ref g);
            }
            catch { }
        }
    }

    // ------------------------------------- Processador por modo (plano de energia ativo, na tomada)
    // Na BIOS deste Victus os modos quase nao mudam o processador; quem faz a diferenca e o plano do Windows.
    //   Desempenho : turbo agressivo, EPP 0, sem teto de frequencia
    //   Equilibrado: EPP 50, teto de 3,4 GHz (medido: teto segura o clock; sem teto o pico passa de 4,4 GHz)
    //   Eco        : sem turbo, EPP 80
    //   Maximo     : alem do modo, estado minimo 100% (clock sempre alto)
    // So os valores "na tomada" mudam; os "na bateria" ficam como estavam. Os originais ficam salvos
    // (cpusaved) e voltam na desinstalacao (--cleanup).
    public static class CpuPlan
    {
        [DllImport("powrprof.dll")] static extern uint PowerGetActiveScheme(IntPtr root, out IntPtr scheme);
        [DllImport("powrprof.dll")] static extern uint PowerSetActiveScheme(IntPtr root, ref Guid scheme);
        [DllImport("powrprof.dll")] static extern uint PowerReadACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint v);
        [DllImport("powrprof.dll")] static extern uint PowerReadDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, out uint v);
        [DllImport("powrprof.dll")] static extern uint PowerWriteACValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint v);
        [DllImport("powrprof.dll")] static extern uint PowerWriteDCValueIndex(IntPtr root, ref Guid scheme, ref Guid sub, ref Guid setting, uint v);
        [DllImport("kernel32.dll")] static extern IntPtr LocalFree(IntPtr p);

        static Guid SUB = new Guid("54533251-82be-4824-96c1-47b60b740d00");
        // ordem: minimo, maximo, EPP, modo de turbo, frequencia maxima, frequencia maxima (nucleos P)
        static readonly Guid[] SETTINGS = {
            new Guid("893dee8e-2bef-41e0-89c6-b55d0929964c"),
            new Guid("bc5038f7-23e0-4960-96da-33abaf5935ec"),
            new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6863"),
            new Guid("be337238-0d82-4146-a960-4f3749d470c7"),
            new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e100"),
            new Guid("75b0ae3f-bce0-45a7-8c89-c9611c25e101"),
            // v1.3.2: as opcoes abaixo travavam o notebook na bateria (nucleos de desempenho em 40%, nucleos dormindo,
            // resfriamento passivo). Agora seguem o modo do app, igual na tomada e na bateria.
            new Guid("bc5038f7-23e0-4960-96da-33abaf5935ed"),   // estado maximo, nucleos de desempenho (classe 1)
            new Guid("893dee8e-2bef-41e0-89c6-b55d0929964d"),   // estado minimo, nucleos de desempenho
            new Guid("36687f9e-e3a5-4dbf-b1dc-15eb381c6864"),   // EPP, nucleos de desempenho
            new Guid("0cc5b647-c1df-4637-891a-dec35c318583"),   // minimo de nucleos acordados (%)
            new Guid("0cc5b647-c1df-4637-891a-dec35c318584"),   // minimo de nucleos acordados, classe 1
            new Guid("94d3a615-a899-4ac5-ae2b-e4d8f634367f"),   // resfriamento: 1 ativo (ventoinha), 0 passivo (baixa o clock)
            new Guid("45bcc044-d885-43e2-8605-ee0ec6e96b59") }; // politica de aceleracao (%)

        public const uint BalancedCapMHz = 3400;

        static uint[] Values(Settings cfg)
        {
            uint min = cfg.MaxFan ? 100u : 5u;
            //                                               min  max EPP turbo  teto           teto1          max1 min1 EPP1 nucleos nuc1 resfr acel
            if (cfg.Mode == PerfMode.Performance) return new uint[] { min, 100,  0, 2, 0,              0,              100, min,  0, 100, 100, 1, 100 };
            if (cfg.Mode == PerfMode.Balanced)    return new uint[] { min, 100, 50, 2, BalancedCapMHz, BalancedCapMHz, 100, min, 50, 100, 100, 1,  60 };
            return new uint[] { min, 100, 80, 0, 0, 0, 100, min, 80, 10, 10, 0, 0 };   // Eco: sem turbo, silencioso
        }

        static Guid Active()
        {
            IntPtr p; PowerGetActiveScheme(IntPtr.Zero, out p);
            var g = (Guid)Marshal.PtrToStructure(p, typeof(Guid)); LocalFree(p); return g;
        }

        // "esquema;ac0,dc0;ac1,dc1;..." com os valores atuais (de onde 'from' ainda nao cobre)
        static string Snapshot(Guid sch, int from, string prefix)
        {
            var sb = new StringBuilder(prefix ?? sch.ToString());
            for (int i = from; i < SETTINGS.Length; i++)
            {
                var st = SETTINGS[i]; uint ac, dc;
                PowerReadACValueIndex(IntPtr.Zero, ref sch, ref SUB, ref st, out ac);
                PowerReadDCValueIndex(IntPtr.Zero, ref sch, ref SUB, ref st, out dc);
                sb.Append(';').Append(ac).Append(',').Append(dc);
            }
            return sb.ToString();
        }

        public static void Apply(Settings cfg)
        {
            var sch = Active();
            // guarda os originais uma vez (e completa backups antigos, que tinham so 4 itens)
            if (string.IsNullOrEmpty(cfg.CpuSaved) || !cfg.CpuSaved.StartsWith(sch.ToString(), StringComparison.OrdinalIgnoreCase))
            { cfg.CpuSaved = Snapshot(sch, 0, null); cfg.Save(); }
            else
            {
                int have = cfg.CpuSaved.Split(';').Length - 1;
                if (have < SETTINGS.Length) { cfg.CpuSaved = Snapshot(sch, have, cfg.CpuSaved); cfg.Save(); }
            }
            var v = Values(cfg);
            for (int i = 0; i < SETTINGS.Length; i++)
            {
                var st = SETTINGS[i];
                // o modo do app manda na tomada e na bateria (antes a bateria ficava com o plano original, que podia travar em 40%)
                PowerWriteACValueIndex(IntPtr.Zero, ref sch, ref SUB, ref st, v[i]);
                PowerWriteDCValueIndex(IntPtr.Zero, ref sch, ref SUB, ref st, v[i]);
            }
            PowerSetActiveScheme(IntPtr.Zero, ref sch);
        }

        public static void Restore(Settings cfg)
        {
            if (string.IsNullOrEmpty(cfg.CpuSaved)) return;
            try
            {
                var parts = cfg.CpuSaved.Split(';');
                var sch = new Guid(parts[0]);
                for (int i = 0; i < SETTINGS.Length && i + 1 < parts.Length; i++)
                {
                    var val = parts[i + 1].Split(','); var st = SETTINGS[i];
                    PowerWriteACValueIndex(IntPtr.Zero, ref sch, ref SUB, ref st, uint.Parse(val[0]));
                    PowerWriteDCValueIndex(IntPtr.Zero, ref sch, ref SUB, ref st, uint.Parse(val[1]));
                }
                if (sch == Active()) PowerSetActiveScheme(IntPtr.Zero, ref sch);
            }
            catch { }
            cfg.CpuSaved = null; cfg.Save();
        }
    }
    // ------------------------------------------------------------- Sensores
    public static class Nvml
    {
        [StructLayout(LayoutKind.Sequential)] struct Util { public uint gpu; public uint mem; }
        [DllImport("nvml.dll", EntryPoint = "nvmlInit_v2")] static extern int Init();
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")] static extern int Handle(uint i, out IntPtr h);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetTemperature")] static extern int Temp(IntPtr h, int sensor, out uint t);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetUtilizationRates")] static extern int Utilz(IntPtr h, out Util u);
        [DllImport("nvml.dll", EntryPoint = "nvmlDeviceGetPowerUsage")] static extern int Power(IntPtr h, out uint mw);

        static IntPtr _h; static bool _ok, _tried;

        static bool Ensure()
        {
            if (_tried) return _ok;
            _tried = true;
            try { _ok = Init() == 0 && Handle(0, out _h) == 0; } catch { _ok = false; }
            return _ok;
        }

        // temp C, uso %, potencia W  (-1 se indisponivel)
        public static double[] Read()
        {
            var r = new double[] { -1, -1, -1 };
            if (!Ensure()) return r;
            uint t, mw; Util u;
            if (Temp(_h, 0, out t) == 0) r[0] = t;
            if (Utilz(_h, out u) == 0) r[1] = u.gpu;
            if (Power(_h, out mw) == 0) r[2] = mw / 1000.0;
            return r;
        }
    }

    public static class CpuSensors
    {
        static PerformanceCounter _util, _perf, _base, _temp;
        static readonly List<PerformanceCounter> _cores = new List<PerformanceCounter>();
        static bool _init;
        static readonly object _lk = new object();

        // Solta os 16 contadores (memoria e handles) enquanto o painel esta escondido
        public static void Release()
        {
            lock (_lk)
            {
                foreach (var c in new[] { _util, _perf, _base, _temp }) if (c != null) c.Dispose();
                foreach (var c in _cores) c.Dispose();
                _cores.Clear(); _util = _perf = _base = _temp = null; _init = false;
            }
        }

        static void Init()
        {
            if (_init) return;
            _init = true;
            try { _util = new PerformanceCounter("Processor Information", "% Processor Utility", "_Total"); _util.NextValue(); } catch { }
            try { _perf = new PerformanceCounter("Processor Information", "% Processor Performance", "_Total"); _perf.NextValue(); } catch { }
            try { _base = new PerformanceCounter("Processor Information", "Processor Frequency", "_Total"); } catch { }
            try
            {
                // um contador por nucleo logico ("0,0", "0,1"...) para achar o pico
                foreach (var n in new PerformanceCounterCategory("Processor Information").GetInstanceNames())
                {
                    if (n.IndexOf('_') >= 0) continue;
                    var c = new PerformanceCounter("Processor Information", "% Processor Performance", n);
                    c.NextValue(); _cores.Add(c);
                }
            }
            catch { }
            try
            {
                var names = new PerformanceCounterCategory("Thermal Zone Information").GetInstanceNames();
                if (names.Length > 0) _temp = new PerformanceCounter("Thermal Zone Information", "High Precision Temperature", names[0]);
            }
            catch { }
        }

        public static double Usage()
        {
            lock (_lk) { Init();
            try { return _util == null ? -1 : Math.Min(100, _util.NextValue()); } catch { return -1; } }
        }

        // Frequencia real em GHz: [media de todos os nucleos (como o Gerenciador de Tarefas), pico do nucleo mais rapido]
        public static double[] FrequencyGhz()
        {
            lock (_lk) { Init();
            var r = new double[] { -1, -1 };
            try
            {
                if (_perf == null || _base == null) return r;
                double b = _base.NextValue();
                if (b <= 0) return r;
                r[0] = b * _perf.NextValue() / 100.0 / 1000.0;
                double max = -1;
                foreach (var c in _cores) { double v = b * c.NextValue() / 100.0 / 1000.0; if (v > max) max = v; }
                r[1] = max;
            }
            catch { }
            return r; }
        }

        // Zona termica ACPI (_TZ.TZ01), em decimos de Kelvin
        public static double Temp()
        {
            lock (_lk) { Init();
            try { return _temp == null ? -1 : _temp.NextValue() / 10.0 - 273.15; } catch { return -1; } }
        }
    }

    // ------------------------------------------------------------- Memoria RAM
    public static class RamCleaner
    {
        [StructLayout(LayoutKind.Sequential)]
        class MEMORYSTATUSEX
        {
            public uint dwLength = (uint)Marshal.SizeOf(typeof(MEMORYSTATUSEX));
            public uint dwMemoryLoad; public ulong ullTotalPhys, ullAvailPhys, ullTotalPageFile, ullAvailPageFile, ullTotalVirtual, ullAvailVirtual, ullAvailExtendedVirtual;
        }
        [DllImport("kernel32.dll")] static extern bool GlobalMemoryStatusEx([In, Out] MEMORYSTATUSEX m);
        [DllImport("ntdll.dll")] static extern int NtSetSystemInformation(int cls, ref int info, int len);
        [DllImport("kernel32.dll")] static extern bool SetSystemFileCacheSize(IntPtr min, IntPtr max, int flags);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool OpenProcessToken(IntPtr h, uint access, out IntPtr tok);
        [DllImport("advapi32.dll", SetLastError = true, CharSet = CharSet.Unicode)] static extern bool LookupPrivilegeValue(string sys, string name, out long luid);
        [DllImport("advapi32.dll", SetLastError = true)] static extern bool AdjustTokenPrivileges(IntPtr tok, bool disableAll, ref TOKEN_PRIV np, int len, IntPtr prev, IntPtr retLen);
        [DllImport("kernel32.dll")] static extern IntPtr GetCurrentProcess();
        [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
        [StructLayout(LayoutKind.Sequential, Pack = 4)] struct TOKEN_PRIV { public int Count; public long Luid; public int Attr; }

        const int SystemMemoryListInformation = 80;
        const int MemoryEmptyWorkingSets = 2, MemoryFlushModifiedList = 3, MemoryPurgeLowPriorityStandbyList = 5;

        // usado GB, total GB, % de uso
        public static double[] Status()
        {
            var m = new MEMORYSTATUSEX();
            if (!GlobalMemoryStatusEx(m)) return new double[] { -1, -1, -1 };
            double tot = m.ullTotalPhys / 1073741824.0, used = (m.ullTotalPhys - m.ullAvailPhys) / 1073741824.0;
            return new[] { used, tot, m.dwMemoryLoad };
        }

        static void EnablePrivilege(string name)
        {
            IntPtr tok;
            if (!OpenProcessToken(GetCurrentProcess(), 0x28, out tok)) return; // ADJUST_PRIVILEGES | QUERY
            try
            {
                long luid;
                if (!LookupPrivilegeValue(null, name, out luid)) return;
                var tp = new TOKEN_PRIV { Count = 1, Luid = luid, Attr = 2 }; // SE_PRIVILEGE_ENABLED
                AdjustTokenPrivileges(tok, false, ref tp, 0, IntPtr.Zero, IntPtr.Zero);
            }
            finally { CloseHandle(tok); }
        }

        static bool MemCmd(int cmd) { return NtSetSystemInformation(SystemMemoryListInformation, ref cmd, 4) == 0; }

        // Mesmo metodo do Mem Reduct (padrao): memoria em uso dos processos, cache de arquivos do sistema,
        // paginas modificadas e cache em espera de baixa prioridade. Retorna MB liberados.
        public static double Clean()
        {
            EnablePrivilege("SeProfileSingleProcessPrivilege");
            EnablePrivilege("SeIncreaseQuotaPrivilege");
            var before = new MEMORYSTATUSEX(); GlobalMemoryStatusEx(before);
            MemCmd(MemoryEmptyWorkingSets);
            try { SetSystemFileCacheSize(new IntPtr(-1), new IntPtr(-1), 0); } catch { }
            MemCmd(MemoryFlushModifiedList);
            MemCmd(MemoryPurgeLowPriorityStandbyList);
            var after = new MEMORYSTATUSEX(); GlobalMemoryStatusEx(after);
            return ((double)after.ullAvailPhys - before.ullAvailPhys) / 1048576.0;
        }
    }
    // ------------------------------------------------------------ Configuracao
    public class Settings
    {
        public PerfMode Mode = PerfMode.Balanced;
        public bool MaxFan = false;
        public bool AutoClean = false;    // limpar a RAM sozinho quando passar de AutoCleanPct
        public int AutoCleanPct = 90;
        public string CpuSaved;           // valores originais do plano de energia (restaurados na desinstalacao)
        public bool AutoPower = false;    // bateria -> Eco; tomada -> volta ao modo escolhido
        public bool Hotkeys = true;       // Ctrl+Alt+P (proximo modo) e Ctrl+Alt+M (Maximo)
        public string Games = "";         // executaveis de jogos, separados por ';' (ex.: cs2.exe)
        public string RuleSaved;          // "Modo,0|1": escolha do usuario guardada enquanto uma regra automatica manda

        static string Dir { get { return Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "VictusPerf"); } }
        static string FilePath { get { return Path.Combine(Dir, "settings.ini"); } }

        public static Settings Load()
        {
            var s = new Settings();
            try
            {
                if (!File.Exists(FilePath)) return s;
                foreach (var line in File.ReadAllLines(FilePath))
                {
                    var kv = line.Split(new[] { '=' }, 2);
                    if (kv.Length != 2) continue;
                    if (kv[0] == "mode") { PerfMode m; if (Enum.TryParse(kv[1], out m)) s.Mode = m; }
                    if (kv[0] == "maxfan") s.MaxFan = kv[1] == "1";
                    if (kv[0] == "autoclean") s.AutoClean = kv[1] == "1";
                    if (kv[0] == "cpusaved") s.CpuSaved = kv[1];
                    if (kv[0] == "autopower") s.AutoPower = kv[1] == "1";
                    if (kv[0] == "hotkeys") s.Hotkeys = kv[1] == "1";
                    if (kv[0] == "games") s.Games = kv[1];
                    if (kv[0] == "rulesaved") s.RuleSaved = kv[1];
                    int pct; if (kv[0] == "autocleanpct" && int.TryParse(kv[1], out pct) && pct >= 50 && pct <= 98) s.AutoCleanPct = pct;
                }
            }
            catch { }
            return s;
        }

        public void Save()
        {
            try
            {
                Directory.CreateDirectory(Dir);
                File.WriteAllText(FilePath, "mode=" + Mode + "\r\nmaxfan=" + (MaxFan ? "1" : "0") + "\r\nautoclean=" + (AutoClean ? "1" : "0") + "\r\nautocleanpct=" + AutoCleanPct + "\r\n"
                    + "autopower=" + (AutoPower ? "1" : "0") + "\r\nhotkeys=" + (Hotkeys ? "1" : "0") + "\r\ngames=" + (Games ?? "") + "\r\n"
                    + (string.IsNullOrEmpty(RuleSaved) ? "" : "rulesaved=" + RuleSaved + "\r\n")
                    + (string.IsNullOrEmpty(CpuSaved) ? "" : "cpusaved=" + CpuSaved + "\r\n"));
            }
            catch { }
        }
    }

    public static class Autostart
    {
        const string Task = "VictusPerf";

        static int Run(string args)
        {
            var psi = new ProcessStartInfo("schtasks.exe", args) { CreateNoWindow = true, UseShellExecute = false, RedirectStandardOutput = true, RedirectStandardError = true };
            using (var p = Process.Start(psi)) { p.WaitForExit(); return p.ExitCode; }
        }

        public static bool IsEnabled() { return Run("/Query /TN " + Task) == 0; }

        public const string OpenTask = "VictusPerf-Abrir";

        public static bool Enable() { return Create(Task, true, "--tray", "IgnoreNew"); }

        // Tarefa sob demanda com privilegio elevado: o atalho roda "schtasks /run" e o app abre sem o aviso do UAC
        public static bool EnableOpenTask() { return Create(OpenTask, false, "", "Parallel"); }

        public static void RemoveAll() { Run("/Delete /F /TN " + Task); Run("/Delete /F /TN " + OpenTask); }

        static bool Create(string name, bool atLogon, string args, string multi)
        {
            // XML para poder liberar bateria e tirar o limite de 72h (o padrao do schtasks mataria o app da bandeja)
            string exe = System.Security.SecurityElement.Escape(Application.ExecutablePath);
            string user = System.Security.SecurityElement.Escape(System.Security.Principal.WindowsIdentity.GetCurrent().Name);
            string trig = atLogon ? "<Triggers><LogonTrigger><Enabled>true</Enabled><UserId>" + user + "</UserId><Delay>PT15S</Delay></LogonTrigger></Triggers>\r\n" : "<Triggers />\r\n";
            string xml =
                "<?xml version=\"1.0\" encoding=\"UTF-16\"?>\r\n" +
                "<Task version=\"1.2\" xmlns=\"http://schemas.microsoft.com/windows/2004/02/mit/task\">\r\n" +
                trig +
                "<Principals><Principal id=\"Author\"><UserId>" + user + "</UserId><LogonType>InteractiveToken</LogonType><RunLevel>HighestAvailable</RunLevel></Principal></Principals>\r\n" +
                "<Settings><MultipleInstancesPolicy>" + multi + "</MultipleInstancesPolicy><DisallowStartIfOnBatteries>false</DisallowStartIfOnBatteries>" +
                "<StopIfGoingOnBatteries>false</StopIfGoingOnBatteries><ExecutionTimeLimit>PT0S</ExecutionTimeLimit><Priority>5</Priority></Settings>\r\n" +
                "<Actions Context=\"Author\"><Exec><Command>" + exe + "</Command><Arguments>" + args + "</Arguments></Exec></Actions>\r\n" +
                "</Task>\r\n";
            string tmp = Path.Combine(Path.GetTempPath(), "VictusPerf-task.xml");
            File.WriteAllText(tmp, xml, Encoding.Unicode);
            try { return Run("/Create /F /TN " + name + " /XML \"" + tmp + "\"") == 0; }
            finally { try { File.Delete(tmp); } catch { } }
        }

        public static bool Disable() { return Run("/Delete /F /TN " + Task) == 0; }
    }

    static class Program
    {
        [DllImport("user32.dll")] static extern bool SetProcessDPIAware();
        [DllImport("user32.dll")] static extern bool PostMessage(IntPtr h, int msg, IntPtr w, IntPtr l);
        static readonly IntPtr HWND_BROADCAST = new IntPtr(0xFFFF);

        [STAThread]
        static int Main(string[] args)
        {
            var argl = new List<string>(args);
            var cfg = Settings.Load();

            // Usados pelo instalador
            if (argl.Contains("--install")) return Autostart.EnableOpenTask() ? 0 : 1;
            if (argl.Contains("--cleanup"))
            {
                // desinstalacao: devolve o plano de energia original, solta as ventoinhas e tira as tarefas
                try { if (!string.IsNullOrEmpty(cfg.CpuSaved)) CpuPlan.Restore(cfg); } catch { }
                try { HpBios.SetMaxFan(false); } catch { }
                Autostart.RemoveAll();
                return 0;
            }

            // Linha de comando: VictusPerf.exe --apply eco|balanced|performance [--maxfan on|off]
            int si = argl.IndexOf("--autostart");
            if (si >= 0 && si + 1 < argl.Count)
                return (argl[si + 1].ToLowerInvariant() == "on" ? Autostart.Enable() : Autostart.Disable()) ? 0 : 1;

            int ai = argl.IndexOf("--apply");
            if (ai >= 0)
            {
                if (ai + 1 < argl.Count)
                {
                    string v = argl[ai + 1].ToLowerInvariant();
                    if (v == "eco") cfg.Mode = PerfMode.Eco;
                    else if (v == "performance" || v == "desempenho") cfg.Mode = PerfMode.Performance;
                    else cfg.Mode = PerfMode.Balanced;
                }
                int fi = argl.IndexOf("--maxfan");
                if (fi >= 0 && fi + 1 < argl.Count) cfg.MaxFan = argl[fi + 1].ToLowerInvariant() == "on";
                cfg.Save();
                var err = MainForm.ApplyAll(cfg);
                Console.WriteLine(err ?? ("OK: " + MainForm.ModeName(cfg.Mode) + ", maxfan=" + cfg.MaxFan));
                return err == null ? 0 : 1;
            }

            bool created;
            using (var mtx = new System.Threading.Mutex(true, "VictusPerf.SingleInstance", out created))
            {
                if (!created)
                {
                    // ja esta rodando (provavelmente na bandeja): so mostra a janela existente
                    PostMessage(HWND_BROADCAST, MainForm.WM_SHOWME, IntPtr.Zero, IntPtr.Zero);
                    return 0;
                }
                try { SetProcessDPIAware(); } catch { }
                Application.EnableVisualStyles();
                Application.SetCompatibleTextRenderingDefault(false);

                bool tray = argl.Contains("--tray");
                var form = new MainForm(cfg, tray);
                // reaplica o ultimo modo (depois que a janela ja existe, para abrir rapido)
                System.Threading.Tasks.Task.Run(() => MainForm.ApplyAll(cfg));
                // a BIOS pode voltar ao padrao apos suspensao: reaplica
                Microsoft.Win32.SystemEvents.PowerModeChanged += (s, e) =>
                {
                    if (e.Mode == Microsoft.Win32.PowerModes.Resume)
                        System.Threading.Tasks.Task.Run(() => MainForm.ApplyAll(cfg));
                };
                Application.Run(form);
            }
            return 0;
        }
    }
}
