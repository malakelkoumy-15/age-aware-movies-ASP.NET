namespace IBT.Application.Common.Exceptions;

// Another program that the API needs does not answer. The browser gets status 503 with this message.
public class ServiceUnavailableException : Exception
{
    public ServiceUnavailableException(string message, Exception? inner = null) : base(message, inner)
    {
    }
}
