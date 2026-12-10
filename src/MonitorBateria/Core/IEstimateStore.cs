namespace MonitorBateria.Core;

/// <summary>Guarda o <see cref="EstimatorState"/> de cada aparelho entre execuções. Nunca lança exceção.</summary>
public interface IEstimateStore
{
    EstimatorState? Load(string device);
    void Save(string device, EstimatorState state);
}
