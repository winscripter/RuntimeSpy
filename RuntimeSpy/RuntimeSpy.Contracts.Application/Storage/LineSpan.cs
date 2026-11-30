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

namespace RuntimeSpy.Contracts.Application.Storage {
    public struct LineSpan {
        public int Start;
        public int End;

        public LineSpan(int start, int end) {
            Start = start;
            End = end;
        }

        public static LineSpan OneLineRange(int start) {
            return new LineSpan(start, start);
        }

        public static LineSpan NumberOfLines(int start, int num) {
            return new LineSpan(start, start + (num - 1));
        }

        public static LineSpan Fix(int start, int end) {
            if (start < end) {
                return new LineSpan(end, start);
            }
            return new LineSpan(start, end);
        }
    }
}
