using System.Text.Json;
using FilterOptimizer.Benchmark;
using FilterOptimizer.Core;
using FilterOptimizer.Models;
using FilterOptimizer.Optimization;

namespace FilterOptimizer;

public class FilterOptimizationService
{
    public OptimizationResult ExecuteTask(OptimizationTaskConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        var filter = new FrequencySamplingFilter(
            config.FilterOrder,
            config.CutoffFrequency,
            config.SamplingFrequency,
            config.TransitionCoefficientsCount);

        var optimizer = new ParallelConstrainedOptimizer(filter);
        return optimizer.Optimize(config);
    }

    public void ExportResultToJson(OptimizationResult result, string filePath)
    {
        ArgumentNullException.ThrowIfNull(result);
        if (string.IsNullOrWhiteSpace(filePath))
            throw new ArgumentException("Шлях до файлу не може бути порожнім.");

        var options = new JsonSerializerOptions { WriteIndented = true };
        string json = JsonSerializer.Serialize(result, options);
        File.WriteAllText(filePath, json);
    }

    public Dictionary<int, long> RunDiagnostics(OptimizationTaskConfig config, int maxThreads)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        var filter = new FrequencySamplingFilter(
            config.FilterOrder,
            config.CutoffFrequency,
            config.SamplingFrequency,
            config.TransitionCoefficientsCount);

        var optimizer = new ParallelConstrainedOptimizer(filter);
        var benchmarker = new OptimizationBenchmarker(optimizer);
        return benchmarker.RunScalabilityTest(config, maxThreads);
    }
}