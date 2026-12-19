using FluentAssertions;
using Library.Modules.Core.Billing.Contracts;
using Library.Modules.Core.Billing.Data;
using Library.Modules.Core.Billing.Features.IssueFine;
using Library.Modules.Core.Shared;
using Library.Modules.Core.Shared.Events;
using Library.UnitTests.TestHelpers;
using MediatR;
using Microsoft.EntityFrameworkCore;
using NSubstitute;
using Xunit;

namespace Library.UnitTests.Billing;

public class IssueFineHandlerTests
{
    private readonly BillingDbContext _db = TestDbContextFactory.CreateBillingDbContext();
    private readonly IssueFineValidator _validator = new();
    private readonly IMediator _mediator = Substitute.For<IMediator>();
    private readonly FakeClock _clock = new(VietnamTime.Today());

    public IssueFineHandlerTests()
    {
        PolicyTestHelper.MockDefaultPolicy(_mediator);
    }

    [Fact]
    public async Task Handle_Should_Create_Fine_And_Publish_Event_When_Valid()
    {
        // Arrange
        var handler = new IssueFineHandler(_db, _validator, _mediator, _clock);
        var request = new IssueFineRequest(
            AccountId: 10,
            LoanSlipDetailId: null,
            IncidentId: null,
            FineType: FineType.Other,
            Amount: 30000,
            PaymentDueDate: DateOnly.FromDateTime(DateTime.Today.AddDays(10))
        );

        // Act
        var result = await handler.Handle(request, CancellationToken.None);

        // Assert
        result.Success.Should().BeTrue();
        result.Data.Should().BeGreaterThan(0);

        var createdFine = await _db.Fines.FirstOrDefaultAsync(f => f.Id == result.Data);
        createdFine.Should().NotBeNull();
        createdFine!.Amount.Should().Be(30000);
        createdFine.Status.Should().Be(FineStatus.Unpaid);
        createdFine.AccountId.Should().Be(10);

        // Verify event was published
        await _mediator.Received(1).Publish(
            Arg.Is<FineIssuedEvent>(e => e.AccountId == 10 && e.Amount == 30000),
            Arg.Any<CancellationToken>()
        );
    }

    [Fact]
    public async Task Handle_Should_Return_Existing_Fine_When_Incident_Fine_Already_Exists_Preventing_Duplicate()
    {
        // Arrange
        var existingFine = new Fine
        {
            AccountId = 10,
            IncidentId = 777,
            FineType = FineType.Compensation,
            Amount = 150000,
            Status = FineStatus.Unpaid
        };
        _db.Fines.Add(existingFine);
        await _db.SaveChangesAsync();

        var handler = new IssueFineHandler(_db, _validator, _mediator, _clock);
        var duplicateRequest = new IssueFineRequest(
            AccountId: 10,
            LoanSlipDetailId: null,
            IncidentId: 777, // Trùng IncidentId
            FineType: FineType.Compensation,
            Amount: 150000,
            PaymentDueDate: null
        );

        // Act
        var result = await handler.Handle(duplicateRequest, CancellationToken.None);

        // Assert
        result.Success.Should().BeTrue();
        result.Data.Should().Be(existingFine.Id);

        var totalFines = await _db.Fines.CountAsync(f => f.IncidentId == 777);
        totalFines.Should().Be(1); // Không tạo thêm phiếu phạt nào
    }

    [Fact]
    public async Task Handle_Should_Fail_When_Amount_Is_Negative()
    {
        // Arrange
        var handler = new IssueFineHandler(_db, _validator, _mediator, _clock);
        var request = new IssueFineRequest(
            AccountId: 10,
            LoanSlipDetailId: null,
            IncidentId: null,
            FineType: FineType.Other,
            Amount: -5000,
            PaymentDueDate: null
        );

        // Act
        var result = await handler.Handle(request, CancellationToken.None);

        // Assert
        result.Success.Should().BeFalse();
        result.Error.Should().Contain("Số tiền phạt phải lớn hơn 0");

        var finesCount = await _db.Fines.CountAsync();
        finesCount.Should().Be(0);
    }

    [Fact]
    public async Task Handle_Should_Block_Active_Overdue_Duplicate_And_Allow_Reissue_After_Cancel()
    {
        var handler = new IssueFineHandler(_db, _validator, _mediator, _clock);
        var first = await handler.Handle(
            new IssueFineRequest(10, 500, null, FineType.Overdue, 25000m, null),
            CancellationToken.None);

        first.Success.Should().BeTrue();
        var createdFine = await _db.Fines.Include(f => f.Details).FirstAsync(f => f.Id == first.Data);
        createdFine.LoanSlipDetailId.Should().BeNull();
        createdFine.Details.Should().ContainSingle(d => d.LoanSlipDetailId == 500 && d.IsActive);

        var dup = await handler.Handle(
            new IssueFineRequest(10, 500, null, FineType.Overdue, 30000m, null),
            CancellationToken.None);
        dup.Success.Should().BeFalse();

        createdFine.Cancel(1);
        await _db.SaveChangesAsync();

        var reissued = await handler.Handle(
            new IssueFineRequest(10, 500, null, FineType.Overdue, 30000m, null),
            CancellationToken.None);
        reissued.Success.Should().BeTrue();
        reissued.Data.Should().NotBe(createdFine.Id);
    }
}
