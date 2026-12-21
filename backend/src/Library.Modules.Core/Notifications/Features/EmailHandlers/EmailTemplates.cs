using System.Net;

namespace Library.Modules.Core.Notifications.Features.EmailHandlers;

/// <summary>
/// Các mẫu HTML Email nhận diện thương hiệu Thư viện Libri (Màu xanh chủ đạo #003D28, chuẩn responsive).
/// </summary>
public static class EmailTemplates
{
    private static string WrapLayout(
        string title, 
        string badgeText, 
        string badgeBgColor, 
        string bodyContent, 
        string? buttonText = null, 
        string? buttonUrl = null,
        string? noteText = null)
    {
        var buttonHtml = !string.IsNullOrWhiteSpace(buttonText) && !string.IsNullOrWhiteSpace(buttonUrl)
            ? $"""
            <div style="text-align: center; margin: 32px 0 24px 0;">
                <a href="{buttonUrl}" style="display: inline-block; background-color: #003D28; color: #ffffff; text-decoration: none; padding: 13px 32px; font-size: 15px; font-weight: 600; border-radius: 6px; letter-spacing: 0.3px; box-shadow: 0 2px 4px rgba(0,61,40,0.15);">
                    {WebUtility.HtmlEncode(buttonText)}
                </a>
            </div>
            """
            : "";

        var noteHtml = !string.IsNullOrWhiteSpace(noteText)
            ? $"""
            <div style="background-color: #fdfbf7; border-left: 3px solid #c5a880; padding: 12px 16px; margin: 20px 0; border-radius: 0 4px 4px 0;">
                <p style="margin: 0; font-size: 13px; color: #6b7280; line-height: 1.5;">{noteText}</p>
            </div>
            """
            : "";

        return $"""
        <!DOCTYPE html>
        <html>
        <head>
            <meta charset="utf-8">
            <meta name="viewport" content="width=device-width, initial-scale=1.0">
            <title>{WebUtility.HtmlEncode(title)}</title>
        </head>
        <body style="margin: 0; padding: 24px 12px; background-color: #f4efe6; font-family: -apple-system, BlinkMacSystemFont, 'Segoe UI', Roboto, Helvetica, Arial, sans-serif; -webkit-font-smoothing: antialiased;">
            <table width="100%" border="0" cellspacing="0" cellpadding="0">
                <tr>
                    <td align="center">
                        <table width="100%" border="0" cellspacing="0" cellpadding="0" style="max-width: 600px; background-color: #ffffff; border: 1px solid #e2dad0; border-radius: 10px; overflow: hidden; box-shadow: 0 4px 12px rgba(0,0,0,0.05);">
                            <!-- Header -->
                            <tr>
                                <td style="background-color: #003D28; padding: 28px 32px; text-align: center;">
                                    <h1 style="margin: 0; color: #ffffff; font-family: Georgia, serif; font-size: 26px; letter-spacing: 2px; font-weight: normal;">LIBRI</h1>
                                    <p style="margin: 6px 0 0 0; color: #d1c7b7; font-size: 13px; letter-spacing: 0.5px;">Hệ Thống Quản Lý Thư Viện Hiện Đại</p>
                                </td>
                            </tr>

                            <!-- Badge & Main Content -->
                            <tr>
                                <td style="padding: 36px 32px 28px 32px;">
                                    <div style="margin-bottom: 20px;">
                                        <span style="display: inline-block; background-color: {badgeBgColor}; color: #ffffff; font-size: 12px; font-weight: bold; padding: 4px 12px; border-radius: 12px; letter-spacing: 0.5px; text-transform: uppercase;">
                                            {WebUtility.HtmlEncode(badgeText)}
                                        </span>
                                    </div>

                                    <h2 style="margin: 0 0 16px 0; color: #111827; font-size: 20px; font-weight: 600; line-height: 1.4;">
                                        {WebUtility.HtmlEncode(title)}
                                    </h2>

                                    {bodyContent}

                                    {noteHtml}

                                    {buttonHtml}
                                </td>
                            </tr>

                            <!-- Footer -->
                            <tr>
                                <td style="background-color: #faf8f5; border-top: 1px solid #f0eae1; padding: 24px 32px; text-align: center;">
                                    <p style="margin: 0 0 6px 0; color: #6b7280; font-size: 13px;">
                                        Thư viện Đại học / Libri Library System
                                    </p>
                                    <p style="margin: 0; color: #9ca3af; font-size: 12px; line-height: 1.5;">
                                        Email này được gửi tự động từ hệ thống thông báo. Vui lòng không phản hồi trực tiếp vào địa chỉ này.
                                    </p>
                                </td>
                            </tr>
                        </table>
                    </td>
                </tr>
            </table>
        </body>
        </html>
        """;
    }

