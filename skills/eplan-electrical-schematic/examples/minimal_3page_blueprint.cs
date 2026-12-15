using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Text;
using Eplan.EplApi.Base;
using Eplan.EplApi.DataModel;
using Eplan.EplApi.DataModel.EObjects;
using Eplan.EplApi.DataModel.Graphics;
using Eplan.EplApi.DataModel.MasterData;
using Eplan.EplApi.EServices;
using Eplan.EplApi.HEServices;
using Align = Eplan.EplApi.DataModel.Graphics.TextBase.JustificationType;

/// <summary>
/// 出版级 0 Errors / 0 Warnings 三页工业电气原理图参考蓝图（脱敏通用模板）：
///   Page 1: 封面与图纸目录 + 器件选型摘要 + 技术参数表 (TitlePage)
///   Page 2: AC 380V/220V 三相五线主回路 + DC 24V 开关电源与跨页断点 (Circuit)
///   Page 3: DC 24V 独立硬线安全链 + 接触器与报警控制回路 + 线圈下方触点映像 (Circuit)
///
/// 配合 scripts/build.ps1 + scripts/NativeRunner.cs 编译执行：
///   .\build.ps1 -Module minimal_3page_blueprint -SourceDir ..\examples -JobArgs "C:\Work\Demo.elk" "C:\Work" "C:\Work\qa" "DEMO_GB_A3"
/// </summary>
class Job
{
    static Project project;
    static SymbolLibrary iec, special;
    static string frameName = "DEMO_GB_A3";
    static string contactMacroPath;
    static Dictionary<string, SymbolVariant> symCache = new Dictionary<string, SymbolVariant>();
    static HashSet<string> stripNames = new HashSet<string>();

    static PointD P(double x, double y) { return new PointD(x, y); }
    static MultiLangString Zh(string s)
    {
        var m = new MultiLangString();
        m.AddString(ISOCode.Language.L_zh_CN, s);
        return m;
    }

    static string FindFile(string[] roots, string pattern)
    {
        foreach (var r in roots)
        {
            if (!Directory.Exists(r)) continue;
            var hit = Directory.GetFiles(r, pattern, SearchOption.AllDirectories).FirstOrDefault();
            if (!string.IsNullOrEmpty(hit)) return hit;
        }
        throw new FileNotFoundException("未在 EPLAN 公共数据目录找到文件: " + pattern);
    }

    static string Safe(Func<string> fn)
    {
        try { return fn() ?? ""; }
        catch { return ""; }
    }

    static string Pos(PointD p)
    {
        return p.X.ToString("0.##", CultureInfo.InvariantCulture) + "," + p.Y.ToString("0.##", CultureInfo.InvariantCulture);
    }

    static SymbolVariant V(SymbolLibrary lib, string name, int variant)
    {
        string k = lib.Name + "/" + name + "/" + variant;
        if (!symCache.ContainsKey(k)) symCache[k] = new SymbolVariant(new Symbol(lib, name), variant);
        return symCache[k];
    }

    // 铁律 4：先全隐藏默认停靠标签，再逐项 Undock + 精确坐标排版
    static void NoLabels(SymbolReference sr)
    {
        if (!sr.UseLocalPropertyPlacements) sr.SwitchLocalPropertyPlacements(true);
        foreach (var t in sr.PropertyPlacements) t.IsVisible = false;
    }

    static void ShowProp(SymbolReference sr, AnyPropertyId propId, double dx, double dy, double h, Align align, short color = 0)
    {
        var t = sr.PropertyPlacements.FirstOrDefault(k => k.DisplayedProperty == propId);
        if (t == null) { t = new PropertyPlacement(); t.Create(sr, propId); }
        if (t.IsDocked) t.UndockText();
        t.IsVisible = true;
        t.Rotation = 0;
        t.Height = h;
        t.Justification = align;
        t.Location = P(dx, dy);
        t.TextColorId = color;
    }

