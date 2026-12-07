using System.Text;

namespace PixelPipeline;

/// <summary>
/// 台帳（Pipeline/ledger.csv）。1行＝候補1つ。構想メモ 5-2 の「記録」。合格基準D1（制作時間）の実測に使う。
/// 道具が書くのは検査の欄と採否だけ。本人の分数、手で受け渡した回数、Claude Code の作業分数、備考は手で書く（道具は消さない）。
/// 文字コードは UTF-8（BOM付き。Excel で開いても文字化けしないため）。
/// </summary>
public sealed class Ledger
{
    public static readonly string[] Columns =
    {
        "注文", "候補", "日付", "依頼文の場所", "道具", "原案", "整形後", "検査の判定", "検査の数値", "警告",
        "Unity上の見え方", "採否", "本人の分数", "手で受け渡した回数", "Claude Codeの作業分数", "Codexの待ち秒", "備考",
    };

    readonly List<Dictionary<string, string>> _rows = new();
    List<string> _header = Columns.ToList();

    public static string PathOf(string root) => System.IO.Path.Combine(root, "Pipeline", "ledger.csv");

    public static Ledger Load(string root)
    {
        var l = new Ledger();
        string path = PathOf(root);
        if (!File.Exists(path)) return l;
        var lines = ParseCsv(File.ReadAllText(path, Encoding.UTF8));
        if (lines.Count == 0) return l;
        l._header = lines[0];
        foreach (var c in Columns) if (!l._header.Contains(c)) l._header.Add(c);
        for (int i = 1; i < lines.Count; i++)
        {
            if (lines[i].All(string.IsNullOrEmpty)) continue;
            var row = new Dictionary<string, string>();
            for (int k = 0; k < lines[0].Count; k++) row[lines[0][k]] = k < lines[i].Count ? lines[i][k] : "";
            l._rows.Add(row);
        }
        return l;
    }

    public Dictionary<string, string> Find(string order, string candidate) =>
        _rows.FirstOrDefault(r => r.GetValueOrDefault("注文") == order && r.GetValueOrDefault("候補") == candidate);

    public Dictionary<string, string> Add(string order, string candidate)
    {
        var row = new Dictionary<string, string> { ["注文"] = order, ["候補"] = candidate, ["採否"] = "未定" };
        _rows.Add(row);
        return row;
    }

    public IReadOnlyList<Dictionary<string, string>> Rows => _rows;

    /// <summary>列がなければ、右端に足す（2026-12-07 Phase 2 建物と設備：本人の選択の分数などを足すため）。</summary>
    public void EnsureColumn(string name)
    {
        if (!_header.Contains(name)) _header.Add(name);
    }

    public void Save(string root)
    {
        var sb = new StringBuilder();
        sb.AppendLine(string.Join(",", _header.Select(Escape)));
        foreach (var r in _rows) sb.AppendLine(string.Join(",", _header.Select(h => Escape(r.GetValueOrDefault(h) ?? ""))));
        File.WriteAllText(PathOf(root), sb.ToString(), new UTF8Encoding(true));
    }

    static string Escape(string s)
    {
        if (s == null) return "";
        if (s.IndexOfAny(new[] { ',', '"', '\n', '\r' }) < 0) return s;
        return "\"" + s.Replace("\"", "\"\"") + "\"";
    }

    static List<List<string>> ParseCsv(string text)
    {
        var rows = new List<List<string>>();
        var row = new List<string>();
        var cell = new StringBuilder();
        bool quoted = false;
        for (int i = 0; i < text.Length; i++)
        {
            char ch = text[i];
            if (quoted)
            {
                if (ch == '"')
                {
                    if (i + 1 < text.Length && text[i + 1] == '"') { cell.Append('"'); i++; }
                    else quoted = false;
                }
                else cell.Append(ch);
                continue;
            }
            switch (ch)
            {
                case '"': quoted = true; break;
                case ',': row.Add(cell.ToString()); cell.Clear(); break;
                case '\r': break;
                case '\n': row.Add(cell.ToString()); cell.Clear(); rows.Add(row); row = new List<string>(); break;
                case '﻿': break;
                default: cell.Append(ch); break;
            }
        }
        if (cell.Length > 0 || row.Count > 0) { row.Add(cell.ToString()); rows.Add(row); }
        return rows;
    }
}
