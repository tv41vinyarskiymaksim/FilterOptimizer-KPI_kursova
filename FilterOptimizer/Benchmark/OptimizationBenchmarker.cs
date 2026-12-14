using FilterOptimizer.Models;
using FilterOptimizer.Optimization;

namespace FilterOptimizer.Benchmark;

public class OptimizationBenchmarker
{
    private readonly IGlobalOptimizer _optimizer;

    public OptimizationBenchmarker(IGlobalOptimizer optimizer)
    {
        _optimizer = optimizer ?? throw new ArgumentNullException(nameof(optimizer));
    }

    public Dictionary<int, long> RunScalabilityTest(OptimizationTaskConfig baseConfig, int maxThreads)
    {
        ArgumentNullException.ThrowIfNull(baseConfig);
        if (maxThreads < 1)
            throw new ArgumentException("Максимальна кількість потоків має бути >= 1.");

        var results = new Dictionary<int, long>();
        int[] threadSteps = new[] { 1, 2, 4, 8, maxThreads }
            .Where(t => t <= maxThreads)
            .Distinct()
            .OrderBy(t => t)
            .ToArray();

        // Прогрів JIT-компілятора для точних замірів
        var warmupConfig = CloneConfig(baseConfig, 1);
        warmupConfig.MaxIterations = 5;
        _optimizer.Optimize(warmupConfig);

        foreach (int threads in threadSteps)
        {
            var testConfig = CloneConfig(baseConfig, threads);
            var result = _optimizer.Optimize(testConfig);
            results[threads] = result.ExecutionTimeMs;
        }

        return results;
    }

    public double CalculateSpeedup(long singleThreadMs, long multiThreadMs)
    {
        if (singleThreadMs <= 0) return 1.0;
        if (multiThreadMs <= 0) return singleThreadMs;
        return Math.Round((double)singleThreadMs / multiThreadMs, 2);
    }

    private static OptimizationTaskConfig CloneConfig(OptimizationTaskConfig src, int threads) => new()
    {
        FilterOrder = src.FilterOrder,
        SamplingFrequency = src.SamplingFrequency,
        CutoffFrequency = src.CutoffFrequency,
        TransitionCoefficientsCount = src.TransitionCoefficientsCount,
        MinCoefficientBound = src.MinCoefficientBound,
        MaxCoefficientBound = src.MaxCoefficientBound,
        MaxIterations = src.MaxIterations,
        PopulationSize = src.PopulationSize,
        TargetTolerance = src.TargetTolerance,
        ThreadCount = threads
    };
}