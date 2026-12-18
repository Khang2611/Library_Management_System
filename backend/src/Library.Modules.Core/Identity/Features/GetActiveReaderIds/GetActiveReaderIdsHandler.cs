using Library.Modules.Core.Identity.Contracts;
using Library.Modules.Core.Identity.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Identity.Features.GetActiveReaderIds;

public sealed class GetActiveReaderIdsHandler : IRequestHandler<GetActiveReaderIdsQuery, List<int>>
{
    private readonly IdentityDbContext _db;
    public GetActiveReaderIdsHandler(IdentityDbContext db) => _db = db;

    public async Task<List<int>> Handle(GetActiveReaderIdsQuery request, CancellationToken ct)
    {
        return await _db.Accounts
            .AsNoTracking()
            .Where(a => a.Role == AccountRole.Reader && a.Status == AccountStatus.Active)
            .Select(a => a.Id)
            .ToListAsync(ct);
    }
}

