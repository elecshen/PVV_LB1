using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Diagnostics.Metrics;
using System.Runtime.Versioning;
using System.Text;

namespace PVV_LB1.Monitoring.Source.MultiAdapter
{
    [SupportedOSPlatform("windows")]
    public class CpuMultiLoadAdapter : IMultiLoadAdapter, IDisposable
    {
        private readonly PerformanceCounter[] _counters;
        private readonly string[] _names;
        private bool _disposed;

        public CpuMultiLoadAdapter(int cores)
        {
            _counters = new PerformanceCounter[cores];
            _names = new string[cores];

            for (int i = 0; i < cores; i++)
            {
                _counters[i] = new PerformanceCounter("Processor", "% Processor Time", i.ToString(), true);
                _counters[i].NextValue(); // прогрев
                _names[i] = $"Core {i}";
            }
        }

        public int[] GetCurrentValues()
        {
            if (_disposed) return new int[_counters.Length];

            int[] values = new int[_counters.Length];
            for (int i = 0; i < _counters.Length; i++)
            {
                try { values[i] = (int)_counters[i].NextValue(); }
                catch { values[i] = 100; }
            }
            return values;
        }

        public int GetMaxValue() => 100;
        public string[] GetNames() => _names;

        public void Dispose()
        {
            if (!_disposed)
            {
                GC.SuppressFinalize(this);
                foreach (var c in _counters) c?.Dispose();
                _disposed = true;
            }
        }
    }
}
