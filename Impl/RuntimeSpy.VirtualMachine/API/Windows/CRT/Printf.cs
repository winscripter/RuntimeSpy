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
//  The printf engine behind api-ms-win-crt-stdio-l1-1-0.dll's __stdio_common_v* functions
//

using System.Globalization;
using System.Numerics;
using RuntimeSpy.VirtualMachine.Memory;

namespace RuntimeSpy.VirtualMachine.API.Windows {
    // printf formatting, for char and wchar_t formats alike, as the UCRT does it:
    //
    //   %[flags][width][.precision][size]type
    //
    //   flags      - + space # 0
    //   width      digits, or * (an int argument; negative means '-')
    //   precision  .digits, or .* (an int argument; negative means none)
    //   size       hh h l ll L j z t w I I32 I64 (l is 32 bits, as on Windows)
    //   type       d i u o x X c C s S p e E f F g G a A %
    //
    // In a wide format, %s and %c are wide with _CRT_INTERNAL_PRINTF_LEGACY_WIDE_SPECIFIERS
    // (what programs get by default) and narrow without it; %S and %C are the other kind;
    // h always means narrow, and l and w wide. A NULL string prints "(null)".
    //
    // Floating point is exact: the digits come from the double's exact decimal value,
    // rounded half to even with _CRT_INTERNAL_PRINTF_STANDARD_ROUNDING and half away from
    // zero without it. Infinity and NaN print as inf, nan, -nan(ind) (the default NaN) and
    // nan(snan), uppercase for E, F, G and A. Exponents have at least two digits (three with
    // _CRT_INTERNAL_PRINTF_LEGACY_THREE_DIGIT_EXPONENTS). %a prints 13 hex digits unless a
    // precision is given.
    //
    // The C locale is used: narrow characters become wide ones by value, and a wide
    // character above 0xFF can't become a narrow one, which fails with EILSEQ.
    //
    // %n is disabled, as in the UCRT by default: like an invalid format, it calls the invalid
    // parameter handler, which fails fast. Positional arguments (%1$d) are only for the
    // _p functions, which aren't supported.
    //
    // Nothing is built up on the host: the output goes to a sink unit by unit, strings are
    // read from guest memory as they're printed, and widths and precisions only count.
    public partial class WindowsMethods {
        // __stdio_common_v* options (corecrt_stdio_config.h).
        private const ulong _CRT_INTERNAL_PRINTF_LEGACY_VSPRINTF_NULL_TERMINATION = 0x1;
        private const ulong _CRT_INTERNAL_PRINTF_STANDARD_SNPRINTF_BEHAVIOR = 0x2;
        private const ulong _CRT_INTERNAL_PRINTF_LEGACY_WIDE_SPECIFIERS = 0x4;
        private const ulong _CRT_INTERNAL_PRINTF_LEGACY_THREE_DIGIT_EXPONENTS = 0x10;
        private const ulong _CRT_INTERNAL_PRINTF_STANDARD_ROUNDING = 0x20;

        private const int EILSEQ = 42;
        private const int EOVERFLOW = 132;

        /// <summary>
        /// The most fraction digits %f works out; a double has at most 1074, so the rest are zeros.
        /// </summary>
        private const int MaxFixedFractionDigits = 1080;

        /// <summary>
        /// The most significant digits %e and %g work out; a double has at most 767, so the rest are zeros.
        /// </summary>
        private const int MaxSignificantDigits = 780;

