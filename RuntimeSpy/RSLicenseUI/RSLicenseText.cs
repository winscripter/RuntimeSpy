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

using System.IO;
using System.Reflection;

namespace RSLicenseUI {
    public static class RSLicenseText {
        static readonly string fullLicense;

        static RSLicenseText() {
            Assembly thisAssembly = typeof(RSLicenseText).Assembly;
            using (Stream? theStream = thisAssembly.GetManifestResourceStream("RSLicenseUI.LICENSE.txt")) {
                if (theStream is null)
                    ThrowHelper.ThrowLicenseFileNotFound();
                using (StreamReader sr = new(theStream!)) {
                    fullLicense = sr.ReadToEnd();
                }
            }
        }

        public static string ShortText => "Copyright (C) 2023-2026, RuntimeSpy";
        public static string FullText => fullLicense;
    }
}
