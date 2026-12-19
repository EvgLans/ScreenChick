using System.IO;
using System.Runtime.InteropServices;

namespace ScreenChick.UI;

public enum UiSound
{
    Stamp,
    Draw,
    Snap,
    Delete,
    Done,
}

/// <summary>
/// Reliable, gentle, polyphonic tactile audio feedback using a persistent Win32 waveOut stream.
/// Keeping the stream warm eliminates WASAPI wake-up drops ("every other sound missing") and lets
/// rapid clicks layer smoothly without cutting each other off. Every interactive sound cycles
/// through soft musical variations, while Done keeps one calm confirmation chime.
/// </summary>
public static class UiSounds
{
    private const int SampleRate = 48000;
    private const int Channels = 2;
    private const int ChunkFrames = 1024; // ~21.3 ms per chunk
    private const int BufferCount = 6;    // ~128 ms ring headroom -> zero underruns

    public static volatile bool Enabled;

    private static readonly object Gate = new();
    private static readonly Dictionary<UiSound, float[][]> Clips = BuildAllClips();
    private static readonly Dictionary<UiSound, int> NextIndex = [];
    private static readonly List<ActiveVoice> Voices = [];

    private static nint _waveOut;
    private static bool _useFloat;
    private static bool _engineFailed;
    private static bool _engineStarted;
    private static AutoResetEvent? _bufferDone;
    private static Thread? _audioThread;

    private sealed class ActiveVoice(float[] samples)
    {
        public readonly float[] Samples = samples;
        public int Position;
    }

    public static void Play(UiSound sound)
    {
        if (!Enabled || _engineFailed) return;
        try
        {
            EnsureStarted();
            if (_engineFailed) return;

            var bank = Clips[sound];
            lock (Gate)
            {
                var idx = NextIndex.GetValueOrDefault(sound, 0);
                NextIndex[sound] = (idx + 1) % bank.Length;
                if (Voices.Count >= 8) Voices.RemoveAt(0);
                Voices.Add(new ActiveVoice(bank[idx]));
            }
        }
        catch
        {
            _engineFailed = true;
        }
    }

    public static int VariationCount(UiSound sound) => Clips[sound].Length;

    /// <summary>Exports a clip variation as a standard 16-bit PCM WAV (useful for tests/inspection).</summary>
    internal static byte[] BuildWav(UiSound sound, int variation = 0)
    {
        var bank = Clips[sound];
        var samples = bank[Math.Clamp(variation, 0, bank.Length - 1)];
        var dataBytes = samples.Length * 2;
        using var ms = new MemoryStream(44 + dataBytes);
        using var w = new BinaryWriter(ms);

        w.Write("RIFF"u8);
        w.Write(36 + dataBytes);
        w.Write("WAVE"u8);
        w.Write("fmt "u8);
        w.Write(16);
        w.Write((short)1);
        w.Write((short)1);
        w.Write(SampleRate);
        w.Write(SampleRate * 2);
        w.Write((short)2);
        w.Write((short)16);
        w.Write("data"u8);
        w.Write(dataBytes);

        foreach (var s in samples)
            w.Write((short)Math.Clamp(Math.Round(s * short.MaxValue), short.MinValue, short.MaxValue));

        return ms.ToArray();
    }

    private static Dictionary<UiSound, float[][]> BuildAllClips() => new()
    {
        // Soft warm felt-marimba / water-droplet variations (gentle pentatonic pitches)
        [UiSound.Stamp] =
        [
            Finish(MakeDroplet(349.23, 523.25, 0.072, 0.105)), // F4 -> C5
            Finish(MakeDroplet(392.00, 587.33, 0.072, 0.105)), // G4 -> D5
            Finish(MakeDroplet(440.00, 659.25, 0.072, 0.105)), // A4 -> E5
            Finish(MakeDroplet(329.63, 493.88, 0.072, 0.105)), // E4 -> B4
        ],
        // Very soft muted wooden brush taps (low, warm, never harsh)
        [UiSound.Draw] =
        [
            Finish(MakeTap(260, 175, 0.052, 0.095)),
            Finish(MakeTap(290, 195, 0.052, 0.095)),
            Finish(MakeTap(240, 165, 0.052, 0.095)),
        ],
        // Delicate warm double-note chimes for snapping & layout switches
        [UiSound.Snap] =
        [
            Finish(MakeChime(440.00, 587.33, 0.100, 0.098)),
            Finish(MakeChime(493.88, 659.25, 0.100, 0.098)),
            Finish(MakeChime(392.00, 523.25, 0.100, 0.098)),
        ],
        // Soft downward exhale/puff for deleting an element
        [UiSound.Delete] =
        [
            Finish(MakeTap(310, 155, 0.068, 0.095)),
            Finish(MakeTap(285, 145, 0.068, 0.095)),
            Finish(MakeTap(330, 165, 0.068, 0.095)),
        ],
        // Single calm signature confirmation chord for Enter / Save / Finish
        [UiSound.Done] =
        [
            Finish(MakeDoneChord()),
        ],
    };

