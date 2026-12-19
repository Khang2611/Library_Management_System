export interface LibraryPolicyDto {
  versionId: number
  versionNumber: number
  effectiveFrom: string
  maxActiveLoans: number
  maxRenewals: number
  renewalExtensionDays: number
  standardLoanDays: number
  maxActiveReservations: number
  reservationHoldHours: number
  reservationHandoverHoldHours: number
  fineDailyRate: number
  fineCapMultiplier: number
  finePaymentDueDays: number
  fineGraceDays: number
  dueSoonRemindDays: number
}

export interface PolicyChangeDto {
  key: string
  displayName: string
  oldValue: string
  newValue: string
  unit: string
}

export interface UpcomingPolicyDto {
  versionId: number
  versionNumber: number
  effectiveFrom: string
  changes: PolicyChangeDto[]
}

export interface PublicPolicyResponseDto {
  current: LibraryPolicyDto
  upcoming: UpcomingPolicyDto | null
}

export type PolicyVersionStatus = 'Draft' | 'Scheduled' | 'Cancelled'

export type PolicyDisplayStatus =
  | 'Chưa phát hành'
  | 'Đã lên lịch'
  | 'Đang áp dụng'
  | 'Đã thay thế'
  | 'Đã hủy'

export interface PolicyVersionSummaryDto {
  id: number
  versionNumber: number
  effectiveFrom: string
  status: PolicyVersionStatus | string
  displayStatus: PolicyDisplayStatus | string
  maxActiveLoans: number
  maxRenewals: number
  renewalExtensionDays: number
  standardLoanDays: number
  maxActiveReservations: number
  reservationHoldHours: number
  reservationHandoverHoldHours: number
  fineDailyRate: number
  fineCapMultiplier: number
  finePaymentDueDays: number
  fineGraceDays: number
  dueSoonRemindDays: number
  reason: string
  createdBy: number
  createdAt: string
  updatedBy?: number | null
  updatedAt?: string | null
  cancelReason?: string | null
  publishedAt?: string | null
  appliedAt?: string | null
  appliedNotifiedAt?: string | null
  rowVersion: number
  changes: PolicyChangeDto[]
}

export interface PolicyParameterValues {
  maxActiveLoans: number
  maxRenewals: number
  renewalExtensionDays: number
  standardLoanDays: number
  maxActiveReservations: number
  reservationHoldHours: number
  reservationHandoverHoldHours: number
  fineDailyRate: number
  fineCapMultiplier: number
  finePaymentDueDays: number
  fineGraceDays: number
  dueSoonRemindDays: number
}

export interface CreatePolicyDraftBody extends PolicyParameterValues {
  effectiveFrom: string
  reason: string
}

export interface UpdatePolicyVersionBody extends PolicyParameterValues {
  effectiveFrom: string
  reason: string
  rowVersion?: number | null
}

export interface CancelPolicyVersionBody {
  cancelReason: string
}

export type PolicyParameterKey = keyof PolicyParameterValues

export type PolicyParameterGroup = 'circulation' | 'reservation' | 'fine' | 'reminder'

export interface PolicyParameterMeta {
  key: PolicyParameterKey
  label: string
  unit: string
  defaultValue: number
  min: number
  max: number
  minExclusive?: boolean
  step: number
  group: PolicyParameterGroup
  applyNote: string
  description: string
}

export const MIN_NOTICE_DAYS = 3

export const DEFAULT_LIBRARY_POLICY: LibraryPolicyDto = {
  versionId: 0,
  versionNumber: 1,
  effectiveFrom: '2026-11-11',
  maxActiveLoans: 5,
  maxRenewals: 3,
  renewalExtensionDays: 7,
  standardLoanDays: 14,
  maxActiveReservations: 3,
  reservationHoldHours: 48,
  reservationHandoverHoldHours: 72,
  fineDailyRate: 5000,
  fineCapMultiplier: 1.5,
  finePaymentDueDays: 7,
  fineGraceDays: 2,
  dueSoonRemindDays: 5,
}

export const POLICY_PARAMETER_GROUPS: Record<
  PolicyParameterGroup,
  { title: string; subtitle: string }
