using System;

namespace Automation_API.Domain
{
    public static class CircuitCurrentCalculator
    {
        public static decimal CalculateSinglePhaseCurrent(decimal power, decimal voltage, decimal powerFactor)
        {
            ValidateInputs(power, voltage, powerFactor);
            return decimal.Round(power / (voltage * powerFactor), 2, MidpointRounding.AwayFromZero);
        }

        public static decimal CalculateThreePhaseCurrent(decimal power, decimal voltage, decimal powerFactor)
        {
            ValidateInputs(power, voltage, powerFactor);
            decimal rootThree = Convert.ToDecimal(Math.Sqrt(3));
            return decimal.Round(power / (rootThree * voltage * powerFactor), 2, MidpointRounding.AwayFromZero);
        }

        private static void ValidateInputs(decimal power, decimal voltage, decimal powerFactor)
        {
            if (power <= 0)
            {
                throw new ArgumentOutOfRangeException("power", "A potencia deve ser maior que zero.");
            }

            if (voltage <= 0)
            {
                throw new ArgumentOutOfRangeException("voltage", "A tensao deve ser maior que zero.");
            }

            if (powerFactor <= 0 || powerFactor > 1)
            {
                throw new ArgumentOutOfRangeException("powerFactor", "O fator de potencia deve estar entre 0 e 1.");
            }
        }
    }
}
