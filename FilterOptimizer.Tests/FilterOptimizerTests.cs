using FilterOptimizer;
using FilterOptimizer.Benchmark;
using FilterOptimizer.Core;
using FilterOptimizer.Models;
using FilterOptimizer.Optimization;

namespace FilterOptimizer.Tests;

public class FilterOptimizerTests
{
    [Fact] // TC-01
    public void ComputeMagnitudeResponse_AtZeroAndPi_ReturnsExpectedPassAndStopLevels()
    {
        var filter = new FrequencySamplingFilter(order: 33, cutoffFrequency: 200.0, samplingFrequency: 1000.0, transitionCount: 3);
        double[] coeffs = { 0.881178, 0.444718, 0.071942 };

        double magAtDc = filter.ComputeMagnitudeResponse(0.0, coeffs);
        double magAtNyquist = filter.ComputeMagnitudeResponse(Math.PI, coeffs);

        Assert.InRange(magAtDc, 0.95, 1.05);
        Assert.True(magAtNyquist < 0.01, $"Очікувалось затухання < 0.01 на частоті Найквіста, отримано {magAtNyquist}");
    }

    [Fact] // TC-02
    public void ComputeMagnitudeResponse_AtDirichletSingularities_DoesNotReturnNaNOrInfinity()
    {
        var filter = new FrequencySamplingFilter(order: 33, cutoffFrequency: 200.0);
        double[] coeffs = { 0.5, 0.3, 0.1 };

        for (int k = 0; k <= 16; k++)
        {
            double omega = 2.0 * Math.PI * k / 33.0;
            double response = filter.ComputeMagnitudeResponse(omega, coeffs);

            Assert.False(double.IsNaN(response));
            Assert.False(double.IsInfinity(response));
        }
    }

    [Fact] // TC-03
    public void EvaluateObjectiveFunction_OptimizedCoefficients_OutperformZeroCoefficients()
    {
        var filter = new FrequencySamplingFilter(order: 33, cutoffFrequency: 200.0);
        double[] zeroCoeffs = { 0.0, 0.0, 0.0 };
        double[] goodCoeffs = { 0.881178, 0.444718, 0.071942 };

        double zeroScore = filter.EvaluateObjectiveFunction(zeroCoeffs);
        double goodScore = filter.EvaluateObjectiveFunction(goodCoeffs);

        Assert.True(goodScore < zeroScore, $"Оптимальні коефіцієнти ({goodScore}) мають давати меншу похибку за нульові ({zeroScore}).");
    }

    [Fact] // TC-04
    public void Optimize_WithCustomBounds_KeepsAllCoefficientsStrictlyWithinBounds()
    {
        var config = new OptimizationTaskConfig
        {
            FilterOrder = 33,
            CutoffFrequency = 200.0,
            SamplingFrequency = 1000.0,
            TransitionCoefficientsCount = 3,
            MinCoefficientBound = 0.15,
            MaxCoefficientBound = 0.75,
            MaxIterations = 60,
            PopulationSize = 40,
            ThreadCount = 2
        };

        var service = new FilterOptimizationService();
        var result = service.ExecuteTask(config);

        Assert.All(result.BestCoefficients, c =>
        {
            Assert.InRange(c, 0.15, 0.75);
        });
    }

    [Fact] // TC-05
    public void Optimize_StandardConfiguration_ConvergesAndAchievesHighAttenuation()
    {
        var config = new OptimizationTaskConfig
        {
            FilterOrder = 33,
            CutoffFrequency = 200.0,
            SamplingFrequency = 1000.0,
            TransitionCoefficientsCount = 3,
            MaxIterations = 50,
            PopulationSize = 30,
            ThreadCount = Environment.ProcessorCount
        };

        var service = new FilterOptimizationService();
        var result = service.ExecuteTask(config);

        Assert.Equal(3, result.BestCoefficients.Length);
        Assert.True(result.StopbandAttenuationDb > 40.0, $"Очікувалось подавлення > 40 дБ, отримано {result.StopbandAttenuationDb} дБ");
        Assert.True(result.IterationsCompleted > 0);
    }

