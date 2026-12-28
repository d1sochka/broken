using System;
using System.Diagnostics;
using System.Reflection;

namespace Broken
{
    public static class Autostart
    {
        private const string TaskName = "BrokenBypassAutostart";

        public static bool IsEnabled()
        {
            try
            {
                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = "/Query /TN \"" + TaskName + "\"",
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(3000);
                    return p.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }

        public static bool SetEnabled(bool enable)
        {
            try
            {
                string exePath = Assembly.GetExecutingAssembly().Location;
                string args = enable
                    ? "/Create /F /RL HIGHEST /SC ONLOGON /TN \"" + TaskName + "\" /TR \"\\\"" + exePath + "\\\"\""
                    : "/Delete /F /TN \"" + TaskName + "\"";

                var psi = new ProcessStartInfo
                {
                    FileName = "schtasks.exe",
                    Arguments = args,
                    UseShellExecute = false,
                    CreateNoWindow = true,
                    RedirectStandardOutput = true,
                    RedirectStandardError = true
                };
                using (var p = Process.Start(psi))
                {
                    p.WaitForExit(4000);
                    return p.ExitCode == 0;
                }
            }
            catch
            {
                return false;
            }
        }
    }
}
