using System;
using System.Collections.Generic;
using System.Numerics;

namespace Comfort.Calculator
{
    public sealed class MaterialCalculator
    {
        private readonly Dictionary<int, decimal> productCoefficients;
        private readonly Dictionary<int, decimal> materialLossFractions;

        public MaterialCalculator(IDictionary<int, decimal> productCoefficients,
            IDictionary<int, decimal> materialLossFractions)
        {
            this.productCoefficients = new Dictionary<int, decimal>(productCoefficients);
            this.materialLossFractions = new Dictionary<int, decimal>(materialLossFractions);
        }

        public int Calculate(int productTypeId, int materialTypeId, int quantity, decimal length, decimal width)
        {
            decimal coefficient;
            decimal loss;
            if (productTypeId <= 0 || materialTypeId <= 0 ||
                quantity <= 0 || length <= 0 || width <= 0 ||
                !productCoefficients.TryGetValue(productTypeId, out coefficient) || coefficient <= 0 ||
                !materialLossFractions.TryGetValue(materialTypeId, out loss) || loss < 0 || loss > 1)
                return -1;

            // Multiply decimal significands exactly so tiny values do not underflow before ceiling.
            int scale = 0;
            BigInteger numerator = quantity * Units(length, ref scale) * Units(width, ref scale) *
                Units(coefficient, ref scale);
            int lossScale = 0;
            BigInteger lossUnits = Units(loss, ref lossScale);
            numerator *= BigInteger.Pow(10, lossScale) + lossUnits;
            BigInteger denominator = BigInteger.Pow(10, scale + lossScale);
            BigInteger rounded = (numerator + denominator - 1) / denominator;
            return rounded > int.MaxValue ? -1 : (int)rounded;
        }

        private static BigInteger Units(decimal value, ref int scale)
        {
            int[] bits = decimal.GetBits(value);
            scale += (bits[3] >> 16) & 0xff;
            return ((BigInteger)(uint)bits[2] << 64) |
                ((BigInteger)(uint)bits[1] << 32) | (uint)bits[0];
        }
    }
}
