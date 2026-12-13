// Copyright (C) 2023-2026, RuntimeSpy
//
//  This file is part of RuntimeSpy.
//
//  RuntimeSpy is free software: you can redistribute it and/or modify
//  it under the terms of the GNU General Public License as published by
//  the Free Software Foundation, either version 3 of the License, or
//  (at your option) any later version.
//
//  RuntimeSpy is distributed in the hope that it will be useful,
//  but WITHOUT ANY WARRANTY, without even the implied warranty of
//  MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the
//  GNU General Public License for more details.
//
//  You should have received a copy of the GNU General Public License
//  along with RuntimeSpy. If not, see <https://www.gnu.org/licenses/>.
//

using RuntimeSpy.Extensions.HelpViewer.Core.Chm;
using RuntimeSpy.Extensions.HelpViewer.Core.Chm.Sitemap;
using RuntimeSpy.Extensions.HelpViewer.Core.Hlp;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;

namespace RuntimeSpy.Extensions.HelpViewer.Example {
    /// <summary>
    /// Writes sample help files with the writers and checks that the readers get the same content back.
    /// </summary>
    static class SampleHelp {
        // A 2x2 red GIF.
        const string PixelGif = "R0lGODlhAgACAIAAAP8AAAAAACH5BAAAAAAALAAAAAACAAIAAAIChF8AOw==";

        public static bool Run(string directory) {
            Directory.CreateDirectory(directory);
            bool ok = WriteChm(Path.Combine(directory, "sample.chm"), stress: false);
            ok &= WriteChm(Path.Combine(directory, "stress.chm"), stress: true);
            ok &= WriteHlp(Path.Combine(directory, "sample.hlp"), stress: false);
            ok &= WriteHlp(Path.Combine(directory, "stress.hlp"), stress: true);
            Console.WriteLine(ok ? "All samples read back correctly." : "Some samples did not read back correctly.");
            return ok;
        }

        static string Page(string title, string body) =>
            "<html><head><title>" + title + "</title><link rel=\"stylesheet\" href=\"/style.css\"></head><body><h1>" + title + "</h1>" + body + "</body></html>";

