using Library.Modules.Core.Policy.Data;
using Library.Modules.Core.Shared;
using MediatR;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;
using Microsoft.EntityFrameworkCore;

namespace Library.Modules.Core.Policy.Features.DeletePolicyDraft;

public sealed record DeletePolicyDraftRequest(int Id) : IRequest<ApiResponse<bool>>;

public sealed class DeletePolicyDraftHandler : IRequestHandler<DeletePolicyDraftRequest, ApiResponse<bool>>
{
    private readonly PolicyDbContext _db;

    public DeletePolicyDraftHandler(PolicyDbContext db) => _db = db;

    public async Task<ApiResponse<bool>> Handle(DeletePolicyDraftRequest request, CancellationToken ct)
    {
        var entity = await _db.PolicyVersions.FirstOrDefaultAsync(v => v.Id == request.Id, ct);
        if (entity is null)
        {
            return ApiResponse<bool>.Fail("Không tìm thấy phiên bản quy định.");
        }

        if (entity.Status != PolicyVersionStatus.Draft)
        {
            return ApiResponse<bool>.Fail("Chỉ được xóa phiên bản ở trạng thái Nháp (Chưa phát hành).");
        }

        _db.PolicyVersions.Remove(entity);
        await _db.SaveChangesAsync(ct);

        return ApiResponse<bool>.Ok(true);
    }
}

public static class DeletePolicyDraftEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapDelete("/api/policy/versions/{id:int}",
            async (int id, IMediator mediator, CancellationToken ct) =>
                Results.Ok(await mediator.Send(new DeletePolicyDraftRequest(id), ct)))
            .WithTags("Policy")
            .WithSummary("Hard delete a draft policy version (Admin only)")
            .RequireAuthorization("AdminOnly");

        return app;
    }
}

