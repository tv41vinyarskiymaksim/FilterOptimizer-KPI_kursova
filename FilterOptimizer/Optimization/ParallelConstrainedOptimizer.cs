using System.Diagnostics;
using FilterOptimizer.Core;
using FilterOptimizer.Models;

namespace FilterOptimizer.Optimization;

public class ParallelConstrainedOptimizer : IGlobalOptimizer
{
    private readonly IFilterTransferFunction _filterFunction;
    private readonly int _seed;

    public ParallelConstrainedOptimizer(IFilterTransferFunction filterFunction, int seed = 42)
    {
        _filterFunction = filterFunction ?? throw new ArgumentNullException(nameof(filterFunction));
        _seed = seed;
    }

    public OptimizationResult Optimize(OptimizationTaskConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);
        config.Validate();

        var stopwatch = Stopwatch.StartNew();

        int popSize = config.PopulationSize;
        int dim = config.TransitionCoefficientsCount;
        double minBound = config.MinCoefficientBound;
        double maxBound = config.MaxCoefficientBound;

        var population = new double[popSize][];
        var scores = new double[popSize];

        var initRng = new Random(_seed);
        for (int i = 0; i < popSize; i++)
        {
            population[i] = new double[dim];
            for (int d = 0; d < dim; d++)
            {
                population[i][d] = minBound + initRng.NextDouble() * (maxBound - minBound);
            }
        }

        // Початкова паралельна оцінка популяції
        EvaluatePopulationParallel(population, scores, config.ThreadCount);

        int bestIdx = FindBestIndex(scores);
        double bestScore = scores[bestIdx];
        double[] bestCoeffs = (double[])population[bestIdx].Clone();

        int iterationsCompleted = 0;
        bool isConverged = false;
        int stagnationCounter = 0;

        for (int gen = 0; gen < config.MaxIterations; gen++)
        {
            iterationsCompleted = gen + 1;
            var trialPopulation = new double[popSize][];
            var trialScores = new double[popSize];

            // Генерація нових кандидатів у межах обмежень [minBound, maxBound]
            for (int i = 0; i < popSize; i++)
            {
                trialPopulation[i] = MutateAndCrossover(population, i, gen, config);
            }

            // Паралельне обчислення цільового функціоналу для всіх кандидатів покоління
            EvaluatePopulationParallel(trialPopulation, trialScores, config.ThreadCount);

            double previousBest = bestScore;

            // Відбір (Selection)
            for (int i = 0; i < popSize; i++)
            {
                if (trialScores[i] <= scores[i])
                {
                    population[i] = trialPopulation[i];
                    scores[i] = trialScores[i];

                    if (trialScores[i] < bestScore)
                    {
                        bestScore = trialScores[i];
                        bestCoeffs = (double[])trialPopulation[i].Clone();
                    }
                }
            }

            if (Math.Abs(previousBest - bestScore) < config.TargetTolerance)
            {
                stagnationCounter++;
                if (stagnationCounter >= 25)
                {
                    isConverged = true;
                    break;
                }
            }
            else
            {
                stagnationCounter = 0;
            }
        }

        stopwatch.Stop();

        double attenuationDb = bestScore > 0 ? -20.0 * Math.Log10(bestScore) : 120.0;

        return new OptimizationResult
        {
            BestCoefficients = bestCoeffs,
            BestQualityScore = bestScore,
            StopbandAttenuationDb = Math.Round(attenuationDb, 2),
            IterationsCompleted = iterationsCompleted,
            ExecutionTimeMs = stopwatch.ElapsedMilliseconds,
            IsConverged = isConverged
        };
    }

    private void EvaluatePopulationParallel(double[][] population, double[] scores, int threadCount)
    {
        var parallelOptions = new ParallelOptions
        {
            MaxDegreeOfParallelism = threadCount
        };

        Parallel.For(0, population.Length, parallelOptions, i =>
        {
            scores[i] = _filterFunction.EvaluateObjectiveFunction(population[i]);
        });
    }

    private double[] MutateAndCrossover(double[][] population, int targetIndex, int generation, OptimizationTaskConfig config)
    {
        int popSize = population.Length;
        int dim = config.TransitionCoefficientsCount;
        var rng = new Random(HashCode.Combine(_seed, generation, targetIndex));

        int r1, r2, r3;
        do { r1 = rng.Next(popSize); } while (r1 == targetIndex);
        do { r2 = rng.Next(popSize); } while (r2 == targetIndex || r2 == r1);
        do { r3 = rng.Next(popSize); } while (r3 == targetIndex || r3 == r1 || r3 == r2);

        const double mutationFactor = 0.7;
        const double crossoverRate = 0.85;
        int forcedIndex = rng.Next(dim);

        var trial = new double[dim];
        for (int d = 0; d < dim; d++)
        {
            if (rng.NextDouble() < crossoverRate || d == forcedIndex)
            {
                double mutated = population[r1][d] + mutationFactor * (population[r2][d] - population[r3][d]);
                // Дотримання обмежень на значення коефіцієнтів
                trial[d] = Math.Clamp(mutated, config.MinCoefficientBound, config.MaxCoefficientBound);
            }
            else
            {
                trial[d] = population[targetIndex][d];
            }
        }

        return trial;
    }

    private static int FindBestIndex(double[] scores)
    {
        int best = 0;
        for (int i = 1; i < scores.Length; i++)
        {
            if (scores[i] < scores[best])
                best = i;
        }
        return best;
    }
}