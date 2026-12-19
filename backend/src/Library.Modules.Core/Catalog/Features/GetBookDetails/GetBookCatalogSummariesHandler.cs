using Library.Modules.Core.Catalog.Contracts;
using Library.Modules.Core.Catalog.Data;
using MediatR;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Catalog.Features.GetBookDetails;

public sealed class GetBookCatalogSummariesHandler
    : IRequestHandler<GetBookCatalogSummariesQuery, IReadOnlyDictionary<int, BookCatalogSummary>>
{
    private readonly CatalogDbContext _db;
    public GetBookCatalogSummariesHandler(CatalogDbContext db) => _db = db;

    public async Task<IReadOnlyDictionary<int, BookCatalogSummary>> Handle(
        GetBookCatalogSummariesQuery request,
        CancellationToken ct)
    {
        if (request.BookIds.Count == 0)
            return new Dictionary<int, BookCatalogSummary>();

        var ids = request.BookIds.Distinct().ToList();
        var items = await _db.Books
            .AsNoTracking()
            .Where(b => ids.Contains(b.Id))
            .Select(b => new
            {
                b.Id,
                b.Title,
                b.CoverImageUrl,
                Authors = b.BookAuthors.Select(ba => ba.Author.Name).ToList(),
                b.PublishedYear,
                IsActive = b.Status == BookStatus.Active,
                TotalCopies = b.Copies.Count,
                AvailableCopies = b.Copies.Count(c => c.Status == CopyStatus.Available)
            })
            .ToListAsync(ct);

        return items.ToDictionary(
            x => x.Id,
            x => new BookCatalogSummary(
                x.Id,
                x.Title,
                x.CoverImageUrl,
                x.Authors.Count > 0 ? string.Join(", ", x.Authors) : "Chưa rõ tác giả",
                x.PublishedYear,
                x.IsActive,
                x.TotalCopies,
                x.AvailableCopies));
    }
}