> = {
  circulation: {
    title: 'Mượn & Gia hạn',
    subtitle: 'Giới hạn số lượng sách, thời hạn mượn chuẩn và số lần gia hạn.',
  },
  reservation: {
    title: 'Đặt mượn & Giữ sách',
    subtitle: 'Giới hạn đặt mượn và thời gian giữ bản sao theo từng tình huống.',
  },
  fine: {
    title: 'Tính phạt & Ân hạn',
    subtitle: 'Đơn giá phạt theo ngày, trần phạt, hạn thanh toán và ân hạn khóa mượn.',
  },
  reminder: {
    title: 'Nhắc nhở hạn trả',
    subtitle: 'Số ngày nhắc trước khi đến hạn trả sách.',
  },
}

export const POLICY_PARAMETERS: PolicyParameterMeta[] = [
  {
    key: 'maxActiveLoans',
    label: 'Số sách mượn tối đa',
    unit: 'cuốn',
    defaultValue: 5,
    min: 1,
    max: 20,
    step: 1,
    group: 'circulation',
    applyNote: 'Áp dụng tại thời điểm mượn mới; không thu hồi sách đang mượn.',
    description: 'Tổng số bản sao tối đa một bạn đọc có thể giữ cùng lúc.',
  },
  {
    key: 'standardLoanDays',
    label: 'Thời hạn mượn chuẩn',
    unit: 'ngày',
    defaultValue: 14,
    min: 1,
    max: 90,
    step: 1,
    group: 'circulation',
    applyNote: 'Áp dụng cho phiếu mượn mới và khi giao sách đặt mượn.',
    description: 'Số ngày mượn mặc định cho một lượt mượn mới.',
  },
  {
    key: 'maxRenewals',
    label: 'Số lần gia hạn tối đa',
    unit: 'lần',
    defaultValue: 3,
    min: 0,
    max: 10,
    step: 1,
    group: 'circulation',
    applyNote: 'Kiểm tra theo giá trị hiện hành tại thời điểm yêu cầu gia hạn.',
    description: 'Số lần tối đa được phép gia hạn cho mỗi bản sao đang mượn.',
  },
  {
    key: 'renewalExtensionDays',
    label: 'Số ngày mỗi lần gia hạn',
    unit: 'ngày',
    defaultValue: 7,
    min: 1,
    max: 60,
    step: 1,
    group: 'circulation',
    applyNote: 'Hiển thị gợi ý trên giao diện khi độc giả và thủ thư gia hạn.',
    description: 'Số ngày cộng thêm đề xuất cho mỗi lần gia hạn.',
  },
  {
    key: 'maxActiveReservations',
    label: 'Số đặt mượn hoạt động tối đa',
    unit: 'yêu cầu',
    defaultValue: 3,
    min: 1,
    max: 20,
    step: 1,
    group: 'reservation',
    applyNote: 'Áp dụng tại thời điểm tạo yêu cầu đặt mượn mới.',
    description: 'Số lượng yêu cầu đặt mượn đang chờ/sẵn sàng tối đa của một bạn đọc.',
  },
  {
    key: 'reservationHoldHours',
    label: 'Giữ sách khi đặt mượn có sẵn',
    unit: 'giờ',
    defaultValue: 48,
    min: 1,
    max: 168,
    step: 1,
    group: 'reservation',
    applyNote: 'Áp dụng cho yêu cầu mới; các đặt mượn đã có hạn giữ nguyên.',
    description: 'Thời gian giữ bản sao khi đặt mượn sách đang có sẵn hoặc từ sự kiện đặt trước.',
  },
  {
    key: 'reservationHandoverHoldHours',
    label: 'Giữ sách khi chuyển cho người chờ kế tiếp',
    unit: 'giờ',
    defaultValue: 72,
    min: 1,
    max: 336,
    step: 1,
    group: 'reservation',
    applyNote: 'Áp dụng khi sách vừa được trả lại hoặc người trước hủy đặt mượn.',
    description: 'Thời gian giữ bản sao khi chuyển lượt nhận sách cho người xếp hàng tiếp theo.',
  },
  {
    key: 'fineDailyRate',
    label: 'Đơn giá phạt mỗi ngày',
    unit: 'đ',
    defaultValue: 5000,
    min: 1,
    max: 1000000,
    minExclusive: true,
    step: 1000,
    group: 'fine',
    applyNote: 'Tính theo từng đoạn ngày: mỗi ngày quá hạn nhân với đơn giá có hiệu lực ngày đó.',
    description: 'Mức tiền phạt trên mỗi ngày quá hạn cho một bản sao.',
  },
  {
    key: 'fineCapMultiplier',
    label: 'Hệ số trần phạt',
    unit: 'lần',
    defaultValue: 1.5,
    min: 1.0,
    max: 5.0,
    step: 0.1,
    group: 'fine',
    applyNote: 'Lấy theo phiên bản hiệu lực tại ngày tính/lập phiếu (áp dụng khi sách có giá trị > 0).',
    description: 'Giới hạn tiền phạt tối đa bằng hệ số nhân với giá trị sách.',
  },
  {
    key: 'finePaymentDueDays',
    label: 'Hạn thanh toán phiếu phạt',
    unit: 'ngày',
    defaultValue: 7,
    min: 1,
    max: 60,
    step: 1,
    group: 'fine',
    applyNote: 'Áp dụng khi lập phiếu phạt mới và lưu cố định vào phiếu.',
    description: 'Số ngày cho phép kể từ lúc lập phiếu đến hạn thanh toán.',
  },
  {
    key: 'fineGraceDays',
    label: 'Ân hạn trước khi khóa mượn',
    unit: 'ngày',
    defaultValue: 2,
    min: 0,
    max: 30,
    step: 1,
    group: 'fine',
    applyNote: 'Áp dụng ngay tại thời điểm kiểm tra điều kiện mượn/gia hạn/đặt mượn.',
    description: 'Số ngày trễ hạn thanh toán phiếu phạt tối đa trước khi bị tạm khóa quyền mượn.',
  },
  {
    key: 'dueSoonRemindDays',
    label: 'Nhắc trước hạn trả tối đa',
    unit: 'ngày',
    defaultValue: 5,
    min: 1,
    max: 14,
    step: 1,
    group: 'reminder',
    applyNote: 'Áp dụng ở đầu mỗi lượt quét nhắc hạn trả (cửa sổ từ 1 đến N ngày).',
    description: 'Gửi thông báo nhắc hạn khi sách sắp đến hạn trả trong khoảng 1 đến N ngày.',
  },
]

