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

using RuntimeSpy.Extensions.HelpViewer.Core;
using RuntimeSpy.Extensions.HelpViewer.Core.Chm;
using RuntimeSpy.Extensions.HelpViewer.Core.Hlp;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;

namespace RuntimeSpy.Extensions.HelpViewer.Example {
    /// <summary>
    /// The commands of the example program. This is a host-side tool, so unlike the library it reads
    /// and writes the host file system.
    /// </summary>
    static class Commands {
        public static void PrintUsage() {
            Console.WriteLine("RuntimeSpy help file tool - reads and writes .chm and .hlp files");
            Console.WriteLine();
            Console.WriteLine("usage:");
            Console.WriteLine("  helpview info <file>                  title, table of contents and index");
            Console.WriteLine("  helpview list <file>                  every file stored in the help file");
            Console.WriteLine("  helpview extract <file> <dir>         extract every file (.hlp: internal files and topic text)");
            Console.WriteLine("  helpview page <file> [<path>] <out>   render one page (default: home page) as standalone HTML");
            Console.WriteLine("  helpview dump <file.hlp>              print every topic as text");
            Console.WriteLine("  helpview verify <file>...             decode every file and topic, reporting errors");
            Console.WriteLine("  helpview repack <in.chm> <out.chm>    rewrite a CHM with the writer and compare the result");
            Console.WriteLine("  helpview demo <dir>                   write sample .chm and .hlp files and read them back");
        }

        static HelpDocument OpenDocument(string path) => HelpDocument.Open(File.OpenRead(path));

        public static void Info(string path) {
            using (HelpDocument document = OpenDocument(path)) {
                Console.WriteLine($"Format:  {document.Format}");
                Console.WriteLine($"Title:   {document.Title}");
                Console.WriteLine($"Home:    {document.HomePath}");
                if (document is ChmHelpDocument chm) {
                    Console.WriteLine($"Locale:  0x{chm.File.Lcid:X4} ({chm.File.Encoding.WebName})");
                    Console.WriteLine($"Files:   {chm.File.Entries.Count(e => !e.IsDirectory)}");
                    Console.WriteLine($"Compiler: {chm.File.SystemInfo.CompilerVersion}");
                } else if (document is HlpHelpDocument hlp) {
                    HlpSystemInfo system = hlp.File.SystemInfo;
                    Console.WriteLine($"Version: {system.MajorVersion}.{system.MinorVersion}, flags {system.Flags}, compiled {system.GeneratedAt:u}");
                    Console.WriteLine($"Encoding: {hlp.File.Encoding.WebName}");
                    Console.WriteLine($"Copyright: {hlp.File.Copyright}");
                    Console.WriteLine($"Topics:  {hlp.File.Topics.Count}, fonts: {hlp.File.Fonts.Count}, keywords: {hlp.File.Keywords.Count}");
                }

                Console.WriteLine();
                Console.WriteLine($"Contents ({document.Contents.Count} top-level entries):");
                int shown = 0;
                foreach (HelpContentsNode node in document.Contents) {
                    PrintContents(node, 1, ref shown);
                }
                Console.WriteLine();
                Console.WriteLine($"Index ({document.Index.Count} keywords):");
                foreach (HelpIndexEntry entry in document.Index.Take(25)) {
                    Console.WriteLine($"  {entry.Keyword} -> {string.Join(", ", entry.Targets.Select(t => t.Value))}");
                }
                if (document.Index.Count > 25) {
                    Console.WriteLine("  ...");
                }
            }
        }

        static void PrintContents(HelpContentsNode node, int depth, ref int shown) {
            if (shown++ >= 40) {
                if (shown == 41) {
                    Console.WriteLine("  ...");
                }
                return;
            }
            Console.WriteLine($"{new string(' ', depth * 2)}{(node.Children.Count > 0 ? "+ " : "- ")}{node.Title}{(node.Path != null ? $"  [{node.Path}]" : string.Empty)}");
            foreach (HelpContentsNode child in node.Children) {
                PrintContents(child, depth + 1, ref shown);
            }
        }

