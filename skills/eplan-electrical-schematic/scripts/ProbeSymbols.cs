using System;
using System.IO;
using System.Linq;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.MasterData;

/// <summary>
/// 阶段 2 必备探针：先探库再画图，严禁盲猜符号名、变体号和连接点偏移坐标。
/// 用法：
///   build.ps1 -Module ProbeSymbols -JobArgs "C:\Work\_probe.elk" [可选:符号名逗号列表，如 "FA4,FA3,FT3,M3_1,G22,K,S,O,X2"]
/// </summary>
class Job
{
    static string FindDefaultTemplate()
    {
        var bases = new System.Collections.Generic.List<string>();
        string envData = Environment.GetEnvironmentVariable("EPLAN_PUBLIC_DATA");
        if (!string.IsNullOrEmpty(envData))
        {
            bases.Add(Path.Combine(envData, "模板"));
            bases.Add(Path.Combine(envData, "Templates"));
        }
        foreach (var drv in new[] { "C:", "D:", "E:", "F:" })
        {
            bases.Add(drv + @"\Users\Public\EPLAN\Data\模板");
            bases.Add(drv + @"\Users\Public\EPLAN\Data\Templates");
        }
        foreach (var b in bases)
        {
            if (!Directory.Exists(b)) continue;
            var hit = Directory.GetFiles(b, "IEC_bas001.zw9", SearchOption.AllDirectories).FirstOrDefault();
            if (!string.IsNullOrEmpty(hit)) return hit;
            var any = Directory.GetFiles(b, "*.zw9", SearchOption.AllDirectories).FirstOrDefault();
            if (!string.IsNullOrEmpty(any)) return any;
            var ept = Directory.GetFiles(b, "IEC_tpl003.ept", SearchOption.AllDirectories).FirstOrDefault();
            if (!string.IsNullOrEmpty(ept)) return ept;
            var anyEpt = Directory.GetFiles(b, "*.ept", SearchOption.AllDirectories).FirstOrDefault();
            if (!string.IsNullOrEmpty(anyEpt)) return anyEpt;
        }
        throw new FileNotFoundException("未在公共 EPLAN 数据目录找到 .zw9/.ept 模板，请在 args[2] 显式传入模板路径。");
    }

    static string GetDesc(Symbol s)
    {
        try
        {
            string zh = ((MultiLangString)s.Properties.SYMB_DESC).GetString(ISOCode.Language.L_zh_CN);
            if (!string.IsNullOrEmpty(zh)) return zh;
        }
        catch { }
        try
        {
            return ((MultiLangString)s.Properties.SYMB_DESC).GetString(ISOCode.Language.L_en_US) ?? "";
        }
        catch { return ""; }
    }

    static void DumpSymbol(Symbol s, int maxVariants = 4)
    {
        Console.WriteLine("  " + s.Name + " | " + GetDesc(s) + " | variants=" + s.Variants.Length);
        int lim = Math.Min(maxVariants, s.Variants.Length);
        for (int vi = 0; vi < lim; vi++)
        {
            var v = new SymbolVariant(s, vi);
            string pts = string.Join("; ", v.ConnectionPoints.Select(
                t => string.Format("p{0}@({1:0.##},{2:0.##},{3})", t.Index, t.Location.X, t.Location.Y, t.Direction)));
            Console.WriteLine("    v" + vi + ": " + pts);
        }
    }

    static void DumpByPred(SymbolLibrary lib, Func<Symbol, string, bool> pred, string title, int limit = 30)
    {
        Console.WriteLine("=== " + title + " (" + lib.Name + ") ===");
        int count = 0;
        foreach (var s in lib.Symbols)
        {
            string desc = GetDesc(s);
            if (pred(s, desc))
            {
                DumpSymbol(s, 2);
                if (++count >= limit) break;
            }
        }
    }

    public static void Run(string[] args)
    {
        string elkPath = Path.GetFullPath(args[0]);
        string filterCsv = args.Length > 1 ? args[1] : "";
        string tplPath = args.Length > 2 ? args[2] : FindDefaultTemplate();

        Directory.CreateDirectory(Path.GetDirectoryName(elkPath));
        var pm = new ProjectManager();
        var p = File.Exists(elkPath) ? pm.OpenProject(elkPath) : pm.CreateProject(elkPath, tplPath);
        try
        {
            Console.WriteLine("Loaded SymbolLibraries: " + string.Join(", ", p.SymbolLibraries.Select(l => l.Name)));
            var iec = p.SymbolLibraries.FirstOrDefault(l => l.Name == "IEC_symbol");
            var sp = p.SymbolLibraries.FirstOrDefault(l => l.Name == "SPECIAL");
            var single = p.SymbolLibraries.FirstOrDefault(l => l.Name == "IEC_single_symbol");

            if (!string.IsNullOrWhiteSpace(filterCsv))
            {
                var targets = filterCsv.Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                    .Select(x => x.Trim()).ToArray();
                foreach (var lib in new[] { iec, sp, single }.Where(l => l != null))
                {
                    Console.WriteLine("=== EXACT LOOKUP in " + lib.Name + " ===");
                    foreach (var name in targets)
                    {
                        var sym = lib.Symbols.FirstOrDefault(s => string.Equals(s.Name, name, StringComparison.OrdinalIgnoreCase));
                        if (sym != null) DumpSymbol(sym, 4);
                    }
                }
                return;
            }

            if (iec != null)
            {
                DumpByPred(iec, (s, d) => s.Name.StartsWith("FA") || s.Name.StartsWith("FI") || d.Contains("断路器"), "BREAKERS");
                DumpByPred(iec, (s, d) => s.Name.StartsWith("G2") || d.Contains("开关电源") || d.Contains("整流"), "POWER_SUPPLY");
                DumpByPred(iec, (s, d) => d.Contains("急停") || d.Contains("温控") || d.Contains("温度") || d.Contains("压力") || d.Contains("行程"), "SAFETY_SWITCHES");
                DumpByPred(iec, (s, d) => s.Name == "K" || s.Name == "S" || s.Name == "O" || s.Name == "FT3" || s.Name == "M3_1" || s.Name == "X2" || s.Name == "SL3" || s.Name == "HSI", "CORE_SYMBOLS");
            }
            if (sp != null)
            {
                DumpByPred(sp, (s, d) => s.Name == "CO" || s.Name == "TLRU" || s.Name == "TLRO" || s.Name == "PCP" || s.Name == "BP" || s.Name == "CDP" || s.Name == "CDPNG" || s.Name == "BBDEF" || s.Name == "BCP2", "ROUTING_SPECIAL");
            }
        }
        finally
        {
            p.Close();
        }
    }
}
