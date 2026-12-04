using System.Globalization;
using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using Deed.Application.Capitals.Responses;
using Deed.Application.Statements;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Infrastructure.Persistence;
using Deed.Tests.Common.Files;
using Deed.Tests.Integration.Infrastructure;
using FluentAssertions;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;

namespace Deed.Tests.Integration.Endpoints.Statements;

public sealed class StatementImportEndpointTests(DeedApiFactory factory)
    : IntegrationTest(factory, "api/statements")
{
    private static readonly object?[] Header =
    [
        "Дата", "Категорія", "Картка", "Опис операції", "Сума в валюті картки", "Валюта картки",
        "Сума в валюті транзакції", "Валюта транзакції", "Залишок на кінець періоду", "Валюта залишку"
    ];

    [Fact]
    public async Task DryRun_ListsEveryCardAndStoresNothing()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m, "Privat salary");

        // Act
        HttpResponseMessage response = await UploadAsync(user, TwoCardStatement(), dryRun: true);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        StatementImportResponse body = (await response.Content.ReadFromJsonAsync<StatementImportResponse>())!;
        body.DryRun.Should().BeTrue();
        body.Imported.Should().Be(0);
        body.Cards.Select(c => c.Card).Should().Equal("*1234", "*9999");
        body.Cards[0].Currency.Should().Be("UAH");
        body.Cards[0].ClosingBalance.Should().Be(30849.50m);
        body.Cards[0].Rows.Select(r => (r.Description, r.Amount, r.Status)).Should().Equal(("Salary", 30000.00m, "New"), ("Silpo", -150.50m, "New"));
        body.Cards[1].Currency.Should().Be("USD");
        body.Cards.Should().OnlyContain(c => c.CapitalId == null);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
        (await CountAsync(userId)).Should().Be((0, 0, 1));
    }

    [Fact]
    public async Task ImportIntoAnExistingCapital_CreatesTheRowsLeavesTheBalanceAndASecondUploadOnlyFindsDuplicates()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m, "Privat salary");
        (int income, int expense, string expenseName) = await GetCategoriesAsync();
        object[] targets = [Existing("*1234", capitalId)];

        // Act
        HttpResponseMessage first = await UploadAsync(user, TwoCardStatement(expenseName), dryRun: false, targets: targets, income: income, expense: expense);

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.OK);
        StatementImportResponse body = (await first.Content.ReadFromJsonAsync<StatementImportResponse>())!;
        body.Imported.Should().Be(2);
        body.Cards[0].Imported.Should().Be(2);
        body.Cards[1].Imported.Should().Be(0);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(1000m);
        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Income salary = await db.Incomes.SingleAsync(i => i.CreatedBy == userId);
            salary.Amount.Should().Be(30000.00m);
            salary.CategoryId.Should().Be(income);
            salary.CapitalId.Should().Be(capitalId);
            salary.Purpose.Should().Be("Salary");
            salary.BankExternalId.Should().Be(body.Cards[0].Rows[0].Id);
            salary.PaymentDate.Should().BeBefore(DateTimeOffset.UtcNow);
            Expense shop = await db.Expenses.SingleAsync(e => e.CreatedBy == userId);
            shop.Amount.Should().Be(150.50m);
            shop.CategoryId.Should().Be((await db.Categories.FirstAsync(c => c.Name == expenseName && c.Type == CategoryType.Expenses)).Id);
            shop.BankExternalId.Should().Be(body.Cards[0].Rows[1].Id);
        }

        // Act
        StatementImportResponse again = (await (await UploadAsync(user, TwoCardStatement(expenseName), dryRun: true, targets: targets)).Content.ReadFromJsonAsync<StatementImportResponse>())!;
        StatementImportResponse secondImport = (await (await UploadAsync(user, TwoCardStatement(expenseName), dryRun: false, targets: targets, income: income, expense: expense)).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Assert
        again.Cards[0].Rows.Should().OnlyContain(r => r.Status == "Duplicate");
        again.Cards[0].CapitalName.Should().Be("Privat salary");
        secondImport.Imported.Should().Be(0);
        (await CountAsync(userId)).Should().Be((1, 1, 1));
    }

    [Fact]
    public async Task OneImport_UpdatesOneCardAndCreatesACapitalForTheOther()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m, "Privat salary");
        (int income, int expense, _) = await GetCategoriesAsync();
        string newName = $"Dollar card {Guid.NewGuid():N}"[..20];

        // Act
        HttpResponseMessage response = await UploadAsync(
            user,
            TwoCardStatement(),
            dryRun: false,
            targets: [Existing("*1234", capitalId, "Apply"), New("*9999", newName, "SetClosing")],
            income: income,
            expense: expense);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.OK);
        StatementImportResponse body = (await response.Content.ReadFromJsonAsync<StatementImportResponse>())!;
        body.Imported.Should().Be(3);
        body.Cards[0].BalanceChange.Should().Be(29849.50m);
        body.Cards[1].CapitalCreated.Should().BeTrue();
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(30849.50m);

        List<CapitalResponse> capitals = await ApiHelpers.ListCapitalsAsync(user);
        CapitalResponse created = capitals.Single(c => c.Name == newName);
        created.Currency.Should().Be("USD");
        created.Balance.Should().Be(90m);
        created.IsManaged.Should().BeFalse();
        created.IncludeInTotal.Should().BeTrue();
        body.Cards[1].CapitalId.Should().Be(created.Id);

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            Expense dollars = await db.Expenses.SingleAsync(e => e.CapitalId == created.Id);
            dollars.Amount.Should().Be(10m);
            dollars.Purpose.Should().Be("Amazon");
            dollars.BankExternalId.Should().Be(body.Cards[1].Rows[0].Id);
            (await db.Incomes.CountAsync(i => i.CreatedBy == userId && i.CapitalId == capitalId)).Should().Be(1);
        }

        // Act
        HttpResponseMessage again = await UploadAsync(
            user,
            TwoCardStatement(),
            dryRun: false,
            targets: [Existing("*1234", capitalId, "Apply"), Existing("*9999", created.Id, "Apply")],
            income: income,
            expense: expense);

        // Assert
        (await again.Content.ReadFromJsonAsync<StatementImportResponse>())!.Imported.Should().Be(0);
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(30849.50m);
        (await ApiHelpers.GetCapitalAsync(user, created.Id)).Balance.Should().Be(90m);
        (await CountAsync(userId)).Should().Be((1, 2, 2));
    }

    [Fact]
    public async Task CardWithoutATarget_IsLeftOutOfTheImport()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, int expense, _) = await GetCategoriesAsync();

        // Act
        HttpResponseMessage response = await UploadAsync(user, TwoCardStatement(), dryRun: false, targets: [Existing("*1234", capitalId)], income: income, expense: expense);

        // Assert
        (await response.Content.ReadFromJsonAsync<StatementImportResponse>())!.Imported.Should().Be(2);
        (await CountAsync(userId)).Should().Be((1, 1, 1));
    }

    [Fact]
    public async Task OnlyTheTickedRows_AreImported()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, int expense, _) = await GetCategoriesAsync();
        object[] targets = [Existing("*1234", capitalId)];
        StatementImportResponse preview = (await (await UploadAsync(user, TwoCardStatement(), dryRun: true, targets: targets)).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Act
        HttpResponseMessage response = await UploadAsync(user, TwoCardStatement(), dryRun: false, targets: targets, income: income, expense: expense, include: [preview.Cards[0].Rows[1].Id]);

        // Assert
        (await response.Content.ReadFromJsonAsync<StatementImportResponse>())!.Imported.Should().Be(1);
        (await CountAsync(userId)).Should().Be((0, 1, 1));
    }

    [Fact]
    public async Task ManualEntryWithTheSameAmountAndDate_IsFlaggedAndOnlyImportedWhenTicked()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, int expense, _) = await GetCategoriesAsync();
        object[] targets = [Existing("*1234", capitalId)];

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            db.Incomes.Add(new Income { Amount = 30000.00m, PaymentDate = DateTimeOffset.UtcNow.AddDays(-9), CategoryId = income, CapitalId = capitalId, CreatedBy = userId });
            await db.SaveChangesAsync();
        }

        // Act
        StatementImportResponse preview = (await (await UploadAsync(user, TwoCardStatement(), dryRun: true, targets: targets)).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Assert
        preview.Cards[0].Rows.Select(r => r.Status).Should().Equal("PossibleDuplicate", "New");

        // Act
        StatementImportResponse untouched = (await (await UploadAsync(user, TwoCardStatement(), dryRun: false, targets: targets, income: income, expense: expense)).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Assert
        untouched.Imported.Should().Be(1);
        (await CountAsync(userId)).Should().Be((1, 1, 1));

        // Act
        StatementImportResponse ticked = (await (await UploadAsync(user, TwoCardStatement(), dryRun: false, targets: targets, income: income, expense: expense, include: [preview.Cards[0].Rows[0].Id])).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Assert
        ticked.Imported.Should().Be(1);
        (await CountAsync(userId)).Should().Be((2, 1, 1));
    }

    [Fact]
    public async Task FutureDatedRows_AreBlockedAndNeverImported()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        (int income, int expense, _) = await GetCategoriesAsync();
        byte[] file = XlsxBuilder.Build(
            [
                Header,
                [When(2), "", "*1234", "Fine", -10, "UAH", -10, "UAH", 90, "UAH"],
                [When(-3), "", "*1234", "Tomorrow", -20, "UAH", -20, "UAH", 70, "UAH"]
            ]);
        object[] targets = [Existing("*1234", capitalId)];

        // Act
        StatementImportResponse preview = (await (await UploadAsync(user, file, dryRun: true, targets: targets)).Content.ReadFromJsonAsync<StatementImportResponse>())!;
        StatementImportResponse imported = (await (await UploadAsync(user, file, dryRun: false, targets: targets, income: income, expense: expense, include: preview.Cards[0].Rows.Select(r => r.Id).ToArray())).Content.ReadFromJsonAsync<StatementImportResponse>())!;

        // Assert
        preview.Cards[0].Rows.Select(r => (r.Description, r.Status)).Should().BeEquivalentTo([("Fine", "New"), ("Tomorrow", "FutureDate")]);
        imported.Imported.Should().Be(1);
        (await CountAsync(userId)).Should().Be((0, 1, 1));
    }

    [Fact]
    public async Task NewCapitalNameAlreadyUsed_IsRejectedAndNothingIsCreated()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m, "Taken name");
        (int income, int expense, _) = await GetCategoriesAsync();

        // Act
        HttpResponseMessage response = await UploadAsync(user, TwoCardStatement(), dryRun: false, targets: [New("*1234", "Taken name")], income: income, expense: expense);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.Conflict);
        (await ApiHelpers.ListCapitalsAsync(user)).Should().ContainSingle();
        (await CountAsync(userId)).Should().Be((0, 0, 1));
    }

    [Fact]
    public async Task MissingCategory_IsRejectedAndEvenTheNewCapitalIsNotCreated()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int existing = await ApiHelpers.CreateCapitalAsync(user, "UAH", 1000m);
        string newName = $"Fresh {Guid.NewGuid():N}"[..14];

        // Act
        HttpResponseMessage response = await UploadAsync(user, TwoCardStatement(), dryRun: false, targets: [Existing("*1234", existing, "Apply"), New("*9999", newName)]);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Bank.CategoryRequired");
        (await ApiHelpers.ListCapitalsAsync(user)).Should().ContainSingle();
        (await ApiHelpers.GetCapitalAsync(user, existing)).Balance.Should().Be(1000m);
        (await CountAsync(userId)).Should().Be((0, 0, 1));
    }

    [Fact]
    public async Task SetClosingWithoutABalanceColumn_IsRejectedAndNothingChanges()
    {
        // Arrange
        string userId = NewUserId("owner");
        HttpClient user = ClientFor(userId);
        int capitalId = await ApiHelpers.CreateCapitalAsync(user, "UAH", 5m);
        (int income, int expense, _) = await GetCategoriesAsync();
        byte[] file = XlsxBuilder.Build([["Дата", "Картка", "Опис операції", "Сума в валюті картки", "Валюта картки"], [When(3), "*1234", "Salary", 100, "UAH"]]);

        // Act
        HttpResponseMessage response = await UploadAsync(user, file, dryRun: false, targets: [Existing("*1234", capitalId, "SetClosing")], income: income, expense: expense);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Statement.ClosingBalanceMissing");
        (await ApiHelpers.GetCapitalAsync(user, capitalId)).Balance.Should().Be(5m);
        (await CountAsync(userId)).Should().Be((0, 0, 1));
    }

    [Fact]
    public async Task ManagedCapitalAndCapitalOfAnotherUser_AreRejected()
    {
        // Arrange
        string ownerId = NewUserId("owner");
        HttpClient owner = ClientFor(ownerId);
        HttpClient stranger = ClientFor(NewUserId("stranger"));
        int managed = await ApiHelpers.CreateCapitalAsync(owner, "UAH", 1000m);
        int foreign = await ApiHelpers.CreateCapitalAsync(stranger, "UAH", 1000m);
        (int income, int expense, _) = await GetCategoriesAsync();

        using (IServiceScope scope = CreateDbScope())
        {
            DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
            (await db.Capitals.SingleAsync(c => c.Id == managed)).IsManaged = true;
            await db.SaveChangesAsync();
        }

        // Act
        HttpResponseMessage onManaged = await UploadAsync(owner, TwoCardStatement(), dryRun: false, targets: [Existing("*1234", managed)], income: income, expense: expense);
        HttpResponseMessage onForeign = await UploadAsync(owner, TwoCardStatement(), dryRun: false, targets: [Existing("*1234", foreign)], income: income, expense: expense);

        // Assert
        onManaged.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await onManaged.Content.ReadAsStringAsync()).Should().Contain("Capital.Managed");
        onForeign.StatusCode.Should().Be(HttpStatusCode.NotFound);
        (await ApiHelpers.GetCapitalAsync(stranger, foreign)).Balance.Should().Be(1000m);
        (await CountAsync(ownerId)).Should().Be((0, 0, 1));
    }

    [Theory]
    [InlineData("not a spreadsheet")]
    [InlineData("PK truncated")]
    public async Task NotAReadableXlsx_IsRejected(string content)
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("owner"));

        // Act
        HttpResponseMessage response = await UploadAsync(user, System.Text.Encoding.UTF8.GetBytes(content), dryRun: true);

        // Assert
        response.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await response.Content.ReadAsStringAsync()).Should().Contain("Statement.Unreadable");
    }

    [Fact]
    public async Task RequestWithoutAFileOrWithBrokenTargets_IsRejected()
    {
        // Arrange
        HttpClient user = ClientFor(NewUserId("owner"));
        using MultipartFormDataContent noFile = new() { { new StringContent("[]"), "targets" } };
        using MultipartFormDataContent brokenTargets = new();
        brokenTargets.Add(new ByteArrayContent(TwoCardStatement()), "file", "statement.xlsx");
        brokenTargets.Add(new StringContent("{ not json"), "targets");
        using MultipartFormDataContent bothDestinations = new();
        bothDestinations.Add(new ByteArrayContent(TwoCardStatement()), "file", "statement.xlsx");
        bothDestinations.Add(new StringContent("""[{"card":"*1234","capitalId":1,"newCapitalName":"x"}]"""), "targets");

        // Act
        HttpResponseMessage first = await user.PostAsync("/api/statements/import?dryRun=true", noFile);
        HttpResponseMessage second = await user.PostAsync("/api/statements/import?dryRun=true", brokenTargets);
        HttpResponseMessage third = await user.PostAsync("/api/statements/import?dryRun=true", bothDestinations);

        // Assert
        first.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await first.Content.ReadAsStringAsync()).Should().Contain("Statement.Unreadable");
        second.StatusCode.Should().Be(HttpStatusCode.BadRequest);
        (await second.Content.ReadAsStringAsync()).Should().Contain("Statement.InvalidTargets");
        third.StatusCode.Should().Be(HttpStatusCode.BadRequest);
    }

    private static object Existing(
        string card,
        int capitalId,
        string mode = "Leave")
        => new { card, capitalId, balanceMode = mode };

    private static object New(
        string card,
        string name,
        string mode = "Leave")
        => new { card, newCapitalName = name, balanceMode = mode };

    private static async Task<HttpResponseMessage> UploadAsync(
        HttpClient client,
        byte[] file,
        bool dryRun,
        object[]? targets = null,
        int? income = null,
        int? expense = null,
        string[]? include = null)
    {
        using MultipartFormDataContent form = new();
        ByteArrayContent content = new(file);
        content.Headers.ContentType = new System.Net.Http.Headers.MediaTypeHeaderValue("application/vnd.openxmlformats-officedocument.spreadsheetml.sheet");
        form.Add(content, "file", "statement.xlsx");

        if (targets is not null)
        {
            form.Add(new StringContent(JsonSerializer.Serialize(targets)), "targets");
        }

        if (income is not null)
        {
            form.Add(new StringContent(income.Value.ToString(CultureInfo.InvariantCulture)), "incomeCategoryId");
        }

        if (expense is not null)
        {
            form.Add(new StringContent(expense.Value.ToString(CultureInfo.InvariantCulture)), "expenseCategoryId");
        }

        foreach (string id in include ?? [])
        {
            form.Add(new StringContent(id), "include");
        }

        return await client.PostAsync($"/api/statements/import?dryRun={dryRun.ToString().ToLowerInvariant()}", form);
    }

    private async Task<(int Income, int Expense, string ExpenseName)> GetCategoriesAsync()
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();
        int income = await db.Categories.Where(c => c.Type == CategoryType.Incomes).OrderBy(c => c.Id).Select(c => c.Id).FirstAsync();
        Category expense = await db.Categories.Where(c => c.Type == CategoryType.Expenses).OrderBy(c => c.Id).FirstAsync();

        return (income, expense.Id, expense.Name);
    }

    private async Task<(int Incomes, int Expenses, int Capitals)> CountAsync(string userId)
    {
        using IServiceScope scope = CreateDbScope();
        DeedDbContext db = scope.ServiceProvider.GetRequiredService<DeedDbContext>();

        return (
            await db.Incomes.CountAsync(i => i.CreatedBy == userId),
            await db.Expenses.CountAsync(e => e.CreatedBy == userId),
            await db.Capitals.CountAsync(c => c.CreatedBy == userId));
    }

    private static byte[] TwoCardStatement(string? shopCategory = null)
        => XlsxBuilder.Build(
            [
                Header,
                [When(9), "Зарплата-test", "*1234", "Salary", 30000, "UAH", 30000, "UAH", 31000, "UAH"],
                [When(8), shopCategory ?? "Супермаркети-test", "*1234", "Silpo", -150.5, "UAH", -150.5, "UAH", 30849.5, "UAH"],
                [When(7), "Покупки-test", "*9999", "Amazon", -10, "USD", -10, "USD", 90, "USD"]
            ]);

    private static string When(int daysAgo) => DateTime.UtcNow.AddDays(-daysAgo).ToString("dd.MM.yyyy HH:mm:ss", CultureInfo.InvariantCulture);
}
