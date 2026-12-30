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

using System.Text.Json.Nodes;

namespace devenv.Programs {
    /// <summary>
    /// Finds and downloads .NET. Runtimes come from NuGet, since Microsoft's own download
    /// server doesn't let websites download from it. SDKs aren't on NuGet, so the user has to
    /// download those.
    /// </summary>
    static class DotNetDownloads {
        const string NuGet = "https://api.nuget.org/v3-flatcontainer";
        const string Releases = "https://raw.githubusercontent.com/dotnet/core/main/release-notes/releases-index.json";

        /// <summary>
        /// The packages of older versions lack a file that the runtime needs.
        /// </summary>
        const int OldestRuntime = 6;

        /// <summary>
        /// Finds the latest release of each version of the runtime.
        /// </summary>
        /// <param name="http">Downloads the list.</param>
        /// <param name="bitness">32 or 64.</param>
        /// <returns>The versions, newest first.</returns>
        public static async Task<string[]> GetRuntimesAsync(HttpClient http, int bitness) {
            return (await GetVersionsAsync(http, GetPackage("Microsoft.NETCore.App", bitness)))
                .Where(v => v.Major >= OldestRuntime)
                .GroupBy(v => (v.Major, v.Minor))
                .Select(g => g.Max()!)
                .OrderDescending()
                .Select(v => v.ToString())
                .ToArray();
        }

        /// <summary>
        /// Finds the latest SDK of each version of .NET.
        /// </summary>
        /// <param name="http">Downloads the list.</param>
        /// <returns>The versions, newest first.</returns>
        public static async Task<string[]> GetSdksAsync(HttpClient http) {
            JsonNode? index = JsonNode.Parse(await http.GetStringAsync(Releases));
            return (index?["releases-index"] as JsonArray ?? [])
                .Select(channel => channel?["latest-sdk"]?.GetValue<string>())
                .Where(version => Version.TryParse(version, out Version? parsed) && parsed.Major >= OldestRuntime)
                .Select(version => version!)
                .ToArray();
        }

        /// <summary>
        /// Where the user can download an SDK as a .zip file.
        /// </summary>
        public static string GetSdkUrl(string version, int bitness) {
            return $"https://builds.dotnet.microsoft.com/dotnet/Sdk/{version}/dotnet-sdk-{version}-{GetRid(bitness)}.zip";
        }

        /// <summary>
        /// Downloads the packages of a runtime.
        /// </summary>
        /// <param name="http">Downloads them.</param>
        /// <param name="version">Its version, one of <see cref="GetRuntimesAsync"/>.</param>
        /// <param name="bitness">32 or 64.</param>
        /// <param name="withAspNetCore">Whether to download ASP.NET Core too.</param>
        /// <param name="progress">Called with how many bytes are downloaded so far, of how many.</param>
        /// <param name="cancellationToken">Cancels the download.</param>
        /// <returns>The packages, for <see cref="RuntimeSpy.VirtualMachine.DotNet.DotNetInstaller.InstallPackagesAsync"/>.</returns>
        public static async Task<Stream[]> DownloadRuntimeAsync(HttpClient http, string version, int bitness, bool withAspNetCore, Action<long, long> progress, CancellationToken cancellationToken) {
            // dotnet.exe. It isn't published for .NET 9 and later, but the last one starts those too.
            string host = $"runtime.{GetRid(bitness)}.microsoft.netcore.dotnethost";
            Version[] hosts = await GetVersionsAsync(http, host);
            string hostVersion = (hosts.FirstOrDefault(v => v.ToString() == version) ?? hosts.Max())?.ToString()
                ?? throw new HttpRequestException("NuGet has no dotnet.exe.");

            List<string> urls = [GetUrl(GetPackage("Microsoft.NETCore.App", bitness), version), GetUrl(host, hostVersion)];

            if (withAspNetCore) {
                urls.Add(GetUrl(GetPackage("Microsoft.AspNetCore.App", bitness), version));
            }

            List<HttpResponseMessage> responses = new();

            try {
                foreach (string url in urls) {
                    HttpResponseMessage response = await http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                    responses.Add(response);
                    response.EnsureSuccessStatusCode();
                }

                long total = responses.Sum(r => r.Content.Headers.ContentLength ?? 0);
                long done = 0;
                List<Stream> packages = new();
                byte[] buffer = new byte[128 * 1024];

                foreach (HttpResponseMessage response in responses) {
                    MemoryStream package = new((int)(response.Content.Headers.ContentLength ?? 0));
                    await using Stream content = await response.Content.ReadAsStreamAsync(cancellationToken);
                    int count;

                    while ((count = await content.ReadAsync(buffer, cancellationToken)) > 0) {
                        await package.WriteAsync(buffer.AsMemory(0, count), cancellationToken);
                        done += count;
                        progress(done, total);
                    }
                    packages.Add(package);
                }
                return packages.ToArray();
            } finally {
                foreach (HttpResponseMessage response in responses) {
                    response.Dispose();
                }
            }
        }

        static string GetRid(int bitness) => bitness == 32 ? "win-x86" : "win-x64";

        static string GetPackage(string framework, int bitness) => $"{framework}.Runtime.{GetRid(bitness)}".ToLowerInvariant();

        static string GetUrl(string package, string version) => $"{NuGet}/{package}/{version}/{package}.{version}.nupkg";

        /// <summary>
        /// The versions of a package, without previews.
        /// </summary>
        static async Task<Version[]> GetVersionsAsync(HttpClient http, string package) {
            JsonNode? index = JsonNode.Parse(await http.GetStringAsync($"{NuGet}/{package}/index.json"));
            return (index?["versions"] as JsonArray ?? [])
                .Select(v => Version.TryParse(v?.GetValue<string>(), out Version? version) ? version : null)
                .OfType<Version>()
                .ToArray();
        }
    }
}
