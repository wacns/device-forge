# Starts a program on a desktop of its own that is never shown: no window, no focus stolen, and it still draws as usual.
#   . .\tools\hidden.ps1 ; $p = Start-Hidden $exe @('-arg', '"a path"')      a normal Process object (WaitForExit, ExitCode, Id)
if (-not ('HiddenDesktop' -as [type])) {
    Add-Type -TypeDefinition @'
using System;
using System.ComponentModel;
using System.Diagnostics;
using System.Runtime.InteropServices;
using System.Text;
public static class HiddenDesktop {
    [StructLayout(LayoutKind.Sequential, CharSet = CharSet.Unicode)]
    struct STARTUPINFO { public int cb; public string lpReserved, lpDesktop, lpTitle; public int dwX, dwY, dwXSize, dwYSize, dwXCountChars, dwYCountChars, dwFillAttribute, dwFlags; public short wShowWindow, cbReserved2; public IntPtr lpReserved2, hStdInput, hStdOutput, hStdError; }
    [StructLayout(LayoutKind.Sequential)]
    struct PROCESS_INFORMATION { public IntPtr hProcess, hThread; public int dwProcessId, dwThreadId; }
    [DllImport("user32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern IntPtr CreateDesktopW(string name, IntPtr device, IntPtr mode, int flags, uint access, IntPtr security);
    [DllImport("kernel32.dll", CharSet = CharSet.Unicode, SetLastError = true)]
    static extern bool CreateProcessW(string app, StringBuilder cmd, IntPtr pa, IntPtr ta, bool inherit, uint flags, IntPtr env, string dir, ref STARTUPINFO si, out PROCESS_INFORMATION pi);
    [DllImport("kernel32.dll")] static extern bool CloseHandle(IntPtr h);
    static IntPtr desk;   // open as long as this shell lives; the desktop goes away with its last user
    const string Name = "SolderlineTests";
    public static Process Start(string exe, string args, string dir) {
        if (desk == IntPtr.Zero) desk = CreateDesktopW(Name, IntPtr.Zero, IntPtr.Zero, 0, 0x10000000, IntPtr.Zero);
        if (desk == IntPtr.Zero) throw new Win32Exception();
        var si = new STARTUPINFO(); si.cb = Marshal.SizeOf(si); si.lpDesktop = "WinSta0\\" + Name;
        PROCESS_INFORMATION pi;
        if (!CreateProcessW(null, new StringBuilder("\"" + exe + "\" " + args), IntPtr.Zero, IntPtr.Zero, false, 0, IntPtr.Zero, dir, ref si, out pi)) throw new Win32Exception();
        var p = Process.GetProcessById(pi.dwProcessId);
        var keep = p.Handle;   // or its exit code is lost
        CloseHandle(pi.hThread); CloseHandle(pi.hProcess);
        return p;
    }
}
'@
}
function Start-Hidden([string]$Exe, [string[]]$Arguments) { return [HiddenDesktop]::Start($Exe, ($Arguments -join ' '), (Split-Path $Exe -Parent)) }
