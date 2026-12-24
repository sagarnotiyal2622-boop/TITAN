using System.Runtime.InteropServices;

namespace Titan.Service;

/// <summary>Real readings: processor and memory from Windows, the card from NVIDIA's own library.</summary>
public sealed unsafe partial class Meters
{
    [StructLayout(LayoutKind.Sequential)] struct Mem { public uint Size, Load; public ulong Total, Free, P1, P2, P3, P4, P5; }
    [DllImport("kernel32")] static extern bool GetSystemTimes(out long idle, out long kernel, out long user); [DllImport("kernel32")] static extern bool GlobalMemoryStatusEx(ref Mem m);
    [DllImport("nvml", EntryPoint = "nvmlInit_v2")] static extern int NvInit(); [DllImport("nvml", EntryPoint = "nvmlDeviceGetHandleByIndex_v2")] static extern int NvDev(uint i, out nint d); [DllImport("nvml", EntryPoint = "nvmlDeviceGetUtilizationRates")] static extern int NvUse(nint d, uint* two); [DllImport("nvml", EntryPoint = "nvmlDeviceGetTemperature")] static extern int NvHeat(nint d, int which, out uint c);
    long _i, _k, _u; nint _d; readonly bool _nv;
    public Meters() { try { _nv = NvInit() == 0 && NvDev(0, out _d) == 0; } catch (Exception e) when (e is DllNotFoundException or EntryPointNotFoundException) { } Read(); }
    public (float Cpu, float Ram, float Gpu, string Heat) Read()
    {
        GetSystemTimes(out var i, out var k, out var u); double all = k - _k + (u - _u), idle = i - _i; (_i, _k, _u) = (i, k, u); var m = new Mem { Size = (uint)sizeof(Mem) }; GlobalMemoryStatusEx(ref m); float g = 0; var h = "–"; if (_nv) { var two = stackalloc uint[2]; if (NvUse(_d, two) == 0) g = two[0] / 100f; if (NvHeat(_d, 0, out var c) == 0) h = c + "°"; }
        return ((float)(all > 0 ? Math.Clamp(1 - idle / all, 0, 1) : 0), m.Load / 100f, g, h);
    }
}
