# 器件级 PDF 核验

1. **先定目标、再看链接。** 用批准版图纸或还原工程记录源、目标器件和目标区域；不能把 PDF 实际链接地址抄成预期。页码用最终 PDF 内从 1 开始的序号，并在发版表另记印刷页号。只用未旋转、单位为 point（1/72 英寸）的 PDF 原始用户坐标，左下方向为横纵正向；不得照抄屏幕像素或从左上角量得的值。目标区域应足够窄，不得把同页邻近器件一起框进去。
2. **锁定要交付的 PDF。** 在批准表加此文件的 SHA-256。对应图号与修订另做 EPLAN 和页清单核对；这个哈希不是修订验证。一个表可含多个链接，每条至少保留如下字段：
   ```json
   {"revision":"R1","pdf_sha256":"替换为最终文件哈希","links":[
     {"source_page":1,"source_device":"-KA1 辅助触点","source_point":[120,360],
      "target_page":2,"target_device":"-KA1 线圈","target_region":[100,280,180,315]}
   ]}
   ```
3. **解析真实 PDF。** 在具备 Python 和 pypdf 的环境，从安装目录运行 `python scripts/pdf_object_gate.py approved-links.json final.pdf`。PASS 仅证明批准点击点有唯一内部链接，且 PDF 的锚点落入预先批准的目标区域；脚本不识别 CAD 器件语义。FAIL（退出 2）先修源图或导出；UNVERIFIED（退出 2）不能算过，例如只含页级 Fit 跳转、重叠注释、坐标不明或格式不支持。图面或 PDF 更新后重新导出、重算哈希、重跑。
4. **用客户约定的查看器实际点击。** 从交付包打开 PDF，点源器件标注中心，确认到的是指定器件和区域，不只看页号。记查看器版本、目标器件、是否明确定位、证据和未测项。没有实点证据标为“查看器未验证”，不要把脚本 PASS 升格为交付通过。
5. **版面单独卡关。** 检查图框边缘、器件/线号重叠。若要修，先移标签或更换已验证等价图框，保留器件与电气连接；重跑版面检测、还原、页清单并逐项核对前后差异。不移除文字、不关闭检查器；例外须记录并由明确的验收依据支持。


## EPLAN 2022.0.3 原生 PDF 的器件标记

- 原生导出的链接可能是标准的整页 `/Fit` 加后续器件标记动作。只看首个目的类型会漏掉器件标记。对已确认是 EPLAN 2022.0.3 导出且同意使用该模式的 PDF，可运行 `python scripts/pdf_object_gate.py approved-links.json final.pdf --eplan-2022-marker`。
- 此模式**不执行 PDF 内的任何脚本**。它要求已验证的文档标记函数、唯一且格式严格的标记调用、与标准内部跳转一致的目标页，以及完全落在批准器件范围内的标记矩形。其他版本或不同导出方案不猜，返回 UNVERIFIED。不能用覆盖多个器件的大矩形代替批准范围。
- 批准表的点位和范围须来自工程图面或独立复核；禁止用链接脚本的输出反填批准表。以错误同页器件作为反例演练，不把“同页”当通过。
- 标记坐标 PASS 仍不是查看器验收。打开原 PDF，在目标阅读器和正常安全设置下逐项点验，记录版本、源、页、目标器件及标记是否出现。只翻页、没有器件定位则不能给查看器 PASS。不得要求降低安全设置，也不要为了过关改写、签发或转换客户 PDF。
- 官方依据：[EPLAN 2022 export 动作](https://www.eplan.help/en-us/Infoportal/Content/Plattform/2022/Content/htm/availableactions_o_export.htm)；[EPLAN PDF 跳转与标记说明](https://www.eplan.help/en-us/Infoportal/Content/Plattform/2026/Content/htm/pdfexportgui_k_grundlagen.htm)。参数是否起效以最终 PDF 和实际查看器为准。

## 可选：为已批准跳转生成独立阅图副本

只有用户明确需要另存阅图版时才做。该副本不替代 EPLAN 原始 PDF 或签发版。工具要求原件 SHA-256、源点击位置和独立批准的目标范围；已知 PDF/A、加密、签名和表单拒绝处理。永不覆盖现有文件，不批量猜目标，不允许多条链接共用未经批准的点。

```text
python scripts/create_pdf_viewer_copy.py approved-links.json final.pdf review-viewer-copy.pdf --acknowledge-viewing-copy --eplan-2022-marker
```

只把批准的链接改成标准 PDF 坐标跳转（`/XYZ`）；新增跳转本身不依靠 JavaScript。原文件和未改的动作保留，原稿中原有的其他 JavaScript 也不会被清理，因此阅图版不是消毒或无脚本副本。实际工具确认绘图流、图幅和注释数不变，发给别人前仍须逐页比对，核验目标查看器是否确实定位，并给副本独立命名。原生 PDF 未定位的结果仍然照实记录。

### 生成后必须从最终包验收阅图副本

用同一份独立批准表（保留**原 PDF** 的 SHA-256，不改成副本哈希）运行：

```text
python scripts/pdf_object_gate.py approved-links.json review-viewer-copy.pdf --source-pdf final.pdf --eplan-2022-marker
```

如果原 PDF 不需要 EPLAN 2022 标记配置，省掉最后那个选项。此模式验证原 PDF 的哈希、原跳转、视窗左上角/缩放/目标页、画面内容流与有效页框，以及未批准的链接是否被改变。视窗左上角不是器件坐标，不用旧版器件锚点规则验阅图副本。仍须在约定的查看器实点，记录实际显示的器件；不能因静态通过就签全部图纸。原生 PDF 仍沿用单独的原生验收标准；阅图副本不替代签发件。
