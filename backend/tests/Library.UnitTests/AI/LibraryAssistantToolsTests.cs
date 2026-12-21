using System.Text.Encodings.Web;
using System.Text.Json;
using FluentAssertions;
using Library.Modules.AI.Services;
using Library.Modules.Core.Billing.Features.GetMyFines;
using Library.Modules.Core.Catalog.Features.SearchBook;
using Library.Modules.Core.Circulation.Features.GetCirculationEligibility;
using Library.Modules.Core.Policy.Contracts;
using Library.Modules.Core.Shared;
using MediatR;
using NSubstitute;

namespace Library.UnitTests.AI;

public class LibraryAssistantToolsTests
{
    private readonly ISender _sender = Substitute.For<ISender>();

    private static readonly JsonSerializerOptions UnescapedJson = new()
    {
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping
    };

    private static string ToJson(object obj) =>
        JsonSerializer.Serialize(obj, UnescapedJson);

    private static JsonElement ParseArgs(string json) =>
        JsonDocument.Parse(json).RootElement;

    [Fact]
    public void GetToolDeclarations_Should_Expose_Only_Public_Tools_For_Guest()
    {
        var tools = LibraryAssistantTools.GetToolDeclarations(isAuthenticated: false);
        var names = tools.Select(t => t.GetType().GetProperty("name")!.GetValue(t)!.ToString()).ToList();

        names.Should().BeEquivalentTo(["search_books", "get_library_policy"]);
    }

    [Fact]
    public void GetToolDeclarations_Should_Include_Personal_Tools_For_Authenticated_User()
    {
        var tools = LibraryAssistantTools.GetToolDeclarations(isAuthenticated: true);
        var names = tools.Select(t => t.GetType().GetProperty("name")!.GetValue(t)!.ToString()).ToList();

        names.Should().BeEquivalentTo([
            "search_books",
            "get_library_policy",
            "get_my_loans",
            "get_my_reservations",
            "get_my_fines",
            "get_my_eligibility"
        ]);
    }

    [Fact]
    public async Task Execute_SearchBooks_Should_Return_Error_When_Keyword_Missing()
    {
        var tools = new LibraryAssistantTools(_sender);

        var result = await tools.ExecuteAsync("search_books", ParseArgs("""{"keyword":"   "}"""), null, CancellationToken.None);
        var json = ToJson(result);

        json.Should().Contain("Thiếu từ khóa tìm kiếm");
        await _sender.DidNotReceiveWithAnyArgs().Send(Arg.Any<SearchBookRequest>(), default);
    }

    [Fact]
    public async Task Execute_SearchBooks_Should_Return_Formatted_Results()
    {
        _sender.Send(Arg.Is<SearchBookRequest>(r => r.Keyword == "Clean Code" && r.PageSize == 5), Arg.Any<CancellationToken>())
            .Returns(ApiResponse<SearchBookResult>.Ok(new SearchBookResult(
                [
                    new BookSummary(
                        Id: 12,
                        Title: "Clean Code",
                        Isbn: "9780132350884",
                        Publisher: "Prentice Hall",
                        PublishedYear: 2008,
                        CoverImageUrl: null,
                        AvailableCopies: 3,
                        TotalCopies: 5,
                        Authors: ["Robert C. Martin"],
                        Categories: ["CNTT"])
                ],
                TotalCount: 1)));

        var tools = new LibraryAssistantTools(_sender);
        var result = await tools.ExecuteAsync("search_books", ParseArgs("""{"keyword":"Clean Code"}"""), null, CancellationToken.None);
        var json = ToJson(result);

        json.Should().Contain("\"totalCount\":1");
        json.Should().Contain("Clean Code");
        json.Should().Contain("/books/12");
    }

