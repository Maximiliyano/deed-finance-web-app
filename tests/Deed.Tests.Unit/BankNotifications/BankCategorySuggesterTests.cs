using Deed.Application.Abstractions.Caching;
using Deed.Application.Abstractions.Settings;
using Deed.Application.BankNotifications.Import;
using Deed.Application.Categories.Response;
using Deed.Domain.Entities;
using Deed.Domain.Enums;
using Deed.Domain.Repositories;
using FluentAssertions;
using Microsoft.Extensions.Options;
using NSubstitute;

namespace Deed.Tests.Unit.BankNotifications;

public sealed class BankCategorySuggesterTests
{
    private readonly ICategoryRepository _repository = Substitute.For<ICategoryRepository>();
    private readonly ICacheService _cache = Substitute.For<ICacheService>();
    private readonly IUnitOfWork _unitOfWork = Substitute.For<IUnitOfWork>();
    private readonly BankCategorySuggester _sut;

    public BankCategorySuggesterTests()
    {
        _repository
            .GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Category> { new(1) { Name = "Groceries", Type = CategoryType.Expenses } });

        _sut = new BankCategorySuggester(_repository, _unitOfWork, _cache, Options.Create(new MemoryCacheSettings { ExchangesTimespanInHours = 12, CategoriesTimespanInHours = 1 }));
    }

    [Fact]
    public async Task FallbackAsync_OtherCategoryIsCached_ReturnsItWithoutWriting()
    {
        // Arrange
        _cache
            .GetAsync<List<CategoryResponse>>(CacheKeys.Category(CategoryType.Expenses, false), Arg.Any<CancellationToken>())
            .Returns(new List<CategoryResponse> { new(16, "Other", CategoryType.Expenses, 0m, false, null, null) });

        // Act
        var result = await _sut.FallbackAsync(Outgoing(null), CancellationToken.None);

        // Assert
        result.Should().Be(new BankCategorySuggestion(16, "Other"));
        _repository.DidNotReceive().Create(Arg.Any<Category>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FallbackAsync_OtherCategoryMissingFromTheCacheOnly_UsesTheStoredOneAndRefreshesTheCache()
    {
        // Arrange
        _cache
            .GetAsync<List<CategoryResponse>>(CacheKeys.Category(CategoryType.Expenses, false), Arg.Any<CancellationToken>())
            .Returns(new List<CategoryResponse> { new(9, "Groceries", CategoryType.Expenses, 0m, false, null, null) });
        _repository
            .GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Category>
            {
                new(9) { Name = "Groceries", Type = CategoryType.Expenses },
                new(16) { Name = "Other", Type = CategoryType.Expenses }
            });

        // Act
        var result = await _sut.FallbackAsync(Outgoing(null), CancellationToken.None);

        // Assert
        result.Should().Be(new BankCategorySuggestion(16, "Other"));
        _repository.DidNotReceive().Create(Arg.Any<Category>());
        await _unitOfWork.DidNotReceive().SaveChangesAsync(Arg.Any<CancellationToken>());
        await _cache.Received().RemoveAsync(CacheKeys.Category(CategoryType.Expenses, false), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FallbackAsync_OtherCategoryDoesNotExist_CreatesItAndEvictsTheCache()
    {
        // Arrange
        // Act
        var result = await _sut.FallbackAsync(Outgoing(null), CancellationToken.None);

        // Assert
        result.Should().NotBeNull();
        result!.Name.Should().Be("Other");
        _repository.Received(1).Create(Arg.Is<Category>(c => c.Name == "Other" && c.Type == CategoryType.Expenses && c.CreatedBy == "System" && c.Icon == "fa-ellipsis" && c.Color == "#78716C"));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
        await _cache.Received().RemoveAsync(CacheKeys.Category(CategoryType.Expenses, false), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FallbackAsync_OtherIncomeCategoryDoesNotExist_CreatesAnIncomeCategory()
    {
        // Arrange
        _repository
            .GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Category> { new(12) { Name = "Salary", Type = CategoryType.Incomes } });
        var notification = new BankNotification
        {
            ExternalId = "in",
            Kind = BankNotificationKind.Transaction,
            Direction = BankTransactionDirection.Incoming
        };

        // Act
        var result = await _sut.FallbackAsync(notification, CancellationToken.None);

        // Assert
        result!.Name.Should().Be("Other income");
        _repository.Received(1).Create(Arg.Is<Category>(c => c.Name == "Other income" && c.Type == CategoryType.Incomes));
        await _unitOfWork.Received(1).SaveChangesAsync(Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task FallbackAsync_ConnectionIssue_ReturnsNullWithoutWriting()
    {
        // Arrange
        var notification = new BankNotification { ExternalId = "x", Kind = BankNotificationKind.ConnectionIssue };

        // Act
        var result = await _sut.FallbackAsync(notification, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        _repository.DidNotReceive().Create(Arg.Any<Category>());
    }

    [Fact]
    public async Task SuggestAsync_CacheMiss_LoadsFromTheRepositoryAndCachesIt()
    {
        // Arrange
        var notification = Outgoing(5411);

        // Act
        var result = await _sut.SuggestAsync(notification, CancellationToken.None);

        // Assert
        result.Should().Be(new BankCategorySuggestion(1, "Groceries"));
        await _repository.Received(1).GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>());
        await _cache.Received(1).SetAsync(
            CacheKeys.Category(CategoryType.Expenses, false),
            Arg.Any<List<CategoryResponse>>(),
            Arg.Any<TimeSpan>(),
            Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_CacheHit_DoesNotTouchTheRepository()
    {
        // Arrange
        _cache
            .GetAsync<List<CategoryResponse>>(CacheKeys.Category(CategoryType.Expenses, false), Arg.Any<CancellationToken>())
            .Returns(new List<CategoryResponse> { new(9, "Groceries", CategoryType.Expenses, 0m, false, null, null) });

        // Act
        var result = await _sut.SuggestAsync(Outgoing(5411), CancellationToken.None);

        // Assert
        result!.Id.Should().Be(9);
        await _repository.DidNotReceive().GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_ManyNotifications_LoadsTheCategoriesOnce()
    {
        // Arrange
        // Act
        await _sut.SuggestAsync(Outgoing(5411), CancellationToken.None);
        await _sut.SuggestAsync(Outgoing(5499), CancellationToken.None);
        await _sut.SuggestAsync(Outgoing(5300), CancellationToken.None);

        // Assert
        await _cache.Received(1).GetAsync<List<CategoryResponse>>(Arg.Any<string>(), Arg.Any<CancellationToken>());
        await _repository.Received(1).GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_ConnectionIssue_ReturnsNullWithoutLoading()
    {
        // Arrange
        var notification = new BankNotification { ExternalId = "x", Kind = BankNotificationKind.ConnectionIssue };

        // Act
        var result = await _sut.SuggestAsync(notification, CancellationToken.None);

        // Assert
        result.Should().BeNull();
        await _repository.DidNotReceive().GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SuggestAsync_Incoming_UsesTheIncomeCategories()
    {
        // Arrange
        _repository
            .GetAllAsync(Arg.Any<ISpecification<Category>>(), Arg.Any<CancellationToken>())
            .Returns(new List<Category> { new(12) { Name = "Salary", Type = CategoryType.Incomes } });
        var notification = new BankNotification
        {
            ExternalId = "in",
            Kind = BankNotificationKind.Transaction,
            Direction = BankTransactionDirection.Incoming,
            Counterparty = "Employer",
            Purpose = "Salary"
        };

        // Act
        var result = await _sut.SuggestAsync(notification, CancellationToken.None);

        // Assert
        result.Should().Be(new BankCategorySuggestion(12, "Salary"));
        await _cache.Received(1).GetAsync<List<CategoryResponse>>(CacheKeys.Category(CategoryType.Incomes, false), Arg.Any<CancellationToken>());
    }

    private static BankNotification Outgoing(int? mcc)
        => new()
        {
            ExternalId = $"tx-{mcc}",
            Kind = BankNotificationKind.Transaction,
            Direction = BankTransactionDirection.Outgoing,
            Mcc = mcc
        };
}
