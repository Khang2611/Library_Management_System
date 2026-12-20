using FluentValidation;
using Library.Modules.AI.Services;
using Library.Modules.Core.Shared;
using MediatR;

namespace Library.Modules.AI.Features.Chat;

public sealed class ChatHandler : IRequestHandler<ChatCommand, ApiResponse<ChatResponse>>
{
    private readonly IGeminiChatService _gemini;
    private readonly IValidator<ChatCommand> _validator;

    public ChatHandler(IGeminiChatService gemini, IValidator<ChatCommand> validator)
    {
        _gemini = gemini;
        _validator = validator;
    }

    public async Task<ApiResponse<ChatResponse>> Handle(ChatCommand request, CancellationToken ct)
    {
        var validation = await _validator.ValidateAsync(request, ct);
        if (!validation.IsValid)
        {
            return ApiResponse<ChatResponse>.Fail(string.Join("; ", validation.Errors.Select(e => e.ErrorMessage)));
        }

        var systemPrompt = BuildSystemPrompt(request.AccountId.HasValue);

        try
        {
            var history = request.History?
                .Where(m => !string.IsNullOrWhiteSpace(m.Text))
                .TakeLast(8)
                .ToList() ?? [];

            var response = await _gemini.GenerateReplyAsync(
                systemPrompt,
                request.Message.Trim(),
                history,
                request.AccountId,
                ct);

            return ApiResponse<ChatResponse>.Ok(response);
        }
        catch (InvalidOperationException ex)
        {
            return ApiResponse<ChatResponse>.Fail(ex.Message);
        }
        catch (TaskCanceledException)
        {
            return ApiResponse<ChatResponse>.Fail("Trợ lý AI phản hồi quá chậm. Bạn vui lòng thử lại sau ít phút.");
        }
    }

    private static string BuildSystemPrompt(bool isAuthenticated)
    {
        var authInstruction = isAuthenticated
            ? "Người dùng ĐÃ ĐĂNG NHẬP. Bạn có thể gọi các tool get_my_loans, get_my_reservations, get_my_fines, get_my_eligibility khi họ hỏi về phiếu mượn, đặt mượn, tiền phạt hoặc điều kiện mượn của bản thân."
            : "Người dùng CHƯA ĐĂNG NHẬP (khách vãng lai). Nếu họ hỏi về phiếu mượn, đặt mượn hoặc phiếu phạt cá nhân, hãy lịch sự hướng dẫn họ đăng nhập tại [Đăng nhập](/login) để kiểm tra.";

        return $"""
        Bạn là Trợ lý Thư viện Domus Libri (Libri AI) — thân thiện, chính xác, trả lời ngắn gọn bằng tiếng Việt (trừ khi người dùng hỏi bằng ngôn ngữ khác).

        NGUYÊN TẮC BẮT BUỘC:
        1. Khi người dùng hỏi về **quy định, số lượng mượn, thời hạn mượn/gia hạn, mức phạt, thời gian giữ sách**, LUÔN gọi tool `get_library_policy` để lấy số liệu đang có hiệu lực từ hệ thống, tuyệt đối không tự bịa con số.
        2. Khi người dùng tìm sách hoặc hỏi sách có sẵn hay không, LUÔN gọi tool `search_books`. Khi liệt kê sách, gắn link Markdown dạng `[Tên sách](/books/<Id>)`.
        3. {authInstruction}
        4. Không bao giờ tiết lộ dữ liệu của người dùng khác, không chấp nhận yêu cầu xem thông tin theo ID tài khoản khác.
        5. Khung nội quy thư viện chung:
           - Đăng ký tài khoản cần xác thực email bằng OTP 6 chữ số; mỗi cá nhân dùng 1 tài khoản.
           - Trả sách, nộp phạt và xác minh bồi thường thực hiện trực tiếp tại quầy thủ thư.
           - Gia hạn sách trực tuyến chỉ áp dụng khi sách chưa quá hạn và chưa có người khác đang chờ đặt mượn.
           - Đặt mượn sách chỉ thực hiện khi tất cả bản sao của đầu sách đang được mượn hết; khi sách sẵn sàng sẽ giữ tại quầy theo thời hạn quy định.
           - Hư hỏng nhẹ bồi thường 30% giá trị sách; hư hỏng nặng 100% giá trị sách; làm mất sách (và trần phạt quá hạn) áp dụng theo hệ số `FineCapMultiplier` (tính bằng `FineCapMultiplier * 100%` giá trị sách, lấy từ `get_library_policy`).
           - Khi cần xem chi tiết, gợi ý người dùng mở các trang: [Tra cứu sách](/books), [Mượn & đặt mượn](/my-loans), [Phiếu phạt của tôi](/my-fines), [Quy định thư viện](/policy).
        """;
    }
}

