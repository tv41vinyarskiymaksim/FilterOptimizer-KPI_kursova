namespace FilterOptimizer.Models;

public class OptimizationResult
{
    public double[] BestCoefficients { get; set; } = Array.Empty<double>();
    public double BestQualityScore { get; set; }
    public double StopbandAttenuationDb { get; set; }
    public int IterationsCompleted { get; set; }
    public long ExecutionTimeMs { get; set; }
    public bool IsConverged { get; set; }
}