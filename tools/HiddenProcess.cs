using System;
using System.ComponentModel;
using System.Runtime.InteropServices;

/// <summary>
/// Runs a program on its own Windows desktop, one that is never shown. Its windows are real and
/// still draw on the GPU, but they cannot appear on screen, take focus or see the user's mouse.
/// Compiled by tools/playtest.ps1 (Windows PowerShell, so C# 5).
/// </summary>
public sealed class HiddenProcess
{
    private const string DesktopName = "playtest";
    private const uint GenericAll = 0x10000000, CreateNoWindow = 0x08000000, StillRunning = 0x102;

    // Held for the life of the script: Windows deletes a desktop once nothing has it open.
    private static readonly IntPtr Desktop = CreateDesktop(DesktopName, null, IntPtr.Zero, 0, GenericAll, IntPtr.Zero);

    private readonly IntPtr _handle;

    public int Id { get; private set; }

    /// <summary>Output goes to files through cmd, which also makes this the root of the process tree.</summary>
    public HiddenProcess(string exe, string arguments, string workingDirectory, string outFile, string errFile)
    {
        if (Desktop == IntPtr.Zero) throw new InvalidOperationException("could not create the hidden desktop");

        string command = string.Format("cmd.exe /d /s /c \"\"{0}\" {1} > \"{2}\" 2> \"{3}\"\"", exe, arguments, outFile, errFile);
        StartupInfo startup = new StartupInfo();
        startup.Size = Marshal.SizeOf(typeof(StartupInfo));
        startup.Desktop = DesktopName;

        ProcessInfo info;
        if (!CreateProcess(null, new System.Text.StringBuilder(command), IntPtr.Zero, IntPtr.Zero, false,
                           CreateNoWindow, IntPtr.Zero, workingDirectory, ref startup, out info))
            throw new Win32Exception();

        CloseHandle(info.Thread);
        _handle = info.Process;
        Id = info.ProcessId;
    }

    public bool HasExited { get { return WaitForSingleObject(_handle, 0) != StillRunning; } }

    public void WaitForExit() { WaitForSingleObject(_handle, 0xFFFFFFFF); }

    public int ExitCode
    {
        get { int code; GetExitCodeProcess(_handle, out code); return code; }
    }

    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    private struct StartupInfo
    {
        public int Size;
        public string Reserved, Desktop, Title;
        public int X, Y, XSize, YSize, XChars, YChars, Fill, Flags;
        public short ShowWindow, Reserved2Size;
        public IntPtr Reserved2, StdInput, StdOutput, StdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    private struct ProcessInfo
    {
        public IntPtr Process, Thread;
        public int ProcessId, ThreadId;
    }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern IntPtr CreateDesktop(string name, string device, IntPtr mode, int flags, uint access, IntPtr security);

    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    private static extern bool CreateProcess(string app, System.Text.StringBuilder command, IntPtr processSecurity,
        IntPtr threadSecurity, bool inherit, uint flags, IntPtr environment, string directory,
        ref StartupInfo startup, out ProcessInfo info);

    [DllImport("kernel32.dll")] private static extern uint WaitForSingleObject(IntPtr handle, uint milliseconds);
    [DllImport("kernel32.dll")] private static extern bool GetExitCodeProcess(IntPtr handle, out int code);
    [DllImport("kernel32.dll")] private static extern bool CloseHandle(IntPtr handle);
}
