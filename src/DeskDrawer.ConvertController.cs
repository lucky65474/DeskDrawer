using System;
using System.Collections.Generic;
using System.IO;
using System.Windows.Controls;

sealed class ConvertController
{
    readonly IConvertHost _h;
    internal ConvertController(IConvertHost h) { _h = h; }

    internal ContextMenu MakeConvertMenu(List<FileItem> items)
    {
        ContextMenu cm = Ui.NewMenu();
        int nWord = 0, nJpg = 0, nPng = 0;
        for (int i = 0; i < items.Count; i++)
        {
            FileItem it = items[i];
            if (it == null || it.Virtual != null || it.IsDir) continue;
            if (FileConverter.WordConversionEnabled && FileConverter.Supports(it.Path, "pdf")) nWord++;
            if (FileConverter.Supports(it.Path, "jpg")) nJpg++;
            if (FileConverter.Supports(it.Path, "png")) nPng++;
        }
        if (nWord > 0)
        {
            List<FileItem> a = new List<FileItem>(items);
            _h.AddMenuItem(cm, "Word 文档 → PDF" + (nWord > 1 ? "（" + nWord + " 项）" : ""), delegate { StartConvert(a, "pdf"); });
        }
        if (nJpg > 0)
        {
            List<FileItem> a = new List<FileItem>(items);
            _h.AddMenuItem(cm, "图片 → JPG" + (nJpg > 1 ? "（" + nJpg + " 项）" : ""), delegate { StartConvert(a, "jpg"); });
        }
        if (nPng > 0)
        {
            List<FileItem> a = new List<FileItem>(items);
            _h.AddMenuItem(cm, "图片 → PNG" + (nPng > 1 ? "（" + nPng + " 项）" : ""), delegate { StartConvert(a, "png"); });
        }
        _h.ArmMenu(cm);
        return cm;
    }

    internal void StartConvert(List<FileItem> items, string op)
    {
        if (op == "pdf" && !FileConverter.WordConversionEnabled) { _h.ShowToast("Word → PDF 已停用"); return; }
        List<string> paths = new List<string>();
        for (int i = 0; i < items.Count; i++)
        {
            FileItem it = items[i];
            if (it == null || it.Virtual != null || it.IsDir) continue;
            if (FileConverter.Supports(it.Path, op) && FileConverter.CanConvert(it.Path)) paths.Add(it.Path);
        }
        if (paths.Count == 0) { _h.ShowToast("没有可转换的文件"); return; }
        string label = op == "pdf" ? "Word → PDF" : ("图片 → " + op.ToUpperInvariant());
        _h.RunJob(label, "convert", delegate
        {
            int ok = 0, fail = 0;
            string firstErr = "";
            for (int i = 0; i < paths.Count; i++)
            {
                string dst = null, err = "";
                _h.PostProgress(label + " " + (i + 1) + "/" + paths.Count + " · " + Path.GetFileName(paths[i]), (i * 100.0) / paths.Count);
                bool good = op == "pdf" ? FileConverter.WordToPdf(paths[i], out dst, out err) : FileConverter.ImageTo(paths[i], op, out dst, out err);
                if (good)
                {
                    ok++;
                    Log.Write("convert ok " + op + " " + paths[i] + " -> " + dst);
                }
                else
                {
                    fail++;
                    if (firstErr.Length == 0) firstErr = err ?? "";
                    Log.Write("convert fail " + op + " " + paths[i] + " : " + (err ?? ""));
                }
            }
            _h.ProgFinal = label + (fail == 0 ? "：完成 " + ok + " 项" : "：成功 " + ok + " 项，失败 " + fail + " 项" + (firstErr.Length > 0 ? "（" + firstErr + "）" : ""));
            Log.Write("convert done op=" + op + " ok=" + ok + " fail=" + fail);
            string msg = _h.ProgFinal;
            try { _h.Dispatcher.BeginInvoke(new Action(delegate { _h.ShowToast(msg); })); }
            catch (Exception __ex) { Log.Swallow(__ex); }
        });
    }
}
