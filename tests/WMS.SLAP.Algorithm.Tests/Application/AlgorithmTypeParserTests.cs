using WMS.SLAP.Algorithm.Application.Queries.ReceiptScheduling;
using WMS.SLAP.Algorithm.Domain.Exceptions;

namespace WMS.SLAP.Algorithm.Tests.Application
{
    public class AlgorithmTypeParserTests
    {
        [Theory]
        [InlineData("TabuSearch", AlgorithmType.TabuSearch)]
        [InlineData("tabusearch", AlgorithmType.TabuSearch)]
        [InlineData(" GeneticAlgorithm ", AlgorithmType.GeneticAlgorithm)]
        [InlineData("differentialevolution", AlgorithmType.DifferentialEvolution)]
        [InlineData("Optimal", AlgorithmType.Optimal)]
        public void Parses_names_ignoring_case(string value, AlgorithmType expected)
        {
            Assert.Equal(expected, AlgorithmTypeParser.Parse(value));
        }

        [Theory]
        [InlineData("GA")]
        [InlineData("")]
        [InlineData(null)]
        [InlineData("1")]
        [InlineData("42")]
        public void Rejects_unknown_values_with_a_scheduling_error(string? value)
        {
            var error = Assert.Throws<SchedulingException>(() => AlgorithmTypeParser.Parse(value));
            Assert.Equal("InvalidAlgorithmType", error.Code);
        }
    }
}
