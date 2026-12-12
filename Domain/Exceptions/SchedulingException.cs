namespace WMS.SLAP.Algorithm.Domain.Exceptions
{
    /// <summary>
    /// A scheduling request that cannot be processed because of its input or the warehouse
    /// configuration (not a server fault). The API answers it with HTTP 400 and this message.
    /// </summary>
    public class SchedulingException : Exception
    {
        public string Code { get; }

        public SchedulingException(string code, string message) : base(message)
        {
            Code = code;
        }
    }
}
