using System.Diagnostics;

namespace PVV_LB1
{
    public static class Profiler
    {
        public static readonly Dictionary<string, List<TimeSpan>> _profiles = [];

        public static IDisposable Step(string name)
        {
            return new ProfileScope(name);
        }

        private class ProfileScope(string name) : IDisposable
        {
            private readonly string _name = name;
            private readonly Stopwatch _sw = Stopwatch.StartNew();

            public void Dispose()
            {
                _sw.Stop();
                lock (_profiles)
                {
                    if (!_profiles.ContainsKey(_name))
                        _profiles[_name] = [];
                    _profiles[_name].Add(_sw.Elapsed);
                }
            }
        }
    }
}