    static void ShowProp(SymbolReference sr, int propId, double dx, double dy, double h, Align align, short color = 0)
    {
        ShowProp(sr, (AnyPropertyId)propId, dx, dy, h, align, color);
    }

    static void ShowPins(Function f, double h = 1.55)
    {
        foreach (var t in f.PropertyPlacements.Where(k => k.DisplayedProperty.AsInt == 20028))
        {
            t.IsVisible = true;
            t.Height = h;
            t.TextColorId = 0;
        }
    }

    static void DrawText(Page pg, string s, double x, double y, double h, Align align = Align.MiddleLeft, short color = 0)
    {
        var t = new Text();
        t.Create(pg, s, h);
        t.Location = P(x, y);
        t.Justification = align;
        t.TextColorId = color;
    }

    static void DrawLine(Page pg, double x1, double y1, double x2, double y2, double w = 0.18, short color = 0)
    {
        var ln = new Line();
        ln.Create(pg, P(x1, y1), P(x2, y2));
        var pen = ln.Pen;
        pen.ColorId = color;
        pen.Width = w;
        ln.Pen = pen;
    }

    static void DrawRect(Page pg, double x1, double y1, double x2, double y2, double w = 0.25, short color = 0)
    {
        DrawLine(pg, x1, y1, x2, y1, w, color);
        DrawLine(pg, x2, y1, x2, y2, w, color);
        DrawLine(pg, x2, y2, x1, y2, w, color);
        DrawLine(pg, x1, y2, x1, y1, w, color);
    }

    static void SetTag(Page pg, Function f, string tag, bool forceVisible = false)
    {
        f.Name = "-" + tag;
        if (forceVisible) f.VisibleName = "-" + tag;
        else new NameService(pg).AdjustVisibleName(f);
    }

    static void AddPart(Function f, string partNr, string maker, string typeNr, string descr, string tech, uint qty = 1)
    {
        var art = project.Articles.FirstOrDefault(a => a.PartNr == partNr);
        if (art == null)
        {
            art = new Article();
            art.Create(project, partNr, "1");
            art.Properties.ARTICLE_MANUFACTURER = maker;
            art.Properties.ARTICLE_TYPENR = typeNr;
            art.Properties.ARTICLE_ORDERNR = typeNr;
            art.Properties.ARTICLE_DESCR1 = Zh(descr);
            art.Properties.ARTICLE_CHARACTERISTICS = Zh(tech);
        }
        f.AddArticleReference(partNr, "1", qty);
    }

    static Function PlaceFn(Page pg, string tag, string sym, double x, double y, string pins, string desc,
        bool isMain = true, int variant = 0, double labelDx = -6.0, double labelDy = 1.4,
        Align labelAlign = Align.MiddleRight, bool forceVisible = false)
    {
        var f = new Function();
        f.Create(pg, V(iec, sym, variant));
        f.Location = P(x, y);
        SetTag(pg, f, tag, forceVisible);
        f.IsMainFunction = isMain;
        f.Properties.FUNC_ALLCONNECTIONDESIGNATIONS = pins;
        f.Properties.FUNC_TEXT = Zh(desc);
        NoLabels(f);
        ShowPins(f, 1.55);
        ShowProp(f, 20010, labelDx, labelDy, 2.75, labelAlign);
        return f;
    }

    // 铁律 5：T 节点使用 POINT_WIRING 顺向菊花链（按实际网表、Number of targets 与器件限制复核）
    static void PlaceRoute(Page pg, string sym, int v, double x, double y)
    {
        var o = new SymbolReference();
        o.Create(pg, V(special, sym, v));
        o.Location = P(x, y);
        if (sym != "CO") o.SymbolWiringType = SymbolReference.PointVariant.POINT_WIRING;
    }
    static void Corner(Page pg, double x, double y, int v) { PlaceRoute(pg, "CO", v, x, y); }
    static void Tee(Page pg, string sym, double x, double y, int v = 0) { PlaceRoute(pg, sym, v, x, y); }

