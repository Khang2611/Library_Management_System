using FluentValidation;

namespace Library.Modules.Core.Circulation.Features.ReviewIncidentReport;

public sealed class ReviewIncidentReportValidator : AbstractValidator<ReviewIncidentReportRequest>
{
    public ReviewIncidentReportValidator()
    {
        RuleFor(x => x.ReportId)
            .GreaterThan(0).WithMessage("Mã báo cáo không hợp lệ.");

        RuleFor(x => x.LibrarianId)
            .GreaterThan(0).WithMessage("Mã thủ thư không hợp lệ.");

        When(x => x.Approved, () =>
        {
            RuleFor(x => x.Severity)
                .NotNull().WithMessage("Vui lòng chọn mức độ nghiêm trọng.")
                .IsInEnum().WithMessage("Mức độ nghiêm trọng không hợp lệ.");

            RuleFor(x => x.CompensationAmount)
                .NotNull().WithMessage("Vui lòng nhập số tiền bồi thường.")
                .GreaterThanOrEqualTo(0).WithMessage("Số tiền bồi thường không được âm.");
        });

        When(x => !x.Approved, () =>
        {
            RuleFor(x => x.RejectReason)
                .NotEmpty().WithMessage("Vui lòng nhập lý do từ chối.")
                .MaximumLength(500).WithMessage("Lý do từ chối không được vượt quá 500 ký tự.");
        });
    }
}