        /// <summary>
        /// Formats a printf format and its arguments into a sink.
        /// </summary>
        /// <param name="sink">Where the output goes.</param>
        /// <param name="format">The format: char units, or wchar_t units if <paramref name="wide"/>.</param>
        /// <param name="wide">Whether the format, and the output, are wide.</param>
        /// <param name="options">The _CRT_INTERNAL_PRINTF_* options.</param>
        /// <param name="argumentList">The va_list.</param>
        /// <returns>How many units it output, or -1 with errno set.</returns>
        /// <exception cref="VMAccessViolationException">The format or an argument isn't readable; on Windows the program would crash too.</exception>
        private long FormatPrintf(PrintfSink sink, ulong format, bool wide, ulong options, ulong argumentList) {
            PrintfArguments arguments = new(this, argumentList);
            bool legacyWide = (options & _CRT_INTERNAL_PRINTF_LEGACY_WIDE_SPECIFIERS) != 0;
            ulong position = format;

            while (true) {
                ushort c = ReadFormatUnit(ref position, wide);

                if (c == 0)
                    break;

                if (c != '%') {
                    sink.Put(c);
                    continue;
                }

                if (!TryParseSpec(ref position, wide, arguments, out PrintfSpec spec))
                    return PrintfInvalidParameter();

                bool ok;

                switch (spec.Type) {
                    case '%':
                        sink.Put('%');
                        ok = true;
                        break;
                    case 'd':
                    case 'i':
                        ok = FormatInteger(sink, arguments, spec, signed: true, radix: 10);
                        break;
                    case 'u':
                        ok = FormatInteger(sink, arguments, spec, signed: false, radix: 10);
                        break;
                    case 'o':
                        ok = FormatInteger(sink, arguments, spec, signed: false, radix: 8);
                        break;
                    case 'x':
                    case 'X':
                        ok = FormatInteger(sink, arguments, spec, signed: false, radix: 16);
                        break;
                    case 'p':
                        ok = FormatPointer(sink, arguments, spec);
                        break;
                    case 'c':
                    case 'C':
                        ok = FormatCharacter(sink, arguments, spec, IsWideArgument(spec, wide, legacyWide), wide);
                        break;
                    case 's':
                    case 'S':
                        ok = FormatString(sink, arguments, spec, IsWideArgument(spec, wide, legacyWide), wide);
                        break;
                    case 'e':
                    case 'E':
                    case 'f':
                    case 'F':
                    case 'g':
                    case 'G':
                    case 'a':
                    case 'A':
                        ok = FormatFloat(sink, arguments, spec, options);
                        break;
                    default:
                        // %n (disabled), or not a conversion at all.
                        return PrintfInvalidParameter();
                }

                if (!ok)
                    return -1;

                if (sink.Failed)
                    break;
            }

            sink.Finish();
            return sink.Failed ? -1 : sink.Count;
        }

        /// <summary>
        /// Reports an invalid format or argument: errno is EINVAL, and the invalid parameter
        /// handler fails fast.
        /// </summary>
        private long PrintfInvalidParameter() {
            SetErrno(EINVAL);
            CrtFailFast(FAST_FAIL_INVALID_ARG);
            return -1;
        }

        /// <summary>
        /// Parses a conversion after its '%': flags, width, precision, size and type.
        /// </summary>
        /// <returns>Whether it's well formed.</returns>
        private bool TryParseSpec(ref ulong position, bool wide, PrintfArguments arguments, out PrintfSpec spec) {
            spec = new PrintfSpec { Precision = -1 };
            ushort c = ReadFormatUnit(ref position, wide);

            for (bool flags = true; flags;) {
                switch (c) {
                    case '-': spec.Left = true; break;
                    case '+': spec.Plus = true; break;
                    case ' ': spec.Space = true; break;
                    case '#': spec.Alternate = true; break;
                    case '0': spec.Zero = true; break;
                    default: flags = false; continue;
                }

                c = ReadFormatUnit(ref position, wide);
            }

            if (c == '*') {
                int width = (int)arguments.NextInt32();

                if (width < 0) {
                    if (width == int.MinValue)
                        return false;

                    spec.Left = true;
                    width = -width;
                }

                spec.Width = width;
                c = ReadFormatUnit(ref position, wide);
            } else {
                while (c >= '0' && c <= '9') {
                    if (!TryAppendDigit(ref spec.Width, c))
                        return false;

                    c = ReadFormatUnit(ref position, wide);
                }
            }

            if (c == '.') {
                spec.Precision = 0;
                c = ReadFormatUnit(ref position, wide);

                if (c == '*') {
                    int precision = (int)arguments.NextInt32();
                    spec.Precision = precision < 0 ? -1 : precision;
                    c = ReadFormatUnit(ref position, wide);
                } else {
                    while (c >= '0' && c <= '9') {
                        if (!TryAppendDigit(ref spec.Precision, c))
                            return false;

                        c = ReadFormatUnit(ref position, wide);
                    }
                }
            }

            switch (c) {
                case 'h':
                    c = ReadFormatUnit(ref position, wide);
                    spec.Size = PrintfSize.Short;

                    if (c == 'h') {
                        spec.Size = PrintfSize.Char;
                        c = ReadFormatUnit(ref position, wide);
                    }

                    break;
                case 'l':
                    c = ReadFormatUnit(ref position, wide);
                    spec.Size = PrintfSize.Long;

                    if (c == 'l') {
                        spec.Size = PrintfSize.LongLong;
                        c = ReadFormatUnit(ref position, wide);
                    }

                    break;
                case 'L':
                    spec.Size = PrintfSize.LongDouble;
                    c = ReadFormatUnit(ref position, wide);
                    break;
                case 'j':
                    spec.Size = PrintfSize.LongLong;
                    c = ReadFormatUnit(ref position, wide);
                    break;
                case 'z':
                case 't':
                    spec.Size = PrintfSize.Pointer;
                    c = ReadFormatUnit(ref position, wide);
                    break;
                case 'w':
                    spec.Size = PrintfSize.Wide;
                    c = ReadFormatUnit(ref position, wide);
                    break;
                case 'I':
                    c = ReadFormatUnit(ref position, wide);

                    if (c == '3' || c == '6') {
                        ushort second = ReadFormatUnit(ref position, wide);

                        if (c == '3' && second == '2')
                            spec.Size = PrintfSize.Int32;
                        else if (c == '6' && second == '4')
                            spec.Size = PrintfSize.LongLong;
                        else
                            return false;

                        c = ReadFormatUnit(ref position, wide);
                    } else {
                        spec.Size = PrintfSize.Pointer;
                    }

                    break;
            }

            spec.Type = (char)c;
            return c != 0;
        }

