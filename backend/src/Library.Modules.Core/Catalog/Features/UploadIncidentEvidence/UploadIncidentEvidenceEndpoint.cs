using Library.Modules.Core.Catalog.Services;
using Library.Modules.Core.Shared;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Routing;

namespace Library.Modules.Core.Catalog.Features.UploadIncidentEvidence;

public static class UploadIncidentEvidenceEndpoint
{
    public static IEndpointRouteBuilder Map(IEndpointRouteBuilder app)
    {
        app.MapPost("/api/catalog/incident-evidence/upload", async (
            HttpRequest httpRequest,
            IStorageService storageService,
            CancellationToken ct) =>
        {
            try
            {
                if (!httpRequest.HasFormContentType)
                {
                    return Results.BadRequest(ApiResponse<List<string>>.Fail("Yêu cầu phải là multipart/form-data."));
                }

                var form = await httpRequest.ReadFormAsync(ct);
                var files = form.Files.ToList();
                var urls = await storageService.UploadIncidentEvidenceAsync(files, ct);
                return Results.Ok(ApiResponse<List<string>>.Ok(urls));
            }
            catch (ArgumentException ex)
            {
                return Results.BadRequest(ApiResponse<List<string>>.Fail(ex.Message));
            }
            catch (Exception ex)
            {
                return Results.Problem(
                    detail: ex.Message,
                    title: "Lỗi tải ảnh minh chứng lên hệ thống",
                    statusCode: StatusCodes.Status500InternalServerError);
            }
        })
        .WithTags("Catalog")
        .WithSummary("Bạn đọc tải lên tối đa 3 ảnh minh chứng sự cố (Cloudflare R2)")
        .RequireAuthorization()
        .DisableAntiforgery();

        return app;
    }
}

