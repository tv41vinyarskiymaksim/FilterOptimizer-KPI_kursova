namespace FilterOptimizer.Models;

public class OptimizationTaskConfig
{
    public int FilterOrder { get; set; } = 513;
    public double SamplingFrequency { get; set; } = 1000.0;
    public double CutoffFrequency { get; set; } = 200.0;
    public int TransitionCoefficientsCount { get; set; } = 5;
    public double MinCoefficientBound { get; set; } = 0.0;
    public double MaxCoefficientBound { get; set; } = 1.0;
    public int MaxIterations { get; set; } = 150;
    public int PopulationSize { get; set; } = 60;
    public double TargetTolerance { get; set; } = 1e-6;
    public int ThreadCount { get; set; } = Environment.ProcessorCount;

    public bool Validate()
    {
        if (FilterOrder < 5 || FilterOrder % 2 == 0)
            throw new ArgumentException("Порядок фільтра (FilterOrder) має бути непарним числом >= 5.");

        if (SamplingFrequency <= 0)
            throw new ArgumentException("Частота дискретизації має бути більшою за 0.");

        if (CutoffFrequency <= 0 || CutoffFrequency >= SamplingFrequency / 2.0)
            throw new ArgumentException("Частота зрізу має знаходитись у межах (0; Fs / 2).");

        if (TransitionCoefficientsCount < 1 || TransitionCoefficientsCount >= (FilterOrder - 1) / 2)
            throw new ArgumentException("Некоректна кількість перехідних коефіцієнтів.");

        if (MinCoefficientBound >= MaxCoefficientBound)
            throw new ArgumentException("Мінімальна межа коефіцієнта має бути меншою за максимальну.");

        if (MaxIterations <= 0 || PopulationSize < 4)
            throw new ArgumentException("Кількість ітерацій має бути > 0, а розмір популяції >= 4.");

        if (ThreadCount <= 0)
            throw new ArgumentException("Кількість потоків має бути >= 1.");

        return true;
    }
}