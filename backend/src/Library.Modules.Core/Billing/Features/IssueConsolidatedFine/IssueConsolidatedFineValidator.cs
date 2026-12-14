using FluentValidation;

namespace Library.Modules.Core.Billing.Features.IssueConsolidatedFine;

public class IssueConsolidatedFineValidator : AbstractValidator<IssueConsolidatedFineCommand>
{
    public IssueConsolidatedFineValidator()
    {
        RuleFor(x => x.AccountId)
            .GreaterThan(0)
            .WithMessage("Mã bạn đọc không hợp lệ.");

        RuleFor(x => x.LoanSlipDetailIds)
            .NotNull().WithMessage("Vui lòng chọn ít nhất một cuốn sách quá hạn.")
            .NotEmpty().WithMessage("Vui lòng chọn ít nhất một cuốn sách quá hạn.");

        RuleForEach(x => x.LoanSlipDetailIds)
            .GreaterThan(0)
            .WithMessage("Mã chi tiết phiếu mượn không hợp lệ.");

        RuleFor(x => x.LoanSlipDetailIds)
            .Must(ids => ids == null || ids.Distinct().Count() == ids.Count)
            .WithMessage("Danh sách khoản mượn chứa mã bị trùng lặp.");

        RuleFor(x => x.Notes)
            .MaximumLength(500)
            .WithMessage("Ghi chú không được vượt quá 500 ký tự.");
    }
}
