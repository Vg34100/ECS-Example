# Runs a command on a separate, invisible Windows desktop and waits for it.
# Nothing appears on the user's screen: no window, no taskbar button, no focus change.
# Usage: powershell -NoProfile -ExecutionPolicy Bypass -File run-hidden.ps1 -WorkingDirectory <dir> -CommandLine "<exe and args>"
#    or: set RUN=<exe and args> and STDOUT=<file>, then pass -FromEnv (playtest.cmd does this: no nested quoting).
param(
    [Parameter(Mandatory = $true)][string]$WorkingDirectory,
    [string]$CommandLine,
    [switch]$FromEnv
)
if ($FromEnv) { $CommandLine = 'cmd.exe /d /c "' + $env:RUN + ' > "' + $env:STDOUT + '" 2>&1"' }

Add-Type -TypeDefinition @"
using System;
using System.Runtime.InteropServices;

public static class HiddenDesktop
{
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO
    {
        public int cb; public string lpReserved; public string lpDesktop; public string lpTitle;
        public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags;
        public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError;
    }

    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }

    [DllImport("user32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern IntPtr CreateDesktop(string name, IntPtr device, IntPtr devmode, int flags, uint access, IntPtr attributes);
    [DllImport("user32.dll")] static extern bool CloseDesktop(IntPtr desktop);
    [DllImport("kernel32.dll", SetLastError = true, CharSet = CharSet.Unicode)]
    static extern bool CreateProcess(string app, string commandLine, IntPtr pa, IntPtr ta, bool inherit, uint flags,
        IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] static extern uint WaitForSingleObject(IntPtr handle, uint ms);
    [DllImport("kernel32.dll")] static extern bool GetExitCodeProcess(IntPtr process, out uint code);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr handle);

    public static int Run(string commandLine, string dir)
    {
        const uint GENERIC_ALL = 0x10000000, CREATE_NO_WINDOW = 0x08000000;
        string name = "ecs-playtest";
        IntPtr desktop = CreateDesktop(name, IntPtr.Zero, IntPtr.Zero, 0, GENERIC_ALL, IntPtr.Zero);
        if (desktop == IntPtr.Zero) throw new Exception("CreateDesktop failed: " + Marshal.GetLastWin32Error());
        try
        {
            var si = new STARTUPINFO { cb = Marshal.SizeOf(typeof(STARTUPINFO)), lpDesktop = "WinSta0\\" + name };
            PROCESS_INFORMATION pi;
            if (!CreateProcess(null, commandLine, IntPtr.Zero, IntPtr.Zero, false, CREATE_NO_WINDOW, IntPtr.Zero, dir, ref si, out pi))
                throw new Exception("CreateProcess failed: " + Marshal.GetLastWin32Error());
            WaitForSingleObject(pi.hProcess, 0xFFFFFFFF);
            uint code; GetExitCodeProcess(pi.hProcess, out code);
            CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
            return (int)code;
        }
        finally { CloseDesktop(desktop); }
    }
}
"@

exit [HiddenDesktop]::Run($CommandLine, $WorkingDirectory)
