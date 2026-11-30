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

using System.Buffers.Binary;
using Zio;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // Directory searches: FindFirstFile(Ex), FindNextFile and FindClose.
    //
    // A search lists the directory's matching names when it starts, sorted case-insensitively
    // as NTFS does, with "." and ".." first in a directory that isn't a drive's root. Entries
    // deleted while the search runs are skipped; entries added aren't seen. Each entry's
    // attributes and size are read when FindNextFile reaches it.
    //
    // The last path component is the pattern: '*' matches any run of characters and '?' one
    // character, case-insensitively unless FIND_FIRST_EX_CASE_SENSITIVE. As on Windows, "*.*"
    // matches every name, and a pattern ending in ".*" also matches names without that dot
    // ("name.*" finds "name"). Short (8.3) names don't exist: cAlternateFileName is always empty.
    //
    // The names a process's open searches hold together are capped (MaxFindEntries), so a
    // program can't use up host memory by starting searches without closing them.
    public partial class WindowsMethods {
        private const uint ERROR_NO_MORE_FILES = 18;

        // FINDEX_INFO_LEVELS.
        private const int FindExInfoStandard = 0;
        private const int FindExInfoBasic = 1;

        // FINDEX_SEARCH_OPS.
        private const int FindExSearchNameMatch = 0;
        private const int FindExSearchLimitToDirectories = 1;
        private const int FindExSearchLimitToDevices = 2;

        // dwAdditionalFlags.
        private const uint FIND_FIRST_EX_CASE_SENSITIVE = 0x1;
        private const uint FIND_FIRST_EX_LARGE_FETCH = 0x2;
        private const uint FIND_FIRST_EX_ON_DISK_ENTRIES_ONLY = 0x4;

        /// <summary>
        /// sizeof(WIN32_FIND_DATAW), the same for 32-bit and 64-bit programs.
        /// </summary>
        private const int FindDataSize = 592;
        private const int FindDataFileNameOffset = 44;
        private const int FindDataFileNameChars = 260;

        /// <summary>
        /// The most names a process's open searches can hold together.
        /// </summary>
        private const int MaxFindEntries = 16384;

        /// <summary>
        /// How many names the process's open searches hold.
        /// </summary>
        private int findEntryCount;

        /// <summary>
        /// Starts a search of a directory, as FindFirstFileExW with the standard info level.
        /// </summary>
        /// <param name="lpFileName">The directory and a pattern, such as <c>C:\Dir\*.txt</c>.</param>
        /// <param name="lpFindFileData">Receives the first match, a WIN32_FIND_DATAW.</param>
        /// <returns>A search handle for FindNextFileW and FindClose, or INVALID_HANDLE_VALUE with the last error set as by FindFirstFileExW.</returns>
        public ulong FindFirstFileW(ulong lpFileName, ulong lpFindFileData) {
            return FindFirstFileExW(lpFileName, FindExInfoStandard, lpFindFileData, FindExSearchNameMatch, 0, 0);
        }

        /// <summary>
        /// Starts a search of a directory.
        /// </summary>
        /// <param name="lpFileName">The directory and a pattern, such as <c>C:\Dir\*.txt</c>. The directory part can't have wildcards.</param>
        /// <param name="fInfoLevelId">FindExInfoStandard (0) or FindExInfoBasic (1); they're the same, since there are no short names.</param>
        /// <param name="lpFindFileData">Receives the first match, a WIN32_FIND_DATAW.</param>
        /// <param name="fSearchOp">
        /// FindExSearchNameMatch (0), or FindExSearchLimitToDirectories (1), which is only a
        /// hint and is ignored, as on NTFS. FindExSearchLimitToDevices (2) isn't supported.
        /// </param>
        /// <param name="lpSearchFilter">Must be NULL.</param>
        /// <param name="dwAdditionalFlags">
        /// FIND_FIRST_EX_CASE_SENSITIVE makes the pattern match case-sensitively.
        /// FIND_FIRST_EX_LARGE_FETCH and FIND_FIRST_EX_ON_DISK_ENTRIES_ONLY change nothing.
        /// </param>
        /// <returns>
        /// A search handle for FindNextFileW and FindClose, or INVALID_HANDLE_VALUE with the
        /// last error set: ERROR_FILE_NOT_FOUND if nothing matches, ERROR_PATH_NOT_FOUND if
        /// the directory doesn't exist, ERROR_INVALID_NAME for wildcards in the directory part,
        /// ERROR_INVALID_PARAMETER, ERROR_NOT_SUPPORTED, ERROR_NOACCESS if an argument isn't
        /// accessible, ERROR_NOT_ENOUGH_MEMORY if the open searches hold too many names, or
        /// ERROR_TOO_MANY_OPEN_FILES.
        /// </returns>
        public ulong FindFirstFileExW(ulong lpFileName, int fInfoLevelId, ulong lpFindFileData, int fSearchOp, ulong lpSearchFilter, uint dwAdditionalFlags) {
            const uint validFlags = FIND_FIRST_EX_CASE_SENSITIVE | FIND_FIRST_EX_LARGE_FETCH | FIND_FIRST_EX_ON_DISK_ENTRIES_ONLY;

            if (fInfoLevelId is not FindExInfoStandard and not FindExInfoBasic ||
                fSearchOp is < FindExSearchNameMatch or > FindExSearchLimitToDevices ||
                lpSearchFilter != 0 || (dwAdditionalFlags & ~validFlags) != 0) {
                SetLastError(ERROR_INVALID_PARAMETER);
                return INVALID_HANDLE_VALUE;
            }

            if (fSearchOp == FindExSearchLimitToDevices) {
                SetLastError(ERROR_NOT_SUPPORTED);
                return INVALID_HANDLE_VALUE;
            }

            GuestStringStatus status = memory.TryReadWideString(lpFileName, MaxPathChars, out string? fileName);

            if (status != GuestStringStatus.Ok) {
                SetLastError(GetStringReadError(status));
                return INVALID_HANDLE_VALUE;
            }

            uint error = TryStartFind(fileName!, (dwAdditionalFlags & FIND_FIRST_EX_CASE_SENSITIVE) != 0, out FindObject? find);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return INVALID_HANDLE_VALUE;
            }

            error = TryWriteNextFindEntry(find!, lpFindFileData);

            if (error != ERROR_SUCCESS) {
                find!.Release();
                SetLastError(error == ERROR_NO_MORE_FILES ? ERROR_FILE_NOT_FOUND : error);
                return INVALID_HANDLE_VALUE;
            }

            if (!handles.TryAdd(find!, HandleAccess.Read, out ulong handle)) {
                find!.Release();
                SetLastError(ERROR_TOO_MANY_OPEN_FILES);
                return INVALID_HANDLE_VALUE;
            }

            return handle;
        }

        /// <summary>
        /// Gets a search's next match.
        /// </summary>
        /// <param name="hFindFile">The search handle.</param>
        /// <param name="lpFindFileData">Receives the match, a WIN32_FIND_DATAW.</param>
        /// <returns>Whether there was one; otherwise ERROR_NO_MORE_FILES, ERROR_INVALID_HANDLE, or ERROR_NOACCESS.</returns>
        public bool FindNextFileW(ulong hFindFile, ulong lpFindFileData) {
            if (!handles.TryGet(hFindFile, out FindObject? find)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            uint error = TryWriteNextFindEntry(find, lpFindFileData);

            if (error != ERROR_SUCCESS) {
                SetLastError(error);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Ends a search.
        /// </summary>
        /// <param name="hFindFile">The search handle.</param>
        /// <returns>Whether it was a search handle; otherwise ERROR_INVALID_HANDLE.</returns>
        public bool FindClose(ulong hFindFile) {
            if (!handles.TryGet(hFindFile, out FindObject? _) || !handles.TryClose(hFindFile)) {
                SetLastError(ERROR_INVALID_HANDLE);
                return false;
            }

            return true;
        }

        /// <summary>
        /// Lists a search's matches.
        /// </summary>
        /// <returns>ERROR_SUCCESS, or the error to report.</returns>
        private uint TryStartFind(string fileName, bool caseSensitive, out FindObject? find) {
            CallDetail = fileName;
            find = null;
            uint error = TryGetFullPath(fileName, out string fullPath, validateNames: false);

            if (error != ERROR_SUCCESS)
                return error;

            int split = fullPath.LastIndexOf('\\');
            string directoryPath = fullPath.Substring(0, split + 1);
            string pattern = fullPath.Substring(split + 1);

            if (directoryPath.IndexOfAny(new[] { '*', '?' }) >= 0)
                return ERROR_INVALID_NAME;

            if (!disk.TryResolve(directoryPath, out DiskPath directory) || !directory.Exists || !directory.IsDirectory)
                return ERROR_PATH_NOT_FOUND;

            if (pattern.Length == 0)
                return ERROR_FILE_NOT_FOUND;

            List<FindEntry> entries = new();
            int budget = MaxFindEntries - findEntryCount;

            // A drive's root has no "." or "..".
            if (directoryPath.Length > 3) {
                foreach (string dots in new[] { ".", ".." }) {
                    if (MatchesFindPattern(dots, pattern, caseSensitive))
                        entries.Add(new FindEntry(dots, directory.Path, isDotEntry: true));
                }
            }

            List<FindEntry> found = new();

            foreach (UPath entry in disk.FileSystem.EnumeratePaths(directory.Path, "*", SearchOption.TopDirectoryOnly, SearchTarget.Both)) {
                string name = entry.GetName();

                if (!MatchesFindPattern(name, pattern, caseSensitive))
                    continue;

                if (entries.Count + found.Count >= budget)
                    return ERROR_NOT_ENOUGH_MEMORY;

                found.Add(new FindEntry(name, entry, isDotEntry: false));
            }

            found.Sort((a, b) => StringComparer.OrdinalIgnoreCase.Compare(a.Name, b.Name));
            entries.AddRange(found);

            if (entries.Count == 0)
                return ERROR_FILE_NOT_FOUND;

            findEntryCount += entries.Count;
            int count = entries.Count;
            find = new FindObject(entries) { Closed = () => findEntryCount -= count };
            return ERROR_SUCCESS;
        }

        /// <summary>
        /// Writes a search's next match that still exists as a WIN32_FIND_DATAW.
        /// </summary>
        /// <returns>ERROR_SUCCESS, ERROR_NO_MORE_FILES, or ERROR_NOACCESS.</returns>
        private uint TryWriteNextFindEntry(FindObject find, ulong address) {
            IFileSystem fs = disk.FileSystem;
            Span<byte> data = stackalloc byte[FindDataSize];

            while (find.Next < find.Entries.Count) {
                FindEntry entry = find.Entries[find.Next++];
                bool isDirectory = entry.IsDotEntry || fs.DirectoryExists(entry.Path);

                if (!isDirectory && !fs.FileExists(entry.Path))
                    continue; // Deleted since the search started.

                data.Clear();
                WriteAttributeData(data, entry.Path, isDirectory);

                // dwReserved0 (the reparse tag) and dwReserved1 stay 0; so does
                // cAlternateFileName, since there are no short names.
                int length = Math.Min(entry.Name.Length, FindDataFileNameChars - 1);

                for (int i = 0; i < length; i++)
                    BinaryPrimitives.WriteUInt16LittleEndian(data.Slice(FindDataFileNameOffset + (i * 2)), entry.Name[i]);

                return memory.TryWrite(address, data) ? ERROR_SUCCESS : ERROR_NOACCESS;
            }

            return ERROR_NO_MORE_FILES;
        }

        /// <summary>
        /// Whether a name matches a FindFirstFile pattern.
        /// </summary>
        private static bool MatchesFindPattern(string name, string pattern, bool caseSensitive) {
            if (pattern == "*" || pattern == "*.*")
                return true;

            if (MatchesWildcards(name, pattern, caseSensitive))
                return true;

            // "name.*" also finds "name", as on Windows.
            return pattern.EndsWith(".*", StringComparison.Ordinal) && MatchesWildcards(name, pattern.Substring(0, pattern.Length - 2), caseSensitive);
        }

        /// <summary>
        /// Whether a name matches a pattern of '*' (any run of characters) and '?' (one character).
        /// </summary>
        private static bool MatchesWildcards(string name, string pattern, bool caseSensitive) {
            int n = 0, p = 0;
            int starPattern = -1, starName = 0;

            while (n < name.Length) {
                if (p < pattern.Length && (pattern[p] == '?' || CharsEqual(pattern[p], name[n], caseSensitive))) {
                    n++;
                    p++;
                } else if (p < pattern.Length && pattern[p] == '*') {
                    starPattern = p++;
                    starName = n;
                } else if (starPattern >= 0) {
                    // Let the last '*' take one more character, and try again from there.
                    p = starPattern + 1;
                    n = ++starName;
                } else {
                    return false;
                }
            }

            while (p < pattern.Length && pattern[p] == '*')
                p++;

            return p == pattern.Length;
        }

        private static bool CharsEqual(char a, char b, bool caseSensitive) {
            return a == b || (!caseSensitive && char.ToUpperInvariant(a) == char.ToUpperInvariant(b));
        }
    }

    /// <summary>
    /// One name a directory search found.
    /// </summary>
    internal readonly struct FindEntry {
        public FindEntry(string name, UPath path, bool isDotEntry) {
            Name = name;
            Path = path;
            IsDotEntry = isDotEntry;
        }

        /// <summary>
        /// The name, with the casing stored on disk.
        /// </summary>
        public string Name { get; }

        /// <summary>
        /// Where the entry lives on the disk; for "." and "..", the directory searched.
        /// </summary>
        public UPath Path { get; }

        /// <summary>
        /// Whether it's "." or "..".
        /// </summary>
        public bool IsDotEntry { get; }
    }

    /// <summary>
    /// A directory search that FindFirstFile started.
    /// </summary>
    internal sealed class FindObject : KernelObject {
        public FindObject(IReadOnlyList<FindEntry> entries) {
            Entries = entries;
        }

        /// <summary>
        /// Every match, in the order they're returned.
        /// </summary>
        public IReadOnlyList<FindEntry> Entries { get; }

        /// <summary>
        /// The index of the entry FindNextFile returns next.
        /// </summary>
        public int Next { get; set; }

        /// <summary>
        /// Called when the search is closed.
        /// </summary>
        public Action? Closed { get; set; }

        protected override void OnClose() => Closed?.Invoke();
    }
}
