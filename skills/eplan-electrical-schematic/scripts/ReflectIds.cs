using System;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Text;

/// <summary>
/// 阶段 2 防幻觉探针：无需启动 EPLAN 进程，直接只读反射检查本机 EPLAN API 属性常量与关键类成员。
/// 在 .NET Framework（EPLAN 2.7–2.9 & 2022–2026）上采用 ReflectionOnlyLoadFrom，
/// 不触发 EPLAN 原生 C++/CLI 静态析构，零进程、零弹窗、零崩溃、兼容非 C 盘与非 GAC 安装。
/// 用法：build.ps1 -Module ReflectIds -JobArgs [可选关键词，逗号分隔]
/// </summary>
class ReflectIds
{
    static string FindLatestBin(string productDir)
    {
        string[] roots = {
            @"C:\Program Files\EPLAN\" + productDir,
            @"D:\Program Files\EPLAN\" + productDir,
            @"E:\Program Files\EPLAN\" + productDir,
            @"F:\Program Files\EPLAN\" + productDir
        };
        foreach (var root in roots)
        {
            if (!Directory.Exists(root)) continue;
            var bin = Directory.GetDirectories(root)
                .OrderByDescending(d => Path.GetFileName(d), StringComparer.OrdinalIgnoreCase)
                .Select(d => Path.Combine(d, "Bin"))
                .FirstOrDefault(Directory.Exists);
            if (!string.IsNullOrEmpty(bin)) return bin;
        }
        return "";
    }

    static void DumpFields(Type t, string[] pats)
    {
        if (t == null) return;
        Console.WriteLine("=== " + t.FullName + " ===");
        foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (pats.Any(p => f.Name.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                Console.WriteLine("  " + f.Name + " (" + f.FieldType.Name + ")");
            }
        }
    }

    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            string[] pats = args.Length > 0
                ? args[0].Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
                : new[] { "CREATOR", "PAGE", "COUNTER", "NOMIN", "DRAWING", "INSTALL", "CROSSREF", "WIRE", "CONNECTION", "DESIGNATION" };

            string platformBin = Environment.GetEnvironmentVariable("EPLAN_PLATFORM_BIN");
            if (string.IsNullOrEmpty(platformBin)) platformBin = FindLatestBin("Platform");
            if (string.IsNullOrEmpty(platformBin) || !Directory.Exists(platformBin))
                throw new DirectoryNotFoundException("EPLAN Platform Bin not found.");

            string dmDll = Path.Combine(platformBin, "Eplan.EplApi.DataModelNetu.dll");
            if (!File.Exists(dmDll)) dmDll = Path.Combine(platformBin, "Eplan.EplApi.DataModelu.dll");
            if (!File.Exists(dmDll))
                throw new FileNotFoundException("Eplan.EplApi.DataModel assembly not found in: " + platformBin);

            Assembly asm;
#if NET8_0_OR_GREATER
            asm = Assembly.LoadFrom(dmDll);
#else
            AppDomain.CurrentDomain.ReflectionOnlyAssemblyResolve += (s, e) =>
            {
                string fileName = new AssemblyName(e.Name).Name + ".dll";
                string candidate = Path.Combine(platformBin, fileName);
                if (File.Exists(candidate)) return Assembly.ReflectionOnlyLoadFrom(candidate);
                return Assembly.ReflectionOnlyLoad(e.Name);
            };
            asm = Assembly.ReflectionOnlyLoadFrom(dmDll);
#endif
            DumpFields(asm.GetType("Eplan.EplApi.DataModel.Properties+Project"), pats);
            DumpFields(asm.GetType("Eplan.EplApi.DataModel.Properties+Page"), pats);
            DumpFields(asm.GetType("Eplan.EplApi.DataModel.Properties+Function"), pats);
            DumpFields(asm.GetType("Eplan.EplApi.DataModel.Properties+InterruptionPoint"), pats);
            DumpFields(asm.GetType("Eplan.EplApi.DataModel.Properties+Connection"), pats);

            var fnType = asm.GetType("Eplan.EplApi.DataModel.Function");
            if (fnType != null)
            {
                Console.WriteLine("=== ContactImage members on Function ===");
                foreach (var m in fnType.GetMembers().Where(x => x.Name.IndexOf("ContactImage", StringComparison.OrdinalIgnoreCase) >= 0))
                    Console.WriteLine("  " + m.MemberType + " " + m.Name);
            }
            return 0;
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex.GetType().FullName + ": " + ex.Message);
            return 1;
        }
    }
}
