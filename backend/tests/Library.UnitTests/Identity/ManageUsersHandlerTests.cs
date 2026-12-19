using FluentAssertions;
using Library.Modules.Core.Identity.Data;
using Library.Modules.Core.Identity.Features.ManageUsers;
using Library.UnitTests.TestHelpers;
using MediatR;
using Microsoft.Extensions.Caching.Memory;
using NSubstitute;

namespace Library.UnitTests.Identity;

public class ManageUsersHandlerTests
{
    [Fact]
    public async Task Handle_Should_Filter_By_Role_And_Support_Numeric_Or_Hash_AccountId_Search()
    {
        using var db = TestDbContextFactory.CreateIdentityDbContext();
        var reader = new Account
        {
            Username = "reader01",
            FullName = "Nguyen Van Ban Doc",
            Email = "reader01@lms.local",
            PasswordHash = "hash",
            PhoneNumber = "0909111222",
            Role = AccountRole.Reader,
            Status = AccountStatus.Active
        };
        var librarian = new Account
        {
            Username = "librarian01",
            FullName = "Thu Thu 01",
            Email = "lib01@lms.local",
            PasswordHash = "hash",
            Role = AccountRole.Librarian,
            Status = AccountStatus.Active
        };
        db.Accounts.AddRange(reader, librarian);
        await db.SaveChangesAsync();

        var handler = new ManageUsersHandler(
            db,
            new ChangeRoleValidator(),
            new ChangeStatusValidator(),
            Substitute.For<IMediator>(),
            new MemoryCache(new MemoryCacheOptions()));

        // Null role returns both Reader and Librarian (no implicit default)
        var allRes = await handler.Handle(new GetUsersRequest(null, null, 1, 20), CancellationToken.None);
        allRes.Data!.TotalCount.Should().Be(2);

        // Filtering Reader excludes Librarian
        var readerOnlyRes = await handler.Handle(new GetUsersRequest(null, AccountRole.Reader, 1, 20), CancellationToken.None);
        readerOnlyRes.Data!.Items.Should().ContainSingle(u => u.Id == reader.Id);

        // Search by #id matches Account.Id
        var hashIdRes = await handler.Handle(new GetUsersRequest($"#{reader.Id}", AccountRole.Reader, 1, 20), CancellationToken.None);
        hashIdRes.Data!.Items.Should().ContainSingle(u => u.Id == reader.Id);
    }
}
