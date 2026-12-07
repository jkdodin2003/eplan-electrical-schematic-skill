using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Text;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.EServices;
using Eplan.EplApi.HEServices;

/// <summary>
/// 阶段 6 黄金发布验收工具：
///   1) 对源 .elk 工程打包自包含 .zw1 备份（含主数据、图框、内嵌宏）；
///   2) 在全新空目录独立还原 .zw1；
///   3) 对还原后的工程重算连接并运行 Standard 校验，强制断言 0 Errors / 0 Warnings；
///   4) 由还原后的工程导出交付级彩色 PDF（确保客户拿到 .zw1 与交付 PDF 100% 一致）。
///
/// 用法：
///   build.ps1 -Module ReleaseVerify -JobArgs "<srcElk>" "<projectTitle>" "<deliverDir>" "<restoreDir>" "<zw1FileName>" "<pdfFileName>"
/// </summary>
class Job
{
    public static void Run(string[] args)
    {
        if (args.Length < 6)
            throw new ArgumentException("Usage: <srcElk> <projectTitle> <deliverDir> <restoreDir> <zw1Name> <pdfName>");

        string srcElk = Path.GetFullPath(args[0]);
        string projectTitle = args[1];
        string deliverDir = Path.GetFullPath(args[2]);
        string restoreDir = Path.GetFullPath(args[3]);
        string zw1Name = args[4];
        string pdfName = args[5];

        Directory.CreateDirectory(deliverDir);
        string zw1Path = Path.Combine(deliverDir, zw1Name);
        if (File.Exists(zw1Path)) File.Delete(zw1Path);

        // 1. 生成完整自包含 .zw1 备份包
        new Backup().Project(
            srcElk,
            projectTitle,
            deliverDir,
            zw1Name,
            Backup.Type.MakeBackup,
            0,
            Backup.Amount.All,
            false,
            true,  // bIncludeExternalDocs
            true,  // bIncludeMasterData
            true   // bIncludeReferencedData
        );
        if (!File.Exists(zw1Path) || new FileInfo(zw1Path).Length == 0)
            throw new IOException("Backup failed: " + zw1Path);
        Console.WriteLine("BACKUP OK: " + zw1Path + " (" + new FileInfo(zw1Path).Length + " bytes)");

        // 2. 全新目录独立还原
        if (Directory.Exists(restoreDir)) Directory.Delete(restoreDir, true);
        Directory.CreateDirectory(restoreDir);
        new Restore().Project(
            new StringCollection { zw1Path },
            restoreDir,
            projectTitle + "_独立还原核验",
            false,
            true
        );
        string restoredElk = Directory.GetFiles(restoreDir, "*.elk", SearchOption.AllDirectories).Single();
        Console.WriteLine("RESTORE OK: " + restoredElk);

        // 3. 打开还原工程 -> 重算连接 -> 强校验 0 错 0 警 -> 导出交付级彩色 PDF
        var p = new ProjectManager().OpenProject(restoredElk);
        try
        {
            new Generate().Connections(p);
            new PrjMessagesCollection(p).Clear();
            new Check().VerifyProject(p, "Standard");

            var col = new PrjMessagesCollection(p);
            var it = col.GetPrjMsgEnumerator();
            int errCnt = 0, warnCnt = 0, hintCnt = 0;
            var rows = new List<string> { "category\tcode\tmessage\tinfo\tobject" };
            while (it.MoveNext())
            {
                var m = it.CurrentProjectMessage;
                var pmsg = m as ProjectMessage;
                string cat = pmsg == null ? "" : pmsg.GetCategory().ToString();
                if (cat == "Error") errCnt++;
                else if (cat == "Warning") warnCnt++;
                else hintCnt++;

                string code = ((int)m.GetGroup()).ToString("000") + "-" + ((int)m.GetId()).ToString("000");
                string msg = (pmsg == null ? m.GetErrorTextParameter() : (pmsg.GetText() ?? ""))
                    .Replace("\t", " ").Replace("\r", "").Replace("\n", " ");
                rows.Add(string.Join("\t", new[] {
                    cat, code, msg, m.GetAdditionalInfo() ?? "",
                    m.GetObject1() == null ? "" : m.GetObject1().ToString()
                }));
            }
            string checkTsv = Path.Combine(restoreDir, "restored-check.tsv");
            File.WriteAllLines(checkTsv, rows, new UTF8Encoding(true));

            var conns = new DMObjectsFinder(p).GetConnections(null);
            int fnCount = p.Pages.Sum(pg => pg.Functions.Length);
            Console.WriteLine(string.Format(
                "RESTORED AUDIT | Pages={0} | Functions={1} | Conns={2} | Errors={3} | Warnings={4} | Hints={5}",
                p.Pages.Length, fnCount, conns.Length, errCnt, warnCnt, hintCnt));

            if (errCnt > 0 || warnCnt > 0)
                throw new InvalidDataException("Restored Standard check FAILED! See: " + checkTsv);

            string finalPdf = Path.Combine(deliverDir, pdfName);
            if (File.Exists(finalPdf)) File.Delete(finalPdf);
            new Export().PdfProject(p, "", finalPdf, Export.DegreeOfColor.Color, false, "zh_CN", false);
            Console.WriteLine("FINAL PDF OK: " + finalPdf + " (" + new FileInfo(finalPdf).Length + " bytes)");
        }
        finally
        {
            p.Close();
        }
    }
}