        public static void List(string path) {
            using (HelpDocument document = OpenDocument(path)) {
                if (document is ChmHelpDocument chm) {
                    foreach (ChmDirectoryEntry entry in chm.File.Entries) {
                        Console.WriteLine($"{entry.Section} {entry.Offset,10} {entry.Length,10}  {entry.Name}");
                    }
                } else if (document is HlpHelpDocument hlp) {
                    foreach (string name in hlp.File.InternalFileNames.OrderBy(n => n, StringComparer.Ordinal)) {
                        Console.WriteLine($"{hlp.File.ReadInternalFile(name).Length,10}  {name}");
                    }
                }
            }
        }

        public static void Extract(string path, string directory) {
            Directory.CreateDirectory(directory);
            string root = Path.GetFullPath(directory);
            using (HelpDocument document = OpenDocument(path)) {
                int count = 0;
                if (document is ChmHelpDocument chm) {
                    foreach (ChmDirectoryEntry entry in chm.File.Entries.Where(e => !e.IsDirectory && e.Name.StartsWith("/", StringComparison.Ordinal))) {
                        WriteSafely(root, entry.Name.TrimStart('/'), chm.File.ReadAllBytes(entry));
                        count++;
                    }
                } else if (document is HlpHelpDocument hlp) {
                    foreach (string name in hlp.File.InternalFileNames) {
                        WriteSafely(root, "internal/" + name.Replace('|', '_'), hlp.File.ReadInternalFile(name));
                        count++;
                    }
                    foreach (HlpTopic topic in hlp.File.Topics) {
                        WriteSafely(root, $"topics/{topic.Index:D4}.html", System.Text.Encoding.UTF8.GetBytes(HlpHtmlRenderer.Render(hlp.File, topic)));
                        count++;
                    }
                }
                Console.WriteLine($"Extracted {count} files to {root}");
            }
        }

        static void WriteSafely(string root, string relative, byte[] data) {
            string target = Path.GetFullPath(Path.Combine(root, relative));
            if (!target.StartsWith(root, StringComparison.OrdinalIgnoreCase)) {
                Console.Error.WriteLine($"skipped '{relative}': it points outside the output folder");
                return;
            }
            Directory.CreateDirectory(Path.GetDirectoryName(target)!);
            File.WriteAllBytes(target, data);
        }

        public static void Page(string path, string? page, string output) {
            using (HelpDocument document = OpenDocument(path)) {
                string? target = page ?? document.HomePath;
                HelpPage? rendered = target == null ? null : document.GetPage(target);
                if (rendered == null) {
                    throw new FileNotFoundException($"The page '{target}' does not exist.");
                }
                File.WriteAllText(output, rendered.Html);
                Console.WriteLine($"Wrote '{rendered.Title}' ({rendered.Html.Length} characters) to {output}");
            }
        }

        public static void Dump(string path) {
            HlpFile file = HlpFile.Load(File.ReadAllBytes(path));
            Console.WriteLine($"{file.Title} - {file.Topics.Count} topics");
            foreach (HlpTopic topic in file.Topics) {
                Console.WriteLine();
                Console.WriteLine($"=== [{topic.Index}] {topic.Title}");
                foreach (HlpParagraph paragraph in topic.Paragraphs) {
                    string links = string.Join(" ", paragraph.Runs.Where(r => r.Link?.TargetTopicIndex != null)
                        .Select(r => $"<{r.Text.Trim()} -> {r.Link!.TargetTopicIndex}>"));
                    Console.WriteLine(paragraph.Text + (links.Length > 0 ? "   " + links : string.Empty));
                }
            }
        }

