namespace Deed.Application.Statements;

public static class StatementLimits
{
    public const int MaxFileBytes = 4 * 1024 * 1024;
    public const int MaxUncompressedBytes = 40 * 1024 * 1024;
    public const int MaxRows = 5000;
}
