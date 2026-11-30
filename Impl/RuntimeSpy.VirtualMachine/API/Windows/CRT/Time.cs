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
//  Implementation of api-ms-win-crt-time-l1-1-0.dll
//

// Almost all CRT methods aren't PascalCase, but casing must match with
// the generated ABI code.
#pragma warning disable IDE1006 // Naming rule violation

using RuntimeSpy.VirtualMachine.Memory;
using System.Buffers.Binary;
using System.Globalization;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // The C runtime's time functions, on the VM's clock. The VM's time zone is UTC, with no
    // daylight saving time, so its zone is "Coordinated Universal Time", as Windows names it.
    //
    // wcsftime uses the "C" locale: English day and month names, %c as
    // "%a %b %e %H:%M:%S %Y", %x as "%m/%d/%y", %X as "%H:%M:%S". The E and O modifiers
    // are accepted and change nothing. Microsoft's '#' flag drops leading zeros from
    // numbers, and makes %c and %x the long forms ("Tuesday, March 14, 1995, 12:41:29").
    public partial class WindowsMethods {
        /// <summary>
        /// The FILETIME of 1970-01-01, where time_t counts from.
        /// </summary>
        private const ulong UnixEpochFileTime = 116444736000000000;

        private const ulong FileTimeTicksPerSecond = 10_000_000;

        /// <summary>
        /// _MAX__TIME64_T: 3000-12-31 23:59:59, the last time the 64-bit functions handle.
        /// </summary>
        private const long MaxTime64 = 32535244799;

        /// <summary>
        /// sizeof(struct tm): nine ints.
        /// </summary>
        private const int TmSize = 36;

        private const string VMTimeZoneName = "Coordinated Universal Time";

        private static readonly string[] CDayNames = { "Sunday", "Monday", "Tuesday", "Wednesday", "Thursday", "Friday", "Saturday" };

        private static readonly string[] CMonthNames = {
            "January", "February", "March", "April", "May", "June",
            "July", "August", "September", "October", "November", "December",
        };

        /// <summary>
        /// Gets the time: seconds since 1970-01-01 00:00:00 UTC.
        /// </summary>
        /// <param name="destTime">Receives it too, or NULL.</param>
        /// <returns>The time.</returns>
        /// <exception cref="VMAccessViolationException"><paramref name="destTime"/> isn't writable; on Windows the program would crash too.</exception>
        public ulong _time64(ulong destTime) {
            ulong seconds = (clock.SystemTimeAsFileTime - UnixEpochFileTime) / FileTimeTicksPerSecond;

            if (destTime != 0 && !memory.TryWrite(destTime, BitConverter.GetBytes(seconds)))
                throw new VMAccessViolationException(destTime, Memory.MemoryAccessKind.Write);

            return seconds;
        }

        /// <summary>
        /// Breaks a time down into its UTC date and time.
        /// </summary>
        /// <param name="tmDest">Receives a struct tm.</param>
        /// <param name="sourceTime">The time: seconds since 1970-01-01 00:00:00 UTC, up to the end of the year 3000.</param>
        /// <returns>
        /// 0, or EINVAL for a time out of range (the struct tm's fields are all -1 then).
        /// A NULL pointer fails fast.
        /// </returns>
        /// <exception cref="VMAccessViolationException">A pointer isn't accessible; on Windows the program would crash too.</exception>
        public int _gmtime64_s(ulong tmDest, ulong sourceTime) {
            if (tmDest == 0) {
                PrintfInvalidParameter();
                return EINVAL;
            }

            Span<byte> tm = stackalloc byte[TmSize];
            tm.Fill(0xFF);

            if (sourceTime == 0) {
                WriteTm(tmDest, tm);
                PrintfInvalidParameter();
                return EINVAL;
            }

            if (!memory.TryReadUInt64(sourceTime, out ulong raw))
                throw new VMAccessViolationException(sourceTime, Memory.MemoryAccessKind.Read);

            long time = (long)raw;

            if (time < 0 || time > MaxTime64) {
                WriteTm(tmDest, tm);
                SetErrno(EINVAL);
                return EINVAL;
            }

            DateTime date = DateTimeOffset.FromUnixTimeSeconds(time).UtcDateTime;
            int[] fields = {
                date.Second, date.Minute, date.Hour, date.Day, date.Month - 1, date.Year - 1900,
                (int)date.DayOfWeek, date.DayOfYear - 1, 0,
            };

            for (int i = 0; i < fields.Length; i++)
                BinaryPrimitives.WriteInt32LittleEndian(tm.Slice(i * 4), fields[i]);

            WriteTm(tmDest, tm);
            return 0;
        }

        /// <summary>
        /// Formats a date and time into a wide buffer.
        /// </summary>
        /// <param name="strDest">The buffer.</param>
        /// <param name="maxsize">Its size in characters.</param>
        /// <param name="format">The format: text and conversions such as %Y-%m-%d.</param>
        /// <param name="timeptr">The struct tm.</param>
        /// <returns>
        /// How many characters it wrote, without the terminator; or 0 if the output doesn't
        /// fit (the buffer is emptied then, and errno is ERANGE). A NULL pointer, a size of 0,
        /// a field out of range or an unknown conversion fails fast.
        /// </returns>
        /// <exception cref="VMAccessViolationException">A pointer isn't accessible; on Windows the program would crash too.</exception>
        public ulong wcsftime(ulong strDest, ulong maxsize, ulong format, ulong timeptr) {
            if (strDest == 0 || maxsize == 0 || format == 0 || timeptr == 0) {
                PrintfInvalidParameter();
                return 0;
            }

            Span<byte> raw = stackalloc byte[TmSize];

            if (!memory.TryRead(timeptr, raw))
                throw new VMAccessViolationException(timeptr, Memory.MemoryAccessKind.Read);

            CTime tm = new(raw);

            if (!tm.IsValid) {
                WriteWideChar(strDest, 0);
                PrintfInvalidParameter();
                return 0;
            }

            GuestBufferSink sink = new(this, strDest, maxsize, wide: true);
            ulong position = format;

            while (true) {
                ushort c = ReadFormatUnit(ref position, wide: true);

                if (c == 0)
                    break;

                if (c != '%') {
                    sink.Put(c);
                    continue;
                }

                c = ReadFormatUnit(ref position, wide: true);
                bool alternate = false;

                if (c == '#') {
                    alternate = true;
                    c = ReadFormatUnit(ref position, wide: true);
                }

                if (c == 'E' || c == 'O')
                    c = ReadFormatUnit(ref position, wide: true);

                string? text = FormatTimeConversion((char)c, tm, alternate);

                if (text == null) {
                    WriteWideChar(strDest, 0);
                    PrintfInvalidParameter();
                    return 0;
                }

                sink.PutAscii(text);
            }

            if ((ulong)sink.Count >= maxsize) {
                WriteWideChar(strDest, 0);
                SetErrno(ERANGE);
                return 0;
            }

            WriteWideChar(strDest + ((ulong)sink.Count * 2), 0);
            return (ulong)sink.Count;
        }

        private void WriteTm(ulong address, ReadOnlySpan<byte> tm) {
            if (!memory.TryWrite(address, tm))
                throw new VMAccessViolationException(address, Memory.MemoryAccessKind.Write);
        }

        /// <summary>
        /// One wcsftime conversion's text, or null for an unknown one.
        /// </summary>
        private static string? FormatTimeConversion(char conversion, CTime tm, bool alternate) {
            string Number(int value, int digits) {
                string text = value.ToString(CultureInfo.InvariantCulture).PadLeft(digits, '0');
                return alternate ? value.ToString(CultureInfo.InvariantCulture) : text;
            }

            string day = CDayNames[tm.WeekDay];
            string month = CMonthNames[tm.Month];
            int hour12 = tm.Hour % 12 == 0 ? 12 : tm.Hour % 12;

            switch (conversion) {
                case 'a': return day.Substring(0, 3);
                case 'A': return day;
                case 'b':
                case 'h': return month.Substring(0, 3);
                case 'B': return month;
                case 'c':
                    return alternate
                        ? string.Format(CultureInfo.InvariantCulture, "{0}, {1} {2}, {3}, {4:00}:{5:00}:{6:00}", day, month, tm.Day, tm.FullYear, tm.Hour, tm.Minute, tm.Second)
                        : string.Format(CultureInfo.InvariantCulture, "{0} {1} {2,2} {3:00}:{4:00}:{5:00} {6}", day.Substring(0, 3), month.Substring(0, 3), tm.Day, tm.Hour, tm.Minute, tm.Second, tm.FullYear);
                case 'C': return Number(tm.FullYear / 100, 2);
                case 'd': return Number(tm.Day, 2);
                case 'D': return string.Format(CultureInfo.InvariantCulture, "{0:00}/{1:00}/{2:00}", tm.Month + 1, tm.Day, tm.FullYear % 100);
                case 'e': return alternate ? Number(tm.Day, 1) : tm.Day.ToString(CultureInfo.InvariantCulture).PadLeft(2, ' ');
                case 'F': return string.Format(CultureInfo.InvariantCulture, "{0:0000}-{1:00}-{2:00}", tm.FullYear, tm.Month + 1, tm.Day);
                case 'g': return Number(IsoWeekYear(tm) % 100, 2);
                case 'G': return Number(IsoWeekYear(tm), 4);
                case 'H': return Number(tm.Hour, 2);
                case 'I': return Number(hour12, 2);
                case 'j': return Number(tm.YearDay + 1, 3);
                case 'm': return Number(tm.Month + 1, 2);
                case 'M': return Number(tm.Minute, 2);
                case 'n': return "\n";
                case 'p': return tm.Hour < 12 ? "AM" : "PM";
                case 'r': return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00} {3}", hour12, tm.Minute, tm.Second, tm.Hour < 12 ? "AM" : "PM");
                case 'R': return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}", tm.Hour, tm.Minute);
                case 'S': return Number(tm.Second, 2);
                case 't': return "\t";
                case 'T':
                case 'X': return string.Format(CultureInfo.InvariantCulture, "{0:00}:{1:00}:{2:00}", tm.Hour, tm.Minute, tm.Second);
                case 'u': return (tm.WeekDay == 0 ? 7 : tm.WeekDay).ToString(CultureInfo.InvariantCulture);
                case 'U': return Number((tm.YearDay + 7 - tm.WeekDay) / 7, 2);
                case 'V': return Number(IsoWeek(tm), 2);
                case 'w': return tm.WeekDay.ToString(CultureInfo.InvariantCulture);
                case 'W': return Number((tm.YearDay + 7 - ((tm.WeekDay + 6) % 7)) / 7, 2);
                case 'x':
                    return alternate
                        ? string.Format(CultureInfo.InvariantCulture, "{0}, {1} {2}, {3}", day, month, tm.Day, tm.FullYear)
                        : string.Format(CultureInfo.InvariantCulture, "{0:00}/{1:00}/{2:00}", tm.Month + 1, tm.Day, tm.FullYear % 100);
                case 'y': return Number(tm.FullYear % 100, 2);
                case 'Y': return tm.FullYear.ToString(CultureInfo.InvariantCulture);
                case 'z': return "+0000";
                case 'Z': return VMTimeZoneName;
                case '%': return "%";
                default: return null;
            }
        }

        /// <summary>
        /// The ISO 8601 week number: weeks start on Monday, and week 1 has the year's first Thursday.
        /// </summary>
        private static int IsoWeek(CTime tm) {
            return ISOWeek.GetWeekOfYear(new DateTime(tm.FullYear, 1, 1).AddDays(tm.YearDay));
        }

        /// <summary>
        /// The year an ISO 8601 week belongs to.
        /// </summary>
        private static int IsoWeekYear(CTime tm) {
            return ISOWeek.GetYear(new DateTime(tm.FullYear, 1, 1).AddDays(tm.YearDay));
        }

        /// <summary>
        /// A struct tm's fields.
        /// </summary>
        private readonly struct CTime {
            public readonly int Second;
            public readonly int Minute;
            public readonly int Hour;
            public readonly int Day;

            /// <summary>
            /// 0 to 11.
            /// </summary>
            public readonly int Month;

            /// <summary>
            /// Years since 1900.
            /// </summary>
            public readonly int Year;

            /// <summary>
            /// 0 (Sunday) to 6.
            /// </summary>
            public readonly int WeekDay;

            /// <summary>
            /// 0 to 365.
            /// </summary>
            public readonly int YearDay;

            public CTime(ReadOnlySpan<byte> tm) {
                Second = BinaryPrimitives.ReadInt32LittleEndian(tm.Slice(0));
                Minute = BinaryPrimitives.ReadInt32LittleEndian(tm.Slice(4));
                Hour = BinaryPrimitives.ReadInt32LittleEndian(tm.Slice(8));
                Day = BinaryPrimitives.ReadInt32LittleEndian(tm.Slice(12));
                Month = BinaryPrimitives.ReadInt32LittleEndian(tm.Slice(16));
                Year = BinaryPrimitives.ReadInt32LittleEndian(tm.Slice(20));
                WeekDay = BinaryPrimitives.ReadInt32LittleEndian(tm.Slice(24));
                YearDay = BinaryPrimitives.ReadInt32LittleEndian(tm.Slice(28));
            }

            public int FullYear => Year + 1900;

            /// <summary>
            /// Whether every field is in range, as the UCRT checks: a leap second is allowed,
            /// and years from 1 to 9999.
            /// </summary>
            public bool IsValid =>
                Second is >= 0 and <= 60 && Minute is >= 0 and <= 59 && Hour is >= 0 and <= 23 &&
                Day is >= 1 and <= 31 && Month is >= 0 and <= 11 && WeekDay is >= 0 and <= 6 &&
                YearDay is >= 0 and <= 365 && FullYear is >= 1 and <= 9999;
        }
    }
}
