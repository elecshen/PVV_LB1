namespace PVV_LB1.Monitoring.Source.Modules
{
    /// <summary>Модуль вывода в консоль</summary>
    public interface IModuleLogger
    {
        IEnumerable<string> GetConsoleLines(int availableWidth);
    }
}
