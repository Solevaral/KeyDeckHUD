using System;
using System.Runtime.InteropServices;
using System.Threading;

// Windows Voice Capture DMO in source mode. All COM calls stay on the worker thread.
[ComVisible(true), Guid("59eff8b9-938c-4a26-82f2-95cb84cdc837"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
public interface IVoiceBuffer
{
    void SetLength(int bytes);
    void GetMaxLength(out int bytes);
    void GetBufferAndLength(IntPtr data, IntPtr length);
}
[ComVisible(true), ClassInterface(ClassInterfaceType.None)]
public sealed class VoiceBuffer : IVoiceBuffer
{
    internal IntPtr data = Marshal.AllocHGlobal(16000);
    internal int length;
    public void SetLength(int bytes)
    {
        if (bytes < 0 || bytes > 16000)
            throw new ArgumentException();
        length = bytes;
    }
    public void GetMaxLength(out int bytes)
    {
        bytes = 16000;
    }
    public void GetBufferAndLength(IntPtr p, IntPtr n)
    {
        if (p != IntPtr.Zero)
            Marshal.WriteIntPtr(p, data);
        if (n != IntPtr.Zero)
            Marshal.WriteInt32(n, length);
    }
}
class Voice
{
    [StructLayout(LayoutKind.Sequential)]
    struct Key
    {
        public Guid fmt;
        public int id;
    }
    [StructLayout(LayoutKind.Explicit, Size = 24)]
    struct Value
    {
        [FieldOffset(0)]
        public short type;
        [FieldOffset(8)]
        public int number;
    }
    [ComImport, Guid("886d8eeb-8cf2-4446-8d02-cdba1dbdcf99"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Props
    {
        void Count();
        void At();
        void Get();
        void Set(ref Key key, ref Value value);
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Media
    {
        public Guid major, sub;
        public int fixedSize, compressed, size;
        public Guid format;
        public IntPtr unk;
        public int bytes;
        public IntPtr data;
    }
    [StructLayout(LayoutKind.Sequential)]
    struct Output
    {
        public IntPtr buffer;
        public int status;
        public long timestamp, duration;
    }
    [ComImport, Guid("d8ad0f58-5494-4102-97c5-ec798e59bcf4"), InterfaceType(ComInterfaceType.InterfaceIsIUnknown)]
    interface Dmo
    {
        void StreamCount();
        void InputInfo();
        void OutputInfo();
        void InputType();
        void OutputType();
        void SetInput();
        void SetOutput(int stream, ref Media media, int flags);
        void InputCurrent();
        void OutputCurrent();
        void InputSize();
        void OutputSize();
        void Latency();
        void SetLatency();
        void Flush();
        void Discontinuity();
        void Allocate();
        void Free();
        void InputStatus();
        void Input();
        [PreserveSig]
        int ProcessOutput(int flags, int count, ref Output output, out int status);
    }
    static void Set(Props props, int id, int number, bool boolean)
    {
        var key = new Key { fmt = new Guid("6f52c567-0360-4bd2-9617-ccbf1421c939"), id = id + 2 };
        var v = new Value { type = (short)(boolean ? 11 : 3), number = boolean ? -number : number };
        props.Set(ref key, ref v);
    }
    public volatile bool Auto = true;
    public volatile int Manual = -42, Level = -80, Threshold = -48, Frames;
    public volatile bool Talking;
    public volatile string Error;
    volatile bool stop;
    Thread thread;
    public void Start(bool noise, bool echo)
    {
        thread = new Thread(new ThreadStart(delegate { Capture(noise, echo); }));
        thread.IsBackground = true;
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }
    public void Stop()
    {
        stop = true;
        if (thread != null)
            thread.Join(650);
    }
    void Capture(bool noise, bool echo)
    {
        var buffer = new VoiceBuffer();
        var output = new Output();
        IntPtr format = Marshal.AllocHGlobal(18);
        Silence reference = null;
        Dmo d = null;
        bool allocated = false;
        string stage = "Audio engine";
        try
        {
            d = (Dmo)Activator.CreateInstance(Type.GetTypeFromCLSID(new Guid("745057c7-f353-4f2d-a7ee-58434477730e")));
            var p = (Props)d;
            stage = "Audio mode";
            Set(p, 0, echo ? 0 : 5, false);
            Set(p, 1, 1, true);
            Set(p, 3, 1, true);
            stage = "Noise filter";
            Set(p, 6, noise ? 1 : 0, false);
            Set(p, 7, 0, true);
            stage = "Audio format";
            byte[] pcm = { 1, 0, 1, 0, 128, 62, 0, 0, 0, 125, 0, 0, 2, 0, 16, 0, 0, 0 };
            Marshal.Copy(pcm, 0, format, 18);
            var m = new Media { major = new Guid("73647561-0000-0010-8000-00aa00389b71"),
                                sub = new Guid("00000001-0000-0010-8000-00aa00389b71"),
                                fixedSize = 1,
                                size = 2,
                                format = new Guid("05589f81-c356-11ce-bf01-00aa0055595a"),
                                bytes = 18,
                                data = format };
            d.SetOutput(0, ref m, 0);
            if (echo)
                reference = new Silence();
            stage = "Microphone";
            d.Allocate();
            allocated = true;
            output.buffer = Marshal.GetComInterfaceForObject(buffer, typeof(IVoiceBuffer));
            var samples = new short[8000];
            int tick = Environment.TickCount;
            while (!stop)
            {
                buffer.length = 0;
                output.status = 0;
                int status;
                int hr = d.ProcessOutput(0, 1, ref output, out status);
                if (hr < 0)
                    Marshal.ThrowExceptionForHR(hr);
                if (buffer.length > 0)
                {
                    int n = buffer.length / 2;
                    Marshal.Copy(buffer.data, samples, 0, n);
                    for (int i = 0; i < n; i++)
                        Feed(samples[i]);
                    tick = Environment.TickCount;
                }
                else if (unchecked((uint)(Environment.TickCount - tick)) > 3000)
                {
                    Error = "No audio. Check the default microphone.";
                    break;
                }
                if ((output.status & 0x1000000) == 0)
                    Thread.Sleep(10);
            }
        }
        catch (Exception e)
        {
            Error = stage + " unavailable (" + e.HResult.ToString("X8") + ")";
        }
        finally
        {
            Talking = false;
            Level = -80;
            if (reference != null)
                reference.Dispose();
            if (allocated)
                try
                {
                    d.Free();
                }
                catch (COMException)
                {
                }
            if (d != null)
                Marshal.FinalReleaseComObject(d);
            if (output.buffer != IntPtr.Zero)
                Marshal.Release(output.buffer);
            Marshal.FreeHGlobal(buffer.data);
            Marshal.FreeHGlobal(format);
        }
    }
    // 20 ms frames. Look for periodic energy to reject short clicks and unvoiced noise.
    readonly double[] frame = new double[320];
    double previous, hp, floor = -62;
    int index, hold, hits;
    public void Feed(short sample)
    {
        hp = sample - previous + 0.96 * hp;
        previous = sample;
        frame[index++] = hp;
        if (index < 320)
            return;
        index = 0;
        double energy = 0;
        for (int i = 0; i < 320; i++)
            energy += frame[i] * frame[i];
        int db = (int)Math.Round(10 * Math.Log10(1e-8 + energy / (320.0 * 32768 * 32768)));
        bool voiced = false;
        if (db > -72)
        {
            for (int lag = 40; lag <= 215; lag += 2)
            {
                double dot = 0, a = 1, b = 1;
                for (int j = lag; j < 320; j += 2)
                {
                    double x = frame[j], y = frame[j - lag];
                    a += x * x;
                    b += y * y;
                    dot += x * y;
                }
                if (dot > 0.46 * Math.Sqrt(a * b))
                {
                    voiced = true;
                    break;
                }
            }
        }
        if (!voiced || db < floor + 5)
            floor += (Math.Max(-75, db) - floor) * (db < floor ? 0.08 : 0.018);
        Threshold = Auto ? Math.Max(-57, Math.Min(-24, (int)floor + 12)) : Manual;
        Level = Math.Min(0, db);
        if (db >= Threshold && voiced)
        {
            if (++hits >= 2)
                hold = 9;
        }
        else
        {
            hits = 0;
            if (hold > 0)
                hold--;
        }
        Talking = hold > 0;
        Frames++;
    }
}
