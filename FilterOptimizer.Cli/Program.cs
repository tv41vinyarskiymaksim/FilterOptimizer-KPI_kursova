using FilterOptimizer;
using FilterOptimizer.Benchmark;
using FilterOptimizer.Core;
using FilterOptimizer.Models;
using FilterOptimizer.Optimization;

Console.OutputEncoding = System.Text.Encoding.UTF8;
Console.WriteLine("=== Модуль глобальної оптимізації передавальної функції цифрового фільтра (FSF) ===\n");

var config = new OptimizationTaskConfig
{
    FilterOrder = 33,
    SamplingFrequency = 1000.0,
    CutoffFrequency = 200.0,
    TransitionCoefficientsCount = 3,
    MinCoefficientBound = 0.0,
    MaxCoefficientBound = 1.0,
    MaxIterations = 120,
    PopulationSize = 60,
    TargetTolerance = 1e-6,
    ThreadCount = Environment.ProcessorCount
};

var service = new FilterOptimizationService();

Console.WriteLine($"Параметри задачі: N={config.FilterOrder}, Fs={config.SamplingFrequency} Гц, Fc={config.CutoffFrequency} Гц");
Console.WriteLine($"Обмеження коефіцієнтів: [{config.MinCoefficientBound}; {config.MaxCoefficientBound}], Потоків: {config.ThreadCount}\n");

// 1. Запуск оптимізації
var result = service.ExecuteTask(config);

Console.WriteLine("--- Результати оптимізації ---");
Console.WriteLine($"Значення цільового функціоналу: {result.BestQualityScore:F6}");
Console.WriteLine($"Подавлення у смузі затримання: {result.StopbandAttenuationDb} дБ");
Console.WriteLine($"Виконано ітерацій: {result.IterationsCompleted} (Збіжність: {result.IsConverged})");
Console.WriteLine($"Час виконання: {result.ExecutionTimeMs} мс");
Console.WriteLine("Оптимальні коефіцієнти перехідної смуги:");
for (int i = 0; i < result.BestCoefficients.Length; i++)
{
    Console.WriteLine($"  T[{i + 1}] = {result.BestCoefficients[i]:F6}");
}

// 2. Експорт результатів у JSON (UC-4)
string outputPath = "optimization_result.json";
service.ExportResultToJson(result, outputPath);
Console.WriteLine($"\nРезультати збережено у файл: {Path.GetFullPath(outputPath)}");

// 3. Тест масштабованості потоків (NFR-01)
Console.WriteLine("\n--- Тест продуктивності та розпаралелювання ---");
int maxThreads = Math.Min(8, Environment.ProcessorCount);
var timings = service.RunDiagnostics(config, maxThreads);

var dummyBench = new OptimizationBenchmarker(
    new ParallelConstrainedOptimizer(new FrequencySamplingFilter(config.FilterOrder, config.CutoffFrequency)));

long singleThreadTime = timings[1];
foreach (var kvp in timings)
{
    double speedup = dummyBench.CalculateSpeedup(singleThreadTime, kvp.Value);
    Console.WriteLine($"Потоків: {kvp.Key} | Час: {kvp.Value} мс | Прискорення (Speedup): {speedup}x");
}