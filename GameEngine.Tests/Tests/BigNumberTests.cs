using GameEngine.Core.Math;
using Newtonsoft.Json;
using Xunit;

namespace GameEngine.Tests.Tests
{
    public class BigNumberTests
    {
        [Fact]
        public void Arithmetic_ScalesIntoQuadrillionsAndBeyondDoubleMax()
        {
            BigNumber trillion = BigNumber.Parse("2.5e12");
            BigNumber quadrillion = BigNumber.Parse("1.5e15");

            BigNumber sum = trillion + quadrillion;
            Assert.Equal("1.50Qa", sum.ToFormattedString(2));

            BigNumber hugeA = new BigNumber(5.0, 400);
            BigNumber hugeB = new BigNumber(2.0, 400);
            BigNumber product = hugeA * hugeB;
            Assert.Equal(1.0, product.Mantissa, 6);
            Assert.Equal(801L, product.Exponent);

            BigNumber quotient = product / hugeB;
            Assert.Equal(hugeA, quotient);
        }

        [Fact]
        public void JsonSerialization_RoundTripsExtremeExponentsLosslessly()
        {
            BigNumber original = new BigNumber(9.87654321, 512);
            string json = JsonConvert.SerializeObject(original);
            BigNumber restored = JsonConvert.DeserializeObject<BigNumber>(json);

            Assert.Equal(original, restored);
            Assert.Equal(512L, restored.Exponent);
        }

        [Fact]
        public void Formatting_AppliesExpectedSuffixes()
        {
            Assert.Equal("1.25K", new BigNumber(1250).ToFormattedString(2));
            Assert.Equal("3.50M", new BigNumber(3_500_000).ToFormattedString(2));
            Assert.Equal("4.20B", new BigNumber(4_200_000_000).ToFormattedString(2));
            Assert.Equal("7.80T", BigNumber.Parse("7.8e12").ToFormattedString(2));
            Assert.Equal("9.10Qa", BigNumber.Parse("9.1e15").ToFormattedString(2));
        }
    }
}
