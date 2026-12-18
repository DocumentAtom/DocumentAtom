namespace DocumentAtom.Server
{
    using System;

    /// <summary>
    /// Thrown when a request supplies a processor setting that cannot be used.  Reported to the caller as a bad request.
    /// </summary>
    internal sealed class InvalidSettingException : Exception
    {
        public InvalidSettingException(string message, Exception innerException = null) : base(message, innerException)
        {

        }
    }
}