    private static float[] MakeDroplet(double f0, double f1, double durationSec, double gain)
    {
        var n = (int)(SampleRate * durationSec);
        var buf = new float[n];
        double phase = 0;
        var attack = (int)(SampleRate * 0.010);

        for (var i = 0; i < n; i++)
        {
            var p = (double)i / n;
            var freq = f0 + (f1 - f0) * Math.Sin(p * Math.PI * 0.5);
            phase += 2 * Math.PI * freq / SampleRate;

            var env = SmoothEnv(i, n, attack, decay: 3.4);
            // Warm fundamental + tiny soft octave
            var sample = Math.Sin(phase) * 0.90 + Math.Sin(phase * 2) * 0.10 * (1 - p);
            buf[i] = (float)(sample * env * gain);
        }
        return buf;
    }

    private static float[] MakeTap(double f0, double f1, double durationSec, double gain)
    {
        var n = (int)(SampleRate * durationSec);
        var buf = new float[n];
        double phase = 0;
        var attack = (int)(SampleRate * 0.008);

        for (var i = 0; i < n; i++)
        {
            var p = (double)i / n;
            var freq = f0 + (f1 - f0) * p;
            phase += 2 * Math.PI * freq / SampleRate;
            var env = SmoothEnv(i, n, attack, decay: 4.4);
            buf[i] = (float)(Math.Sin(phase) * env * gain);
        }
        return buf;
    }

    private static float[] MakeChime(double f1, double f2, double durationSec, double gain)
    {
        var n = (int)(SampleRate * durationSec);
        var buf = new float[n];
        var split = (int)(n * 0.36);
        var attack = (int)(SampleRate * 0.010);

        for (var i = 0; i < n; i++)
        {
            var t = (double)i / SampleRate;
            var s1 = Math.Sin(2 * Math.PI * f1 * t) * SmoothEnv(i, n, attack, decay: 3.8);
            double s2 = 0;
            if (i >= split)
            {
                var i2 = i - split;
                var n2 = n - split;
                var t2 = (double)i2 / SampleRate;
                s2 = Math.Sin(2 * Math.PI * f2 * t2) * SmoothEnv(i2, n2, attack, decay: 3.4);
            }
            buf[i] = (float)((s1 * 0.55 + s2 * 0.65) * gain);
        }
        return buf;
    }

    private static float[] MakeDoneChord()
    {
        const double durationSec = 0.145;
        const double gain = 0.098;
        var n = (int)(SampleRate * durationSec);
        var buf = new float[n];
        var attack = (int)(SampleRate * 0.014);
        var delay2 = (int)(SampleRate * 0.030);

        for (var i = 0; i < n; i++)
        {
            var t = (double)i / SampleRate;
            // Warm soft C5 + E5 + G4 felt chord
            var a = (Math.Sin(2 * Math.PI * 392.00 * t) * 0.35 + Math.Sin(2 * Math.PI * 523.25 * t) * 0.55)
                    * SmoothEnv(i, n, attack, decay: 3.0);
            double b = 0;
            if (i >= delay2)
            {
                var i2 = i - delay2;
                var n2 = n - delay2;
                var t2 = (double)i2 / SampleRate;
                b = Math.Sin(2 * Math.PI * 659.25 * t2) * 0.50 * SmoothEnv(i2, n2, attack, decay: 2.8);
            }
            buf[i] = (float)((a + b) * gain);
        }
        return buf;
    }

