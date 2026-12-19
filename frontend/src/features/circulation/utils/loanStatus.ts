/**
 * Một dòng chi tiết phiếu mượn chỉ được coi là "đang mượn" (tính hạn, quá hạn, gia hạn)
 * khi ở trạng thái Borrowing (hoặc Overdue nếu còn dữ liệu cũ).
 * IncidentReported tạm dừng tính quá hạn/phạt trong lúc chờ thủ thư xác nhận.
 */
export const isLoanDetailActive = (status?: string | null): boolean =>
  status === 'Borrowing' || status === 'Overdue'

/**
 * Các dòng hiển thị trong tab "Đang Mượn" của bạn đọc bao gồm cả dòng đang chờ xác nhận sự cố.
 */
export const isLoanDetailInActiveTab = (status?: string | null): boolean =>
  status === 'Borrowing' || status === 'Overdue' || status === 'IncidentReported'


