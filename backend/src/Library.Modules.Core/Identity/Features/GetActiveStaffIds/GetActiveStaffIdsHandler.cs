using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Identity.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Identity.Features.GetActiveStaffIds;

public sealed class GetActiveStaffIdsHandler : IRequestHandler<GetActiveStaffIdsQuery, List<int>>
{
    private readonly IdentityDbContext _db;
    public GetActiveStaffIdsHandler(IdentityDbContext db) => _db = db;

    public async Task<List<int>> Handle(GetActiveStaffIdsQuery request, CancellationToken ct)
    {
        return await _db.Accounts
            .AsNoTracking()
            .Where(a => (a.Role == AccountRole.Librarian || a.Role == AccountRole.Admin)
                     && a.Status == AccountStatus.Active)
            .Select(a => a.Id)
            .ToListAsync(ct);
    }
}