    /// <summary>
    /// Smoothly tapers each clip to exact zero with a cosine-squared release so it never lingers
    /// in a low-bit staircase tail, and applies a gentle zero-phase low-pass pass to eliminate any high-frequency hiss.
    /// </summary>
    private static float[] Finish(float[] src)
    {
        var n = src.Length;
        var work = new double[n];
        for (var i = 0; i < n; i++) work[i] = src[i];

        // Zero-phase gentle low-pass (~3.2 kHz cutoff at 48 kHz) -> removes all high-frequency fizz
        const double alpha = 0.34;
        for (var pass = 0; pass < 2; pass++)
        {
            double prev = 0;
            for (var i = 0; i < n; i++) { prev += alpha * (work[i] - prev); work[i] = prev; }
            prev = 0;
            for (var i = n - 1; i >= 0; i--) { prev += alpha * (work[i] - prev); work[i] = prev; }
        }

        // Enforce exact zero endpoints with a silky cosine taper over the final 25% of the clip
        var fadeStart = (int)(n * 0.72);
        var fadeLen = Math.Max(1, n - fadeStart);
        var result = new float[n];
        for (var i = 0; i < n; i++)
        {
            var v = work[i];
            if (i >= fadeStart)
            {
                var t = (double)(i - fadeStart) / fadeLen;
                var w = 0.5 * (1.0 + Math.Cos(Math.PI * t));
                v *= w * w;
            }
            // Clamp sub-audible tail directly to 0 to prevent 1-LSB quantization noise
            result[i] = Math.Abs(v) < 0.00018 ? 0f : (float)v;
        }
        result[0] = 0f;
        result[n - 1] = 0f;
        return result;
    }

    private static double SmoothEnv(int i, int total, int attack, double decay)
    {
        var att = i < attack ? 0.5 * (1 - Math.Cos(Math.PI * i / attack)) : 1.0;
        var p = (double)i / total;
        var rel = Math.Exp(-decay * p) * Math.Cos(p * Math.PI * 0.5);
        return att * rel;
    }

    // ---- Persistent Win32 waveOut mixer (48 kHz stereo, 32-bit IEEE float with 16-bit PCM fallback) ----

    private static void EnsureStarted()
    {
        if (_engineStarted || _engineFailed) return;
        lock (Gate)
        {
            if (_engineStarted || _engineFailed) return;

            _bufferDone = new AutoResetEvent(false);
            const uint CallbackEvent = 0x00050000;
            var eventHandle = _bufferDone.SafeWaitHandle.DangerousGetHandle();

            // Prefer native 32-bit IEEE float 48 kHz stereo: zero resampling and zero 16-bit tail quantization hiss.
            var floatFmt = new WaveFormatEx
            {
                FormatTag = 3, // WAVE_FORMAT_IEEE_FLOAT
                Channels = Channels,
                SamplesPerSec = SampleRate,
                BitsPerSample = 32,
                BlockAlign = Channels * 4,
                AvgBytesPerSec = SampleRate * Channels * 4,
            };
            var res = WaveOutOpen(out _waveOut, -1, ref floatFmt, eventHandle, 0, CallbackEvent);
            if (res == 0 && _waveOut != 0)
            {
                _useFloat = true;
            }
            else
            {
                var pcmFmt = new WaveFormatEx
                {
                    FormatTag = 1, // WAVE_FORMAT_PCM
                    Channels = Channels,
                    SamplesPerSec = SampleRate,
                    BitsPerSample = 16,
                    BlockAlign = Channels * 2,
                    AvgBytesPerSec = SampleRate * Channels * 2,
                };
                res = WaveOutOpen(out _waveOut, -1, ref pcmFmt, eventHandle, 0, CallbackEvent);
                if (res != 0 || _waveOut == 0)
                {
                    _engineFailed = true;
                    return;
                }
                _useFloat = false;
            }

            _engineStarted = true;
            _audioThread = new Thread(AudioLoop) { IsBackground = true, Name = "ScreenChick.Audio", Priority = ThreadPriority.AboveNormal };
            _audioThread.Start();
        }
    }

