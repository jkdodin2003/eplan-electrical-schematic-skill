using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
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
        string projectTitle = CheckLeaf(args[1], null, "restore project title");
        string deliverDir = Path.GetFullPath(args[2]);
        string restoreDir = Path.GetFullPath(args[3]);
        string zw1Name = CheckLeaf(args[4], ".zw1", "backup filename");
        string pdfName = CheckLeaf(args[5], ".pdf", "PDF filename");
        ValidateReleasePaths(srcElk, deliverDir, restoreDir);

        Directory.CreateDirectory(deliverDir);
        string zw1Path = Path.Combine(deliverDir, zw1Name);


        // 1. 生成完整自包含 .zw1 备份包（兼容 EPLAN 2.7–2.9 与 2022–2027）
#if EPLAN_LEGACY_2X
        new Backup().Project(
            srcElk,
            projectTitle,
            deliverDir,
            zw1Name,
            Backup.Type.MakeBackup,
            Backup.Medium.Disk,
            0.0,
            Backup.Amount.All,
            false, // bCompressPrj
            true,  // bInclExtDocs
            true,  // bInclImages
            true   // bCopyReferencedData
        );
#else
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
#endif
        RequireNonemptyFile(zw1Path, "Backup");
        Console.WriteLine("BACKUP OK: " + zw1Path + " (" + new FileInfo(zw1Path).Length + " bytes) SHA256=" + ComputeSha256(zw1Path));

        // 2. 全新目录独立还原（使用纯净 projectTitle，避免临时后缀污染标题栏、书签与 PDF 元数据）

        Directory.CreateDirectory(restoreDir);
        new Restore().Project(
            new StringCollection { zw1Path },
            restoreDir,
            projectTitle,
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
            if (p.Pages.Length == 0)
                throw new InvalidDataException("Restored project contains 0 pages.");
            int fnCount = p.Pages.Sum(pg => pg.Functions.Length);
            Console.WriteLine(string.Format(
                "RESTORED AUDIT | Pages={0} | Functions={1} | Conns={2} | Errors={3} | Warnings={4} | Hints={5}",
                p.Pages.Length, fnCount, conns.Length, errCnt, warnCnt, hintCnt));

            if (errCnt > 0 || warnCnt > 0)
                throw new InvalidDataException("Restored Standard check FAILED! See: " + checkTsv);

            string finalPdf = Path.Combine(deliverDir, pdfName);
            if (File.Exists(finalPdf) || Directory.Exists(finalPdf))
                throw new IOException("Refusing to overwrite: " + finalPdf);
            new Export().PdfProject(p, "", finalPdf, Export.DegreeOfColor.Color, false, "zh_CN", false);
            RequireNonemptyFile(finalPdf, "PDF export");
            RequirePdfHeader(finalPdf);
            Console.WriteLine("FINAL PDF OK: " + finalPdf + " (" + new FileInfo(finalPdf).Length + " bytes) SHA256=" + ComputeSha256(finalPdf));
        }
        finally
        {
            p.Close();
        }
    }
    private static void RequireNonemptyFile(string path, string step)
    {
        if (!File.Exists(path) || new FileInfo(path).Length == 0)
            throw new IOException(step + " produced no usable file: " + path);
    }

    private static string CheckLeaf(string value, string extension, string label)
    {
        if (string.IsNullOrWhiteSpace(value) || value != value.Trim() ||
            value.EndsWith(".", StringComparison.Ordinal) ||
            value.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 ||
            value.IndexOfAny(new[] { '/', '\\', ':' }) >= 0 ||
            value == "." || value == ".." || Path.IsPathRooted(value) ||
            (extension != null &&
             !string.Equals(Path.GetExtension(value), extension, StringComparison.OrdinalIgnoreCase)))
            throw new ArgumentException("Invalid " + label + ": use a plain name" +
                (extension == null ? "." : " ending in " + extension + "."));

        // Windows device names may be rejected even if a filename has an extension.
        string stem = value.Split('.')[0].TrimEnd(' ').ToUpperInvariant();
        if (new[] { "CON", "PRN", "AUX", "NUL", "CONIN$", "CONOUT$" }.Contains(stem) ||
            (stem.Length == 4 && (stem.StartsWith("COM", StringComparison.Ordinal) ||
                                 stem.StartsWith("LPT", StringComparison.Ordinal)) &&
             "123456789¹²³".Contains(stem[3])))
            throw new ArgumentException("Reserved Windows name for " + label + ".");
        return value;
    }

    private static bool SameOrInside(string child, string root)
    {
        char[] seps = { Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar };
        string c = child.TrimEnd(seps);
        string r = root.TrimEnd(seps);
        return string.Equals(c, r, StringComparison.OrdinalIgnoreCase) ||
               c.StartsWith(r + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase);
    }

    private static void RejectReparseAncestors(string path)
    {
        for (DirectoryInfo cur = new DirectoryInfo(path); cur != null; cur = cur.Parent)
        {
            if (cur.Exists && (cur.Attributes & FileAttributes.ReparsePoint) != 0)
                throw new IOException("Do not use a junction or symbolic link for a release path: " + cur.FullName);
        }
    }

    private static void ValidateReleasePaths(string src, string destination, string restore)
    {
        if (!string.Equals(Path.GetExtension(src), ".elk", StringComparison.OrdinalIgnoreCase) || !File.Exists(src))
            throw new ArgumentException("Source must be an existing .elk project link.");
        if ((File.GetAttributes(src) & FileAttributes.ReparsePoint) != 0)
            throw new IOException("Do not use a symlink as the source .elk.");
        RejectReparseAncestors(Path.GetDirectoryName(src));
        RejectReparseAncestors(destination);
        RejectReparseAncestors(restore);
        string edb = Path.ChangeExtension(src, ".edb");
        if (SameOrInside(destination, restore) || SameOrInside(restore, destination) ||
            SameOrInside(src, destination) || SameOrInside(src, restore) ||
            SameOrInside(destination, edb) || SameOrInside(restore, edb))
            throw new ArgumentException("Source, release and scratch restore paths must not overlap.");
        if (Directory.Exists(destination) || File.Exists(destination) ||
            Directory.Exists(restore) || File.Exists(restore))
            throw new IOException("Release and restore directories must both be new. Use fresh per-run paths; nothing was removed.");
    }

    private static void RequirePdfHeader(string pdf)
    {
        using (var stream = File.OpenRead(pdf))
        {
            byte[] header = Encoding.ASCII.GetBytes("%PDF-");
            foreach (byte expected in header)
                if (stream.ReadByte() != expected)
                    throw new InvalidDataException("Export did not produce a PDF: " + pdf);
        }
    }

    private static string ComputeSha256(string path)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(path))
        {
            byte[] hash = sha.ComputeHash(stream);
            var sb = new StringBuilder(hash.Length * 2);
            foreach (byte b in hash) sb.Append(b.ToString("x2"));
            return sb.ToString();
        }
    }
}
