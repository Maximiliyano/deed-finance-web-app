using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text;
using Deed.Application.Capitals.Responses;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using UglyToad.PdfPig.Content;
using UglyToad.PdfPig.Core;
using UglyToad.PdfPig.Fonts.Standard14Fonts;
using UglyToad.PdfPig.Writer;

namespace Deed.Tests.Integration.Endpoints.Capitals;

public sealed class CapitalStatementEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/capitals")
{
    [Fact]
    public async Task DryRun_ListsTheRowsAsNewAndStoresNothing()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m, "Privat24 salary");

        // Act
        HttpResponseMessage response = await UploadAsync(user, capitalId, StatementPdf(), dryRun: true);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        StatementImportResponse body = (await response.Content.ReadFromJsonAsync<StatementImportResponse>())!;
        body.DryRun.Should().BeTrue();
        body.Currency.Should().Be("UAH");
        body.Imported.Should().Be(0);
        body.CurrentBalance.Should().Be(1000m);
        body.ClosingBalance.Should().Be(30849.50m);
        body.Rows.Select(r => (r.Description, r.Amount, r.Status)).Should().Equal(
            ("Salary", 30000.00m, "New"),
            ("Silpo groceries", -150.50m, "New"));
        body.Rows.Select(r => r.Id).Should().OnlyHaveUniqueItems().And.OnlyContain(id => id.StartsWith("pdf:", StringComparison.Ordinal));
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
        (await CountRowsAsync(userId)).Should().Be((0, 0));
    }

    [Fact]
    public async Task Import_CreatesTheRowsLeavesTheBalanceAndASecondUploadOnlyFindsDuplicates()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m, "Privat24 salary");
        (int income, int expense) = await GetCategoriesAsync();

        // Act
        HttpResponseMessage first = await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense);

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        StatementImportResponse body = (await first.Content.ReadFromJsonAsync<StatementImportResponse>())!;
        body.Imported.Should().Be(2);
        body.BalanceChange.Should().Be(0m);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Income salary = await db.Incomes.SingleAsync(i => i.CreatedBy == userId);
            salary.Amount.Should().Be(30000.00m);
            salary.CategoryId.Should().Be(income);
            salary.CapitalId.Should().Be(capitalId);
            salary.Purpose.Should().Be("Salary");
            salary.BankExternalId.Should().Be(body.Rows[0].Id);
            salary.PaymentDate.Should().BeBefore(DateTimeOffset.UtcNow);
            Expense shop = await db.Expenses.SingleAsync(e => e.CreatedBy == userId);
            shop.Amount.Should().Be(150.50m);
            shop.CategoryId.Should().Be(expense);
            shop.BankExternalId.Should().Be(body.Rows[1].Id);
        }

        // Act
        StatementImportResponse again = (await (await UploadAsync(user, capitalId, StatementPdf(), dryRun: true)).Content.ReadFromJsonAsync<StatementImportResponse>())!;
        HttpResponseMessage secondImport = await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense);

        // Assert
        again.Rows.Should().OnlyContain(r => r.Status == "Duplicate");
        (await secondImport.Content.ReadFromJsonAsync<StatementImportResponse>())!.Imported.Should().Be(0);
        (await CountRowsAsync(userId)).Should().Be((1, 1));
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
    }

    [Fact]
    public async Task Import_ApplyMode_AddsTheSignedSumToTheBalanceOnce()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, int expense) = await GetCategoriesAsync();

        // Act
        HttpResponseMessage response = await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense, mode: "Apply");

        // Assert
        (await response.Content.ReadFromJsonAsync<StatementImportResponse>())!.BalanceChange.Should().Be(29849.50m);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(30849.50m);

        // Act
        await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense, mode: "Apply");

        // Assert
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(30849.50m);
        (await CountRowsAsync(userId)).Should().Be((1, 1));
    }

    [Fact]
    public async Task Import_SetClosingMode_SetsTheBalanceToTheStatementClosingBalance()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 5m);
        (int income, int expense) = await GetCategoriesAsync();

        // Act
        HttpResponseMessage response = await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense, mode: "SetClosing");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(30849.50m);
    }

    [Fact]
    public async Task Import_SetClosingWithoutABalanceColumn_IsRejectedAndNothingChanges()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 5m);
        (int income, int expense) = await GetCategoriesAsync();
        byte[] noBalance = BuildPdf(["Date", "Description", "Amount"], [DaysAgo(3), "Salary", "+100.00"]);

        // Act
        HttpResponseMessage response = await UploadAsync(user, capitalId, noBalance, dryRun: false, income: income, expense: expense, mode: "SetClosing");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Statement.ClosingBalanceMissing");
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(5m);
        (await CountRowsAsync(userId)).Should().Be((0, 0));
    }

    [Fact]
    public async Task Import_OnlyTheTickedRows_AreCreated()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, int expense) = await GetCategoriesAsync();
        StatementImportResponse preview = (await (await UploadAsync(user, capitalId, StatementPdf(), dryRun: true)).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Act
        HttpResponseMessage response = await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense, include: [preview.Rows[1].Id]);

        // Assert
        (await response.Content.ReadFromJsonAsync<StatementImportResponse>())!.Imported.Should().Be(1);
        (await CountRowsAsync(userId)).Should().Be((0, 1));
    }

    [Fact]
    public async Task ManualEntryWithTheSameAmountAndDate_IsFlaggedAndOnlyImportedWhenTicked()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, int expense) = await GetCategoriesAsync();

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            db.Incomes.Add(new Income { Amount = 30000.00m, PaymentDate = DateTimeOffset.UtcNow.AddDays(-9), CategoryId = income, CapitalId = capitalId, CreatedBy = userId });
            await db.SaveChangesAsync();
        }

        // Act
        StatementImportResponse preview = (await (await UploadAsync(user, capitalId, StatementPdf(), dryRun: true)).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Assert
        preview.Rows.Select(r => r.Status).Should().Equal("PossibleDuplicate", "New");

        // Act
        StatementImportResponse untouched = (await (await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense)).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Assert
        untouched.Imported.Should().Be(1);
        (await CountRowsAsync(userId)).Should().Be((1, 1));

        // Act
        StatementImportResponse ticked = (await (await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense, include: [preview.Rows[0].Id])).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Assert
        ticked.Imported.Should().Be(1);
        (await CountRowsAsync(userId)).Should().Be((2, 1));
    }

    [Fact]
    public async Task FutureDatedAndForeignCurrencyRows_AreBlockedAndNeverImported()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, int expense) = await GetCategoriesAsync();
        byte[] pdf = BuildPdf(
            ["Date", "Description", "Amount", "Currency"],
            [DaysAgo(2), "Fine", "-10.00", "UAH"],
            [DaysAgo(-3), "Tomorrow", "-20.00", "UAH"],
            [DaysAgo(2), "Dollars", "-30.00", "USD"]);

        // Act
        StatementImportResponse preview = (await (await UploadAsync(user, capitalId, pdf, dryRun: true)).Content.ReadFromJsonAsync<StatementImportResponse>())!;
        StatementImportResponse imported = (await (await UploadAsync(user, capitalId, pdf, dryRun: false, income: income, expense: expense, include: preview.Rows.Select(r => r.Id).ToArray())).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Assert
        preview.Rows.Select(r => (r.Description, r.Status)).Should().BeEquivalentTo(
            [("Fine", "New"), ("Tomorrow", "FutureDate"), ("Dollars", "CurrencyMismatch")]);
        imported.Imported.Should().Be(1);
        (await CountRowsAsync(userId)).Should().Be((0, 1));
    }

    [Fact]
    public async Task Import_WithoutACategoryForADirection_IsRejectedAndNothingChanges()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, _) = await GetCategoriesAsync();

        // Act
        HttpResponseMessage response = await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, mode: "Apply");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Bank.CategoryRequired");
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
        (await CountRowsAsync(userId)).Should().Be((0, 0));
    }

    [Fact]
    public async Task Import_WithACategoryOfTheOtherType_IsRejectedAndNothingChanges()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int incomeCategory, int expenseCategory) = await GetCategoriesAsync();

        // Act
        HttpResponseMessage response = await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: expenseCategory, expense: incomeCategory);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Bank.CategoryTypeMismatch");
        (await CountRowsAsync(userId)).Should().Be((0, 0));
    }

    [Fact]
    public async Task ManagedCapital_IsRejectedForBothPreviewAndImport()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, int expense) = await GetCategoriesAsync();

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.Capitals.SingleAsync(c => c.Id == capitalId)).IsManaged = true;
            await db.SaveChangesAsync();
        }

        // Act
        HttpResponseMessage preview = await UploadAsync(user, capitalId, StatementPdf(), dryRun: true);
        HttpResponseMessage import = await UploadAsync(user, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense);

        // Assert
        preview.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        import.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await import.Content.ReadAsStringAsync()).Should().Contain("Capital.Managed");
        (await CountRowsAsync(userId)).Should().Be((0, 0));
    }

    [Fact]
    public async Task CapitalOfAnotherUser_IsNotFoundAndNothingIsCreated()
    {
        // Arrange
        string ownerId = NewUserId("owner");
        HttpClient owner = ClientFor(ownerId);
        HttpClient stranger = ClientFor(NewUserId("stranger"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(owner, "UAH", 1000m);
        (int income, int expense) = await GetCategoriesAsync();

        // Act
        HttpResponseMessage response = await UploadAsync(stranger, capitalId, StatementPdf(), dryRun: false, income: income, expense: expense, mode: "Apply");

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(owner, capitalId)).Balance.Should().Be(1000m);
        (await CountRowsAsync(ownerId)).Should().Be((0, 0));
    }

    [Theory]
    [InlineData("not a pdf")]
    [InlineData("%PDF-1.4 truncated")]
    public async Task NotAReadablePdf_IsRejected(string content)
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("owner"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);

        // Act
        HttpResponseMessage response = await UploadAsync(user, capitalId, Encoding.UTF8.GetBytes(content), dryRun: true);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Statement.Unreadable");
    }

    [Fact]
    public async Task RequestWithoutAFile_IsRejected()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("owner"));
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        using MultipartFormDataContent form = new() { { new StringContent("Apply"), "balanceMode" } };

        // Act
        HttpResponseMessage response = await user.PostAsync($"/api/capitals/{capitalId}/statement?dryRun=true", form);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Statement.Unreadable");
    }

    private static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client,
        int capitalId,
        byte[] pdf,
        bool dryRun,
        int? income = null,
        int? expense = null,
        string? mode = null,
        string[]? include = null)
    {
        using MultipartFormDataContent form = new();
        ByteArrayContent file = new(pdf);
        file.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/pdf");
        form.Add(file, "file", "statement.pdf");

        if (income is not null)
        {
            form.Add(new StringContent(income.Value.ToString(CultureInfo.InvariantCulture)), "incomeCategoryId");
        }

        if (expense is not null)
        {
            form.Add(new StringContent(expense.Value.ToString(CultureInfo.InvariantCulture)), "expenseCategoryId");
        }

        if (mode is not null)
        {
            form.Add(new StringContent(mode), "balanceMode");
        }

        foreach (string id in include ?? [])
        {
            form.Add(new StringContent(id), "include");
        }

        return await client.PostAsync($"/api/capitals/{capitalId}/statement?dryRun={dryRun.ToString().ToLowerInvariant()}", form);
    }

    private async Task<(int Income, int Expense)> GetCategoriesAsync()
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        int income = await db.Categories.Where(c => c.Type == CategoryType.Incomes).Select(c => c.Id).FirstAsync();
        int expense = await db.Categories.Where(c => c.Type == CategoryType.Expenses).Select(c => c.Id).FirstAsync();

        return (income, expense);
    }

    private async Task<(int Incomes, int Expenses)> CountRowsAsync(string userId)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        return (await db.Incomes.CountAsync(i => i.CreatedBy == userId), await db.Expenses.CountAsync(e => e.CreatedBy == userId));
    }

    private static byte[] StatementPdf()
        => BuildPdf(
            ["Date", "Description", "Amount", "Balance"],
            [DaysAgo(9), "Salary", "+30000.00", "31000.00"],
            [DaysAgo(8), "Silpo groceries", "-150.50", "30849.50"]);

    private static string DaysAgo(int days) => DateTime.UtcNow.AddDays(-days).ToString("dd.MM.yyyy", CultureInfo.InvariantCulture);

    private static byte[] BuildPdf(string[] header, params string[][] rows)
    {
        using PdfDocumentBuilder builder = new();
        PdfDocumentBuilder.AddedFont font = builder.AddStandard14Font(Standard14Font.Helvetica);
        PdfPageBuilder page = builder.AddPage(PageSize.A4);
        double[] columns = [40, 120, 330, 420, 500];

        for (int i = 0; i < header.Length; i++)
        {
            page.AddText(header[i], 10, new PdfPoint(columns[i], 800), font);
        }

        for (int row = 0; row < rows.Length; row++)
        {
            for (int i = 0; i < rows[row].Length; i++)
            {
                page.AddText(rows[row][i], 10, new PdfPoint(columns[i], 780 - row * 20), font);
            }
        }

        return builder.Build();
    }
}