    private static void AudioLoop()
    {
        var bytesPerSample = _useFloat ? 4 : 2;
        var bufferBytes = ChunkFrames * Channels * bytesPerSample;
        var floatBuffers = _useFloat ? new float[BufferCount][] : null;
        var pcmBuffers = _useFloat ? null : new short[BufferCount][];
        var handles = new GCHandle[BufferCount];
        var headerPtrs = new nint[BufferCount];
        var hdrSize = Marshal.SizeOf<WaveHdr>();
        var flagsOffset = Marshal.OffsetOf<WaveHdr>(nameof(WaveHdr.Flags)).ToInt32();

        try
        {
            for (var i = 0; i < BufferCount; i++)
            {
                if (_useFloat)
                {
                    floatBuffers![i] = new float[ChunkFrames * Channels];
                    handles[i] = GCHandle.Alloc(floatBuffers[i], GCHandleType.Pinned);
                }
                else
                {
                    pcmBuffers![i] = new short[ChunkFrames * Channels];
                    handles[i] = GCHandle.Alloc(pcmBuffers[i], GCHandleType.Pinned);
                }
                var hdr = new WaveHdr
                {
                    Data = handles[i].AddrOfPinnedObject(),
                    BufferLength = bufferBytes,
                };
                headerPtrs[i] = Marshal.AllocHGlobal(hdrSize);
                Marshal.StructureToPtr(hdr, headerPtrs[i], false);
                WaveOutPrepareHeader(_waveOut, headerPtrs[i], hdrSize);
                WaveOutWrite(_waveOut, headerPtrs[i], hdrSize);
            }

            const uint WhdrDone = 0x00000001;
            var next = 0;
            while (true)
            {
                _bufferDone!.WaitOne(15);
                // Always refill in strict FIFO ring order so chunks can never play out of order.
                for (var checkedCount = 0; checkedCount < BufferCount; checkedCount++)
                {
                    var flags = (uint)Marshal.ReadInt32(headerPtrs[next], flagsOffset);
                    if ((flags & WhdrDone) == 0) break;

                    if (_useFloat) FillChunkFloat(floatBuffers![next]);
                    else FillChunkPcm(pcmBuffers![next]);
                    WaveOutWrite(_waveOut, headerPtrs[next], hdrSize);
                    next = (next + 1) % BufferCount;
                }
            }
        }
        catch
        {
            _engineFailed = true;
        }
    }

    private static void FillChunkFloat(float[] dest)
    {
        Array.Clear(dest);
        lock (Gate)
        {
            if (Voices.Count == 0) return;

            for (var frame = 0; frame < ChunkFrames; frame++)
            {
                float mix = 0;
                for (var v = Voices.Count - 1; v >= 0; v--)
                {
                    var voice = Voices[v];
                    if (voice.Position < voice.Samples.Length)
                        mix += voice.Samples[voice.Position++];
                    if (voice.Position >= voice.Samples.Length)
                        Voices.RemoveAt(v);
                }
                if (mix != 0)
                {
                    var clamped = Math.Clamp(mix, -0.95f, 0.95f);
                    dest[frame * 2] = clamped;
                    dest[frame * 2 + 1] = clamped;
                }
            }
        }
    }

    private static void FillChunkPcm(short[] dest)
    {
        Array.Clear(dest);
        lock (Gate)
        {
            if (Voices.Count == 0) return;

            for (var frame = 0; frame < ChunkFrames; frame++)
            {
                float mix = 0;
                for (var v = Voices.Count - 1; v >= 0; v--)
                {
                    var voice = Voices[v];
                    if (voice.Position < voice.Samples.Length)
                        mix += voice.Samples[voice.Position++];
                    if (voice.Position >= voice.Samples.Length)
                        Voices.RemoveAt(v);
                }
                if (mix != 0)
                {
                    var sample = (short)Math.Clamp(Math.Round(mix * short.MaxValue), short.MinValue, short.MaxValue);
                    dest[frame * 2] = sample;
                    dest[frame * 2 + 1] = sample;
                }
            }
        }
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveFormatEx
    {
        public ushort FormatTag;
        public ushort Channels;
        public uint SamplesPerSec;
        public uint AvgBytesPerSec;
        public ushort BlockAlign;
        public ushort BitsPerSample;
        public ushort Size;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct WaveHdr
    {
        public nint Data;
        public int BufferLength;
        public int BytesRecorded;
        public nint User;
        public uint Flags;
        public uint Loops;
        public nint Next;
        public nint Reserved;
    }

    [DllImport("winmm.dll", EntryPoint = "waveOutOpen")]
    private static extern int WaveOutOpen(out nint hWaveOut, int deviceId, ref WaveFormatEx format, nint callback, nint instance, uint flags);

    [DllImport("winmm.dll", EntryPoint = "waveOutPrepareHeader")]
    private static extern int WaveOutPrepareHeader(nint hWaveOut, nint header, int size);

    [DllImport("winmm.dll", EntryPoint = "waveOutWrite")]
    private static extern int WaveOutWrite(nint hWaveOut, nint header, int size);
}