        private static bool TryAppendDigit(ref int value, ushort digit) {
            long next = ((long)value * 10) + (digit - '0');

            if (next > int.MaxValue)
                return false;

            value = (int)next;
            return true;
        }

        /// <summary>
        /// Whether a %c or %s argument is wide.
        /// </summary>
        private static bool IsWideArgument(PrintfSpec spec, bool wideFormat, bool legacyWide) {
            if (spec.Size is PrintfSize.Short or PrintfSize.Char)
                return false;

            if (spec.Size is PrintfSize.Long or PrintfSize.Wide)
                return true;

            // What %s and %c mean; %S and %C mean the other kind.
            bool natural = wideFormat && legacyWide;
            return spec.Type is 'S' or 'C' ? !natural : natural;
        }

        private bool FormatInteger(PrintfSink sink, PrintfArguments arguments, PrintfSpec spec, bool signed, int radix) {
            ulong magnitude;
            bool negative = false;

            switch (spec.Size) {
                case PrintfSize.LongLong: {
                    ulong raw = arguments.NextInt64();
                    negative = signed && (long)raw < 0;
                    magnitude = negative ? 0 - raw : raw;
                    break;
                }
                case PrintfSize.Pointer when pointerSize == 8: {
                    ulong raw = arguments.NextPointer();
                    negative = signed && (long)raw < 0;
                    magnitude = negative ? 0 - raw : raw;
                    break;
                }
                default: {
                    uint raw = spec.Size == PrintfSize.Pointer ? (uint)arguments.NextPointer() : arguments.NextInt32();
                    long value = spec.Size switch {
                        PrintfSize.Char => signed ? (long)(sbyte)raw : (long)(byte)raw,
                        PrintfSize.Short => signed ? (long)(short)raw : (long)(ushort)raw,
                        _ => signed ? (long)(int)raw : (long)raw,
                    };

                    negative = value < 0;
                    magnitude = negative ? (ulong)(-value) : (ulong)value;
                    break;
                }
            }

            bool upper = spec.Type == 'X';
            string digits = magnitude == 0 && spec.Precision == 0 ? string.Empty : ToRadix(magnitude, radix, upper);
            string prefix = string.Empty;

            if (signed)
                prefix = negative ? "-" : spec.Plus ? "+" : spec.Space ? " " : string.Empty;
            else if (spec.Alternate && radix == 16 && magnitude != 0)
                prefix = upper ? "0X" : "0x";

            long zeros = Math.Max(0, spec.Precision - digits.Length);

            // '#' with 'o' makes sure the number starts with a 0.
            if (spec.Alternate && radix == 8 && zeros == 0 && (digits.Length == 0 || digits[0] != '0'))
                zeros = 1;

            EmitPadded(sink, spec, prefix, zeros, digits, 0, string.Empty, zeroPadding: spec.Precision < 0);
            return true;
        }

