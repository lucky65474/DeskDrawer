using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Runtime.InteropServices;
using System.Text;
using System.Threading;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using System.Windows.Media.Imaging;
using Sh = System.Windows.Shapes;
using System.Windows.Threading;
using Microsoft.Win32;
using D = System.Drawing;
using D2 = System.Drawing.Drawing2D;
using DI = System.Drawing.Imaging;
using WF = System.Windows.Forms;


// —— 新建空白 Office 文档：手写最小合法 OOXML（python-docx / openpyxl / python-pptx 均已验证可打开） ——
static class Docs
{
    const string NSR = "http://schemas.openxmlformats.org/officeDocument/2006/relationships";
    const string NSPKG = "http://schemas.openxmlformats.org/package/2006/relationships";
    const string CT = "application/vnd.openxmlformats-officedocument";
    const string CTX = "http://schemas.openxmlformats.org/package/2006/content-types";
    const string HEAD = "<?xml version=\"1.0\" encoding=\"UTF-8\" standalone=\"yes\"?>";

    public static void Create(string path, string kind)
    {
        if (kind == "docx") Docx(path);
        else if (kind == "xlsx") Xlsx(path);
        else if (kind == "pptx") Pptx(path);
        else File.WriteAllText(path, "", new UTF8Encoding(false));
    }

    static void Put(ZipArchive zip, string name, string text)
    {
        ZipArchiveEntry e = zip.CreateEntry(name, CompressionLevel.Optimal);
        byte[] b = new UTF8Encoding(false).GetBytes(text);
        using (Stream s = e.Open()) { s.Write(b, 0, b.Length); }
    }

