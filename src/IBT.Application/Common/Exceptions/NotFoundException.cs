namespace IBT.Application.Common.Exceptions
{
    public class NotFoundException : Exception
    {
        public NotFoundException(string name, object key) : base($"Entity \"{name}\" ({key}) was not found.")
        {
        }

        // With a message that the viewer can understand
        public NotFoundException(string message) : base(message)
        {
        }
    }
}