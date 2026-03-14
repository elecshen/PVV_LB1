using System.Diagnostics;
using System.Runtime.InteropServices;

namespace PVV_LB1
{
    public static class AffinityHelper
    {
        [DllImport("kernel32.dll", SetLastError = true)]
        static extern bool SetProcessAffinityMask(IntPtr hProcess, IntPtr dwProcessAffinityMask);

        public static void SetActiveCores(int coresNum)
        {
            Process currentProcess = Process.GetCurrentProcess();
            int affinityMask = (1 << coresNum) - 1;
            IntPtr affinityMaskPtr = new(affinityMask);
            if (!SetProcessAffinityMask(currentProcess.Handle, affinityMaskPtr))
            {
                throw new Exception("Не удалось установить маску процессора. Ошибка: " + Marshal.GetLastWin32Error());
            }
        }
    }
}