    static void Docx(string path)
    {
        using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            Put(zip, "[Content_Types].xml",
                HEAD + "<Types xmlns=\"" + CTX + "\">"
                + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
                + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                + "<Override PartName=\"/word/document.xml\" ContentType=\"" + CT + ".wordprocessingml.document.main+xml\"/>"
                + "</Types>");
            Put(zip, "_rels/.rels",
                HEAD + "<Relationships xmlns=\"" + NSPKG + "\">"
                + "<Relationship Id=\"rId1\" Type=\"" + NSR + "/officeDocument\" Target=\"word/document.xml\"/>"
                + "</Relationships>");
            Put(zip, "word/document.xml",
                HEAD + "<w:document xmlns:w=\"http://schemas.openxmlformats.org/wordprocessingml/2006/main\">"
                + "<w:body><w:p/><w:sectPr>"
                + "<w:pgSz w:w=\"11906\" w:h=\"16838\"/>"
                + "<w:pgMar w:top=\"1440\" w:right=\"1800\" w:bottom=\"1440\" w:left=\"1800\" w:header=\"851\" w:footer=\"992\" w:gutter=\"0\"/>"
                + "</w:sectPr></w:body></w:document>");
        }
    }

    static void Xlsx(string path)
    {
        using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            Put(zip, "[Content_Types].xml",
                HEAD + "<Types xmlns=\"" + CTX + "\">"
                + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
                + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                + "<Override PartName=\"/xl/workbook.xml\" ContentType=\"" + CT + ".spreadsheetml.sheet.main+xml\"/>"
                + "<Override PartName=\"/xl/worksheets/sheet1.xml\" ContentType=\"" + CT + ".spreadsheetml.worksheet+xml\"/>"
                + "</Types>");
            Put(zip, "_rels/.rels",
                HEAD + "<Relationships xmlns=\"" + NSPKG + "\">"
                + "<Relationship Id=\"rId1\" Type=\"" + NSR + "/officeDocument\" Target=\"xl/workbook.xml\"/>"
                + "</Relationships>");
            Put(zip, "xl/workbook.xml",
                HEAD + "<workbook xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\" xmlns:r=\"" + NSR + "\">"
                + "<sheets><sheet name=\"Sheet1\" sheetId=\"1\" r:id=\"rId1\"/></sheets></workbook>");
            Put(zip, "xl/_rels/workbook.xml.rels",
                HEAD + "<Relationships xmlns=\"" + NSPKG + "\">"
                + "<Relationship Id=\"rId1\" Type=\"" + NSR + "/worksheet\" Target=\"worksheets/sheet1.xml\"/>"
                + "</Relationships>");
            Put(zip, "xl/worksheets/sheet1.xml",
                HEAD + "<worksheet xmlns=\"http://schemas.openxmlformats.org/spreadsheetml/2006/main\"><sheetData/></worksheet>");
        }
    }

    static void Pptx(string path)
    {
        const string NS_A = "http://schemas.openxmlformats.org/drawingml/2006/main";
        const string NS_P = "http://schemas.openxmlformats.org/presentationml/2006/main";
        string spTree =
            "<p:spTree><p:nvGrpSpPr><p:cNvPr id=\"1\" name=\"\"/><p:cNvGrpSpPr/><p:nvPr/></p:nvGrpSpPr>"
            + "<p:grpSpPr><a:xfrm><a:off x=\"0\" y=\"0\"/><a:ext cx=\"0\" cy=\"0\"/><a:chOff x=\"0\" y=\"0\"/><a:chExt cx=\"0\" cy=\"0\"/></a:xfrm></p:grpSpPr></p:spTree>";
        using (ZipArchive zip = ZipFile.Open(path, ZipArchiveMode.Create))
        {
            Put(zip, "[Content_Types].xml",
                HEAD + "<Types xmlns=\"" + CTX + "\">"
                + "<Default Extension=\"rels\" ContentType=\"application/vnd.openxmlformats-package.relationships+xml\"/>"
                + "<Default Extension=\"xml\" ContentType=\"application/xml\"/>"
                + "<Override PartName=\"/ppt/presentation.xml\" ContentType=\"" + CT + ".presentationml.presentation.main+xml\"/>"
                + "<Override PartName=\"/ppt/slides/slide1.xml\" ContentType=\"" + CT + ".presentationml.slide+xml\"/>"
                + "<Override PartName=\"/ppt/slideMasters/slideMaster1.xml\" ContentType=\"" + CT + ".presentationml.slideMaster+xml\"/>"
                + "<Override PartName=\"/ppt/slideLayouts/slideLayout1.xml\" ContentType=\"" + CT + ".presentationml.slideLayout+xml\"/>"
                + "<Override PartName=\"/ppt/theme/theme1.xml\" ContentType=\"application/vnd.openxmlformats-officedocument.theme+xml\"/>"
                + "</Types>");
            Put(zip, "_rels/.rels",
                HEAD + "<Relationships xmlns=\"" + NSPKG + "\">"
                + "<Relationship Id=\"rId1\" Type=\"" + NSR + "/officeDocument\" Target=\"ppt/presentation.xml\"/>"
                + "</Relationships>");
            Put(zip, "ppt/presentation.xml",
                HEAD + "<p:presentation xmlns:a=\"" + NS_A + "\" xmlns:r=\"" + NSR + "\" xmlns:p=\"" + NS_P + "\">"
                + "<p:sldMasterIdLst><p:sldMasterId id=\"2147483648\" r:id=\"rId1\"/></p:sldMasterIdLst>"
                + "<p:sldIdLst><p:sldId id=\"256\" r:id=\"rId2\"/></p:sldIdLst>"
                + "<p:sldSz cx=\"12192000\" cy=\"6858000\"/><p:notesSz cx=\"6858000\" cy=\"9144000\"/>"
                + "</p:presentation>");
            Put(zip, "ppt/_rels/presentation.xml.rels",
                HEAD + "<Relationships xmlns=\"" + NSPKG + "\">"
                + "<Relationship Id=\"rId1\" Type=\"" + NSR + "/slideMaster\" Target=\"slideMasters/slideMaster1.xml\"/>"
                + "<Relationship Id=\"rId2\" Type=\"" + NSR + "/slide\" Target=\"slides/slide1.xml\"/>"
                + "<Relationship Id=\"rId3\" Type=\"" + NSR + "/theme\" Target=\"theme/theme1.xml\"/>"
                + "</Relationships>");
            Put(zip, "ppt/slides/slide1.xml",
                HEAD + "<p:sld xmlns:a=\"" + NS_A + "\" xmlns:r=\"" + NSR + "\" xmlns:p=\"" + NS_P + "\">"
                + "<p:cSld>" + spTree + "</p:cSld><p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sld>");
            Put(zip, "ppt/slides/_rels/slide1.xml.rels",
                HEAD + "<Relationships xmlns=\"" + NSPKG + "\">"
                + "<Relationship Id=\"rId1\" Type=\"" + NSR + "/slideLayout\" Target=\"../slideLayouts/slideLayout1.xml\"/>"
                + "</Relationships>");
            Put(zip, "ppt/slideMasters/slideMaster1.xml",
                HEAD + "<p:sldMaster xmlns:a=\"" + NS_A + "\" xmlns:r=\"" + NSR + "\" xmlns:p=\"" + NS_P + "\">"
                + "<p:cSld>" + spTree + "</p:cSld>"
                + "<p:clrMap bg1=\"lt1\" tx1=\"dk1\" bg2=\"lt2\" tx2=\"dk2\" accent1=\"accent1\" accent2=\"accent2\" accent3=\"accent3\" accent4=\"accent4\" accent5=\"accent5\" accent6=\"accent6\" hlink=\"hlink\" folHlink=\"folHlink\"/>"
                + "<p:sldLayoutIdLst><p:sldLayoutId id=\"2147483649\" r:id=\"rId1\"/></p:sldLayoutIdLst>"
                + "</p:sldMaster>");
            Put(zip, "ppt/slideMasters/_rels/slideMaster1.xml.rels",
                HEAD + "<Relationships xmlns=\"" + NSPKG + "\">"
                + "<Relationship Id=\"rId1\" Type=\"" + NSR + "/slideLayout\" Target=\"../slideLayouts/slideLayout1.xml\"/>"
                + "<Relationship Id=\"rId2\" Type=\"" + NSR + "/theme\" Target=\"../theme/theme1.xml\"/>"
                + "</Relationships>");
            Put(zip, "ppt/slideLayouts/slideLayout1.xml",
                HEAD + "<p:sldLayout xmlns:a=\"" + NS_A + "\" xmlns:r=\"" + NSR + "\" xmlns:p=\"" + NS_P + "\" type=\"blank\" preserve=\"1\">"
                + "<p:cSld name=\"Blank\">" + spTree + "</p:cSld>"
                + "<p:clrMapOvr><a:masterClrMapping/></p:clrMapOvr></p:sldLayout>");
            Put(zip, "ppt/slideLayouts/_rels/slideLayout1.xml.rels",
                HEAD + "<Relationships xmlns=\"" + NSPKG + "\">"
                + "<Relationship Id=\"rId1\" Type=\"" + NSR + "/slideMaster\" Target=\"../slideMasters/slideMaster1.xml\"/>"
                + "</Relationships>");
            Put(zip, "ppt/theme/theme1.xml",
                HEAD + "<a:theme xmlns:a=\"" + NS_A + "\" name=\"Office\"><a:themeElements>"
                + "<a:clrScheme name=\"Office\">"
                + "<a:dk1><a:sysClr val=\"windowText\" lastClr=\"000000\"/></a:dk1><a:lt1><a:sysClr val=\"window\" lastClr=\"FFFFFF\"/></a:lt1>"
                + "<a:dk2><a:srgbClr val=\"44546A\"/></a:dk2><a:lt2><a:srgbClr val=\"E7E6E6\"/></a:lt2>"
                + "<a:accent1><a:srgbClr val=\"4472C4\"/></a:accent1><a:accent2><a:srgbClr val=\"ED7D31\"/></a:accent2>"
                + "<a:accent3><a:srgbClr val=\"A5A5A5\"/></a:accent3><a:accent4><a:srgbClr val=\"FFC000\"/></a:accent4>"
                + "<a:accent5><a:srgbClr val=\"5B9BD5\"/></a:accent5><a:accent6><a:srgbClr val=\"70AD47\"/></a:accent6>"
                + "<a:hlink><a:srgbClr val=\"0563C1\"/></a:hlink><a:folHlink><a:srgbClr val=\"954F72\"/></a:folHlink>"
                + "</a:clrScheme>"
                + "<a:fontScheme name=\"Office\"><a:majorFont><a:latin typeface=\"Calibri Light\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:majorFont>"
                + "<a:minorFont><a:latin typeface=\"Calibri\"/><a:ea typeface=\"\"/><a:cs typeface=\"\"/></a:minorFont></a:fontScheme>"
                + "<a:fmtScheme name=\"Office\">"
                + "<a:fillStyleLst><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>"
                + "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill></a:fillStyleLst>"
                + "<a:lnStyleLst><a:ln><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill></a:ln>"
                + "<a:ln><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill></a:ln>"
                + "<a:ln><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill></a:ln></a:lnStyleLst>"
                + "<a:effectStyleLst><a:effectStyle><a:effectLst/></a:effectStyle>"
                + "<a:effectStyle><a:effectLst/></a:effectStyle><a:effectStyle><a:effectLst/></a:effectStyle></a:effectStyleLst>"
                + "<a:bgFillStyleLst><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill>"
                + "<a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill><a:solidFill><a:schemeClr val=\"phClr\"/></a:solidFill></a:bgFillStyleLst>"
                + "</a:fmtScheme></a:themeElements></a:theme>");
        }
    }
}
