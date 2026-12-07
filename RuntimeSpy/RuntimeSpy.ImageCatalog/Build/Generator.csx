using System.IO;
using System.Linq;

const string BASE_NAMESPACE = "RuntimeSpy.ImageCatalog.";

using (FileStream fs = File.Open("KnownImages.g.cs", FileMode.Create))
{
    using (StreamWriter sw = new(fs))
    {
        sw.WriteLine(
        @"// Copyright (C) 2023-2026, RuntimeSpy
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

namespace RuntimeSpy.ImageCatalog {
    [System.CodeDom.Compiler.GeneratedCode(""Build\\Generator.csx"", ""1.0"")]
    public static partial class KnownImages {
    ");


        foreach (string directory in Directory.GetDirectories("Images"))
        {
            string theDirectoryName = Path.GetFileName(directory);
            sw.WriteLine($"        public static readonly ImageFiles {theDirectoryName} = new(");
            sw.WriteLine($"            typeof(KnownImages).Assembly,");
            string[] files = Directory.GetFiles(directory);
            string png = files.SingleOrDefault(x => x.EndsWith(".png")) ?? "null /* PNG is missing */";
            string bmp = files.SingleOrDefault(x => x.EndsWith(".bmp")) ?? "null /* BMP is missing */";
            string svg = files.SingleOrDefault(x => x.EndsWith(".svg")) ?? "null /* SVG is missing */";
            if (!png.StartsWith("null /*"))
                png = $"@\"{BASE_NAMESPACE}{png.Replace('\\', '.')}\"";
            if (!bmp.StartsWith("null /*"))
                bmp = $"@\"{BASE_NAMESPACE}{bmp.Replace('\\', '.')}\"";
            if (!svg.StartsWith("null /*"))
                svg = $"@\"{BASE_NAMESPACE}{svg.Replace('\\', '.')}\"";
            sw.WriteLine($"            {png},");
            sw.WriteLine($"            {bmp},");
            sw.WriteLine($"            {svg});");
        }

        sw.WriteLine("    }");
        sw.WriteLine("}");
    }
}