    /// <summary>
    /// Kịch bản 1: Đặt mượn sách thành công
    /// </summary>
    public static string ReservationCreated(string readerName, string bookTitle, bool isReady, DateTime? expiresAt, string appUrl)
    {
        var title = isReady 
            ? "Sách đặt mượn đã sẵn sàng tại quầy" 
            : "Đăng ký đặt mượn sách thành công";

        var badgeText = isReady ? "Sẵn sàng nhận sách" : "Đã vào hàng chờ";
        var badgeColor = isReady ? "#003D28" : "#854d0e"; // Xanh đậm hoặc Vàng đất

        string body;
        string? note;

        if (isReady)
        {
            var expStr = expiresAt.HasValue ? expiresAt.Value.AddHours(7).ToString("dd/MM/yyyy HH:mm") : "trong 48 giờ tới";
            body = $"""
            <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
                Xin chào <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
            </p>
            <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
                Cuốn sách <strong>"{WebUtility.HtmlEncode(bookTitle)}"</strong> mà bạn vừa đặt mượn hiện đã có sẵn một bản sao tại quầy tiếp đón của thư viện.
            </p>
            <div style="background-color: #f9f6f0; border: 1px solid #e5dfd5; border-radius: 6px; padding: 16px; margin: 20px 0;">
                <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Tác phẩm:</strong> {WebUtility.HtmlEncode(bookTitle)}</p>
                <p style="margin: 0; font-size: 14px; color: #b45309;"><strong>Hạn chót đến nhận:</strong> {expStr} (Thời hạn 48 giờ)</p>
            </div>
            """;
            note = "Sau thời hạn 48 giờ kể từ lúc sách sẵn sàng, nếu bạn không đến nhận tại quầy, lượt giữ sách sẽ tự động bị hủy để chuyển cho bạn đọc kế tiếp.";
        }
        else
        {
            body = $"""
            <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
                Xin chào <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
            </p>
            <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
                Bạn đã đăng ký đặt mượn thành công cho tác phẩm <strong>"{WebUtility.HtmlEncode(bookTitle)}"</strong>.
            </p>
            <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
                Hiện tại tất cả các bản sao của cuốn sách này đang được mượn bởi các bạn đọc khác. Hệ thống đã đưa bạn vào hàng đợi ưu tiên.
            </p>
            """;
            note = "Ngay khi có độc giả hoàn trả bản sao về thư viện, hệ thống sẽ tự động gán sách và gửi email thông báo kèm thời hạn nhận sách cho bạn.";
        }

        return WrapLayout(title, badgeText, badgeColor, body, "Quản lý phiếu đặt mượn", $"{appUrl.TrimEnd('/')}/my-loans", note);
    }

    /// <summary>
    /// Kịch bản 2: Tài khoản bị khóa
    /// </summary>
    public static string AccountLocked(string readerName, string reason, DateTime lockedAt, string appUrl)
    {
        var title = "Thông báo tạm khóa tài khoản độc giả";
        var badgeText = "Tài khoản bị khóa";
        var badgeColor = "#991b1b"; // Đỏ đậm

        var timeStr = lockedAt.AddHours(7).ToString("dd/MM/yyyy HH:mm");
        var body = $"""
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Kính gửi <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
        </p>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Hệ thống quản lý thư viện xin thông báo: Tài khoản độc giả của bạn đã bị <strong>tạm khóa</strong> vào lúc <strong>{timeStr}</strong>.
        </p>
        <div style="background-color: #fef2f2; border: 1px solid #fecaca; border-radius: 6px; padding: 16px; margin: 20px 0;">
            <p style="margin: 0; font-size: 14px; color: #991b1b;">
                <strong>Lý do tạm khóa:</strong> {WebUtility.HtmlEncode(reason)}
            </p>
        </div>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Trong thời gian bị khóa, các quyền mượn sách mới, gia hạn sách và đặt mượn sách của bạn sẽ tạm thời bị ngưng kích hoạt.
        </p>
        """;

        var note = "Nếu bạn cần giải đáp thắc mắc hoặc xử lý các nghĩa vụ quá hạn / bồi hoàn để mở lại tài khoản, vui lòng liên hệ trực tiếp quầy thủ thư hoặc gửi email hỗ trợ.";

        return WrapLayout(title, badgeText, badgeColor, body, "Xem thông tin tài khoản", $"{appUrl.TrimEnd('/')}/profile", note);
    }

