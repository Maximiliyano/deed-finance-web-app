using System.Linq.Expressions;

namespace Deed.Application.Abstractions;

internal sealed class ParameterReplacer(
    ParameterExpression from,
    ParameterExpression to) : ExpressionVisitor
{
    protected override Expression VisitParameter(ParameterExpression node)
        => node == from ? to : base.VisitParameter(node);
}