    static void IncomingPot(Page pg, string name, double x, double y, Eplan.EplApi.Base.Enums.PinPotentialType ptype)
    {
        var f = new PotentialDefinition();
        f.Create(pg, V(special, "PCP", 3));
        f.Location = P(x, y);
        f.PotentialName = name;
        f.Properties.POTENTIAL_TYPE = (int)ptype;
        NoLabels(f);
        DrawText(pg, name, x - 1.5, y + 2.6, 2.2, Align.MiddleLeft);
    }

    static void PlaceBP(Page pg, string name, double x, double y, bool labelRight, string caption = null)
    {
        var f = new InterruptionPoint();
        f.Create(pg, V(special, "BP", 0));
        f.Location = P(x, y);
        f.VisibleName = name;
        new NameService(pg).AdjustFullName(f);
        NoLabels(f);
        ShowProp(f, 20010, labelRight ? 2.6 : -2.6, 2.0, 2.25, labelRight ? Align.MiddleLeft : Align.MiddleRight);
        ShowProp(f, Properties.InterruptionPoint.INTERRUPTIONPOINT_CROSSREFERENCE,
            labelRight ? 2.6 : -2.6, -2.0, 1.85, labelRight ? Align.MiddleLeft : Align.MiddleRight);
        if (!string.IsNullOrEmpty(caption))
            DrawText(pg, caption, labelRight ? x + 2.6 : x - 2.6, y + 5.6, 1.9, labelRight ? Align.MiddleLeft : Align.MiddleRight);
    }

    static void PlaceTerminal(Page pg, string strip, string pin, double x, double y, bool horiz, bool showStripTag, bool isPE, string funcText)
    {
        var t = new Terminal();
        t.Create(pg, V(iec, "X2", horiz ? 1 : 0));
        t.Location = P(x, y);
        SetTag(pg, t, strip + ":" + pin);
        t.IsMainTerminal = true;
        if (isPE)
        {
            t.FunctionDefinition = project.FunctionDefinitionLibrary.FunctionDefinitions
                .First(z => z.Name.GetString(ISOCode.Language.L_en_US) == "PE terminal, 2 connection points");
        }
        NoLabels(t);
        if (horiz)
        {
            ShowProp(t, 20030, 1.6, 2.3, 1.85, Align.MiddleLeft);
            if (showStripTag) ShowProp(t, 20010, -1.2, 3.0, 2.2, Align.MiddleRight);
        }
        else
        {
            ShowProp(t, 20030, 1.7, 1.2, 1.85, Align.MiddleLeft);
            if (showStripTag) ShowProp(t, 20010, -3.4, 1.0, 2.25, Align.MiddleRight);
        }
        t.Properties.FUNC_TEXT = Zh(funcText);
        AddPart(t, isPE ? "PXC.3211822" : "PXC.3211814", "Phoenix Contact", isPE ? "PT 10-PE" : "PT 10", isPE ? "PE端子" : "标准直通端子", "10 mm²");

        // 铁律 6：首次使用端子排时在项目级建隐藏「端子排定义」
        if (stripNames.Add(strip))
        {
            var def = project.FunctionDefinitionLibrary.FunctionDefinitions
                .First(z => z.Name.GetString(ISOCode.Language.L_zh_CN) == "端子排定义"
                         || z.Name.GetString(ISOCode.Language.L_en_US) == "Terminal strip definition");
            var fn = new Function();
            fn.Create(project, def);
            fn.Name = "-" + strip;
            fn.IsMainFunction = true;
        }
    }

