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

using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;
using SoundServer;
using System.Net;
using System.Text;

var sc = new ServiceCollection();
sc.AddLogging(loggingBuilder => loggingBuilder.AddConsole());

using var serviceProvider = sc.BuildServiceProvider();
var logger = serviceProvider.GetRequiredService<ILogger<Program>>();

using var audioPlayer = new AudioPlayer(logger);
using var listener = new HttpListener();
string prefix = ConfigLoader.LoadConfig(logger).Target ?? "http://localhost:17389/";
listener.Prefixes.Add(prefix);
listener.Start();

Console.WriteLine("Listening on " + prefix);

while (true) {
    var context = await listener.GetContextAsync();
    try {
        var request = context.Request;
        var response = context.Response;

        string[] parts = request.Url!.AbsolutePath.Split('/', StringSplitOptions.RemoveEmptyEntries);

        if (request.HttpMethod == "POST" && parts.Length == 3 && parts[0] == "play") {
            string aesthetic = parts[1];
            string sound = parts[2];

            if (!Enum.TryParse(aesthetic, ignoreCase: true, out Aesthetic preferredAesthetic)) {
                logger.LogError("Got aesthetic {aesthetic}, but it's not a known kind of aesthetic.", aesthetic);
                response.StatusCode = 404;
            } else {
                string? folder = AudioChooser.GetBestFolder(preferredAesthetic, logger);
                if (folder is null) {
                    logger.LogError("Tried to play audio with aeshetic: {aesthetic}.  Sounds for this aesthetic don't exist.  You can create a folder with that name in the sounds folder and put audio files there, or you can create a folder named Default in the sounds folder and put audio files there.", aesthetic);
                    response.StatusCode = 404;
                } else {
                    string file = Path.Combine(folder, sound + ".wav");
                    response.StatusCode = 200;

                    byte[] data = Encoding.UTF8.GetBytes("OK");
                    response.ContentType = "text/plain; charset=utf-8";
                    response.ContentLength64 = data.Length;

                    await response.OutputStream.WriteAsync(data);

                    try {
                        audioPlayer.Play(file);
                    } catch {
                    }
                }
            }
        } else {
            response.StatusCode = 404;
        }
    } catch (Exception ex) {
        Console.WriteLine("REQUEST ERROR:");
        Console.WriteLine(ex);

        context.Response.StatusCode = 500;
    } finally {
        context.Response.Close();
    }
}
