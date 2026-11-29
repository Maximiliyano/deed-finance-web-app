using Deed.Infrastructure.Services;
using FluentAssertions;

namespace Deed.Tests.Unit.Infrastructure;

public sealed class HtmlTextTests
{
    [Fact]
    public void ToPlain_StripsTagsAndKeepsParagraphsOnSeparateLines()
    {
        // Arrange
        const string html = "<h2>Summary</h2><p>Balance: <strong>10.00 UAH</strong></p><ul><li>Cash</li><li>Card</li></ul>";

        // Act
        var text = HtmlText.ToPlain(html);

        // Assert
        text.Should().Be("Summary\nBalance: 10.00 UAH\nCash\nCard");
    }

    [Fact]
    public void ToPlain_DecodesEntities()
    {
        // Act
        var text = HtmlText.ToPlain("<p>Water &lt;b&gt; &amp; gas</p>");

        // Assert
        text.Should().Be("Water <b> & gas");
    }

    [Fact]
    public void ToPlain_TableRowsBecomeLines()
    {
        // Act
        var text = HtmlText.ToPlain("<table><tr><td>Water</td><td>20.00 UAH</td></tr><tr><td>Gas</td><td>5.00 UAH</td></tr></table>");

        // Assert
        text.Should().Contain("Water 20.00 UAH").And.Contain("Gas 5.00 UAH");
    }

    [Fact]
    public void ToPlain_CollapsesRunsOfBlankLines()
    {
        // Act
        var text = HtmlText.ToPlain("<p>A</p><br/><br/><br/><br/><p>B</p>");

        // Assert
        text.Should().NotContain("\n\n\n");
    }
}