    static void PlaceContactorPoles(Page pg, string tag, double x, double y, string desc)
    {
        new Insert().WindowMacro(contactMacroPath, 0, pg, P(x, y), Insert.MoveKind.Absolute);
        var poles = pg.Functions
            .Where(f => Math.Abs(f.Location.Y - y) < 0.05 && f.Location.X >= x - 0.05 && f.Location.X <= x + 16.05)
            .OrderBy(f => f.Location.X).ToArray();
        if (poles.Length != 3) throw new InvalidDataException("Expected 3 poles from macro, got " + poles.Length);
        for (int i = 0; i < 3; i++)
        {
            var f = poles[i];
            SetTag(pg, f, tag);
            f.IsMainFunction = false; // 辅功能，与控制页线圈自动双向关联
            f.Properties.FUNC_ALLCONNECTIONDESIGNATIONS = (2 * i + 1) + "/L" + (i + 1) + ";" + (2 * i + 2) + "/T" + (i + 1);
            f.Properties.FUNC_TEXT = Zh(desc);
            NoLabels(f);
            ShowPins(f, 1.5);
            if (i == 0)
            {
                ShowProp(f, 20010, -5.5, 1.6, 2.75, Align.MiddleRight);
                ShowProp(f, Properties.Function.FUNC_CROSSREFERENCE, -5.5, -2.2, 1.85, Align.MiddleRight);
            }
        }
    }

    static void PlaceContactImage(Function coil, double absX, double absY)
    {
        var ci = coil.ContactImage;
        if (ci != null)
        {
            ci.AutoAlign = false;
            ci.Location = P(absX, absY);
        }
    }

    static void BuildPage1()
    {
        var props = new PagePropertyList();
        props.PAGE_COUNTER = 1;
        var pg = new Page();
        pg.Create(project, DocumentTypeManager.DocumentType.TitlePage, props);
        pg.Properties.PAGE_FORMPLOT = frameName;
        pg.Properties.PAGE_NOMINATIOMN = Zh("封面与图纸目录");

        DrawRect(pg, 22, 220, 398, 276, 0.35);
        DrawRect(pg, 24, 222, 396, 274, 0.16);
        DrawText(pg, "工业自动化电控标准示范工程", 210, 265, 3.8, Align.MiddleCenter);
        DrawText(pg, "双电机驱动与安全链控制系统", 210, 250, 6.2, Align.MiddleCenter);
        DrawText(pg, "电  气  原  理  图  集", 210, 236, 4.4, Align.MiddleCenter);
        DrawText(pg, "执行标准：GB/T 4728  /  GB 50055  /  GB/T 15706  /  IEC 60617", 210, 226.5, 2.3, Align.MiddleCenter);

        DrawText(pg, "一、图纸目录", 22, 214, 3.2, Align.MiddleLeft);
        double[] lx = { 22, 52, 204 };
        double[] ly = { 210, 196, 182, 168, 154 };
        DrawRect(pg, lx[0], ly[4], lx[2], ly[0], 0.25);
        DrawLine(pg, lx[1], ly[4], lx[1], ly[0], 0.16);
        for (int i = 1; i < 4; i++) DrawLine(pg, lx[0], ly[i], lx[2], ly[i], i == 1 ? 0.22 : 0.16);
        string[,] rows = {
            { "页码", "图纸名称" },
            { "/1", "封面与图纸目录" },
            { "/2", "电气主回路原理图" },
            { "/3", "安全链与控制回路原理图" }
        };
        for (int r = 0; r < 4; r++)
        {
            double yc = (ly[r] + ly[r + 1]) / 2.0;
            DrawText(pg, rows[r, 0], (lx[0] + lx[1]) / 2.0, yc, 2.4, Align.MiddleCenter);
            DrawText(pg, rows[r, 1], (lx[1] + lx[2]) / 2.0, yc, 2.4, Align.MiddleCenter);
        }
    }