        private bool FormatPointer(PrintfSink sink, PrintfArguments arguments, PrintfSpec spec) {
            // As MSVC prints it: uppercase hex, all of the pointer's digits, no prefix.
            string digits = ToRadix(arguments.NextPointer(), 16, upper: true);
            EmitPadded(sink, spec, string.Empty, (pointerSize * 2) - digits.Length, digits, 0, string.Empty, zeroPadding: false);
            return true;
        }

        private bool FormatCharacter(PrintfSink sink, PrintfArguments arguments, PrintfSpec spec, bool wideArgument, bool wideOutput) {
            uint raw = arguments.NextInt32();
            ushort unit = wideArgument ? (ushort)raw : (byte)raw;

            if (wideArgument && !wideOutput && unit > 0xFF) {
                SetErrno(EILSEQ);
                return false;
            }

            long fill = Math.Max(0, spec.Width - 1);

            if (!spec.Left)
                sink.Pad(' ', fill);

            sink.Put(unit);

            if (spec.Left)
                sink.Pad(' ', fill);

            return true;
        }

        private bool FormatString(PrintfSink sink, PrintfArguments arguments, PrintfSpec spec, bool wideArgument, bool wideOutput) {
            ulong text = arguments.NextPointer();

            if (text == 0) {
                string nullText = "(null)";

                if (spec.Precision >= 0 && spec.Precision < nullText.Length)
                    nullText = nullText.Substring(0, spec.Precision);

                EmitPadded(sink, spec, string.Empty, 0, nullText, 0, string.Empty, zeroPadding: false);
                return true;
            }

            ulong unitSize = wideArgument ? 2UL : 1UL;
            long limit = spec.Precision < 0 ? long.MaxValue : spec.Precision;
            long length = 0;

            // Counted first, for the padding; the precision keeps it from reading further.
            while (length < limit && ReadUnit(text + ((ulong)length * unitSize), wideArgument) != 0)
                length++;

            long fill = Math.Max(0, spec.Width - length);

            if (!spec.Left)
                sink.Pad(' ', fill);

            for (long i = 0; i < length && !sink.Failed; i++) {
                ushort unit = ReadUnit(text + ((ulong)i * unitSize), wideArgument);

                if (wideArgument && !wideOutput && unit > 0xFF) {
                    SetErrno(EILSEQ);
                    return false;
                }

                sink.Put(unit);
            }

            if (spec.Left)
                sink.Pad(' ', fill);

            return true;
        }

        private bool FormatFloat(PrintfSink sink, PrintfArguments arguments, PrintfSpec spec, ulong options) {
            double value = arguments.NextDouble();
            char type = spec.Type;
            bool upper = type is 'E' or 'F' or 'G' or 'A';
            long bits = BitConverter.DoubleToInt64Bits(value);
            bool negative = bits < 0;
            string sign = negative ? "-" : spec.Plus ? "+" : spec.Space ? " " : string.Empty;

            if (!double.IsFinite(value)) {
                string body;

                if (double.IsInfinity(value)) {
                    body = "inf";
                } else {
                    bool quiet = (bits & (1L << 51)) != 0;
                    long payload = bits & ((1L << 51) - 1);
                    body = !quiet ? "nan(snan)" : negative && payload == 0 ? "nan(ind)" : "nan";
                }

                EmitPadded(sink, spec, sign, 0, upper ? body.ToUpperInvariant() : body, 0, string.Empty, zeroPadding: false);
                return true;
            }

            double magnitude = Math.Abs(value);
            bool halfEven = (options & _CRT_INTERNAL_PRINTF_STANDARD_ROUNDING) != 0;
            bool threeDigits = (options & _CRT_INTERNAL_PRINTF_LEGACY_THREE_DIGIT_EXPONENTS) != 0;
            FloatText text;
            string prefix = sign;

            switch (type) {
                case 'f':
                case 'F':
                    text = FormatFixed(magnitude, spec.Precision < 0 ? 6 : spec.Precision, spec.Alternate, halfEven);
                    break;
                case 'e':
                case 'E':
                    text = FormatExponent(magnitude, spec.Precision < 0 ? 6 : spec.Precision, spec.Alternate, upper, threeDigits, halfEven);
                    break;
                case 'g':
                case 'G':
                    text = FormatGeneral(magnitude, spec.Precision, spec.Alternate, upper, threeDigits, halfEven);
                    break;
                default:
                    text = FormatHexFloat(magnitude, spec.Precision, spec.Alternate, upper, halfEven);
                    prefix += upper ? "0X" : "0x";
                    break;
            }

            EmitPadded(sink, spec, prefix, 0, text.Head, text.Zeros, text.Tail, zeroPadding: true);
            return true;
        }

