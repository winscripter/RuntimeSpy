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

using Microsoft.Extensions.Logging;
using NAudio.Wave;
using NAudio.Wave.Alsa;

namespace SoundServer {
    sealed partial class AudioPlayer : IDisposable {
        readonly IWavePlayer wavePlayer;
        readonly ILogger logger;
        IWaveProvider? waveProvider;
        bool disposed;

        public AudioPlayer(ILogger logger) {
            this.logger = logger;

            if (OperatingSystem.IsWindows()) {
                wavePlayer = new WaveOut();
            } else if (OperatingSystem.IsLinux()) {
                wavePlayer = new AlsaOut();
            } else {
                throw new PlatformNotSupportedException("This operating system isn't supported.");
            }

            wavePlayer.PlaybackStopped += WavePlayer_PlaybackStopped;
        }

        public IWavePlayer WavePlayer => wavePlayer;
        public ILogger Logger => logger;

        public void Play(string audioFile) {
            ObjectDisposedException.ThrowIf(disposed, this);

            if (!File.Exists(audioFile)) {
                throw new FileNotFoundException("Audio file not found.", audioFile);
            }

            if (wavePlayer.PlaybackState != PlaybackState.Stopped) {
                wavePlayer.Stop();
            }

            (waveProvider as IDisposable)?.Dispose();
            waveProvider = null;

            NotifyPlayingAudioFile(audioFile);

            waveProvider = GetWaveProvider(audioFile);

            try {
                wavePlayer.Init(waveProvider);
                wavePlayer.Play();
            } catch {
                (waveProvider as IDisposable)?.Dispose();
                waveProvider = null;
                throw;
            }
        }

        void WavePlayer_PlaybackStopped(object? sender, StoppedEventArgs e) {
            if (e.Exception is not null) {
                logger.LogError(e.Exception, "Audio playback failed.");
            }

            (waveProvider as IDisposable)?.Dispose();
            waveProvider = null;
        }

        static IWaveProvider GetWaveProvider(string file) {
            return Path.GetExtension(file).ToLowerInvariant() switch {
                ".wav" => new WaveFileReader(file),
                ".mp3" => throw new NotImplementedException("We don't support MP3 yet. Convert your audio file to a wav."),
                _ => throw new NotSupportedException("This audio format isn't supported.")
            };
        }

        public void Dispose() {
            if (disposed) {
                return;
            }

            disposed = true;

            wavePlayer.PlaybackStopped -= WavePlayer_PlaybackStopped;

            wavePlayer.Stop();
            wavePlayer.Dispose();

            (waveProvider as IDisposable)?.Dispose();
            waveProvider = null;
        }

        [LoggerMessage(Level = LogLevel.Information, Message = "Playing audio file: {audioFilePath}")]
        private partial void NotifyPlayingAudioFile(string audioFilePath);
    }
}
