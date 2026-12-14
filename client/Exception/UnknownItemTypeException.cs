namespace APNestClient.Exception;

public class UnknownItemTypeException : APNestException
{
    public UnknownItemTypeException()
    {}
    
    public UnknownItemTypeException(string message) : base(message)
    {}
    
    public UnknownItemTypeException(string message, System.Exception inner) : base(message, inner)
    {}
}