        /// <summary>
        /// %f: <paramref name="precision"/> digits after the point.
        /// </summary>
        private static FloatText FormatFixed(double value, int precision, bool alternate, bool halfEven) {
            int capped = Math.Min(precision, MaxFixedFractionDigits);
            GetExactDecimal(value, out string digits, out int integerDigits);

            string rounded = RoundDigits(digits, integerDigits + capped, halfEven, out _);

            if (rounded.Length < capped + 1)
                rounded = new string('0', capped + 1 - rounded.Length) + rounded;

            string integerPart = rounded.Substring(0, rounded.Length - capped).TrimStart('0');
            string fraction = rounded.Substring(rounded.Length - capped);

            if (integerPart.Length == 0)
                integerPart = "0";

            string head = integerPart + (precision > 0 || alternate ? "." : string.Empty) + fraction;
            return new FloatText(head, precision - capped, string.Empty);
        }

        /// <summary>
        /// %e: one digit, the point, <paramref name="precision"/> digits, then the exponent.
        /// </summary>
        private static FloatText FormatExponent(double value, int precision, bool alternate, bool upper, bool threeDigits, bool halfEven) {
            int capped = Math.Min(precision, MaxSignificantDigits);
            string mantissa;
            int exponent;

            if (value == 0) {
                mantissa = new string('0', capped + 1);
                exponent = 0;
            } else {
                GetExactDecimal(value, out string digits, out int integerDigits);
                mantissa = RoundDigits(digits, capped + 1, halfEven, out int carry);
                mantissa = mantissa.Substring(0, capped + 1);
                exponent = integerDigits - 1 + carry;
            }

            string head = mantissa.Substring(0, 1) + (precision > 0 || alternate ? "." : string.Empty) + mantissa.Substring(1);
            string tail = (upper ? "E" : "e") + (exponent < 0 ? "-" : "+") +
                Math.Abs(exponent).ToString(threeDigits ? "000" : "00", CultureInfo.InvariantCulture);

            return new FloatText(head, precision - capped, tail);
        }

        /// <summary>
        /// %g: %e or %f, whichever C picks for <paramref name="precision"/> significant
        /// digits; without '#', trailing zeros and a bare point go.
        /// </summary>
        private static FloatText FormatGeneral(double value, int precision, bool alternate, bool upper, bool threeDigits, bool halfEven) {
            if (precision < 0)
                precision = 6;
            else if (precision == 0)
                precision = 1;

            // The exponent %e would print with this precision.
            int exponent = 0;

            if (value != 0) {
                GetExactDecimal(value, out string digits, out int integerDigits);
                _ = RoundDigits(digits, Math.Min(precision, MaxSignificantDigits), halfEven, out int carry);
                exponent = integerDigits - 1 + carry;
            }

            FloatText text = precision > exponent && exponent >= -4
                ? FormatFixed(value, precision - 1 - exponent, alternate, halfEven)
                : FormatExponent(value, precision - 1, alternate, upper, threeDigits, halfEven);

            if (alternate)
                return text;

            string head = text.Head;

            if (head.IndexOf('.') >= 0) {
                head = head.TrimEnd('0');

                if (head.EndsWith(".", StringComparison.Ordinal))
                    head = head.Substring(0, head.Length - 1);
            }

            return new FloatText(head, 0, text.Tail);
        }