    static void BuildPage2()
    {
        var props = new PagePropertyList();
        props.PAGE_COUNTER = 2;
        var pg = new Page();
        pg.Create(project, DocumentTypeManager.DocumentType.Circuit, props);
        pg.Properties.PAGE_FORMPLOT = frameName;
        pg.Properties.PAGE_NOMINATIOMN = Zh("电气主回路原理图");

        DrawText(pg, "电气主回路", 18, 276, 3.8, Align.MiddleLeft);
        DrawText(pg, "AC 380 V / 220 V   50 Hz   三相五线", 66, 276, 2.7, Align.MiddleLeft);
        DrawText(pg, "相色图例：L1 黄   L2 绿   L3 红   N 蓝   PE 黄绿   L+ 红   M 蓝", 216, 276, 2.25, Align.MiddleLeft);

        double[] yBus = { 256, 248, 240, 232 };
        string[] busNames = { "L1", "L2", "L3", "N" };
        var busTypes = new[] {
            Eplan.EplApi.Base.Enums.PinPotentialType.L,
            Eplan.EplApi.Base.Enums.PinPotentialType.L,
            Eplan.EplApi.Base.Enums.PinPotentialType.L,
            Eplan.EplApi.Base.Enums.PinPotentialType.N
        };
        for (int i = 0; i < 4; i++)
        {
            IncomingPot(pg, busNames[i], 20, yBus[i], busTypes[i]);
            PlaceTerminal(pg, "X1", i < 3 ? (i + 1).ToString() : "N", 36, yBus[i], true, i == 0, false, "总电源进线");
        }
        const double yPE = 100;
        IncomingPot(pg, "PE", 20, yPE, Eplan.EplApi.Base.Enums.PinPotentialType.PE);
        PlaceTerminal(pg, "X1", "PE", 36, yPE, true, true, true, "保护接地排");

        var qf1 = PlaceFn(pg, "QF1", "FA4", 56, 256, "7;8;5;6;3;4;1;2", "总断路器", true, 1, 0, 8.8, Align.MiddleCenter);
        AddPart(qf1, "MCB-4P-63A", "通用品牌", "C63 / 4P", "总断路器", "63 A / 4P");
        DrawText(pg, "63 A / 4P", 56, 218.5, 2.25, Align.MiddleCenter);

        // 支路 1：电机 M1 (x = 104, 112, 120, PE = 128)
        double x1 = 104;
        Tee(pg, "TLRU", x1, 256, 0);
        Corner(pg, x1 + 8, 248, 3);
        Corner(pg, x1 + 16, 240, 3);
        Corner(pg, x1 + 24, yPE, 3);
        DrawText(pg, "电机 M1 主回路", x1 + 12, 265, 2.75, Align.MiddleCenter);

        var qf2 = PlaceFn(pg, "QF2", "FA3", x1, 204, "1;2;3;4;5;6", "电机断路器", true, 0, -10.5, 1.5, Align.MiddleRight);
        AddPart(qf2, "MCB-3P-16A", "通用品牌", "C16 / 3P", "电机断路器", "16 A / 3P");
        PlaceContactorPoles(pg, "KM1", x1, 164, "电机接触器主触点");

        var fr1 = PlaceFn(pg, "FR1", "FT3", x1, 126, "1/L1;2/T1;3/L2;4/T2;5/L3;6/T3", "热继电器", true, 0, -6.0, 1.4, Align.MiddleRight);
        foreach (int p in new[] { 1, 3, 5 }) fr1.Properties.FUNC_LOGDEF_TYPE[p] = (int)Pin.ConnPointType.Wireing;
        AddPart(fr1, "FR-10A", "通用品牌", "JR36-20", "热继电器", "7~10 A");

        for (int i = 0; i < 4; i++)
            PlaceTerminal(pg, "X2", i == 3 ? "PE1" : (i + 1).ToString(), x1 + i * 8, 84, false, i == 0, i == 3, "电机出线");
        DrawLine(pg, x1 - 2, 63, x1 + 26, 63, 0.16);
        DrawText(pg, "-W1  YJV-4×4 mm²", x1 + 28.5, 63, 2.0, Align.MiddleLeft);

        var m1 = PlaceFn(pg, "M1", "M3_1", x1, 48, "U1;V1;W1;PE", "主电机", true, 0, -5.5, 0, Align.MiddleRight);
        AddPart(m1, "M3-4KW", "通用品牌", "Y2-112M-4", "三相异步电机", "4 kW / 380 V");

        // 支路 2：控制电源 GS1 (x = 304, 320)
        double x3 = 304;
        Corner(pg, x3, 256, 3);
        Corner(pg, x3 + 16, 232, 3);
        DrawText(pg, "控制电源回路", x3 + 8, 265, 2.75, Align.MiddleCenter);

        var qf4 = PlaceFn(pg, "QF4", "FA2", x3, 204, "1;2;3;4", "控制电源断路器", true, 0, -10.5, 1.5, Align.MiddleRight);
        AddPart(qf4, "MCB-2P-6A", "通用品牌", "C6 / 2P", "控制断路器", "6 A / 2P");

        var gs1 = PlaceFn(pg, "GS1", "G22", x3, 156, "L;L+;N;M", "开关电源", true, 0, -6.0, 1.5, Align.MiddleRight);
        AddPart(gs1, "PSU-24V", "通用品牌", "LRS-350-24", "开关电源", "AC 220V / DC 24V");

        Corner(pg, x3, 128, 1);
        Corner(pg, x3 + 16, 112, 1);
        PlaceBP(pg, "L+", 380, 128, true, "DC 24 V");
        PlaceBP(pg, "M", 380, 112, true, "0 V");
    }