    /// <summary>
    /// Kịch bản 3: Sắp tới hạn trả sách 3 - 5 ngày
    /// </summary>
    public static string LoanDueSoon(string readerName, string bookTitle, DateOnly dueDate, int daysUntilDue, string appUrl)
    {
        var title = $"Nhắc nhở: Sách sắp đến hạn trả trong {daysUntilDue} ngày tới";
        var badgeText = $"Còn {daysUntilDue} ngày";
        var badgeColor = "#b45309"; // Cam đất

        var body = $"""
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Xin chào <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
        </p>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Thư viện xin gửi email nhắc nhở về cuốn sách bạn đang mượn sắp đến thời hạn hoàn trả theo quy định:
        </p>
        <div style="background-color: #fdf6ec; border: 1px solid #f9dfb5; border-radius: 6px; padding: 16px; margin: 20px 0;">
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Tên sách:</strong> {WebUtility.HtmlEncode(bookTitle)}</p>
            <p style="margin: 0; font-size: 14px; color: #b45309;"><strong>Ngày hạn trả:</strong> {dueDate:dd/MM/yyyy} (Còn {daysUntilDue} ngày)</p>
        </div>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Nếu bạn vẫn còn nhu cầu tiếp tục đọc, bạn có thể thực hiện <strong>Gia hạn sách trực tuyến</strong> ngay trên website nếu cuốn sách chưa có người khác đặt mượn.
        </p>
        """;

        var note = "Xin lưu ý hoàn trả sách đúng thời hạn để tránh phát sinh chi phí phạt quá hạn (5.000 VNĐ / ngày trễ) và đảm bảo quyền lợi mượn sách cho các bạn đọc khác.";

        return WrapLayout(title, badgeText, badgeColor, body, "Gia hạn sách ngay", $"{appUrl.TrimEnd('/')}/my-loans", note);
    }

    /// <summary>
    /// Kịch bản 4: Sách đã quá hạn trả
    /// </summary>
    public static string LoanOverdue(string readerName, string bookTitle, DateOnly dueDate, int daysOverdue, decimal fineAmount, string appUrl)
    {
        var title = "Cảnh báo: Sách mượn đã quá hạn trả";
        var badgeText = "Đã quá hạn";
        var badgeColor = "#991b1b"; // Đỏ cảnh báo

        var fineStr = fineAmount.ToString("N0") + " VNĐ";
        var body = $"""
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Xin chào <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
        </p>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Hệ thống ghi nhận cuốn sách bạn đang mượn hiện <strong>đã quá hạn trả</strong>:
        </p>
        <div style="background-color: #fef2f2; border: 1px solid #fecaca; border-radius: 6px; padding: 16px; margin: 20px 0;">
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Tên sách:</strong> {WebUtility.HtmlEncode(bookTitle)}</p>
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Ngày đến hạn:</strong> {dueDate:dd/MM/yyyy}</p>
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #991b1b;"><strong>Số ngày trễ hạn:</strong> {daysOverdue} ngày</p>
            <p style="margin: 0; font-size: 14px; color: #991b1b;"><strong>Mức phạt tạm tính (5.000đ/ngày):</strong> {fineStr}</p>
        </div>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Vui lòng mang sách đến quầy tiếp đón của thư viện để hoàn trả trong thời gian sớm nhất, tránh làm gia tăng chi phí phạt và ảnh hưởng đến quyền mượn sách của tài khoản.
        </p>
        """;

        var note = "Nếu bạn đã hoàn trả sách trong ngày hôm nay nhưng vẫn nhận được email này, xin vui lòng kiểm tra lại trạng thái trên website hoặc liên hệ thủ thư để được xác nhận.";

        return WrapLayout(title, badgeText, badgeColor, body, "Kiểm tra khoản phạt & sách", $"{appUrl.TrimEnd('/')}/my-loans", note);
    }