export function validatePolicyValues(values: PolicyParameterValues): string[] {
  const errors: string[] = []

  for (const param of POLICY_PARAMETERS) {
    const val = values[param.key]
    if (typeof val !== 'number' || Number.isNaN(val)) {
      errors.push(`${param.label} phải là số hợp lệ.`)
      continue
    }
    if (param.minExclusive ? val <= 0 : val < param.min) {
      errors.push(`${param.label} phải ${param.minExclusive ? 'lớn hơn 0' : `từ ${param.min}`} đến ${param.max}.`)
    } else if (val > param.max) {
      errors.push(`${param.label} không được vượt quá ${param.max}.`)
    }
  }

  if (values.reservationHandoverHoldHours < values.reservationHoldHours) {
    errors.push(
      'Giữ sách khi chuyển cho người chờ kế tiếp phải lớn hơn hoặc bằng Giữ sách khi đặt mượn có sẵn.'
    )
  }

  if (values.reservationHoldHours * 60 <= 15) {
    errors.push('Giữ sách khi đặt mượn có sẵn phải lớn hơn chu kỳ 15 phút của tiến trình kiểm tra hết hạn.')
  }

  if (values.maxRenewals * values.renewalExtensionDays > 180) {
    errors.push('Tổng thời gian gia hạn tối đa (Số lần gia hạn × Số ngày gia hạn) không được vượt quá 180 ngày.')
  }

  if (values.dueSoonRemindDays >= values.standardLoanDays) {
    errors.push('Nhắc trước hạn trả tối đa phải nhỏ hơn Thời hạn mượn chuẩn.')
  }

  return errors
}

export function extractPolicyValues(policy: PolicyParameterValues): PolicyParameterValues {
  return {
    maxActiveLoans: policy.maxActiveLoans,
    maxRenewals: policy.maxRenewals,
    renewalExtensionDays: policy.renewalExtensionDays,
    standardLoanDays: policy.standardLoanDays,
    maxActiveReservations: policy.maxActiveReservations,
    reservationHoldHours: policy.reservationHoldHours,
    reservationHandoverHoldHours: policy.reservationHandoverHoldHours,
    fineDailyRate: policy.fineDailyRate,
    fineCapMultiplier: policy.fineCapMultiplier,
    finePaymentDueDays: policy.finePaymentDueDays,
    fineGraceDays: policy.fineGraceDays,
    dueSoonRemindDays: policy.dueSoonRemindDays,
  }
}

