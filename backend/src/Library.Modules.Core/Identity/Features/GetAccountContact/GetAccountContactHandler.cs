using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Identity.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Identity.Features.GetAccountContact;

/// <summary>
/// Handler cung cấp thông tin liên hệ (Email, Họ tên, SĐT) của tài khoản cho các module khác qua MediatR,
/// tuân thủ ranh giới module (Module Boundary) của Modular Monolith.
/// </summary>
public sealed class GetAccountContactHandler :
    IRequestHandler<GetAccountContactQuery, AccountContactDto?>,
    IRequestHandler<GetAccountContactsQuery, IReadOnlyDictionary<int, AccountContactDto>>,
    IRequestHandler<GetStaffContactsQuery, List<AccountContactDto>>
{
    private readonly IdentityDbContext _db;

    public GetAccountContactHandler(IdentityDbContext db) => _db = db;

    public async Task<AccountContactDto?> Handle(GetAccountContactQuery request, CancellationToken ct)
    {
        return await _db.Accounts
            .AsNoTracking()
            .Where(a => a.Id == request.AccountId)
            .Select(a => new AccountContactDto(
                a.Id,
                a.FullName,
                a.Email,
                a.Username,
                a.Status.ToString(),
                a.PhoneNumber,
                a.Role.ToString()))
            .FirstOrDefaultAsync(ct);
    }

    public async Task<IReadOnlyDictionary<int, AccountContactDto>> Handle(GetAccountContactsQuery request, CancellationToken ct)
    {
        if (request.AccountIds.Count == 0)
            return new Dictionary<int, AccountContactDto>();

        return await _db.Accounts
            .AsNoTracking()
            .Where(a => request.AccountIds.Contains(a.Id))
            .Select(a => new AccountContactDto(
                a.Id,
                a.FullName,
                a.Email,
                a.Username,
                a.Status.ToString(),
                a.PhoneNumber,
                a.Role.ToString()))
            .ToDictionaryAsync(a => a.AccountId, a => a, ct);
    }

    public async Task<List<AccountContactDto>> Handle(GetStaffContactsQuery request, CancellationToken ct)
    {
        return await _db.Accounts
            .AsNoTracking()
            .Where(a => (a.Role == AccountRole.Librarian || a.Role == AccountRole.Admin)
                     && a.Status == AccountStatus.Active)
            .Select(a => new AccountContactDto(
                a.Id,
                a.FullName,
                a.Email,
                a.Username,
                a.Status.ToString(),
                a.PhoneNumber,
                a.Role.ToString()))
            .ToListAsync(ct);
    }
}
