namespace FilterOptimizer.Core;

public interface IFilterTransferFunction
{
    double ComputeMagnitudeResponse(double omega, double[] coefficients);
    double EvaluateObjectiveFunction(double[] coefficients);
}