    static void BuildPage3(out Function k0Coil, out Function km1Coil)
    {
        var props = new PagePropertyList();
        props.PAGE_COUNTER = 3;
        var pg = new Page();
        pg.Create(project, DocumentTypeManager.DocumentType.Circuit, props);
        pg.Properties.PAGE_FORMPLOT = frameName;
        pg.Properties.PAGE_NOMINATIOMN = Zh("安全链与控制回路原理图");

        DrawText(pg, "安全链与控制回路", 18, 276, 3.8, Align.MiddleLeft);
        const double yTop = 252, yBot = 76;
        PlaceBP(pg, "L+", 36, yTop, false, "DC 24 V");
        PlaceBP(pg, "M", 36, yBot, false, "0 V");

        double c1 = 120, c2 = 240;
        Tee(pg, "TLRU", c1, yTop, 0);
        Tee(pg, "TLRO", c1, yBot, 0);
        Corner(pg, c2, yTop, 3);
        Corner(pg, c2, yBot, 2);

        DrawText(pg, "① 独立硬线安全链", c1, 264, 2.75, Align.MiddleCenter);
        DrawText(pg, "② 电机控制回路", c2, 264, 2.75, Align.MiddleCenter);

        var sb0 = PlaceFn(pg, "SB0", "SONOT2", c1, 210, "11;12", "急停按钮", true, 0, -14.0, 1.4, Align.MiddleRight);
        AddPart(sb0, "ESTOP-1NC", "通用品牌", "LAY37-01ZS", "急停按钮", "1NC");
        DrawText(pg, "急停按钮", c1 + 7.5, 210, 2.25, Align.MiddleLeft);

        k0Coil = PlaceFn(pg, "K0", "K", c1, 96, "A1;A2", "安全继电器", true, 0, -6.5, 1.4, Align.MiddleRight);
        AddPart(k0Coil, "SAFETY-K0", "Siemens", "3SK1", "安全继电器", "DC 24 V");
        DrawText(pg, "安全继电器", c1 + 8.5, 96, 2.25, Align.MiddleLeft);

        var ka1 = PlaceFn(pg, "KA1", "S", c2, 198, "13;14", "启动触点", true, 0, -6.0, 1.4, Align.MiddleRight);
        AddPart(ka1, "RELAY-KA1", "通用品牌", "MY2NJ", "中间继电器", "DC 24 V");
        DrawText(pg, "启停触点", c2 + 6.5, 198, 2.2, Align.MiddleLeft);

        var k0No = PlaceFn(pg, "K0", "S", c2, 146, "13;14", "安全链许可", false, 0, -6.0, 1.5, Align.MiddleRight, true);
        ShowProp(k0No, Properties.Function.FUNC_CROSSREFERENCE, -6.0, -2.2, 1.85, Align.MiddleRight);
        DrawText(pg, "安全链许可", c2 + 6.5, 146, 2.15, Align.MiddleLeft);

        km1Coil = PlaceFn(pg, "KM1", "K", c2, 96, "A1;A2", "电机接触器线圈", true, 0, -6.5, 1.4, Align.MiddleRight);
        AddPart(km1Coil, "KM-0910", "通用品牌", "CJX2-0910", "接触器", "DC 24 V");
        DrawText(pg, "电机接触器", c2 + 8.5, 96, 2.25, Align.MiddleLeft);
    }

