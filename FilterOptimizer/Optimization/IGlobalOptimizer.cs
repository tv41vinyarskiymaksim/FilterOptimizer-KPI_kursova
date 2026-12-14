using FilterOptimizer.Models;

namespace FilterOptimizer.Optimization;

public interface IGlobalOptimizer
{
    OptimizationResult Optimize(OptimizationTaskConfig config);
}