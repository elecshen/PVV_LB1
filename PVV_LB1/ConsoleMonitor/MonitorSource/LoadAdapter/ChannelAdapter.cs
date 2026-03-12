using System.Threading.Channels;

namespace PVV_LB1.ConsoleMonitor.MonitorSource.LoadAdapter
{
    public class ChannelAdapter<T>(Channel<T> channel, int max) : ILoadAdapter
    {
        private readonly Channel<T> _channel = channel ?? throw new ArgumentNullException(nameof(channel));
        private readonly int _max = max;

        public int GetCurrent() => _channel.Reader.Count;

        public int GetMax() => _max;
    }
}