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

using RuntimeSpy.Extensions.HelpViewer.Example;
using System;
using System.IO;

if (args.Length == 0) {
    Commands.PrintUsage();
    return 1;
}

try {
    switch (args[0].ToLowerInvariant()) {
        case "info" when args.Length == 2:
            Commands.Info(args[1]);
            return 0;
        case "list" when args.Length == 2:
            Commands.List(args[1]);
            return 0;
        case "extract" when args.Length == 3:
            Commands.Extract(args[1], args[2]);
            return 0;
        case "page" when args.Length == 3 || args.Length == 4:
            Commands.Page(args[1], args.Length == 4 ? args[2] : null, args[args.Length - 1]);
            return 0;
        case "dump" when args.Length == 2:
            Commands.Dump(args[1]);
            return 0;
        case "verify" when args.Length >= 2:
            return Commands.Verify(args[1..]) ? 0 : 2;
        case "repack" when args.Length == 3:
            return Commands.Repack(args[1], args[2]) ? 0 : 2;
        case "demo" when args.Length == 2:
            return SampleHelp.Run(args[1]) ? 0 : 2;
        default:
            Commands.PrintUsage();
            return 1;
    }
} catch (Exception ex) when ((ex is IOException) || (ex is InvalidDataException) || (ex is UnauthorizedAccessException)) {
    Console.Error.WriteLine($"error: {ex.Message}");
    return 3;
}