    /// <summary>
    /// Kịch bản 5: Bạn đọc gửi báo cáo mất/hỏng sách (gửi cho Thủ thư/Admin)
    /// </summary>
    public static string IncidentReportSubmitted(
        string staffName,
        string readerName,
        string bookTitle,
        string barcode,
        string incidentTypeLabel,
        DateOnly occurredOn,
        string appUrl)
    {
        var title = $"Báo cáo sự cố sách mới từ độc giả {readerName}";
        var badgeText = "Chờ xác nhận";
        var badgeColor = "#b45309";

        var body = $"""
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Xin chào <strong>{WebUtility.HtmlEncode(staffName)}</strong>,
        </p>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Độc giả <strong>{WebUtility.HtmlEncode(readerName)}</strong> vừa gửi một báo cáo sự cố sách cần được thủ thư kiểm tra và xác nhận:
        </p>
        <div style="background-color: #fdf6ec; border: 1px solid #f9dfb5; border-radius: 6px; padding: 16px; margin: 20px 0;">
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Tên sách:</strong> {WebUtility.HtmlEncode(bookTitle)} ({WebUtility.HtmlEncode(barcode)})</p>
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Loại sự cố:</strong> {WebUtility.HtmlEncode(incidentTypeLabel)}</p>
            <p style="margin: 0; font-size: 14px; color: #b45309;"><strong>Ngày xảy ra:</strong> {occurredOn:dd/MM/yyyy}</p>
        </div>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Trong thời gian chờ xử lý, dòng mượn sách này đã tạm dừng tính quá hạn và tiền phạt tự động. Vui lòng truy cập trang quản trị để xem ảnh minh chứng và duyệt/từ chối báo cáo.
        </p>
        """;

        var note = "Email này được gửi tự động tới đội ngũ thủ thư khi có báo cáo sự cố mới từ bạn đọc.";
        return WrapLayout(title, badgeText, badgeColor, body, "Xem báo cáo sự cố chờ duyệt", $"{appUrl.TrimEnd('/')}/admin/incident-reports", note);
    }

    /// <summary>
    /// Kịch bản 6: Kết quả duyệt / từ chối báo cáo sự cố (gửi cho Bạn đọc)
    /// </summary>
    public static string IncidentReportReviewed(
        string readerName,
        string bookTitle,
        string incidentTypeLabel,
        bool approved,
        string? rejectReason,
        decimal? compensationAmount,
        string appUrl)
    {
        var title = approved
            ? "Báo cáo sự cố sách đã được xác nhận"
            : "Báo cáo sự cố sách bị từ chối";
        var badgeText = approved ? "Đã xác nhận" : "Bị từ chối";
        var badgeColor = approved ? "#1F3A2E" : "#991b1b";

        var detailHtml = approved
            ? $"""
               <div style="background-color: #f0f9f4; border: 1px solid #b8e2cb; border-radius: 6px; padding: 16px; margin: 20px 0;">
                   <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Tên sách:</strong> {WebUtility.HtmlEncode(bookTitle)}</p>
                   <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Loại sự cố:</strong> {WebUtility.HtmlEncode(incidentTypeLabel)}</p>
                   <p style="margin: 0; font-size: 14px; color: #1F3A2E;"><strong>Mức bồi thường áp dụng:</strong> {(compensationAmount ?? 0):N0} VNĐ</p>
               </div>
               <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
                   Thủ thư đã xác nhận biên bản sự cố và lập phiếu phạt bồi thường tương ứng. Vui lòng kiểm tra mục <strong>Phiếu phạt của tôi</strong> để hoàn tất thanh toán tại quầy.
               </p>
               """
            : $"""
               <div style="background-color: #fef2f2; border: 1px solid #fecaca; border-radius: 6px; padding: 16px; margin: 20px 0;">
                   <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Tên sách:</strong> {WebUtility.HtmlEncode(bookTitle)}</p>
                   <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Loại sự cố:</strong> {WebUtility.HtmlEncode(incidentTypeLabel)}</p>
                   <p style="margin: 0; font-size: 14px; color: #991b1b;"><strong>Lý do từ chối:</strong> {WebUtility.HtmlEncode(rejectReason ?? "Không hợp lệ")}</p>
               </div>
               <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
                   Sách đã được khôi phục về trạng thái đang mượn theo hạn trả ban đầu. Vui lòng kiểm tra lại thông tin tại mục <strong>Sách mượn của tôi</strong> hoặc liên hệ quầy thủ thư nếu cần hỗ trợ.
               </p>
               """;

        var body = $"""
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Xin chào <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
        </p>
        {detailHtml}
        """;

        var ctaUrl = approved ? $"{appUrl.TrimEnd('/')}/my-fines" : $"{appUrl.TrimEnd('/')}/my-loans";
        var ctaLabel = approved ? "Xem phiếu phạt của tôi" : "Xem sách mượn của tôi";
        var note = "Nếu có thắc mắc về kết quả xử lý, vui lòng liên hệ trực tiếp quầy thủ thư.";

        return WrapLayout(title, badgeText, badgeColor, body, ctaLabel, ctaUrl, note);
    }

