namespace IpMonitor.Core.Scanning;

public static class ScanPlanner
{
    /// <summary>
    /// Inizio del prossimo ciclo pianificato: un intervallo dopo l'inizio dell'ultimo.
    /// Se nel frattempo è già passato (ciclo più lungo dell'intervallo), quel ciclo non parte
    /// e si passa alla scadenza successiva.
    /// </summary>
    public static DateTime AfterCycle(DateTime cycleStart, TimeSpan interval, DateTime now)
    {
        var next = cycleStart + interval;
        while (next <= now)
        {
            next += interval;
        }

        return next;
    }
}
