using Deed.Domain.Results;

namespace Deed.Application.Statements;

public interface IStatementParser
{
    Result<ParsedStatement> Parse(byte[] content);
}
