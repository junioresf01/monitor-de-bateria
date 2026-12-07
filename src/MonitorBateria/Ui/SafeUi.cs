namespace MonitorBateria.Ui;

/// <summary>Executa trabalho de UI sem deixar exceções virarem janelas de erro por cima do jogo.</summary>
public static class SafeUi
{
    public static bool Try(Action action)
    {
        try
        {
            action();
            return true;
        }
        catch (Exception e)
        {
            System.Diagnostics.Debug.WriteLine($"MonitorBateria: {e}");
            return false;
        }
    }
}