    [Fact] // TC-06
    public void ExportResultToJson_ValidResult_CreatesNonEmptyJsonFile()
    {
        var service = new FilterOptimizationService();
        var sampleResult = new OptimizationResult
        {
            BestCoefficients = new[] { 0.88, 0.44, 0.07 },
            BestQualityScore = 0.0004,
            StopbandAttenuationDb = 67.9,
            IterationsCompleted = 80,
            ExecutionTimeMs = 120,
            IsConverged = true
        };

        string tempFile = Path.Combine(Path.GetTempPath(), $"fsf_test_{Guid.NewGuid()}.json");

        try
        {
            service.ExportResultToJson(sampleResult, tempFile);

            Assert.True(File.Exists(tempFile));
            string content = File.ReadAllText(tempFile);
            Assert.Contains("BestCoefficients", content);
            Assert.Contains("0.88", content);
        }
        finally
        {
            if (File.Exists(tempFile))
                File.Delete(tempFile);
        }
    }

    [Fact] // TC-07
    public void Validate_MinBoundGreaterOrEqualMaxBound_ThrowsArgumentException()
    {
        var config = new OptimizationTaskConfig
        {
            MinCoefficientBound = 1.0,
            MaxCoefficientBound = 0.5
        };

        Assert.Throws<ArgumentException>(() => config.Validate());
    }

    [Theory] // TC-08
    [InlineData(32, 200.0, 1000.0)]  // Парний порядок фільтра
    [InlineData(3, 200.0, 1000.0)]   // Занадто малий порядок
    [InlineData(33, 550.0, 1000.0)]  // Частота зрізу >= Fs / 2
    [InlineData(33, -10.0, 1000.0)]  // Від'ємна частота
    public void Validate_InvalidFilterParameters_ThrowsArgumentException(int order, double cutoff, double fs)
    {
        var config = new OptimizationTaskConfig
        {
            FilterOrder = order,
            CutoffFrequency = cutoff,
            SamplingFrequency = fs
        };

        Assert.Throws<ArgumentException>(() => config.Validate());
    }

    [Fact] // TC-09
    public void RunScalabilityTest_MultiThreadedExecution_ReturnsValidTimingsAndSpeedup()
    {
        var config = new OptimizationTaskConfig
        {
            FilterOrder = 33,
            CutoffFrequency = 200.0,
            SamplingFrequency = 1000.0,
            MaxIterations = 10,
            PopulationSize = 16
        };

        var filter = new FrequencySamplingFilter(config.FilterOrder, config.CutoffFrequency, config.SamplingFrequency);
        var optimizer = new ParallelConstrainedOptimizer(filter);
        var benchmarker = new OptimizationBenchmarker(optimizer);

        int targetThreads = Math.Min(4, Environment.ProcessorCount);
        var timings = benchmarker.RunScalabilityTest(config, targetThreads);

        Assert.True(timings.ContainsKey(1));
        Assert.True(timings.ContainsKey(targetThreads));
        Assert.True(timings[1] >= 0 && timings[targetThreads] >= 0);

        // Перевірка формули розрахунку прискорення Speedup = T1 / Tp
        double expectedSpeedup = benchmarker.CalculateSpeedup(4000, 1000);
        Assert.Equal(4.0, expectedSpeedup);
    }

    [Fact] // TC-10
    public void Optimize_StressTestHighIterations_CompletesCleanly()
    {
        var config = new OptimizationTaskConfig
        {
            FilterOrder = 35,
            CutoffFrequency = 220.0,
            SamplingFrequency = 1000.0,
            MaxIterations = 40,
            PopulationSize = 30,
            TargetTolerance = 1e-12, // Примушуємо пройти всі 40 ітерацій
            ThreadCount = Environment.ProcessorCount
        };

        var service = new FilterOptimizationService();
        var result = service.ExecuteTask(config);

        Assert.Equal(40, result.IterationsCompleted);
        Assert.True(result.BestQualityScore < 0.05);
    }
}