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

using System;
using System.IO;

namespace RuntimeSpy.Extensions.HelpViewer.Core.Chm {
    /// <summary>
    /// Constants and small helpers of the ITSF (CHM) container format.
    /// </summary>
    static class ChmFormat {
        public static readonly Guid ItsfGuid1 = new("7C01FD10-7BAA-11D0-9E0C-00A0C922E6EC");
        public static readonly Guid ItsfGuid2 = new("7C01FD11-7BAA-11D0-9E0C-00A0C922E6EC");
        public static readonly Guid ItspGuid = new("5D02926A-212E-11D0-9DF9-00A0C922E6EC");
        public const string LzxTransformGuid = "{7FC28940-9D31-11D0-9B27-00A0C91E9C7C}";

        public const string NameListPath = "::DataSpace/NameList";
        public const string ContentPath = "::DataSpace/Storage/MSCompressed/Content";
        public const string ControlDataPath = "::DataSpace/Storage/MSCompressed/ControlData";
        public const string SpanInfoPath = "::DataSpace/Storage/MSCompressed/SpanInfo";
        public const string TransformListPath = "::DataSpace/Storage/MSCompressed/Transform/List";
        public const string ResetTablePath = "::DataSpace/Storage/MSCompressed/Transform/" + LzxTransformGuid + "/InstanceData/ResetTable";
        public const string SystemPath = "/#SYSTEM";

        public const int ItsfHeaderLengthV3 = 0x60;
        public const int ItsfHeaderLengthV2 = 0x58;
        public const int HeaderSection0Length = 0x18;
        public const int ItspHeaderLength = 0x54;
        public const int PmglHeaderLength = 0x14;
        public const int PmgiHeaderLength = 0x08;
        public const int DirectoryChunkSize = 0x1000;
        public const int QuickRefDensity = 2;

        /// <summary>
        /// Reads a variable-length big-endian integer: seven bits per byte, high bit set on all but the last byte.
        /// </summary>
        public static long ReadEncInt(byte[] data, ref int position) {
            long value = 0;
            while (true) {
                if (position >= data.Length) {
                    throw new InvalidDataException("A CHM directory entry is truncated.");
                }
                byte b = data[position++];
                value = (value << 7) | (long)(b & 0x7F);
                if ((b & 0x80) == 0) {
                    return value;
                }
            }
        }

        public static void WriteEncInt(Stream stream, long value) {
            Span<byte> buffer = stackalloc byte[10];
            int count = 0;
            do {
                buffer[count++] = (byte)(value & 0x7F);
                value >>= 7;
            } while (value != 0);
            for (int i = count - 1; i >= 0; i--) {
                stream.WriteByte((byte)(buffer[i] | (i != 0 ? 0x80 : 0)));
            }
        }

        public static int GetEncIntSize(long value) {
            int count = 1;
            while ((value >>= 7) != 0) {
                count++;
            }
            return count;
        }

        /// <summary>
        /// Gets the ANSI code page that Windows uses for a locale, without depending on globalization data
        /// (which a browser-hosted runtime may not have).
        /// </summary>
        public static int GetAnsiCodePage(int lcid) {
            int primary = lcid & 0x3FF;
            switch (primary) {
                case 0x01: return 1256; // Arabic
                case 0x02:
                case 0x19:
                case 0x22:
                case 0x23:
                case 0x2F:
                    return 1251; // Bulgarian, Russian, Ukrainian, Belarusian, Macedonian
                case 0x04: return (lcid == 0x0404) || (lcid == 0x0C04) || (lcid == 0x1404) ? 950 : 936;
                case 0x05:
                case 0x0E:
                case 0x15:
                case 0x18:
                case 0x1B:
                case 0x1C:
                case 0x24:
                    return 1250; // Czech, Hungarian, Polish, Romanian, Slovak, Albanian, Slovenian
                case 0x1A: return lcid == 0x0C1A ? 1251 : 1250; // Serbian (Cyrillic) or Croatian
                case 0x08: return 1253;
                case 0x0D: return 1255;
                case 0x11: return 932;
                case 0x12: return 949;
                case 0x1E: return 874;
                case 0x1F: return 1254;
                case 0x25:
                case 0x26:
                case 0x27:
                    return 1257;
                case 0x2A: return 1258;
                default: return 1252;
            }
        }
    }
}
