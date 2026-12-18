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

using System.Globalization;
using System.Text;

namespace ClassicUI {
    public readonly record struct ClassicColor(byte R, byte G, byte B) {
        static readonly char[] separator = new[] { ',', ' ', '/' };

        public static ClassicColor White => new(255, 255, 255);
        public static ClassicColor Black => new(0, 0, 0);

        public static bool TryParse(string? value, out ClassicColor color) {
            color = default;
            if (string.IsNullOrWhiteSpace(value))
                return false;

            var s = value.Trim();
            if (s[0] == '#') {
                var hex = s[1..];
                if (hex.Length is 3 or 4)
                    hex = string.Concat(hex[..3].Select(c => new string(c, 2)));
                else if (hex.Length is 6 or 8)
                    hex = hex[..6];
                else
                    return false;

                if (!int.TryParse(hex, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out var v))
                    return false;

                color = new((byte)(v >> 16), (byte)((v >> 8) & 0xFF), (byte)(v & 0xFF));
                return true;
            }

            if (s.StartsWith("rgb", StringComparison.OrdinalIgnoreCase)) {
                var open = s.IndexOf('(');
                var close = s.LastIndexOf(')');
                if (open < 0 || close < open)
                    return false;

                var parts = s[(open + 1)..close].Split(separator, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length < 3)
                    return false;

                Span<byte> channels = stackalloc byte[3];
                for (var i = 0; i < 3; i++) {
                    var part = parts[i];
                    var percent = part.EndsWith('%');
                    if (!double.TryParse(percent ? part[..^1] : part, NumberStyles.Float, CultureInfo.InvariantCulture, out var d))
                        return false;
                    if (percent)
                        d = d * 255 / 100;
                    channels[i] = (byte)Math.Clamp(Math.Round(d), 0, 255);
                }

                color = new(channels[0], channels[1], channels[2]);
                return true;
            }

            return false;
        }

        public ClassicColor Mix(ClassicColor other, double amount) {
            amount = Math.Clamp(amount, 0, 1);
            return new(
                (byte)Math.Round(R + ((other.R - R) * amount)),
                (byte)Math.Round(G + ((other.G - G) * amount)),
                (byte)Math.Round(B + ((other.B - B) * amount)));
        }

        public ClassicColor Lighten(double amount) => Mix(White, amount);

        public ClassicColor Darken(double amount) => Mix(Black, amount);

        public bool IsLight => ((R * 2) + (G * 5) + B) / 8.0 > 128;

        public string ToHex() => $"#{R:X2}{G:X2}{B:X2}";

        public override string ToString() => ToHex();
    }

    public static class ClassicAccentColors {
        public const string Blue = "#0078D7";
        public const string Windows11Blue = "#005FB8";
        public const string NavyBlue = "#0063B1";
        public const string Gold = "#FFB900";
        public const string Orange = "#FF8C00";
        public const string Red = "#E81123";
        public const string Rose = "#C30052";
        public const string Purple = "#881798";
        public const string Lavender = "#8E8CD8";
        public const string Seafoam = "#00B294";
        public const string Green = "#10893E";
        public const string Gray = "#7A7574";

        public static IReadOnlyList<string> All { get; } =
            new List<string>() {
                Blue, Windows11Blue, NavyBlue, Gold, Orange, Red, Rose, Purple, Lavender, Seafoam, Green, Gray,
            };
    }

    static class AccentCss {
        public static string Build(string? accent, string? foreground) {
            accent = Sanitize(accent);
            foreground = Sanitize(foreground);

            var sb = new StringBuilder();
            if (accent is not null) {
                if (ClassicColor.TryParse(accent, out var c)) {
                    _ = sb.Append("--cui-accent:").Append(c.ToHex()).Append(';')
                      .Append("--cui-accent-light:").Append(c.Lighten(0.45).ToHex()).Append(';')
                      .Append("--cui-accent-dark:").Append(c.Darken(0.3).ToHex()).Append(';');
                    foreground ??= c.IsLight ? "#000" : "#fff";
                } else {
                    // Named colors, hsl(), var(...): let the browser derive the shades.
                    _ = sb.Append("--cui-accent:").Append(accent).Append(';')
                      .Append("--cui-accent-light:color-mix(in srgb, ").Append(accent).Append(" 55%, white);")
                      .Append("--cui-accent-dark:color-mix(in srgb, ").Append(accent).Append(" 70%, black);");
                    foreground ??= "#fff";
                }
            }

            if (foreground is not null)
                _ = sb.Append("--cui-accent-fg:").Append(foreground).Append(';');

            return sb.ToString();
        }

        static string? Sanitize(string? value) {
            if (string.IsNullOrWhiteSpace(value))
                return null;
            var cleaned = new string(value.Where(ch => ch is not (';' or '{' or '}' or '<' or '>' or '"' or '\'')).ToArray()).Trim();
            return cleaned.Length == 0 ? null : cleaned;
        }
    }
}
