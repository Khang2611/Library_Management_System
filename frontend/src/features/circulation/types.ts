export type LoanStatus = 'Pending' | 'Active' | 'Borrowing' | 'Returned' | 'Overdue' | 'Cancelled' | 'PartiallyReturned'
export type ReservationStatus =
  | 'Waiting'
  | 'Ready'
  | 'Completed'
  | 'Cancelled'
  | 'Expired'
export type RenewalStatus = 'Pending' | 'Approved' | 'Rejected'
export type IncidentType = 'Lost' | 'Damaged'
export type IncidentSeverity = 'Minor' | 'Major' | 'TotalLoss'

export interface LoanDetailDto {
  id: string
  detailId?: number
  loanSlipId: string
  bookCopyId: string
  bookCopyIdInt?: number
  barcode: string
  bookTitle: string
  bookValue?: number
  dueDate: string
  returnDate?: string
  returnedDate?: string
  actualReturnDate?: string
  status: 'Borrowing' | 'Returned' | 'Overdue' | 'Damaged' | 'Lost' | 'IncidentReported' | string
  renewalCount: number
  renewalsCount?: number
  fineAmount?: number
  notes?: string
}

export interface LoanSlipDto {
  id: string
  loanSlipId?: number
  slipNumber: string
  readerId: string
  accountId?: number
  readerName: string
  readerEmail?: string
  librarianId?: string
  borrowDate: string
  borrowedAt?: string
  dueDate: string
  actualReturnDate?: string
  status: LoanStatus | string
  details: LoanDetailDto[]
  notes?: string
  detailCount?: number
}

export interface ReservationDto {
  id: string
  reservationId?: number
  bookId: string
  bookIdInt?: number
  bookTitle: string
  readerId: string
  accountId?: number
  readerName: string
  reservedAt: string
  expiresAt?: string
  status: ReservationStatus | string
  bookCopyId?: number | null
  barcode?: string | null
  copyLocationLabel?: string | null
}

export interface RenewalRequestDto {
  id: string
  renewalId?: number
  loanSlipDetailId: string
  loanSlipId?: string
  accountId?: number
  bookTitle: string
  barcode: string
  readerName: string
  currentDueDate: string
  oldDueDate?: string
  requestedNewDueDate: string
  newDueDate?: string
  reason?: string
  status: RenewalStatus | string
  renewalNumber?: number
  reviewedAt?: string
  reviewNotes?: string
  librarianId?: number | string
}

export interface CreateReservationRequest {
  bookId: string
  bookIdInt?: number
  accountId?: number
}

export interface RequestRenewalRequest {
  newDueDate: string
  reason?: string
}

export interface CreateStaffLoanRequest {
  accountId: string
  accountIdInt?: number
  dueDate: string
  bookCopyIds: string[]
  bookCopyIdInts?: number[]
  librarianId?: number
  notes?: string
}

export interface ReturnBookCopyItem {
  loanSlipDetailId: string | number
  notes?: string
}

export interface ReturnLoanRequest {
  loanSlipId?: number | string
  librarianId?: number | string
  returnedCopies: ReturnBookCopyItem[]
  notes?: string
}

export interface ApproveRenewalRequest {
  renewalId?: number | string
  librarianId?: number | string
  status: 'Approved' | 'Rejected'
  reason?: string
}

export interface ReportIncidentRequest {
  loanSlipDetailId: string | number
  librarianId?: string | number
  incidentType: IncidentType
  severity: IncidentSeverity
  description: string
  compensationAmount: number
}

// ── Kết quả kiểm tra tình trạng lưu thông sách của bạn đọc ──────────────────
export interface CirculationEligibilityResult {
  isEligible: boolean
  restrictionReason?: string | null
  hasOverdueLoans: boolean
  overdueLoansCount: number
  hasOverdueFines: boolean
  overdueFinesCount: number
  totalOverdueFineAmount: number
}

export type BookLaunchEventStatus = 'Draft' | 'Published' | 'Closed' | 'Cancelled'
export type PreOrderStatus = 'Waiting' | 'Converted' | 'Cancelled' | 'Expired'

export interface EventBookItemDto {
  id: number
  bookId: number
  bookTitle: string
  coverImageUrl?: string | null
  authors: string
  publishedYear?: number | null
  maxPreOrders: number
  currentPreOrders: number
  remainingSlots: number
  myPreOrderId?: number | null
  myQueuePosition?: number | null
  myPreOrderStatus?: PreOrderStatus | string | null
}

export interface BookLaunchEventDto {
  id: number
  title: string
  description?: string | null
  startAt?: string | null
  endAt?: string | null
  expectedReleaseDate?: string | null
  status: BookLaunchEventStatus | string
  createdAt: string
  publishedAt?: string | null
  books: EventBookItemDto[]
}

export interface CreateBookLaunchEventRequest {
  title: string
  description?: string
  startAt?: string | null
  endAt?: string | null
  expectedReleaseDate?: string | null
  publishNow: boolean
  books: Array<{ bookId: number; maxPreOrders: number }>
}

export interface EventPreOrderDto {
  id: number
  eventId: number
  bookId: number
  bookTitle: string
  accountId: number
  readerName: string
  queuePosition: number
  status: PreOrderStatus | string
  createdAt: string
  convertedAt?: string | null
  reservationId?: number | null
}

export interface MyPreOrderDto {
  id: number
  eventId: number
  eventTitle: string
  expectedReleaseDate?: string | null
  bookId: number
  bookTitle: string
  coverImageUrl?: string | null
  authors: string
  queuePosition?: number | null
  status: PreOrderStatus | string
  createdAt: string
  convertedAt?: string | null
  reservationId?: number | null
}

export type IncidentReportStatus = 'Pending' | 'Approved' | 'Rejected'

export interface MyIncidentReportDto {
  id: number
  loanSlipDetailId: number
  loanSlipId: number
  bookCopyId: number
  bookTitle?: string | null
  barcode?: string | null
  incidentType: IncidentType
  description: string
  occurredOn: string
  evidenceUrls: string[]
  status: IncidentReportStatus
  rejectReason?: string | null
  incidentId?: number | null
  createdAt: string
  reviewedAt?: string | null
}

export interface AdminIncidentReportDto extends MyIncidentReportDto {
  reporterAccountId: number
  readerName?: string | null
  bookValue?: number | null
  librarianId?: number | null
}

export interface SubmitIncidentReportPayload {
  loanSlipDetailId: number
  incidentType: IncidentType
  description: string
  occurredOn: string
  evidenceUrls?: string[]
}

export interface ReviewIncidentReportPayload {
  approved: boolean
  severity?: IncidentSeverity
  compensationAmount?: number
  rejectReason?: string
}