        static bool WriteChm(string path, bool stress) {
            ChmWriter writer = new() {
                Title = stress ? "RuntimeSpy CHM stress test" : "RuntimeSpy Sample Help",
                DefaultTopic = "index.htm",
                CompiledFileName = Path.GetFileNameWithoutExtension(path)
            };
            writer.AddTextFile("style.css", "body { font-family: Verdana, sans-serif; } h1 { color: #003399; } .pic { background: url(images/pixel.gif); }");
            writer.AddFile("images/pixel.gif", Convert.FromBase64String(PixelGif));
            writer.AddTextFile("index.htm", Page("Welcome", "<p>This file was written by the RuntimeSpy CHM writer.</p><p><a href=\"topics/intro.htm\">Introduction</a> | <a href=\"topics/details.htm#second\">Details, second part</a></p><img src=\"images/pixel.gif\" width=\"32\" height=\"32\">"));
            writer.AddTextFile("topics/intro.htm", Page("Introduction", "<p>Pages live in an LZX-compressed section. <a href=\"../index.htm\">Back</a>.</p>"));
            writer.AddTextFile("topics/details.htm", Page("Details", "<p>First part.</p>" + string.Concat(Enumerable.Repeat("<p>Filler paragraph to make the page scroll.</p>", 40)) + "<h2 id=\"second\">Second part</h2><p>Anchors work too.</p>"));
            writer.AddFile("readme.txt", Encoding.ASCII.GetBytes("Stored uncompressed in section 0."), compress: false);

            ChmSitemapDocument toc = new();
            toc.Properties.Add(new KeyValuePair<string, string>("ImageType", "Folder"));
            ChmSitemapEntry book = new("Topics", null);
            book.Children.Add(new ChmSitemapEntry("Introduction", "topics/intro.htm"));
            book.Children.Add(new ChmSitemapEntry("Details", "topics/details.htm"));
            toc.Entries.Add(new ChmSitemapEntry("Welcome", "index.htm"));
            toc.Entries.Add(book);

            ChmSitemapDocument index = new();
            index.Entries.Add(new ChmSitemapEntry("anchor", "topics/details.htm#second"));
            index.Entries.Add(new ChmSitemapEntry("introduction", "topics/intro.htm"));
            index.Entries.Add(new ChmSitemapEntry("welcome", "index.htm"));

            Dictionary<string, byte[]> expected = new(StringComparer.OrdinalIgnoreCase);
            if (stress) {
                // Enough files for several directory chunks (and so an index chunk), and enough data
                // for many LZX frames and reset intervals, including incompressible data.
                Random random = new(12345);
                ChmSitemapEntry generated = new("Generated pages", null);
                for (int i = 0; i < 600; i++) {
                    StringBuilder body = new();
                    for (int p = 0; p < 1 + (i % 7); p++) {
                        body.Append("<p>Paragraph ").Append(p).Append(" of generated page ").Append(i).Append(": ");
                        for (int w = 0; w < 30; w++) {
                            body.Append(Words[random.Next(Words.Length)]).Append(' ');
                        }
                        body.Append("</p>");
                    }
                    string name = $"generated/section{i / 100}/Page_{i:D4}.htm";
                    writer.AddTextFile(name, Page($"Generated page {i}", body.ToString()));
                    generated.Children.Add(new ChmSitemapEntry($"Generated page {i}", name));
                }
                toc.Entries.Add(generated);
                byte[] noise = new byte[300_000];
                random.NextBytes(noise);
                writer.AddFile("data/noise.bin", noise);
                writer.AddFile("data/zeros.bin", new byte[200_000]);
            }
            writer.TableOfContents = toc;
            writer.Index = index;

            using (FileStream stream = File.Create(path)) {
                writer.Save(stream);
            }

            using (ChmFile file = ChmFile.Open(File.OpenRead(path))) {
                int checkedFiles = 0;
                bool ok = file.Title == writer.Title && file.DefaultTopic == "/index.htm";
                foreach (string name in writer.Files) {
                    checkedFiles++;
                    if (!file.Contains(name)) {
                        Console.WriteLine($"  missing {name}");
                        ok = false;
                    }
                }
                ChmSitemapDocument? readToc = file.ReadTableOfContents();
                ok &= readToc != null && readToc.Flatten().Count() == toc.Flatten().Count();
                ok &= file.ReadIndex()?.Entries.Count == 3;
                ok &= file.ReadAllText("topics/intro.htm").Contains("LZX-compressed", StringComparison.Ordinal);
                if (stress) {
                    ok &= file.ReadAllBytes("data/zeros.bin").All(b => b == 0);
                }
                Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {path}: {new FileInfo(path).Length:N0} bytes, {checkedFiles} files, {readToc?.Flatten().Count()} TOC entries");
                return ok;
            }
        }

        static readonly string[] Words = {
            "virtual", "machine", "register", "stack", "heap", "thread", "module", "export", "import", "section",
            "compiler", "decompiler", "window", "message", "handle", "process", "debugger", "breakpoint", "symbol", "assembly"
        };

