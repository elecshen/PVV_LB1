namespace PVV_LB1.Monitoring.Source.Modules
{
    /// <summary>Модуль прогресса</summary>
    public interface IModuleProgress
    {
        void SetTarget(int target);
        void Increment();
        void Increment(int delta = 1);
        void StartTiming();
        void StopTiming();
        double GetSpeed();                    // единиц в секунду
        TimeSpan GetEstimatedTimeLeft();
        string GetFileLogLine();              // строка для log.txt
    }
}
