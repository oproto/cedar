namespace Oproto.Cedar.Merge.Tool;

/// <summary>A usage or I/O problem. The tool reports the message on stderr and exits with code 2.</summary>
internal sealed class ToolException : Exception
{
    public ToolException(string message)
        : base(message)
    {
    }

    public ToolException(string message, Exception inner)
        : base(message, inner)
    {
    }
}
