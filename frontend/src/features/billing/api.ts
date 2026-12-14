/* eslint-disable @typescript-eslint/no-explicit-any */
import { apiClient } from '@/shared/api/client'
import type { ApiResponse, PagedResult } from '@/shared/api/types'
import type {
  FineDto,
  FineItemDetailDto,
  FineStatus,
  FineSummaryStats,
  PaymentMethod,
  CreateFineRequest,
  CreateConsolidatedFineRequest,
  PayFineRequest,
  ReaderOverdueCandidatesResult,
} from './types'

// Khớp đúng giá trị enum FineStatus trên Backend: Unpaid = 0, Paid = 2, Cancelled = 3
const FINE_STATUS_MAP: Record<FineStatus, number> = {
  Unpaid: 0,
  PartiallyPaid: 1,
  Paid: 2,
  Cancelled: 3,
}

const PAYMENT_METHOD_MAP: Record<PaymentMethod, number> = {
  Cash: 0,
  BankTransfer: 1,
  Other: 2,
}

const formatFineTypeLabel = (fineType?: string, detailCount = 0): string => {
  if (fineType === 'Overdue') {
    return detailCount > 1
      ? `Phiếu phạt quá hạn tổng hợp (${detailCount} cuốn)`
      : 'Phí trả sách trễ hạn'
  }
  if (fineType === 'Compensation') return 'Phí bồi thường tài liệu'
  if (fineType === 'Other') return 'Khoản phí phạt khác'
  return fineType || 'Khoản phí phạt thư viện'
}

const mapFineDetail = (d: any): FineItemDetailDto => ({
  id: Number(d.id),
  loanSlipDetailId: Number(d.loanSlipDetailId),
  loanSlipId: d.loanSlipId !== undefined && d.loanSlipId !== null ? Number(d.loanSlipId) : null,
  bookCopyId: d.bookCopyId !== undefined && d.bookCopyId !== null ? Number(d.bookCopyId) : null,
  bookTitle: d.bookTitle ?? null,
  barcode: d.barcode ?? null,
  loanDate: d.loanDate ? String(d.loanDate) : null,
  dueDate: String(d.dueDate),
  calculatedForDate: String(d.calculatedForDate),
  overdueDays: Number(d.overdueDays ?? 0),
  bookValue: d.bookValue !== undefined && d.bookValue !== null ? Number(d.bookValue) : null,
  dailyRate: Number(d.dailyRate ?? 5000),
  capMultiplier: Number(d.capMultiplier ?? 1.5),
  calculatedAmount: Number(d.calculatedAmount ?? 0),
  segments: Array.isArray(d.segments)
    ? d.segments.map((s: any) => ({
        fromDate: String(s.fromDate),
        toDate: String(s.toDate),
        days: Number(s.days ?? 0),
        dailyRate: Number(s.dailyRate ?? 0),
        policyVersionNumber: Number(s.policyVersionNumber ?? 1),
        amount: Number(s.amount ?? 0),
      }))
    : null,
  capReduction: Number(d.capReduction ?? 0),
  floorAdjustment: Number(d.floorAdjustment ?? 0),
})

const mapFineSummary = (f: any, isStaffView: boolean): FineDto => {
  const amount = Number(f.amount ?? 0)
  const status = String(f.status || 'Unpaid')
  const details: FineItemDetailDto[] = Array.isArray(f.details) ? f.details.map(mapFineDetail) : []
  const detailCount = Number(f.detailCount ?? details.length)

  const apiReaderName =
    typeof f.readerName === 'string' && f.readerName.trim() ? f.readerName.trim() : ''
  const fallbackReaderName =
    isStaffView && f.accountId !== undefined ? `Account #${f.accountId}` : 'Bạn đọc'

  const due = f.paymentDueDate ?? f.dueDate

  return {
    id: String(f.id),
    fineId: f.id,
    fineNumber: `FP-${f.id}`,
    readerId: isStaffView && f.accountId !== undefined ? String(f.accountId) : '',
    accountId: f.accountId,
    readerName: apiReaderName || fallbackReaderName,
    readerEmail: '',
    fineType: f.fineType,
    loanSlipDetailId:
      f.loanSlipDetailId !== undefined && f.loanSlipDetailId !== null
        ? String(f.loanSlipDetailId)
        : undefined,
    incidentId:
      f.incidentId !== undefined && f.incidentId !== null ? String(f.incidentId) : undefined,
    bookTitle: details.length === 1 ? details[0].bookTitle || undefined : undefined,
    amount,
    status,
    reason: f.fineType || 'Overdue',
    description: formatFineTypeLabel(f.fineType, detailCount),
    notes: f.notes ? String(f.notes) : undefined,
    createdAt: f.issuedAt,
    issuedAt: f.issuedAt,
    dueDate: due ? String(due) : undefined,
    paymentDueDate: due ? String(due) : undefined,
    detailCount,
    details,
  }
}

