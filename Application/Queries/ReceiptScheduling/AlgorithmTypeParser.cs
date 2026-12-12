using WMS.SLAP.Algorithm.Domain.Exceptions;

namespace WMS.SLAP.Algorithm.Application.Queries.ReceiptScheduling
{
    public static class AlgorithmTypeParser
    {
        /// <summary>
        /// Parses the algorithm name from the query string, ignoring case. An unknown name is a client
        /// error (HTTP 400); before, it silently produced an empty result.
        /// </summary>
        public static AlgorithmType Parse(string? value)
        {
            if (!string.IsNullOrWhiteSpace(value)
                && !int.TryParse(value, out _)
                && Enum.TryParse(value.Trim(), ignoreCase: true, out AlgorithmType algorithmType)
                && Enum.IsDefined(algorithmType))
            {
                return algorithmType;
            }

            throw new SchedulingException("InvalidAlgorithmType",
                $"Thuật toán '{value}' không hợp lệ. Các giá trị hợp lệ: {string.Join(", ", Enum.GetNames<AlgorithmType>())}.");
        }
    }
}
