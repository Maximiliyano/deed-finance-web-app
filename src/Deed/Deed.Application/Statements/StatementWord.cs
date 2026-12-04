namespace Deed.Application.Statements;

public readonly record struct StatementWord(string Text, double Left, double Right, double Y)
{
    public double Center => (Left + Right) / 2;
}
