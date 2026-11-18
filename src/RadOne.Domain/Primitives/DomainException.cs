namespace RadOne.Domain.Primitives;

public class DomainException : Exception
{
    public string Code { get; }

    public DomainException(string code, string messageFa)
        : base(messageFa)
    {
        Code = code;
    }
}
