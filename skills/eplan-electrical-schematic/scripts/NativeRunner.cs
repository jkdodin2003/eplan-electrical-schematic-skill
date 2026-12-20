using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Runtime.CompilerServices;
using Eplan.EplApi.Starter;
using Eplan.EplApi.System;
using Eplan.EplApi.DataModel;

/// <summary>
/// EPLAN Electric P8 无头离线原生启动壳。
/// 要点：
/// 1) 必须标注 [STAThread]；
/// 2) 必须在 Main 中先 PinToEplan()，再调用带 [NoInlining] 的 Work()，避免 JIT 提前解析 DataModelu.dll；
/// 3) 全程 QuietMode.ShowNoDialogs + LockingStep 事务锁 + finally 释放许可证。
/// </summary>
class NativeRunner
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

    [STAThread]
    static int Main(string[] args)
    {
        Console.OutputEncoding = new UTF8Encoding(false);
        try
        {
            string platformBin = Environment.GetEnvironmentVariable("EPLAN_PLATFORM_BIN");
            if (string.IsNullOrEmpty(platformBin)) platformBin = FindLatestBin("Platform");

            string variantBin = Environment.GetEnvironmentVariable("EPLAN_VARIANT_BIN");
            if (string.IsNullOrEmpty(variantBin)) variantBin = FindLatestBin("Electric P8");

            if (!Directory.Exists(platformBin) || !Directory.Exists(variantBin))
                throw new DirectoryNotFoundException("EPLAN Bin not found. Platform=" + platformBin + " | Variant=" + variantBin);

            var resolver = new AssemblyResolver();
            resolver.SetBinPaths(platformBin, variantBin);
            resolver.PinToEplan();
            return Work(variantBin, args);
        }
        catch (Exception ex)
        {
            Console.Error.WriteLine(ex);
            return 1;
        }
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    static int Work(string variantBin, string[] args)
    {
        var app = new EplApplication();
        app.EplanBinFolder = variantBin;
        app.QuietMode = EplApplication.QuietModes.ShowNoDialogs;
        // 可选身份覆盖：改客户原图时设为原图作者标识，新建干净项目时设为中性占位符，
        // 避免本机 Windows 用户名被硬刻进页面只读属性 11022（最后修改者）与 PDF 元数据。
        string customUser = Environment.GetEnvironmentVariable("EPLAN_CUSTOM_USER");
        if (!string.IsNullOrEmpty(customUser))
            app.User = customUser;
        app.Init("", false, false);
        try
        {
            using (var step = new LockingStep())
            {
                Job.Run(args);
            }
        }
        finally
        {
            app.Exit();
        }
        return 0;
    }
}
