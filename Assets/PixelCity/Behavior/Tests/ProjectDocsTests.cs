using System;
using System.IO;
using System.Linq;
using System.Text.RegularExpressions;
using NUnit.Framework;

namespace PixelCity.Behavior.Tests
{
    /// <summary>
    /// 2026-12-20（指示：Phase 2 陸上競技場 その3c-3 の「始める前に」。本人の決定と許可）：`CLAUDE.md` の点検。
    /// ① 「作る前に読む文書」の表に書いたファイルが、実際にあること。② `CLAUDE.md` が 120行を超えていないこと（「この文書の保ち方」）。
    /// </summary>
    public class ProjectDocsTests
    {
        static string Root => Path.GetFullPath(Path.Combine(UnityEngine.Application.dataPath, ".."));
        static string[] ClaudeMd => File.ReadAllLines(Path.Combine(Root, "CLAUDE.md"));

        /// <summary>表の「読む文書」の列にある `…` の中の、ファイルの場所。</summary>
        public static string[] ReadFirstFiles(string[] lines)
        {
            int s = Array.FindIndex(lines, l => l.StartsWith("## 作る前に読む文書"));
            if (s < 0) return new string[0];
            var rows = lines.Skip(s + 1).TakeWhile(l => !l.StartsWith("## ")).Where(l => l.TrimStart().StartsWith("|")).ToList();
            return rows.Skip(2) // 見出しの行と、区切りの行
                .Select(r => r.Split('|')).Where(c => c.Length > 2)
                .SelectMany(c => Regex.Matches(c[2], "`([^`]+)`").Cast<Match>().Select(m => m.Groups[1].Value.Trim()))
                .ToArray();
        }

        [Test]
        public void ClaudeMd_ReadFirstTable_FilesExist()
        {
            var files = ReadFirstFiles(ClaudeMd);
            Assert.Greater(files.Length, 0, "「作る前に読む文書」の表が見つからない");
            var missing = files.Where(f => !File.Exists(Path.Combine(Root, f))).ToList();
            Assert.IsEmpty(missing, "表に書いたのに、ないファイル：" + string.Join("、", missing));
        }

        [Test]
        public void ClaudeMd_AtMost120Lines()
        {
            int n = ClaudeMd.Length;
            Assert.LessOrEqual(n, 120, $"CLAUDE.md が {n} 行（120行まで）");
        }
    }
}
