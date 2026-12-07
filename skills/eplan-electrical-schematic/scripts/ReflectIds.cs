using System;
using System.Linq;
using System.Reflection;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.Graphics;

/// <summary>
/// 阶段 2 防幻觉探针：无需启动 EPLAN 进程，直接反射检查本机 EPLAN API 属性常量与关键类成员。
/// 用法：build.ps1 -Module ReflectIds -JobArgs [可选关键词，逗号分隔]
/// </summary>
class ReflectIds
{
    static void DumpFields(Type t, string[] pats)
    {
        Console.WriteLine("=== " + t.FullName + " ===");
        foreach (var f in t.GetFields(BindingFlags.Public | BindingFlags.Static))
        {
            if (pats.Any(p => f.Name.IndexOf(p, StringComparison.OrdinalIgnoreCase) >= 0))
            {
                Console.WriteLine("  " + f.Name + " = " + f.GetValue(null));
            }
        }
    }

    static void Main(string[] args)
    {
        string[] pats = args.Length > 0
            ? args[0].Split(new[] { ',', ';' }, StringSplitOptions.RemoveEmptyEntries)
            : new[] { "CREATOR", "PAGE", "COUNTER", "NOMIN", "DRAWING", "INSTALL", "CROSSREF", "WIRE", "CONNECTION", "DESIGNATION" };

        DumpFields(typeof(Properties.Project), pats);
        DumpFields(typeof(Properties.Page), pats);
        DumpFields(typeof(Properties.Function), pats);
        DumpFields(typeof(Properties.InterruptionPoint), pats);
        DumpFields(typeof(Properties.Connection), pats);

        Console.WriteLine("=== ContactImage members on Function ===");
        foreach (var m in typeof(Function).GetMembers().Where(x => x.Name.IndexOf("ContactImage", StringComparison.OrdinalIgnoreCase) >= 0))
            Console.WriteLine("  " + m.MemberType + " " + m.Name);
    }
}
