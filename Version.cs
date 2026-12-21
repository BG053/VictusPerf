// Versao do app. O GitHub Actions reescreve os numeros a partir da tag (ex.: v1.2.0).
using System.Reflection;

[assembly: AssemblyTitle("VictusPerf")]
[assembly: AssemblyProduct("VictusPerf")]
[assembly: AssemblyDescription("Controle de desempenho leve para HP Victus")]
[assembly: AssemblyCompany("BG053")]
[assembly: AssemblyCopyright("© 2026 BG053")]
[assembly: AssemblyVersion("1.1.0.0")]
[assembly: AssemblyFileVersion("1.1.0.0")]

namespace VictusPerf
{
    static class AppInfo
    {
        public const string Version = "1.1.0";
        public const string Repo = "BG053/VictusPerf";
    }
}