    public static void Run(string[] args)
    {
        string elkPath = Path.GetFullPath(args[0]);
        string qaDir = Path.GetFullPath(args[2]);
        if (args.Length > 3 && !string.IsNullOrWhiteSpace(args[3])) frameName = args[3];
        Directory.CreateDirectory(Path.GetDirectoryName(elkPath));
        Directory.CreateDirectory(qaDir);

        string templateZw9 = FindFile(new[] { @"C:\Users\Public\EPLAN\Data\模板", @"C:\Users\Public\EPLAN\Data\Templates" }, "IEC_bas001.zw9");
        contactMacroPath = FindFile(new[] { @"C:\Users\Public\EPLAN\Data\宏", @"C:\Users\Public\EPLAN\Data\Macros" }, "Page_1_3_C_Triple_power_NO_SL3.ema");

        string edbDir = Path.ChangeExtension(elkPath, ".edb");
        if (File.Exists(elkPath)) File.Delete(elkPath);
        if (Directory.Exists(edbDir)) Directory.Delete(edbDir, true);

        project = new ProjectManager().CreateProject(elkPath, templateZw9);
        try
        {
            foreach (var old in project.Pages.ToArray()) old.Remove();
            var ret = new Masterdata().AddToProjectEx(project, new StringCollection { frameName + ".fn1" });
            if (ret.Count > 0) throw new InvalidDataException("Frame import error: " + string.Join(",", ret.Values.Cast<object>()));

            iec = project.SymbolLibraries.Single(l => l.Name == "IEC_symbol");
            special = project.SymbolLibraries.Single(l => l.Name == "SPECIAL");

            // 图层去蓝清洗
            foreach (var l in project.LayerTable.Layers.Where(l => l.Id >= 100 && l.Id < 500 && l.Pen.ColorId == 5))
            {
                var pen = l.Pen; pen.ColorId = 0; l.Pen = pen; l.Store();
            }

            BuildPage1();
            BuildPage2();
            Function k0Coil, km1Coil;
            BuildPage3(out k0Coil, out km1Coil);

            new Generate().Connections(project);
            new ConnectionService().PlaceConnectionDefinitionPoints(project, "", true);
            new Generate().Connections(project);

            // 触点映像整齐放置于蓝色 0V 母线 (y=76) 下方 y=67
            PlaceContactImage(k0Coil, 120, 67);
            PlaceContactImage(km1Coil, 240, 67);

            // 统一线号/相色后重算并执行 Standard 校验
            new Generate().Connections(project);
            new PrjMessagesCollection(project).Clear();
            new Check().VerifyProject(project, "Standard");

            int errs = 0, warns = 0;
            var it = new PrjMessagesCollection(project).GetPrjMsgEnumerator();
            while (it.MoveNext())
            {
                var pm = it.CurrentProjectMessage as ProjectMessage;
                string cat = pm == null ? "" : pm.GetCategory().ToString();
                if (cat == "Error") errs++;
                else if (cat == "Warning") warns++;
            }
            Console.WriteLine("BUILD DONE | Pages=" + project.Pages.Length + " | Errors=" + errs + " | Warnings=" + warns);

            string draftPdf = Path.Combine(qaDir, "draft.pdf");
            new Export().PdfProject(project, "", draftPdf, Export.DegreeOfColor.Color, false, "zh_CN", false);
            Console.WriteLine("DRAFT PDF: " + draftPdf);
        }
        finally
        {
            project.Close();
        }
    }
}
