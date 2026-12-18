using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Reflection;
using Microsoft.Win32;
using WpfMediaPlayer = System.Windows.Media.MediaPlayer;

namespace LangSwitchGuard
{
    public enum AlertSoundType
    {
        SoftDoubleTone = 0,
        WindowsError = 1,
        ShortLowBuzz = 2,
        CustomRandom = 3,
        CustomSingle = 4
    }

    public static class SoundEngine
    {
        private const string SettingsRegPath = @"Software\LangSwitchGuard";
        private const string EmbeddedPrefix = "DefaultSound.";
        private const long MaxAudioFileSizeBytes = 20L * 1024L * 1024L; // 20 MB safety cap

        private static readonly SoundPlayer SoftDoubleTonePlayer = CreateLoadedPlayer(BuildDoubleToneWav(480.0, 310.0, 75, 45, 95, 0.35));
        private static readonly SoundPlayer ShortLowBuzzPlayer = CreateLoadedPlayer(BuildSingleToneWav(260.0, 140, 0.35, true));
        private static readonly WpfMediaPlayer CustomPlayer = new WpfMediaPlayer();
        private static readonly Random Rng = new Random();
        private static readonly string[] SupportedExtensions = new[] { ".mp3", ".wav", ".m4a", ".wma" };

        private static readonly HashSet<string> DisabledFiles = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        private static bool _disabledLoaded;
        private static string _lastPlayedFile;
        private static int _volumePercent = 80;

        public static int VolumePercent
        {
            get { return _volumePercent; }
            set
            {
                int clamped = Math.Max(0, Math.Min(100, value));
                _volumePercent = clamped;
                try { CustomPlayer.Volume = clamped / 100.0; } catch { }
            }
        }

        public static string CustomSoundsFolder
        {
            get
            {
                string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
                string dir = Path.Combine(appData, "LangSwitchGuard", "Sounds");
                try
                {
                    if (!Directory.Exists(dir)) Directory.CreateDirectory(dir);
                }
                catch { }
                return dir;
            }
        }