        static bool WriteHlp(string path, bool stress) {
            HlpWriter writer = new() {
                Title = stress ? "RuntimeSpy WinHelp stress test" : "RuntimeSpy Sample WinHelp",
                Copyright = "Copyright (c) 2023-2026, RuntimeSpy and Contributors",
                ContentsContext = "IDH_CONTENTS"
            };

            HlpTopic contents = new("Contents", "IDH_CONTENTS");
            contents.Keywords.Add("contents");
            contents.Paragraphs.Add(new HlpParagraph(new HlpRun("RuntimeSpy Sample Help", 3)) { Alignment = HlpAlignment.Center });
            contents.Paragraphs.Add(new HlpParagraph(
                new HlpRun("Start with "),
                new HlpRun("Getting Started", 0, HlpLink.JumpTo("IDH_START")),
                new HlpRun(", or see what a "),
                new HlpRun("popup", 0, HlpLink.PopupOf("IDH_POPUP")),
                new HlpRun(" looks like.")));
            contents.Paragraphs.Add(new HlpParagraph(new HlpRun("Line one\nLine two\tafter a tab", 4)));

            HlpTopic start = new("Getting Started", "IDH_START");
            start.Keywords.Add("getting started");
            start.Keywords.Add("introduction");
            start.Paragraphs.Add(new HlpParagraph(new HlpRun("Getting Started", 3)));
            start.Paragraphs.Add(new HlpParagraph(new HlpRun("Bold text", 1), new HlpRun(" and "), new HlpRun("italic text", 2), new HlpRun(".")));
            start.Paragraphs.Add(new HlpParagraph(new HlpRun("Back to "), new HlpRun("Contents", 0, HlpLink.JumpTo("IDH_CONTENTS"))));

            HlpTopic popup = new("A popup", "IDH_POPUP");
            popup.Paragraphs.Add(new HlpParagraph(new HlpRun("This topic is shown as a popup.")));
            writer.Topics.Add(contents);
            writer.Topics.Add(start);
            writer.Topics.Add(popup);

            if (stress) {
                Random random = new(54321);
                for (int i = 0; i < 400; i++) {
                    HlpTopic topic = new($"Generated topic {i}", $"IDH_GEN_{i}");
                    topic.Keywords.Add($"generated {i % 37}");
                    for (int p = 0; p < 1 + (i % 9); p++) {
                        StringBuilder text = new();
                        for (int w = 0; w < 25 + (p * 10); w++) {
                            text.Append(Words[random.Next(Words.Length)]).Append(' ');
                        }
                        topic.Paragraphs.Add(new HlpParagraph(
                            new HlpRun(text.ToString(), p % 3),
                            new HlpRun("next", 0, HlpLink.JumpTo($"IDH_GEN_{(i + 1) % 400}"))));
                    }
                    writer.Topics.Add(topic);
                }
            }

            using (FileStream stream = File.Create(path)) {
                writer.Save(stream);
            }

            HlpFile file = HlpFile.Load(File.ReadAllBytes(path));
            bool ok = (file.Title == writer.Title) && (file.Topics.Count == writer.Topics.Count) && (file.UnparsedRecordCount == 0);
            for (int i = 0; ok && (i < writer.Topics.Count); i++) {
                HlpTopic written = writer.Topics[i];
                HlpTopic read = file.Topics[i];
                ok &= read.Title == written.Title;
                ok &= read.Text == written.Text;
                ok &= file.FindTopicByContext(written.ContextNames[0])?.Index == i;
                List<HlpLink> writtenLinks = written.Paragraphs.SelectMany(p => p.Runs).Where(r => r.Link != null).Select(r => r.Link!).ToList();
                List<HlpLink> readLinks = read.Paragraphs.SelectMany(p => p.Runs).Where(r => r.Link != null).Select(r => r.Link!).ToList();
                ok &= writtenLinks.Count == readLinks.Count;
                for (int l = 0; ok && (l < writtenLinks.Count); l++) {
                    ok &= readLinks[l].Kind == writtenLinks[l].Kind;
                    ok &= readLinks[l].TargetTopicIndex == file.FindTopicByContext(writtenLinks[l].ContextName!)?.Index;
                }
                if (!ok) {
                    Console.WriteLine($"  topic {i} differs: '{read.Title}' / '{read.Text}'");
                }
            }
            ok &= file.ContentsTopic?.Index == 0;
            ok &= file.Keywords.Any(k => k.Text == "introduction" && k.TopicIndexes.SequenceEqual(new[] { 1 }));
            ok &= file.Fonts.Count == writer.Fonts.Count && file.Fonts[1].Bold && file.Fonts[4].FaceName == "Courier New";
            Console.WriteLine($"{(ok ? "OK  " : "FAIL")} {path}: {new FileInfo(path).Length:N0} bytes, {file.Topics.Count} topics, {file.Keywords.Count} keywords, |TOPIC {file.ReadInternalFile("|TOPIC").Length:N0} bytes");
            return ok;
        }
    }
}
