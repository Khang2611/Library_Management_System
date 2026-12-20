using System.Text.Json;
using Library.Modules.Core.Billing.Features.GetMyFines;
using Library.Modules.Core.Catalog.Features.SearchBook;
using Library.Modules.Core.Circulation.Features.GetCirculationEligibility;
using Library.Modules.Core.Circulation.Features.GetMyLoans;
using Library.Modules.Core.Circulation.Features.GetMyReservations;
using Library.Modules.Core.Policy.Contracts;
using MediatR;

namespace Library.Modules.AI.Services;

/// <summary>
/// Cung cấp các công cụ (Function Calling) để Gemini tra cứu dữ liệu thư viện thật qua MediatR.
/// AccountId luôn được lấy từ JWT Claims ở Backend, không nhận từ prompt người dùng.
/// </summary>
public sealed class LibraryAssistantTools
{
    private readonly ISender _sender;

    public LibraryAssistantTools(ISender sender) => _sender = sender;

    public static object[] GetToolDeclarations(bool isAuthenticated)
    {
        var tools = new List<object>
        {
            new
            {
                name = "search_books",
                description = "Tìm kiếm sách trong danh mục thư viện theo từ khóa (tên sách, tác giả, ISBN). Trả về tối đa 5 kết quả kèm số bản sao còn trống.",
                parameters = new
                {
                    type = "OBJECT",
                    properties = new
                    {
                        keyword = new
                        {
                            type = "STRING",
                            description = "Từ khóa tìm kiếm tên sách, tác giả hoặc ISBN."
                        }
                    },
                    required = new[] { "keyword" }
                }
            },
            new
            {
                name = "get_library_policy",
                description = "Lấy bộ tham số quy định hiện hành của thư viện (số sách mượn tối đa, số ngày mượn, số lần gia hạn, mức phạt quá hạn/ngày, trần phạt, thời gian giữ sách đặt mượn).",
                parameters = new
                {
                    type = "OBJECT",
                    properties = new { }
                }
            }
        };

        if (isAuthenticated)
        {
            tools.Add(new
            {
                name = "get_my_loans",
                description = "Lấy danh sách các phiếu mượn sách hiện tại và lịch sử mượn gần đây của bạn đọc đang đăng nhập.",
                parameters = new { type = "OBJECT", properties = new { } }
            });
            tools.Add(new
            {
                name = "get_my_reservations",
                description = "Lấy danh sách các yêu cầu đặt mượn sách đang chờ hoặc sẵn sàng nhận tại quầy của bạn đọc đang đăng nhập.",
                parameters = new { type = "OBJECT", properties = new { } }
            });
            tools.Add(new
            {
                name = "get_my_fines",
                description = "Lấy danh sách các phiếu phạt (quá hạn, mất/hỏng sách) và số tiền cần thanh toán của bạn đọc đang đăng nhập.",
                parameters = new { type = "OBJECT", properties = new { } }
            });
            tools.Add(new
            {
                name = "get_my_eligibility",
                description = "Kiểm tra xem bạn đọc đang đăng nhập có đủ điều kiện mượn/đặt mượn sách mới hay đang bị hạn chế do quá hạn/nợ phạt không.",
                parameters = new { type = "OBJECT", properties = new { } }
            });
        }

        return tools.ToArray();
    }

