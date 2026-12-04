using Deed.Application.Tags;
using Deed.Domain.Entities;
using Deed.Domain.Repositories;
using FluentAssertions;
using NSubstitute;

namespace Deed.Tests.Unit.Tags;

public sealed class TagLinkSynchronizerTests
{
    private readonly ITagRepository _tagRepository = Substitute.For<ITagRepository>();

    private static ExpenseTag Link(
        int tagId,
        string name,
        bool isDeleted = false) => new()
    {
        Tag = new Tag { Id = tagId, Name = name },
        TagId = tagId,
        IsDeleted = isDeleted
    };

    private static ExpenseTag CreateLink(Tag tag) => new() { Tag = tag, TagId = tag.Id };

    [Fact]
    public void Normalize_TrimsDropsEmptyNamesAndDeduplicatesIgnoringCase()
    {
        // Arrange
        string[] names = [" Food ", "food", "FOOD", "", "   ", "Travel"];

        // Act
        var result = TagLinkSynchronizer.Normalize(names);

        // Assert
        result.Should().Equal("Food", "Travel");
    }

    [Fact]
    public void HasSameTags_IgnoresCaseOrderAndDeletedLinks()
    {
        // Arrange
        List<ExpenseTag> links = [Link(1, "Food"), Link(2, "travel"), Link(3, "old", isDeleted: true)];

        // Act
        var result = TagLinkSynchronizer.HasSameTags(links, ["TRAVEL", "food"]);

        // Assert
        result.Should().BeTrue();
    }

    [Theory]
    [InlineData("food")]
    [InlineData("food", "travel", "extra")]
    [InlineData("food", "other")]
    public void HasSameTags_ReturnsFalseWhenTheSetsDiffer(params string[] desired)
    {
        // Arrange
        List<ExpenseTag> links = [Link(1, "food"), Link(2, "travel")];

        // Act
        var result = TagLinkSynchronizer.HasSameTags(links, desired);

        // Assert
        result.Should().BeFalse();
    }

    [Fact]
    public async Task SyncAsync_LinksNoLongerDesired_AreSoftDeletedWithoutLoadingTags()
    {
        // Arrange
        var food = Link(1, "food");
        var travel = Link(2, "travel");
        List<ExpenseTag> links = [food, travel];

        // Act
        await TagLinkSynchronizer.SyncAsync(
            links,
            ["Food"],
            _tagRepository,
            CreateLink,
            CancellationToken.None);

        // Assert
        food.IsDeleted.Should().BeFalse();
        travel.IsDeleted.Should().BeTrue();
        links.Should().HaveCount(2);
        await _tagRepository.DidNotReceive().GetAllAsync(Arg.Any<ISpecification<Tag>>(), Arg.Any<CancellationToken>());
    }

    [Fact]
    public async Task SyncAsync_UnknownName_CreatesANewTagAndLink()
    {
        // Arrange
        List<ExpenseTag> links = [];
        _tagRepository.GetAllAsync(Arg.Any<ISpecification<Tag>>(), Arg.Any<CancellationToken>())
            .Returns(Enumerable.Empty<Tag>());

        // Act
        await TagLinkSynchronizer.SyncAsync(
            links,
            ["Food"],
            _tagRepository,
            CreateLink,
            CancellationToken.None);

        // Assert
        var link = links.Should().ContainSingle().Subject;
        link.Tag.Name.Should().Be("Food");
        link.Tag.Id.Should().Be(0);
        link.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task SyncAsync_ExistingTag_IsReusedInsteadOfDuplicated()
    {
        // Arrange
        var existing = new Tag { Id = 5, Name = "food" };
        List<ExpenseTag> links = [];
        _tagRepository.GetAllAsync(Arg.Any<ISpecification<Tag>>(), Arg.Any<CancellationToken>())
            .Returns([existing]);

        // Act
        await TagLinkSynchronizer.SyncAsync(
            links,
            ["FOOD"],
            _tagRepository,
            CreateLink,
            CancellationToken.None);

        // Assert
        var link = links.Should().ContainSingle().Subject;
        link.Tag.Should().BeSameAs(existing);
        link.TagId.Should().Be(5);
    }

    [Fact]
    public async Task SyncAsync_SoftDeletedLinkOfAnExistingTag_IsRevivedWithoutANewLink()
    {
        // Arrange
        var removed = Link(5, "food", isDeleted: true);
        List<ExpenseTag> links = [removed];
        _tagRepository.GetAllAsync(Arg.Any<ISpecification<Tag>>(), Arg.Any<CancellationToken>())
            .Returns([removed.Tag]);

        // Act
        await TagLinkSynchronizer.SyncAsync(
            links,
            ["food"],
            _tagRepository,
            CreateLink,
            CancellationToken.None);

        // Assert
        links.Should().ContainSingle().Which.Should().BeSameAs(removed);
        removed.IsDeleted.Should().BeFalse();
    }

    [Fact]
    public async Task SyncAsync_MixedChanges_KeepsRemovesRevivesAndAdds()
    {
        // Arrange
        var kept = Link(1, "kept");
        var dropped = Link(2, "dropped");
        var revived = Link(3, "revived", isDeleted: true);
        List<ExpenseTag> links = [kept, dropped, revived];
        _tagRepository.GetAllAsync(Arg.Any<ISpecification<Tag>>(), Arg.Any<CancellationToken>())
            .Returns([revived.Tag]);

        // Act
        await TagLinkSynchronizer.SyncAsync(
            links,
            ["kept", "revived", "fresh"],
            _tagRepository,
            CreateLink,
            CancellationToken.None);

        // Assert
        kept.IsDeleted.Should().BeFalse();
        dropped.IsDeleted.Should().BeTrue();
        revived.IsDeleted.Should().BeFalse();
        links.Where(l => !l.IsDeleted).Select(l => l.Tag.Name).Should().BeEquivalentTo("kept", "revived", "fresh");
    }
}
