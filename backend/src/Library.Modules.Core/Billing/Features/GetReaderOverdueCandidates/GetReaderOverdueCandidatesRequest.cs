using Library.Modules.Core.Shared;
using MediatR;

namespace Library.Modules.Core.Billing.Features.GetReaderOverdueCandidates;

public record GetReaderOverdueCandidatesRequest(int ReaderId)
    : IRequest<ApiResponse<ReaderOverdueCandidatesResult>>;

public record ReaderCandidateInfoDto(
    int Id,
    string Username,
    string FullName,
    string Email,
    string? PhoneNumber,
    string Role,
    string Status
);

public record ReaderLoanFineCandidateDto(
    long LoanSlipDetailId,
    long LoanSlipId,
    int BookCopyId,
    int BookId,
    string BookTitle,
    string Barcode,
    DateTime BorrowedAt,
    DateOnly DueDate,
    bool IsOverdue,
    int OverdueDays,
    decimal? BookValue,
    decimal DailyRate,
    decimal CapMultiplier,
    decimal RawAmount,
    decimal? CapAmount,
    decimal EstimatedFineAmount,
    bool IsCapped,
    bool HasActiveOverdueFine,
    long? ExistingFineId,
    string? ExistingFineStatus,
    bool Selectable,
    IReadOnlyList<FineDetailSegmentDto>? Segments = null
);

public record ReaderOverdueCandidatesResult(
    ReaderCandidateInfoDto Reader,
    List<ReaderLoanFineCandidateDto> Items,
    int ActiveLoansCount,
    int OverdueCount,
    int EligibleCount
);
