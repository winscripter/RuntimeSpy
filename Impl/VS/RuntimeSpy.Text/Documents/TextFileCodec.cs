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

using Microsoft.VisualStudio.Text;
using System.Collections.Generic;
using System.IO;
using System.Text;

namespace RuntimeSpy.Text.Documents {
    /// <summary>
    /// Detects the encoding of file contents and decodes them, noting characters that could not be decoded.
    /// </summary>
    static class TextFileCodec {
        /// <summary>
        /// The character put in place of bytes that cannot be decoded, U+FFFD.
        /// </summary>
        const char ReplacementCharacter = (char)0xFFFD;

        /// <summary>
        /// Detects the encoding of file contents.
        /// </summary>
        /// <param name="bytes">The contents.</param>
        /// <param name="detectors">Extensions asked after the byte order mark is checked.</param>
        /// <param name="attemptUtf8Detection">Whether to use UTF-8 for contents that are valid UTF-8.</param>
        /// <param name="fallback">The encoding to use when nothing else applies.</param>
        /// <param name="preambleLength">Set to the length of the byte order mark, which is not part of the text.</param>
        /// <param name="wellDefined">Set to whether the encoding was detected, rather than the fallback.</param>
        /// <returns>The encoding, which writes the same byte order mark (or none) when saving.</returns>
        public static Encoding Detect(byte[] bytes, IEnumerable<IEncodingDetector> detectors, bool attemptUtf8Detection, Encoding fallback, out int preambleLength, out bool wellDefined) {
            wellDefined = true;
            Encoding? bom = DetectByteOrderMark(bytes, out preambleLength);
            if (bom != null) {
                return bom;
            }
            foreach (IEncodingDetector detector in detectors) {
                using MemoryStream stream = new(bytes, writable: false);
                Encoding? detected = detector.GetStreamEncoding(stream);
                if (detected != null) {
                    preambleLength = StartsWith(bytes, detected.GetPreamble()) ? detected.GetPreamble().Length : 0;
                    return detected;
                }
            }
            if (attemptUtf8Detection && IsValidUtf8(bytes)) {
                return new UTF8Encoding(encoderShouldEmitUTF8Identifier: false);
            }
            wellDefined = false;
            preambleLength = StartsWith(bytes, fallback.GetPreamble()) ? fallback.GetPreamble().Length : 0;
            return fallback;
        }

        /// <summary>
        /// Gets the length of the byte order mark of an encoding at the start of file contents.
        /// </summary>
        /// <param name="bytes">The contents.</param>
        /// <param name="encoding">The encoding.</param>
        /// <returns>The length of the byte order mark, or 0 if the contents do not start with it.</returns>
        public static int GetPreambleLength(byte[] bytes, Encoding encoding) {
            byte[] preamble = encoding.GetPreamble();
            return StartsWith(bytes, preamble) ? preamble.Length : 0;
        }

        /// <summary>
        /// Decodes file contents.
        /// </summary>
        /// <param name="bytes">The contents.</param>
        /// <param name="start">Where the text starts, after the byte order mark.</param>
        /// <param name="encoding">The encoding. Only its code page is used; undecodable bytes become U+FFFD.</param>
        /// <param name="substitutionsOccurred">Set to whether some bytes could not be decoded.</param>
        /// <returns>The text.</returns>
        public static string Decode(byte[] bytes, int start, Encoding encoding, out bool substitutionsOccurred) {
            SubstitutionTrackingFallback tracking = new();
            Encoding decoder = (Encoding)encoding.Clone();
            decoder.DecoderFallback = tracking;
            string text = decoder.GetString(bytes, start, bytes.Length - start);
            substitutionsOccurred = tracking.Occurred;
            return text;
        }

        static Encoding? DetectByteOrderMark(byte[] b, out int length) {
            // UTF-32 LE must be checked before UTF-16 LE, whose mark it starts with.
            if (b.Length >= 4 && b[0] == 0xFF && b[1] == 0xFE && b[2] == 0x00 && b[3] == 0x00) {
                length = 4;
                return new UTF32Encoding(bigEndian: false, byteOrderMark: true);
            }
            if (b.Length >= 4 && b[0] == 0x00 && b[1] == 0x00 && b[2] == 0xFE && b[3] == 0xFF) {
                length = 4;
                return new UTF32Encoding(bigEndian: true, byteOrderMark: true);
            }
            if (b.Length >= 3 && b[0] == 0xEF && b[1] == 0xBB && b[2] == 0xBF) {
                length = 3;
                return new UTF8Encoding(encoderShouldEmitUTF8Identifier: true);
            }
            if (b.Length >= 2 && b[0] == 0xFF && b[1] == 0xFE) {
                length = 2;
                return new UnicodeEncoding(bigEndian: false, byteOrderMark: true);
            }
            if (b.Length >= 2 && b[0] == 0xFE && b[1] == 0xFF) {
                length = 2;
                return new UnicodeEncoding(bigEndian: true, byteOrderMark: true);
            }
            length = 0;
            return null;
        }

        static bool IsValidUtf8(byte[] bytes) {
            try {
                new UTF8Encoding(false, throwOnInvalidBytes: true).GetCharCount(bytes);
                return true;
            } catch (DecoderFallbackException) {
                return false;
            }
        }

        static bool StartsWith(byte[] bytes, byte[] prefix) {
            if (prefix.Length == 0 || bytes.Length < prefix.Length) {
                return false;
            }
            for (int i = 0; i < prefix.Length; i++) {
                if (bytes[i] != prefix[i]) {
                    return false;
                }
            }
            return true;
        }

        /// <summary>
        /// Replaces undecodable bytes with U+FFFD, and remembers that it did.
        /// </summary>
        sealed class SubstitutionTrackingFallback : DecoderFallback {
            public bool Occurred { get; private set; }

            public override int MaxCharCount => 1;

            public override DecoderFallbackBuffer CreateFallbackBuffer() => new Buffer(this);

            sealed class Buffer : DecoderFallbackBuffer {
                readonly SubstitutionTrackingFallback owner;
                int remaining;

                public Buffer(SubstitutionTrackingFallback owner) {
                    this.owner = owner;
                }

                public override int Remaining => remaining;

                public override bool Fallback(byte[] bytesUnknown, int index) {
                    owner.Occurred = true;
                    remaining = 1;
                    return true;
                }

                public override char GetNextChar() {
                    if (remaining == 0) {
                        return '\0';
                    }
                    remaining--;
                    return ReplacementCharacter;
                }

                public override bool MovePrevious() {
                    if (remaining != 0) {
                        return false;
                    }
                    remaining = 1;
                    return true;
                }

                public override void Reset() => remaining = 0;
            }
        }
    }
}
