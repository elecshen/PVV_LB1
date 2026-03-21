namespace PVV_LB1.Monitoring
{
    public record class ProgressControls
    {
        private static readonly Action Noop = delegate { };

        public Action Start { get; init; } = Noop;
        public Action Increment { get; init; } = Noop;
        public Action Stop { get; init; } = Noop;
    }
}