export const billingApi = {
  // Tiền phạt của bạn đọc hiện tại
  getMyFines: async (): Promise<FineDto[]> => {
    const res = await apiClient.get<ApiResponse<any[]>>('/api/billing/my-fines')
    const list = res.data.data || []
    return list.map((f: any) => mapFineSummary(f, false))
  },

  // Tra cứu sách đang mượn & ứng viên lập phạt quá hạn của một bạn đọc (StaffOnly)
  getReaderOverdueCandidates: async (
    readerId: number | string
  ): Promise<ReaderOverdueCandidatesResult> => {
    const res = await apiClient.get<ApiResponse<ReaderOverdueCandidatesResult>>(
      `/api/billing/readers/${readerId}/overdue-candidates`
    )
    if (!res.data.success || !res.data.data) {
      throw new Error(res.data.error || 'Không thể tải danh sách sách mượn của bạn đọc')
    }
    return res.data.data
  },

  // Lập 1 phiếu phạt tổng hợp cho nhiều cuốn sách quá hạn (StaffOnly)
  createConsolidatedFine: async (payload: CreateConsolidatedFineRequest): Promise<number> => {
    const body = {
      accountId: Number(payload.accountId),
      loanSlipDetailIds: payload.loanSlipDetailIds.map(Number),
      paymentDueDate: payload.paymentDueDate || null,
      notes: payload.notes?.trim() || null,
    }
    const res = await apiClient.post<ApiResponse<number>>('/api/billing/fines/consolidated', body)
    if (!res.data.success || !res.data.data) {
      throw new Error(res.data.error || 'Không thể lập phiếu phạt tổng hợp')
    }
    return res.data.data
  },

  // Thanh toán trực tiếp toàn bộ tiền phạt một lần (StaffOnly - Direct Full Payment)
  payFine: async (id: string, data: PayFineRequest): Promise<void> => {
    const methodEnum = PAYMENT_METHOD_MAP[data.paymentMethod]
    if (methodEnum === undefined) {
      throw new Error('Phương thức thanh toán không được hệ thống hỗ trợ')
    }

    const payload: Record<string, unknown> = {
      paymentMethod: methodEnum,
    }
    if (data.notes && data.notes.trim()) {
      payload.notes = data.notes.trim()
    }

    await apiClient.post<ApiResponse>(`/api/billing/fines/${id}/payments`, payload)
  },

  // Lấy danh sách tất cả phiếu phạt phân trang, tìm kiếm & lọc trạng thái (StaffOnly)
  getAllFines: async (params?: {
    status?: FineStatus | string | number
    keyword?: string
    page?: number
    pageSize?: number
  }): Promise<PagedResult<FineDto> & { summary: FineSummaryStats | null }> => {
    const rawPage = params?.page
    const rawPageSize = params?.pageSize
    const page = rawPage !== undefined && rawPage >= 1 ? rawPage : 1
    const pageSize = rawPageSize !== undefined && rawPageSize >= 1 ? Math.min(rawPageSize, 100) : 10

    const queryParams: Record<string, unknown> = { page, pageSize }
    if (params?.keyword && params.keyword.trim()) {
      queryParams.keyword = params.keyword.trim()
    }
    if (params?.status !== undefined && params.status !== null && params.status !== '' && params.status !== 'ALL') {
      const statusInt =
        typeof params.status === 'number'
          ? params.status
          : (FINE_STATUS_MAP[params.status as FineStatus] ??
            (isNaN(Number(params.status)) ? undefined : Number(params.status)))
      if (statusInt !== undefined && [0, 1, 2, 3].includes(statusInt)) {
        queryParams.status = statusInt
      }
    }

    const res = await apiClient.get<
      ApiResponse<{ items: any[]; totalCount: number; summary?: FineSummaryStats | null }>
    >('/api/billing/fines', {
      params: queryParams,
    })
    const data = res.data.data
    const list = data?.items || []
    const totalCount = data?.totalCount ?? 0
    const rawSummary = data?.summary
    const summary: FineSummaryStats | null =
      rawSummary !== undefined && rawSummary !== null
        ? {
            totalFineAmount: Number(rawSummary.totalFineAmount ?? 0),
            totalPaidAmount: Number(rawSummary.totalPaidAmount ?? 0),
            totalRemainingAmount: Number(rawSummary.totalRemainingAmount ?? 0),
          }
        : null

    return {
      items: list.map((f: any) => mapFineSummary(f, true)),
      totalCount,
      page,
      pageSize,
      totalPages: Math.ceil(totalCount / pageSize) || 1,
      summary,
    }
  },

  // Lập phiếu phạt đơn lẻ thủ công (Compensation / Other)
  createFine: async (data: CreateFineRequest): Promise<FineDto> => {
    const typeMap: Record<string, number> = {
      Overdue: 0,
      DamagedBook: 1,
      Damage: 1,
      Compensation: 1,
      LostBook: 1,
      Lost: 1,
      AdministrativeFee: 2,
      Other: 2,
    }

    let fineTypeEnum = 2
    if (typeof data.fineType === 'number') {
      fineTypeEnum = data.fineType
    } else if (data.fineType && typeMap[data.fineType] !== undefined) {
      fineTypeEnum = typeMap[data.fineType]
    } else if (data.reason && typeMap[data.reason] !== undefined) {
      fineTypeEnum = typeMap[data.reason]
    }

    const dueDateVal = data.paymentDueDate || data.dueDate
    const payload = {
      accountId: Number(data.accountId),
      loanSlipDetailId: data.loanSlipDetailId ? Number(data.loanSlipDetailId) : null,
      incidentId: data.incidentId ? Number(data.incidentId) : null,
      fineType: fineTypeEnum,
      amount: Number(data.amount),
      paymentDueDate: dueDateVal ? (dueDateVal.includes('T') ? dueDateVal.split('T')[0] : dueDateVal) : null,
      notes: data.description?.trim() || null,
    }

    const res = await apiClient.post<ApiResponse<number>>('/api/billing/fines', payload)
    const newFineId = String(res.data.data)

    const fineTypeName =
      fineTypeEnum === 0 ? 'Overdue' : fineTypeEnum === 1 ? 'Compensation' : 'Other'

    return {
      id: newFineId,
      fineId: res.data.data,
      fineNumber: `FP-${newFineId}`,
      readerId: String(data.accountId),
      accountId: Number(data.accountId),
      readerName: `Account #${data.accountId}`,
      amount: data.amount,
      status: 'Unpaid',
      reason: fineTypeName,
      description: formatFineTypeLabel(fineTypeName),
      createdAt: new Date().toISOString(),
    }
  },
}