    /// <summary>
    /// Kịch bản 7: Nhắc nhở yêu cầu đặt mượn đã sẵn sàng sắp hết hạn giữ tại quầy
    /// </summary>
    public static string ReservationExpiringSoon(string readerName, string bookTitle, DateTime expiresAt, string appUrl)
    {
        var title = "Sách đặt mượn sắp hết hạn giữ tại quầy";
        var badgeText = "Sắp hết hạn";
        var badgeColor = "#b45309";
        var deadlineText = expiresAt.AddHours(7).ToString("HH:mm dd/MM/yyyy");

        var body = $"""
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Xin chào <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
        </p>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Cuốn sách <strong>"{WebUtility.HtmlEncode(bookTitle)}"</strong> mà bạn đặt mượn hiện vẫn đang được giữ tại quầy, nhưng sắp hết thời hạn nhận sách.
        </p>
        <div style="background-color: #fdf6ec; border: 1px solid #f9dfb5; border-radius: 6px; padding: 16px; margin: 20px 0;">
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Tên sách:</strong> {WebUtility.HtmlEncode(bookTitle)}</p>
            <p style="margin: 0; font-size: 14px; color: #b45309;"><strong>Hạn chót nhận sách:</strong> {deadlineText}</p>
        </div>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Vui lòng đến quầy thủ thư nhận sách trước thời điểm trên. Sau thời hạn này, yêu cầu đặt mượn sẽ tự động hết hiệu lực và bản sao sẽ được chuyển cho bạn đọc tiếp theo.
        </p>
        """;

        var note = "Nếu bạn không còn nhu cầu mượn sách, bạn có thể hủy yêu cầu đặt mượn trực tuyến để nhường lượt cho bạn đọc khác.";
        return WrapLayout(title, badgeText, badgeColor, body, "Xem phiếu đặt mượn của tôi", $"{appUrl.TrimEnd('/')}/my-loans", note);
    }

    /// <summary>
    /// Kịch bản 8: Thư viện công bố sự kiện ra mắt &amp; đặt trước sách mới
    /// </summary>
    public static string BookLaunchEventPublished(
        string readerName,
        string eventTitle,
        string bookSummary,
        DateOnly? expectedReleaseDate,
        string appUrl)
    {
        var title = $"Sự kiện đặt trước sách mới: {eventTitle}";
        var badgeText = "Sự kiện sách mới";
        var badgeColor = "#1F3A2E";
        var releaseHtml = expectedReleaseDate.HasValue
            ? $"<p style=\"margin: 0; font-size: 14px; color: #1F3A2E;\"><strong>Dự kiến có sách tại quầy:</strong> {expectedReleaseDate.Value:dd/MM/yyyy}</p>"
            : "";

        var body = $"""
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Xin chào <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
        </p>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Thư viện Domus Libri vừa công bố sự kiện ra mắt và mở đăng ký đặt trước cho các đầu sách mới:
        </p>
        <div style="background-color: #f9f6f0; border: 1px solid #e5dfd5; border-radius: 6px; padding: 16px; margin: 20px 0;">
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Sự kiện:</strong> {WebUtility.HtmlEncode(eventTitle)}</p>
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Đầu sách nổi bật:</strong> {WebUtility.HtmlEncode(bookSummary)}</p>
            {releaseHtml}
        </div>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Các suất đặt trước được ghi nhận theo thứ tự ưu tiên FIFO. Hãy truy cập mục <strong>Sự kiện sách mới</strong> để đăng ký sớm nhất!
        </p>
        """;

        var note = "Mỗi độc giả được đăng ký tối đa 1 bản sao cho mỗi đầu sách và tối đa 3 cuốn đặt trước đang chờ cùng lúc.";
        return WrapLayout(title, badgeText, badgeColor, body, "Xem sự kiện đặt trước", $"{appUrl.TrimEnd('/')}/events", note);
    }

