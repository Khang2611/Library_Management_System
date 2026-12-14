export type FineStatus = 'Unpaid' | 'PartiallyPaid' | 'Paid' | 'Cancelled'
export type FineType = 'Overdue' | 'Compensation' | 'Other' | 0 | 1 | 2
export type FineReason = 'Overdue' | 'DamagedBook' | 'LostBook' | 'AdministrativeFee' | 'Compensation' | 'Other'
export type PaymentMethod = 'Cash' | 'BankTransfer' | 'Other'

export interface FineDetailSegmentDto {
  fromDate: string
  toDate: string
  days: number
  dailyRate: number
  policyVersionNumber: number
  amount: number
}

export interface FineItemDetailDto {
  id: number
  loanSlipDetailId: number
  loanSlipId?: number | null
  bookCopyId?: number | null
  bookTitle?: string | null
  barcode?: string | null
  loanDate?: string | null
  dueDate: string
  calculatedForDate: string
  overdueDays: number
  bookValue?: number | null
  dailyRate: number
  capMultiplier: number
  calculatedAmount: number
  segments?: FineDetailSegmentDto[] | null
  capReduction?: number
  floorAdjustment?: number
}

export interface FineDto {
  id: string
  fineId?: number
  fineNumber: string
  readerId: string
  accountId?: number
  readerName: string
  readerEmail?: string
  fineType?: FineType | string
  loanSlipDetailId?: string
  incidentId?: string
  bookTitle?: string
  amount: number
  status: FineStatus | string
  reason: FineReason | string
  description?: string
  notes?: string
  createdAt: string
  issuedAt?: string
  dueDate?: string
  paymentDueDate?: string
  paidAt?: string
  paymentMethod?: PaymentMethod | string
  detailCount?: number
  details?: FineItemDetailDto[]
}

export interface ReaderCandidateInfoDto {
  id: number
  username: string
  fullName: string
  email: string
  phoneNumber?: string | null
  role: string
  status: string
}

export interface ReaderLoanFineCandidateDto {
  loanSlipDetailId: number
  loanSlipId: number
  bookCopyId: number
  bookId: number
  bookTitle: string
  barcode: string
  borrowedAt: string
  dueDate: string
  isOverdue: boolean
  overdueDays: number
  bookValue?: number | null
  dailyRate: number
  capMultiplier: number
  rawAmount: number
  capAmount?: number | null
  estimatedFineAmount: number
  isCapped: boolean
  hasActiveOverdueFine: boolean
  existingFineId?: number | null
  existingFineStatus?: string | null
  selectable: boolean
}

export interface ReaderOverdueCandidatesResult {
  reader: ReaderCandidateInfoDto
  items: ReaderLoanFineCandidateDto[]
  activeLoansCount: number
  overdueCount: number
  eligibleCount: number
}

export interface CreateConsolidatedFineRequest {
  accountId: number
  loanSlipDetailIds: number[]
  paymentDueDate?: string
  notes?: string
}

export interface CreateFineRequest {
  accountId: string
  accountIdInt?: number
  amount: number
  fineType?: FineType | number
  reason: FineReason | string
  description?: string
  loanSlipDetailId?: string | number
  incidentId?: string | number
  paymentDueDate?: string
  dueDate?: string // Tương thích ngược
}

export interface PayFineRequest {
  paymentMethod: PaymentMethod
  notes?: string
}

export interface FineSummaryStats {
  totalFineAmount: number
  totalPaidAmount: number
  totalRemainingAmount: number
}
