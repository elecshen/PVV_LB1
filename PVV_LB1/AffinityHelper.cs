using System.Runtime.InteropServices;

namespace PVV_LB1
{
    public static class AffinityHelper
    {
        [DllImport("kernel32.dll")]
        private static extern IntPtr SetThreadAffinityMask(IntPtr hThread, IntPtr dwThreadAffinityMask);

        [DllImport("kernel32.dll")]
        private static extern IntPtr GetCurrentThread();

        public static void SetActiveCores(int coresNum)
        {
            int affinityMask = (1 << coresNum) - 1;
            IntPtr affinityMaskPtr = new(affinityMask);
            SetThreadAffinityMask(GetCurrentThread(), affinityMaskPtr);
        }
    }
}