    /// <summary>
    /// Kịch bản 9: Xác nhận đăng ký đặt trước sách mới thành công (FIFO)
    /// </summary>
    public static string PreOrderCreated(
        string readerName,
        string bookTitle,
        int queuePosition,
        DateOnly? expectedReleaseDate,
        string appUrl)
    {
        var title = "Đăng ký đặt trước sách mới thành công";
        var badgeText = $"Hàng chờ FIFO #{queuePosition}";
        var badgeColor = "#1F3A2E";
        var releaseHtml = expectedReleaseDate.HasValue
            ? $"<p style=\"margin: 0; font-size: 14px; color: #1F3A2E;\"><strong>Ngày dự kiến về kho:</strong> {expectedReleaseDate.Value:dd/MM/yyyy}</p>"
            : "";

        var body = $"""
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Xin chào <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
        </p>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Bạn đã đăng ký đặt trước thành công cho đầu sách mới dưới đây:
        </p>
        <div style="background-color: #f0f9f4; border: 1px solid #b8e2cb; border-radius: 6px; padding: 16px; margin: 20px 0;">
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Tên sách:</strong> {WebUtility.HtmlEncode(bookTitle)}</p>
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Thứ tự ưu tiên (FIFO):</strong> #{queuePosition}</p>
            {releaseHtml}
        </div>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Ngay khi sách về kho và được gán bản sao, hệ thống sẽ tự động chuyển sang phiếu giữ sách và gửi thông báo để bạn đến quầy nhận trong thời hạn quy định.
        </p>
        """;

        var note = "Bạn có thể theo dõi thứ tự hàng chờ hoặc hủy đăng ký bất kỳ lúc nào tại mục Mượn & đặt mượn.";
        return WrapLayout(title, badgeText, badgeColor, body, "Theo dõi đặt trước của tôi", $"{appUrl.TrimEnd('/')}/my-loans", note);
    }

    /// <summary>
    /// Kịch bản 10: Yêu cầu đặt mượn đã hết hạn do quá hạn chưa đến nhận sách tại quầy
    /// </summary>
    public static string ReservationExpired(string readerName, string bookTitle, string appUrl)
    {
        var title = "Yêu cầu đặt mượn đã hết hạn";
        var badgeText = "Đã hết hạn";
        var badgeColor = "#991b1b";

        var body = $"""
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Xin chào <strong>{WebUtility.HtmlEncode(readerName)}</strong>,
        </p>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Yêu cầu đặt mượn của bạn đối với cuốn sách <strong>"{WebUtility.HtmlEncode(bookTitle)}"</strong> đã hết hạn do quá thời gian giữ sách tại quầy mà bạn chưa đến nhận.
        </p>
        <div style="background-color: #fef2f2; border: 1px solid #fecaca; border-radius: 6px; padding: 16px; margin: 20px 0;">
            <p style="margin: 0 0 8px 0; font-size: 14px; color: #374151;"><strong>Tên sách:</strong> {WebUtility.HtmlEncode(bookTitle)}</p>
            <p style="margin: 0; font-size: 14px; color: #991b1b;"><strong>Trạng thái:</strong> Đã hết hạn giữ sách</p>
        </div>
        <p style="color: #374151; font-size: 15px; line-height: 1.6; margin: 0 0 16px 0;">
            Bản sao sách đã được thu hồi để phục vụ bạn đọc khác. Nếu vẫn còn nhu cầu mượn sách, bạn có thể thực hiện đặt mượn lại trên hệ thống.
        </p>
        """;

        var note = "Vui lòng kiểm tra trạng thái các yêu cầu đặt mượn khác của bạn trong mục Mượn & đặt mượn.";
        return WrapLayout(title, badgeText, badgeColor, body, "Đặt mượn lại sách", $"{appUrl.TrimEnd('/')}/my-loans", note);
    }
}

