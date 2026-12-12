namespace WMS.SLAP.Algorithm.Domain.Exceptions
{
    /// <summary>
    /// A scheduling request that cannot be processed because of its input or the warehouse
    /// configuration (not a server fault). The API answers it with HTTP 400 and this message.
    /// </summary>
    public class SchedulingException : Exception
    {
        public string Code { get; }

        /// <summary>Optional structured detail returned with the error (e.g. the lots that were not allocated).</summary>
        public object? Detail { get; }

        public SchedulingException(string code, string message, object? detail = null) : base(message)
        {
            Code = code;
            Detail = detail;
        }
    }
}