    [Fact]
    public async Task Execute_GetLibraryPolicy_Should_Return_Active_Policy()
    {
        _sender.Send(Arg.Any<GetLibraryPolicyQuery>(), Arg.Any<CancellationToken>())
            .Returns(new LibraryPolicyDto(
                VersionId: 2,
                VersionNumber: 2,
                EffectiveFrom: new DateOnly(2026, 12, 1),
                MaxActiveLoans: 5,
                MaxRenewals: 3,
                RenewalExtensionDays: 7,
                StandardLoanDays: 14,
                MaxActiveReservations: 3,
                ReservationHoldHours: 48,
                ReservationHandoverHoldHours: 48,
                FineDailyRate: 5000m,
                FineCapMultiplier: 1.5m,
                FinePaymentDueDays: 7,
                FineGraceDays: 2,
                DueSoonRemindDays: 3));

        var tools = new LibraryAssistantTools(_sender);
        var result = await tools.ExecuteAsync("get_library_policy", ParseArgs("{}"), null, CancellationToken.None);
        var json = ToJson(result);

        json.Should().Contain("\"VersionNumber\":2");
        json.Should().Contain("01/12/2026");
        json.Should().Contain("5000");
    }

    [Theory]
    [InlineData("get_my_loans")]
    [InlineData("get_my_reservations")]
    [InlineData("get_my_fines")]
    [InlineData("get_my_eligibility")]
    public async Task Execute_Personal_Tools_Should_Reject_Unauthenticated_User(string toolName)
    {
        var tools = new LibraryAssistantTools(_sender);

        var result = await tools.ExecuteAsync(toolName, ParseArgs("{}"), accountId: null, CancellationToken.None);
        var json = ToJson(result);

        json.Should().Contain("Người dùng chưa đăng nhập");
    }

    [Fact]
    public async Task Execute_GetMyFines_Should_Return_Reader_Fines_When_Authenticated()
    {
        _sender.Send(Arg.Is<GetMyFinesRequest>(r => r.AccountId == 99), Arg.Any<CancellationToken>())
            .Returns(ApiResponse<List<FineDto>>.Ok([
                new FineDto(
                    Id: 101,
                    FineType: "Overdue",
                    Amount: 15000m,
                    Status: "Unpaid",
                    DueDate: new DateOnly(2026, 12, 25),
                    IssuedAt: new DateTime(2026, 12, 18, 3, 0, 0, DateTimeKind.Utc),
                    Notes: "Trễ 3 ngày")
            ]));

        var tools = new LibraryAssistantTools(_sender);
        var result = await tools.ExecuteAsync("get_my_fines", ParseArgs("{}"), accountId: 99, CancellationToken.None);
        var json = ToJson(result);

        json.Should().Contain("15000");
        json.Should().Contain("Unpaid");
        json.Should().Contain("25/12/2026");
    }

    [Fact]
    public async Task Execute_GetMyEligibility_Should_Return_Dto_When_Authenticated()
    {
        var dto = new CirculationEligibilityDto(
            IsEligible: false,
            RestrictionReason: "Có 1 khoản phạt quá hạn thanh toán.",
            HasOverdueLoans: false,
            OverdueLoansCount: 0,
            HasOverdueFines: true,
            OverdueFinesCount: 1,
            TotalOverdueFineAmount: 50000m);

        _sender.Send(Arg.Is<GetCirculationEligibilityRequest>(r => r.AccountId == 7), Arg.Any<CancellationToken>())
            .Returns(ApiResponse<CirculationEligibilityDto>.Ok(dto));

        var tools = new LibraryAssistantTools(_sender);
        var result = await tools.ExecuteAsync("get_my_eligibility", ParseArgs("{}"), accountId: 7, CancellationToken.None);

        result.Should().BeEquivalentTo(dto);
    }

    [Fact]
    public async Task Execute_UnknownTool_Should_Return_Unsupported_Error()
    {
        var tools = new LibraryAssistantTools(_sender);

        var result = await tools.ExecuteAsync("drop_database", ParseArgs("{}"), accountId: 1, CancellationToken.None);
        var json = ToJson(result);

        json.Should().Contain("không được hỗ trợ");
    }
}

