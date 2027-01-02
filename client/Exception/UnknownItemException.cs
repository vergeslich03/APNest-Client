namespace APNestClient.Exception;

public class UnknownItemException : APNestException
{
    public UnknownItemException()
    {}
    
    public UnknownItemException(string message) : base(message)
    {}
    
    public UnknownItemException(string message, System.Exception inner) : base(message, inner)
    {}
}