        public static void EnsureDefaultSoundsInstalled()
        {
            EnsureDisabledLoaded();

            bool alreadySeeded = false;
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsRegPath, false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("DefaultsSeeded");
                        if (val is int && (int)val >= 1)
                        {
                            alreadySeeded = true;
                        }
                    }
                }
            }
            catch { }

            if (alreadySeeded) return;

            string dir = CustomSoundsFolder;
            try
            {
                Assembly asm = Assembly.GetExecutingAssembly();
                string[] resNames = asm.GetManifestResourceNames();
                for (int i = 0; i < resNames.Length; i++)
                {
                    string res = resNames[i];
                    if (!res.StartsWith(EmbeddedPrefix, StringComparison.OrdinalIgnoreCase)) continue;
                    string fileName = res.Substring(EmbeddedPrefix.Length);
                    string dest = Path.Combine(dir, fileName);
                    if (!File.Exists(dest))
                    {
                        using (Stream s = asm.GetManifestResourceStream(res))
                        {
                            if (s != null)
                            {
                                using (FileStream fs = File.Create(dest))
                                {
                                    s.CopyTo(fs);
                                }
                            }
                        }
                    }
                }

                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (key != null)
                    {
                        key.SetValue("DefaultsSeeded", 1, RegistryValueKind.DWord);
                    }
                }
            }
            catch { }
        }

        private static void EnsureDisabledLoaded()
        {
            if (_disabledLoaded) return;
            _disabledLoaded = true;
            DisabledFiles.Clear();
            try
            {
                using (RegistryKey key = Registry.CurrentUser.OpenSubKey(SettingsRegPath, false))
                {
                    if (key != null)
                    {
                        object val = key.GetValue("DisabledSounds");
                        if (val is string)
                        {
                            string raw = (string)val;
                            string[] parts = raw.Split(new[] { '|' }, StringSplitOptions.RemoveEmptyEntries);
                            for (int i = 0; i < parts.Length; i++)
                            {
                                DisabledFiles.Add(parts[i]);
                            }
                        }
                    }
                }
            }
            catch { }
        }

        private static void SaveDisabledFiles()
        {
            try
            {
                using (RegistryKey key = Registry.CurrentUser.CreateSubKey(SettingsRegPath))
                {
                    if (key != null)
                    {
                        var list = new List<string>(DisabledFiles);
                        key.SetValue("DisabledSounds", string.Join("|", list.ToArray()), RegistryValueKind.String);
                    }
                }
            }
            catch { }
        }

        public static bool IsSoundDisabled(string fileName)
        {
            EnsureDisabledLoaded();
            if (string.IsNullOrEmpty(fileName)) return false;
            return DisabledFiles.Contains(fileName);
        }

        public static void SetSoundDisabled(string fileName, bool disabled)
        {
            EnsureDisabledLoaded();
            if (string.IsNullOrEmpty(fileName)) return;
            if (disabled)
            {
                DisabledFiles.Add(fileName);
            }
            else
            {
                DisabledFiles.Remove(fileName);
            }
            SaveDisabledFiles();
        }

        public static string[] GetCustomSoundFiles()
        {
            var results = new List<string>();
            try
            {
                string dir = CustomSoundsFolder;
                if (!Directory.Exists(dir)) return results.ToArray();

                string[] allFiles = Directory.GetFiles(dir);
                Array.Sort(allFiles, StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < allFiles.Length; i++)
                {
                    string ext = Path.GetExtension(allFiles[i]);
                    if (string.IsNullOrEmpty(ext)) continue;
                    for (int j = 0; j < SupportedExtensions.Length; j++)
                    {
                        if (string.Equals(ext, SupportedExtensions[j], StringComparison.OrdinalIgnoreCase))
                        {
                            results.Add(allFiles[i]);
                            break;
                        }
                    }
                }
            }
            catch { }
            return results.ToArray();
        }

        public static string[] GetActiveRandomSoundFiles()
        {
            EnsureDisabledLoaded();
            string[] all = GetCustomSoundFiles();
            var active = new List<string>(all.Length);
            for (int i = 0; i < all.Length; i++)
            {
                string name = Path.GetFileName(all[i]);
                if (!DisabledFiles.Contains(name))
                {
                    active.Add(all[i]);
                }
            }
            return active.ToArray();
        }

        public static bool IsSupportedAudioExtension(string path)
        {
            if (string.IsNullOrEmpty(path)) return false;
            string ext = Path.GetExtension(path);
            if (string.IsNullOrEmpty(ext)) return false;
            for (int j = 0; j < SupportedExtensions.Length; j++)
            {
                if (string.Equals(ext, SupportedExtensions[j], StringComparison.OrdinalIgnoreCase))
                {
                    return true;
                }
            }
            return false;
        }

        public static bool IsPathInsideCustomSoundsFolder(string candidatePath)
        {
            if (string.IsNullOrEmpty(candidatePath)) return false;
            try
            {
                string root = Path.GetFullPath(CustomSoundsFolder).TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar)
                    + Path.DirectorySeparatorChar;
                string full = Path.GetFullPath(candidatePath);
                return full.StartsWith(root, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
            }
        }

        public static int AddCustomSoundFiles(string[] sourcePaths)
        {
            if (sourcePaths == null || sourcePaths.Length == 0) return 0;
            string targetDir = CustomSoundsFolder;
            int added = 0;

            for (int i = 0; i < sourcePaths.Length; i++)
            {
                string src = sourcePaths[i];
                if (string.IsNullOrEmpty(src) || !File.Exists(src)) continue;
                if (!IsSupportedAudioExtension(src)) continue;
                try
                {
                    var fi = new FileInfo(src);
                    if (fi.Length <= 0 || fi.Length > MaxAudioFileSizeBytes) continue;

                    string fileName = Path.GetFileName(src);
                    if (string.IsNullOrEmpty(fileName)) continue;

                    string dest = Path.Combine(targetDir, fileName);
                    if (!IsPathInsideCustomSoundsFolder(dest)) continue;

                    if (!string.Equals(Path.GetFullPath(src), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                    {
                        File.Copy(src, dest, true);
                    }
                    SetSoundDisabled(fileName, false);
                    added++;
                }
                catch { }
            }
            return added;
        }

        private static SoundPlayer CreateLoadedPlayer(byte[] wavData)
        {
            var player = new SoundPlayer(new MemoryStream(wavData));
            player.Load();
            return player;
        }

        public static void Play(AlertSoundType type)
        {
            Play(type, null);
        }

        public static void Play(AlertSoundType type, string singleFileName)
        {
            if (_volumePercent <= 0) return;
            try
            {
                switch (type)
                {
                    case AlertSoundType.WindowsError:
                        SystemSounds.Hand.Play();
                        break;
                    case AlertSoundType.ShortLowBuzz:
                        PlayScaledTone(260.0, 140, true);
                        break;
                    case AlertSoundType.CustomSingle:
                        if (!PlayNamedCustomFile(singleFileName))
                        {
                            if (!PlayRandomCustomFile())
                            {
                                PlayScaledDoubleTone();
                            }
                        }
                        break;
                    case AlertSoundType.CustomRandom:
                        if (!PlayRandomCustomFile())
                        {
                            PlayScaledDoubleTone();
                        }
                        break;
                    case AlertSoundType.SoftDoubleTone:
                    default:
                        PlayScaledDoubleTone();
                        break;
                }
            }
            catch
            {
                try { SystemSounds.Beep.Play(); } catch { }
            }
        }

        private static void PlayScaledDoubleTone()
        {
            double vol = 0.45 * (_volumePercent / 100.0);
            byte[] wav = BuildDoubleToneWav(480.0, 310.0, 75, 45, 95, vol);
            using (var ms = new MemoryStream(wav))
            using (var player = new SoundPlayer(ms))
            {
                player.Play();
            }
        }

        private static void PlayScaledTone(double freq, int durMs, bool richHarmonic)
        {
            double vol = 0.45 * (_volumePercent / 100.0);
            byte[] wav = BuildSingleToneWav(freq, durMs, vol, richHarmonic);
            using (var ms = new MemoryStream(wav))
            using (var player = new SoundPlayer(ms))
            {
                player.Play();
            }
        }

        public static bool PlayNamedCustomFile(string fileName)
        {
            if (string.IsNullOrEmpty(fileName)) return false;
            // Reject any path traversal, rooted paths, or UNC paths
            if (!string.Equals(Path.GetFileName(fileName), fileName, StringComparison.Ordinal)) return false;
            if (!IsSupportedAudioExtension(fileName)) return false;

            string fullPath = Path.Combine(CustomSoundsFolder, fileName);
            if (!IsPathInsideCustomSoundsFolder(fullPath)) return false;
            return PlaySpecificFile(fullPath);
        }

        public static bool PlaySpecificFile(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return false;
            if (!IsPathInsideCustomSoundsFolder(fullPath)) return false;
            if (!IsSupportedAudioExtension(fullPath)) return false;
            if (!File.Exists(fullPath)) return false;
            try
            {
                CustomPlayer.Stop();
                CustomPlayer.Close();
                CustomPlayer.Volume = _volumePercent / 100.0;
                CustomPlayer.Open(new Uri(Path.GetFullPath(fullPath), UriKind.Absolute));
                CustomPlayer.Position = TimeSpan.Zero;
                CustomPlayer.Play();
                return true;
            }
            catch
            {
                return false;
            }
        }

        public static void StopCustomPlayback()
        {
            try
            {
                CustomPlayer.Stop();
                CustomPlayer.Close();
            }
            catch { }
        }

        public static bool DeleteCustomSoundFile(string fullPath)
        {
            if (string.IsNullOrEmpty(fullPath)) return false;
            if (!IsPathInsideCustomSoundsFolder(fullPath)) return false;
            if (!IsSupportedAudioExtension(fullPath)) return false;
            StopCustomPlayback();
            try
            {
                if (File.Exists(fullPath))
                {
                    string name = Path.GetFileName(fullPath);
                    File.Delete(fullPath);
                    SetSoundDisabled(name, false);
                    if (string.Equals(_lastPlayedFile, fullPath, StringComparison.OrdinalIgnoreCase))
                    {
                        _lastPlayedFile = null;
                    }
                    return true;
                }
            }
            catch { }
            return false;
        }

        private static bool PlayRandomCustomFile()
        {
            string[] files = GetActiveRandomSoundFiles();
            if (files.Length == 0) return false;

            string chosen;
            if (files.Length == 1)
            {
                chosen = files[0];
            }
            else
            {
                int idx = Rng.Next(files.Length);
                if (string.Equals(files[idx], _lastPlayedFile, StringComparison.OrdinalIgnoreCase))
                {
                    idx = (idx + 1 + Rng.Next(files.Length - 1)) % files.Length;
                }
                chosen = files[idx];
            }

            _lastPlayedFile = chosen;
            return PlaySpecificFile(chosen);
        }

        private static byte[] BuildDoubleToneWav(
            double freq1, double freq2,
            int dur1Ms, int gapMs, int dur2Ms,
            double volume)
        {
            const int sampleRate = 44100;
            int n1 = sampleRate * dur1Ms / 1000;
            int nGap = sampleRate * gapMs / 1000;
            int n2 = sampleRate * dur2Ms / 1000;
            int totalSamples = n1 + nGap + n2;

            short[] samples = new short[totalSamples];
            FillTone(samples, 0, n1, freq1, sampleRate, volume, false);
            FillTone(samples, n1 + nGap, n2, freq2, sampleRate, volume, false);

            return EncodePcm16Wav(samples, sampleRate);
        }

        private static byte[] BuildSingleToneWav(double freq, int durMs, double volume, bool richHarmonic)
        {
            const int sampleRate = 44100;
            int totalSamples = sampleRate * durMs / 1000;
            short[] samples = new short[totalSamples];
            FillTone(samples, 0, totalSamples, freq, sampleRate, volume, richHarmonic);
            return EncodePcm16Wav(samples, sampleRate);
        }

        private static void FillTone(
            short[] buffer, int offset, int count,
            double freq, int sampleRate, double volume, bool richHarmonic)
        {
            int fadeSamples = Math.Min(count / 5, sampleRate * 10 / 1000);
            for (int i = 0; i < count; i++)
            {
                double t = (double)i / sampleRate;
                double wave = Math.Sin(2.0 * Math.PI * freq * t);
                if (richHarmonic)
                {
                    wave = 0.7 * wave + 0.3 * Math.Sin(2.0 * Math.PI * (freq * 1.5) * t);
                }
                else
                {
                    wave = 0.85 * wave + 0.15 * Math.Sin(2.0 * Math.PI * (freq * 2.0) * t);
                }

                double env = 1.0;
                if (i < fadeSamples)
                {
                    env = (double)i / fadeSamples;
                }
                else if (i > count - fadeSamples)
                {
                    env = (double)(count - i) / fadeSamples;
                }

                double sampleVal = wave * env * volume * short.MaxValue;
                buffer[offset + i] = (short)Math.Max(short.MinValue, Math.Min(short.MaxValue, sampleVal));
            }
        }

        private static byte[] EncodePcm16Wav(short[] samples, int sampleRate)
        {
            int dataBytes = samples.Length * 2;
            using (var ms = new MemoryStream(44 + dataBytes))
            using (var bw = new BinaryWriter(ms))
            {
                bw.Write(new[] { 'R', 'I', 'F', 'F' });
                bw.Write(36 + dataBytes);
                bw.Write(new[] { 'W', 'A', 'V', 'E' });

                bw.Write(new[] { 'f', 'm', 't', ' ' });
                bw.Write(16);
                bw.Write((short)1);
                bw.Write((short)1);
                bw.Write(sampleRate);
                bw.Write(sampleRate * 2);
                bw.Write((short)2);
                bw.Write((short)16);

                bw.Write(new[] { 'd', 'a', 't', 'a' });
                bw.Write(dataBytes);
                for (int i = 0; i < samples.Length; i++)
                {
                    bw.Write(samples[i]);
                }
                return ms.ToArray();
            }
        }
    }
}