        public static bool Verify(IEnumerable<string> paths) {
            bool allGood = true;
            foreach (string path in paths) {
                Stopwatch watch = Stopwatch.StartNew();
                try {
                    using (HelpDocument document = OpenDocument(path)) {
                        if (document is ChmHelpDocument chm) {
                            long bytes = 0;
                            int files = 0;
                            foreach (ChmDirectoryEntry entry in chm.File.Entries.Where(e => !e.IsDirectory)) {
                                bytes += chm.File.ReadAllBytes(entry).Length;
                                files++;
                            }
                            int pages = 0;
                            foreach (HelpContentsNode node in document.Contents.SelectMany(Flatten).Where(n => n.Path != null)) {
                                if (document.GetPage(node.Path!) != null) {
                                    pages++;
                                }
                            }
                            Console.WriteLine($"OK   {Path.GetFileName(path)}: {files} files, {bytes:N0} bytes, {pages} TOC pages rendered, {document.Index.Count} keywords, {watch.ElapsedMilliseconds} ms");
                        } else if (document is HlpHelpDocument hlp) {
                            int links = hlp.File.Topics.SelectMany(t => t.Paragraphs).SelectMany(p => p.Runs).Count(r => r.Link?.TargetTopicIndex != null);
                            int characters = hlp.File.Topics.Sum(t => t.Text.Length);
                            foreach (HlpTopic topic in hlp.File.Topics) {
                                document.GetPage(HlpHtmlRenderer.GetTopicPath(topic.Index));
                            }
                            Console.WriteLine($"OK   {Path.GetFileName(path)}: v{hlp.File.SystemInfo.MajorVersion}.{hlp.File.SystemInfo.MinorVersion}, {hlp.File.Topics.Count} topics, {characters:N0} characters, {links} resolved links, {hlp.File.Keywords.Count} keywords, {hlp.File.UnparsedRecordCount} unparsed records, {watch.ElapsedMilliseconds} ms");
                        }
                    }
                } catch (Exception ex) when ((ex is InvalidDataException) || (ex is IOException)) {
                    allGood = false;
                    Console.WriteLine($"FAIL {Path.GetFileName(path)}: {ex.Message}");
                }
            }
            return allGood;
        }

        static IEnumerable<HelpContentsNode> Flatten(HelpContentsNode node) => new[] { node }.Concat(node.Children.SelectMany(Flatten));

        public static bool Repack(string input, string output) {
            using (ChmFile source = ChmFile.Open(File.OpenRead(input))) {
                ChmWriter writer = new() {
                    Lcid = source.Lcid,
                    Title = source.Title,
                    DefaultTopic = source.SystemInfo.DefaultTopic,
                    CompiledFileName = source.SystemInfo.CompiledFile
                };
                if (source.FindContentsFile() is string contents) {
                    writer.ContentsFileName = contents;
                }
                if (source.FindIndexFile() is string index) {
                    writer.IndexFileName = index;
                }
                List<ChmDirectoryEntry> copied = source.Entries
                    .Where(e => !e.IsDirectory && e.Name.StartsWith("/", StringComparison.Ordinal) && !e.Name.Equals(ChmFormatPaths.System, StringComparison.OrdinalIgnoreCase))
                    .ToList();
                foreach (ChmDirectoryEntry entry in copied) {
                    writer.AddFile(entry.Name, source.ReadAllBytes(entry), compress: entry.Section == 1);
                }

                Stopwatch watch = Stopwatch.StartNew();
                using (FileStream stream = File.Create(output)) {
                    writer.Save(stream);
                }
                Console.WriteLine($"Wrote {output} ({new FileInfo(output).Length:N0} bytes, source {new FileInfo(input).Length:N0} bytes) in {watch.ElapsedMilliseconds} ms");

                using (ChmFile result = ChmFile.Open(File.OpenRead(output))) {
                    int mismatches = 0;
                    foreach (ChmDirectoryEntry entry in copied) {
                        if (!result.TryGetEntry(entry.Name, out ChmDirectoryEntry? written) || !result.ReadAllBytes(written).AsSpan().SequenceEqual(source.ReadAllBytes(entry))) {
                            Console.WriteLine($"MISMATCH {entry.Name}");
                            mismatches++;
                        }
                    }
                    Console.WriteLine(mismatches == 0
                        ? $"All {copied.Count} files read back identical. Title '{result.Title}', default topic '{result.DefaultTopic}'."
                        : $"{mismatches} of {copied.Count} files differ.");
                    return mismatches == 0;
                }
            }
        }

        static class ChmFormatPaths {
            public const string System = "/#SYSTEM";
        }
    }
}