        /// <summary>
        /// %a: the hex digit before the point (1, or 0 for zero and subnormals), the hex
        /// fraction, then a binary exponent. The "0x" is the caller's.
        /// </summary>
        private static FloatText FormatHexFloat(double value, int precision, bool alternate, bool upper, bool halfEven) {
            long bits = BitConverter.DoubleToInt64Bits(value);
            int biased = (int)((bits >> 52) & 0x7FF);
            ulong fraction = (ulong)bits & 0xFFFFFFFFFFFFFUL;
            int lead = biased == 0 ? 0 : 1;
            int exponent = biased == 0 ? (fraction == 0 ? 0 : -1022) : biased - 1023;
            int digitCount = precision < 0 ? 13 : precision;
            string digits;

            if (digitCount < 13) {
                int dropped = (13 - digitCount) * 4;
                ulong kept = fraction >> dropped;
                ulong rest = fraction & ((1UL << dropped) - 1);
                ulong half = 1UL << (dropped - 1);
                bool odd = digitCount == 0 ? (lead & 1) != 0 : (kept & 1) != 0;

                if (rest > half || (rest == half && (!halfEven || odd))) {
                    kept++;

                    if (kept == 1UL << (digitCount * 4)) {
                        kept = 0;
                        lead++;
                    }
                }

                digits = digitCount == 0 ? string.Empty : kept.ToString("x" + digitCount.ToString(CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
            } else {
                digits = fraction.ToString("x13", CultureInfo.InvariantCulture);
            }

            string head = lead.ToString(CultureInfo.InvariantCulture) + (digitCount > 0 || alternate ? "." : string.Empty) + digits;
            string tail = (upper ? "P" : "p") + (exponent < 0 ? "-" : "+") + Math.Abs(exponent).ToString(CultureInfo.InvariantCulture);

            if (upper)
                head = head.ToUpperInvariant();

            return new FloatText(head, Math.Max(0, digitCount - 13), tail);
        }

        /// <summary>
        /// A non-negative finite double's exact decimal value.
        /// </summary>
        /// <param name="value">The double.</param>
        /// <param name="digits">Its significant digits, without leading or trailing zeros ("0" for zero).</param>
        /// <param name="integerDigits">How many of them come before the decimal point; 0 or less for a value below 1.</param>
        private static void GetExactDecimal(double value, out string digits, out int integerDigits) {
            if (value == 0) {
                digits = "0";
                integerDigits = 1;
                return;
            }

            long bits = BitConverter.DoubleToInt64Bits(value);
            int biased = (int)((bits >> 52) & 0x7FF);
            long mantissa = bits & 0xFFFFFFFFFFFFFL;

            if (biased == 0)
                biased = 1;
            else
                mantissa |= 1L << 52;

            // value = mantissa * 2^exponent, which for a negative exponent is
            // mantissa * 5^-exponent / 10^-exponent: exact in decimal.
            int exponent = biased - 1075;
            BigInteger scaled;
            int fractionDigits;

            if (exponent >= 0) {
                scaled = new BigInteger(mantissa) << exponent;
                fractionDigits = 0;
            } else {
                scaled = new BigInteger(mantissa) * BigInteger.Pow(5, -exponent);
                fractionDigits = -exponent;
            }

            string all = scaled.ToString(CultureInfo.InvariantCulture);
            integerDigits = all.Length - fractionDigits;
            digits = all.TrimEnd('0');
        }

        /// <summary>
        /// Rounds an exact digit string to its first <paramref name="keep"/> digits.
        /// </summary>
        /// <param name="digits">The digits, exact: the value has no others.</param>
        /// <param name="keep">How many to keep; 0 or less keeps none (what rounds up becomes "1").</param>
        /// <param name="halfEven">Whether a tie rounds to even; otherwise away from zero.</param>
        /// <param name="carry">1 if rounding up added a digit in front ("999" to "1000"), else 0.</param>
        /// <returns><paramref name="keep"/> digits (padded with zeros), plus the carried one; empty if nothing is kept and it rounds down.</returns>
        private static string RoundDigits(string digits, int keep, bool halfEven, out int carry) {
            carry = 0;

            if (keep >= digits.Length)
                return digits + new string('0', keep - digits.Length);

            // Below a tenth of the last kept place: rounds down to nothing.
            if (keep < 0)
                return string.Empty;

            int next = digits[keep] - '0';
            bool restNonZero = false;

            for (int i = keep + 1; i < digits.Length && !restNonZero; i++)
                restNonZero = digits[i] != '0';

            bool previousOdd = keep > 0 && ((digits[keep - 1] - '0') & 1) != 0;
            bool up = next > 5 || (next == 5 && (restNonZero || !halfEven || previousOdd));
            char[] kept = digits.Substring(0, keep).ToCharArray();

            if (up) {
                int i = keep - 1;

                while (i >= 0 && kept[i] == '9') {
                    kept[i] = '0';
                    i--;
                }

                if (i < 0) {
                    carry = 1;
                    return "1" + new string(kept);
                }

                kept[i]++;
            }

            return new string(kept);
        }

        private static string ToRadix(ulong value, int radix, bool upper) {
            switch (radix) {
                case 16:
                    return value.ToString(upper ? "X" : "x", CultureInfo.InvariantCulture);
                case 10:
                    return value.ToString(CultureInfo.InvariantCulture);
                default:
                    return Convert.ToString((long)value, 8);
            }
        }

        /// <summary>
        /// Outputs a conversion with its width: spaces before (or after with '-'), or with
        /// '0' zeros after the prefix.
        /// </summary>
        /// <param name="sink">Where it goes.</param>
        /// <param name="spec">The conversion.</param>
        /// <param name="prefix">The sign, "0x" and such.</param>
        /// <param name="zeros">Zeros between the prefix and the body, for an integer's precision.</param>
        /// <param name="body">The digits.</param>
        /// <param name="trailingZeros">Zeros after the body, for precision past what's worked out.</param>
        /// <param name="tail">An exponent.</param>
        /// <param name="zeroPadding">Whether '0' applies.</param>
        private static void EmitPadded(PrintfSink sink, PrintfSpec spec, string prefix, long zeros, string body, long trailingZeros, string tail, bool zeroPadding) {
            zeros = Math.Max(0, zeros);
            long length = prefix.Length + zeros + body.Length + trailingZeros + tail.Length;
            long fill = Math.Max(0, spec.Width - length);
            bool padWithZeros = zeroPadding && spec.Zero && !spec.Left;

            if (!spec.Left && !padWithZeros)
                sink.Pad(' ', fill);

            sink.PutAscii(prefix);

            if (padWithZeros)
                sink.Pad('0', fill);

            sink.Pad('0', zeros);
            sink.PutAscii(body);
            sink.Pad('0', trailingZeros);
            sink.PutAscii(tail);

            if (spec.Left)
                sink.Pad(' ', fill);
        }

        /// <summary>
        /// Reads a format's next unit and moves past it.
        /// </summary>
        private ushort ReadFormatUnit(ref ulong position, bool wide) {
            ushort unit = ReadUnit(position, wide);
            position += wide ? 2UL : 1UL;
            return unit;
        }

        /// <exception cref="VMAccessViolationException">The unit isn't readable.</exception>
        private ushort ReadUnit(ulong address, bool wide) {
            return wide ? ReadWideChar(address) : ReadByte(address);
        }

        /// <summary>
        /// The sizes a conversion can have.
        /// </summary>
        private enum PrintfSize {
            Default,
            Char,
            Short,
            Long,
            LongLong,
            LongDouble,
            Pointer,
            Int32,
            Wide,
        }

        /// <summary>
        /// A parsed conversion.
        /// </summary>
        private struct PrintfSpec {
            public bool Left;
            public bool Plus;
            public bool Space;
            public bool Alternate;
            public bool Zero;
            public int Width;

            /// <summary>
            /// The precision, or -1 for none.
            /// </summary>
            public int Precision;

            public PrintfSize Size;
            public char Type;
        }

        /// <summary>
        /// A formatted number: <see cref="Head"/>, then <see cref="Zeros"/> zeros, then <see cref="Tail"/>.
        /// </summary>
        private readonly struct FloatText {
            public readonly string Head;
            public readonly long Zeros;
            public readonly string Tail;

            public FloatText(string head, long zeros, string tail) {
                Head = head;
                Zeros = zeros;
                Tail = tail;
            }
        }

        /// <summary>
        /// Reads a va_list's arguments: on x64 each takes an 8-byte slot; on x86 an int or
        /// pointer takes 4 bytes, and a 64-bit integer or double 8.
        /// </summary>
        private sealed class PrintfArguments {
            private readonly WindowsMethods owner;
            private ulong next;

            public PrintfArguments(WindowsMethods owner, ulong argumentList) {
                this.owner = owner;
                next = argumentList;
            }

            private bool Is64Bit => owner.pointerSize == 8;

            public uint NextInt32() => (uint)Read(4);

            public ulong NextInt64() => Read(8);

            public ulong NextPointer() => Read(owner.pointerSize);

            public double NextDouble() => BitConverter.Int64BitsToDouble((long)Read(8));

            /// <exception cref="VMAccessViolationException">The argument isn't readable.</exception>
            private ulong Read(int size) {
                ulong address = next;
                next += Is64Bit ? 8UL : (ulong)size;

                if (size == 8) {
                    if (!owner.memory.TryReadUInt64(address, out ulong value))
                        throw new VMAccessViolationException(address, MemoryAccessKind.Read);

                    return value;
                }

                if (!owner.memory.TryReadUInt32(address, out uint value32))
                    throw new VMAccessViolationException(address, MemoryAccessKind.Read);

                return value32;
            }
        }

        /// <summary>
        /// Where printf's output goes, one unit (char or wchar_t) at a time. It counts every
        /// unit, including ones it can't store.
        /// </summary>
        private abstract class PrintfSink {
            /// <summary>
            /// How many units were output.
            /// </summary>
            public long Count { get; private set; }

            /// <summary>
            /// Whether writing failed (errno says why); nothing more is written then.
            /// </summary>
            public bool Failed { get; protected set; }

            public void Put(ushort unit) {
                if (!Failed)
                    Write(unit, Count);

                Count++;
            }

            public void Pad(ushort unit, long count) {
                if (count <= 0)
                    return;

                if (!Failed)
                    WriteRepeated(unit, Count, count);

                Count += count;
            }

            public void PutAscii(string text) {
                foreach (char c in text)
                    Put(c);
            }

            /// <summary>
            /// Writes out anything held back.
            /// </summary>
            public virtual void Finish() {
            }

            /// <param name="unit">The unit.</param>
            /// <param name="index">How many units came before it.</param>
            protected abstract void Write(ushort unit, long index);

            protected virtual void WriteRepeated(ushort unit, long index, long count) {
                for (long i = 0; i < count && !Failed; i++)
                    Write(unit, index + i);
            }
        }

        /// <summary>
        /// Only counts, as for _vscprintf.
        /// </summary>
        private sealed class CountingSink : PrintfSink {
            protected override void Write(ushort unit, long index) {
            }

            protected override void WriteRepeated(ushort unit, long index, long count) {
            }
        }

        /// <summary>
        /// Writes into a guest buffer of chars or wchar_ts, as far as it goes.
        /// </summary>
        private sealed class GuestBufferSink : PrintfSink {
            private readonly WindowsMethods owner;
            private readonly ulong buffer;
            private readonly ulong capacity;
            private readonly bool wide;

            public GuestBufferSink(WindowsMethods owner, ulong buffer, ulong capacity, bool wide) {
                this.owner = owner;
                this.buffer = buffer;
                this.capacity = capacity;
                this.wide = wide;
            }

            protected override void Write(ushort unit, long index) {
                if ((ulong)index < capacity)
                    owner.WriteUnit(buffer, (ulong)index, unit, wide);
            }

            protected override void WriteRepeated(ushort unit, long index, long count) {
                if ((ulong)index >= capacity)
                    return;

                ulong end = Math.Min(capacity, (ulong)index + (ulong)count);

                for (ulong i = (ulong)index; i < end; i++)
                    owner.WriteUnit(buffer, i, unit, wide);
            }
        }

        /// <summary>
        /// Writes a char or wchar_t at an index of a buffer.
        /// </summary>
        /// <exception cref="VMAccessViolationException">It isn't writable; on Windows the program would crash too.</exception>
        private void WriteUnit(ulong buffer, ulong index, ushort unit, bool wide) {
            if (wide)
                WriteWideChar(buffer + (index * 2), unit);
            else
                WriteByte(buffer + index, (byte)unit);
        }
    }
}
