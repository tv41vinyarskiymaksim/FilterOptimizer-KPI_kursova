namespace FilterOptimizer.Core;

public class FrequencySamplingFilter : IFilterTransferFunction
{
    private readonly int _filterOrder;
    private readonly int _halfOrder;
    private readonly int _passbandSamples;
    private readonly int _transitionCount;
    private readonly double _passbandEdgeOmega;
    private readonly double _stopbandEdgeOmega;

    public FrequencySamplingFilter(int order, double cutoffFrequency, double samplingFrequency = 1000.0, int transitionCount = 3)
    {
        if (order < 5 || order % 2 == 0)
            throw new ArgumentException("Порядок фільтра має бути непарним числом >= 5.");
        if (samplingFrequency <= 0 || cutoffFrequency <= 0 || cutoffFrequency >= samplingFrequency / 2.0)
            throw new ArgumentException("Некоректні частотні параметри фільтра.");

        _filterOrder = order;
        _halfOrder = (order - 1) / 2;
        _transitionCount = transitionCount;

        double normalizedCutoff = cutoffFrequency / (samplingFrequency / 2.0);
        _passbandSamples = Math.Max(1, Math.Min(_halfOrder - transitionCount, (int)Math.Round(normalizedCutoff * _halfOrder)));

        _passbandEdgeOmega = 2.0 * Math.PI * _passbandSamples / _filterOrder;
        _stopbandEdgeOmega = 2.0 * Math.PI * (_passbandSamples + _transitionCount + 1) / _filterOrder;
    }

    /// <summary>
    /// Обчислює модуль передавальної функції FSF на нормованій частоті omega in [0, PI].
    /// </summary>
    public double ComputeMagnitudeResponse(double omega, double[] coefficients)
    {
        if (coefficients == null || coefficients.Length != _transitionCount)
            throw new ArgumentException($"Очікується масив із {_transitionCount} коефіцієнтів.");

        if (double.IsNaN(omega) || omega < 0.0 || omega > Math.PI + 1e-12)
            throw new ArgumentOutOfRangeException(nameof(omega), "Частота omega має бути в діапазоні [0, PI].");

        // Формуємо вектор частотних вибірок H[k], k = 0..M:
        // H[k] = 1 у смузі пропускання, H[k] = coefficients[j] у перехідній смузі, H[k] = 0 у смузі затримання
        double sum = DirichletKernel(_filterOrder, omega); // H[0] = 1.0

        for (int k = 1; k <= _halfOrder; k++)
        {
            double hk;
            if (k <= _passbandSamples)
            {
                hk = 1.0;
            }
            else if (k <= _passbandSamples + _transitionCount)
            {
                hk = coefficients[k - _passbandSamples - 1];
            }
            else
            {
                hk = 0.0;
            }

            if (Math.Abs(hk) < 1e-15)
                continue;

            double deltaMinus = omega - (2.0 * Math.PI * k / _filterOrder);
            double deltaPlus = omega + (2.0 * Math.PI * k / _filterOrder);

            sum += hk * (DirichletKernel(_filterOrder, deltaMinus) + DirichletKernel(_filterOrder, deltaPlus));
        }

        return Math.Abs(sum) / _filterOrder;
    }

    /// <summary>
    /// Цільовий функціонал якості фільтрації (мінімізація максимального рівня бічних пелюсток у смузі затримання).
    /// </summary>
    public double EvaluateObjectiveFunction(double[] coefficients)
    {
        const int gridPoints = 1500;
        double maxStopbandRipple = 0.0;
        double maxPassbandError = 0.0;

        // Оцінка нерівномірності у смузі пропускання [0, omega_p]
        int passPoints = gridPoints / 3;
        for (int i = 0; i <= passPoints; i++)
        {
            double omega = _passbandEdgeOmega * i / passPoints;
            double mag = ComputeMagnitudeResponse(omega, coefficients);
            double err = Math.Abs(1.0 - mag);
            if (err > maxPassbandError)
                maxPassbandError = err;
        }

        // Оцінка максимального просочування сигналу (sidelobe) у смузі затримання [omega_s, PI]
        int stopPoints = gridPoints - passPoints;
        for (int i = 0; i <= stopPoints; i++)
        {
            double omega = _stopbandEdgeOmega + (Math.PI - _stopbandEdgeOmega) * i / stopPoints;
            double mag = ComputeMagnitudeResponse(omega, coefficients);
            if (mag > maxStopbandRipple)
                maxStopbandRipple = mag;
        }

        // Комбінований мінімаксний функціонал (менше значення = краща фільтрація)
        return maxStopbandRipple + 0.15 * maxPassbandError;
    }

    private static double DirichletKernel(int n, double theta)
    {
        double halfTheta = 0.5 * theta;
        double sinHalf = Math.Sin(halfTheta);

        // Усунення невизначеності 0/0 поблизу точок k * 2*PI
        if (Math.Abs(sinHalf) < 1e-12)
        {
            return Math.Cos((n - 1) * halfTheta) * n;
        }

        return Math.Sin(0.5 * n * theta) / sinHalf;
    }
}