    public async Task<object> ExecuteAsync(string toolName, JsonElement args, int? accountId, CancellationToken ct)
    {
        switch (toolName)
        {
            case "search_books":
            {
                var keyword = args.TryGetProperty("keyword", out var kw) ? kw.GetString()?.Trim() : null;
                if (string.IsNullOrWhiteSpace(keyword))
                {
                    return new { error = "Thiếu từ khóa tìm kiếm." };
                }

                var res = await _sender.Send(new SearchBookRequest(
                    Keyword: keyword,
                    AuthorId: null,
                    CategoryId: null,
                    Language: null,
                    PublishedYear: null,
                    Page: 1,
                    PageSize: 5), ct);

                if (!res.Success || res.Data is null)
                {
                    return new { error = res.Error ?? "Không thể tìm kiếm sách." };
                }

                return new
                {
                    totalCount = res.Data.TotalCount,
                    items = res.Data.Items.Select(b => new
                    {
                        b.Id,
                        b.Title,
                        authors = b.Authors ?? [],
                        categories = b.Categories ?? [],
                        b.PublishedYear,
                        b.AvailableCopies,
                        b.TotalCopies,
                        url = $"/books/{b.Id}"
                    })
                };
            }

            case "get_library_policy":
            {
                var policy = await _sender.Send(new GetLibraryPolicyQuery(), ct);
                return new
                {
                    policy.VersionNumber,
                    effectiveFrom = policy.EffectiveFrom.ToString("dd/MM/yyyy"),
                    policy.MaxActiveLoans,
                    policy.StandardLoanDays,
                    policy.MaxRenewals,
                    policy.RenewalExtensionDays,
                    policy.MaxActiveReservations,
                    policy.ReservationHoldHours,
                    policy.ReservationHandoverHoldHours,
                    policy.FineDailyRate,
                    policy.FineCapMultiplier,
                    policy.FinePaymentDueDays,
                    policy.FineGraceDays,
                    policy.DueSoonRemindDays
                };
            }

            case "get_my_loans":
            {
                if (!accountId.HasValue)
                    return new { error = "Người dùng chưa đăng nhập." };

                var res = await _sender.Send(new GetMyLoansRequest(accountId.Value), ct);
                if (!res.Success || res.Data is null)
                    return new { error = res.Error ?? "Không thể tải danh sách phiếu mượn." };

                return new
                {
                    loans = res.Data.Take(10).Select(l => new
                    {
                        l.LoanSlipId,
                        borrowDate = l.BorrowDate.AddHours(7).ToString("dd/MM/yyyy"),
                        l.Status,
                        details = l.Details.Select(d => new
                        {
                            d.BookTitle,
                            d.Barcode,
                            dueDate = d.DueDate.ToString("dd/MM/yyyy"),
                            returnedDate = d.ReturnedDate?.ToString("dd/MM/yyyy"),
                            d.Status,
                            d.RenewalsCount
                        })
                    })
                };
            }

            case "get_my_reservations":
            {
                if (!accountId.HasValue)
                    return new { error = "Người dùng chưa đăng nhập." };

                var res = await _sender.Send(new GetMyReservationsRequest(accountId.Value), ct);
                if (!res.Success || res.Data is null)
                    return new { error = res.Error ?? "Không thể tải danh sách đặt mượn." };

                return new
                {
                    reservations = res.Data.Take(10).Select(r => new
                    {
                        r.Id,
                        r.BookTitle,
                        r.Barcode,
                        r.Status,
                        reservedAt = r.ReservedAt.AddHours(7).ToString("dd/MM/yyyy HH:mm"),
                        expiresAt = r.ExpiresAt?.AddHours(7).ToString("dd/MM/yyyy HH:mm")
                    })
                };
            }

            case "get_my_fines":
            {
                if (!accountId.HasValue)
                    return new { error = "Người dùng chưa đăng nhập." };

                var res = await _sender.Send(new GetMyFinesRequest(accountId.Value), ct);
                if (!res.Success || res.Data is null)
                    return new { error = res.Error ?? "Không thể tải danh sách phiếu phạt." };

                return new
                {
                    fines = res.Data.Take(10).Select(f => new
                    {
                        f.Id,
                        f.FineType,
                        f.Amount,
                        f.Status,
                        dueDate = f.DueDate?.ToString("dd/MM/yyyy"),
                        issuedAt = f.IssuedAt.AddHours(7).ToString("dd/MM/yyyy"),
                        f.Notes
                    })
                };
            }

            case "get_my_eligibility":
            {
                if (!accountId.HasValue)
                    return new { error = "Người dùng chưa đăng nhập." };

                var res = await _sender.Send(new GetCirculationEligibilityRequest(accountId.Value), ct);
                if (!res.Success || res.Data is null)
                    return new { error = res.Error ?? "Không thể kiểm tra điều kiện mượn sách." };

                return res.Data;
            }

            default:
                return new { error = $"Công cụ '{toolName}' không được hỗ trợ." };
        }
    }
}
