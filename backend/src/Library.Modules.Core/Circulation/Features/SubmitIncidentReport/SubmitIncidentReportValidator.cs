using FluentValidation;

namespace Library.Modules.Core.Circulation.Features.SubmitIncidentReport;

public sealed class SubmitIncidentReportValidator : AbstractValidator<SubmitIncidentReportRequest>
{
    public SubmitIncidentReportValidator()
    {
        RuleFor(x => x.LoanSlipDetailId)
            .GreaterThan(0).WithMessage("Mã chi tiết phiếu mượn không hợp lệ.");

        RuleFor(x => x.AccountId)
            .GreaterThan(0).WithMessage("Tài khoản không hợp lệ.");

        RuleFor(x => x.IncidentType)
            .IsInEnum().WithMessage("Loại sự cố không hợp lệ (Lost hoặc Damaged).");

        RuleFor(x => x.Description)
            .NotEmpty().WithMessage("Vui lòng mô tả hoàn cảnh và tình trạng sự cố.")
            .MaximumLength(1000).WithMessage("Mô tả không được vượt quá 1000 ký tự.");

        RuleFor(x => x.EvidenceUrls)
            .Must(urls => urls == null || urls.Count <= 3)
            .WithMessage("Chỉ được đính kèm tối đa 3 ảnh minh chứng.");
    }
}

