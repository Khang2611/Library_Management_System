import React from 'react'
import { Table, Tag } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import type { FineItemDetailDto } from '../types'
import { formatCurrency, formatDate } from '@/shared/utils/format'
import { mutedText12Style, strongTextStyle } from '@/shared/styles/ui'

interface FineDetailsBreakdownProps {
  details: FineItemDetailDto[]
  compact?: boolean
}

export const FineDetailsBreakdown: React.FC<FineDetailsBreakdownProps> = ({
  details,
  compact = false,
}) => {
  if (!details || details.length === 0) return null

  if (compact) {
    return (
      <div style={{ display: 'flex', flexDirection: 'column', gap: 6 }}>
        {details.map((d) => (
          <div
            key={d.id}
            style={{
              display: 'flex',
              justifyContent: 'space-between',
              alignItems: 'center',
              gap: 8,
              padding: '6px 10px',
              background: 'var(--muted)',
              borderRadius: 'var(--radius-sm)',
              border: '1px solid var(--border)',
              fontSize: 12,
            }}
          >
            <div>
              <div style={strongTextStyle}>
                {d.bookTitle || `Khoản mượn #${d.loanSlipDetailId}`}
              </div>
              <div style={mutedText12Style}>
                {d.barcode ? `Mã bản sao: ${d.barcode} • ` : ''}
                Trễ {d.overdueDays} ngày (Hạn: {formatDate(d.dueDate)})
              </div>
            </div>
            <strong style={{ color: 'var(--destructive)', fontVariantNumeric: 'tabular-nums' }}>
              {formatCurrency(d.calculatedAmount)}
            </strong>
          </div>
        ))}
      </div>
    )
  }

  const columns: ColumnsType<FineItemDetailDto> = [
    {
      title: 'Tài liệu',
      key: 'book',
      render: (_, d) => (
        <div>
          <div style={strongTextStyle}>{d.bookTitle || `Khoản mượn #${d.loanSlipDetailId}`}</div>
          <div style={mutedText12Style}>
            {d.barcode ? `Mã bản sao: ${d.barcode}` : `LoanDetail #${d.loanSlipDetailId}`}
            {d.loanSlipId ? ` • Phiếu mượn #${d.loanSlipId}` : ''}
          </div>
        </div>
      ),
    },
    {
      title: 'Hạn trả',
      dataIndex: 'dueDate',
      key: 'dueDate',
      width: 115,
      render: (date: string) => formatDate(date),
    },
    {
      title: 'Quá hạn',
      dataIndex: 'overdueDays',
      key: 'overdueDays',
      width: 100,
      render: (days: number) => <Tag color="orange">{days} ngày</Tag>,
    },
    {
      title: 'Giá sách',
      dataIndex: 'bookValue',
      key: 'bookValue',
      width: 125,
      render: (val?: number | null) =>
        val && val > 0 ? formatCurrency(val) : <span style={mutedText12Style}>Không áp trần</span>,
    },
    {
      title: 'Chi tiết tính phạt',
      key: 'segments',
      render: (_, d) => {
        const segs = d.segments ?? []
        const capRed = d.capReduction ?? 0
        const floorAdj = d.floorAdjustment ?? 0
        if (segs.length === 0) {
          return (
            <span style={mutedText12Style}>
              {d.overdueDays} ngày × {formatCurrency(d.dailyRate)}
            </span>
          )
        }
        return (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 2, fontSize: 12 }}>
            {segs.map((s, idx) => (
              <div key={idx}>
                {formatDate(s.fromDate)}–{formatDate(s.toDate)}: {s.days} ngày × {formatCurrency(s.dailyRate)}{' '}
                <span style={mutedText12Style}>(v{s.policyVersionNumber})</span> ={' '}
                <strong>{formatCurrency(s.amount)}</strong>
              </div>
            ))}
            {capRed > 0 && (
              <div style={{ color: '#2b6a4b' }}>Giảm do trần: −{formatCurrency(capRed)}</div>
            )}
            {floorAdj > 0 && (
              <div style={{ color: '#b45309' }}>Bù giữ mức cũ: +{formatCurrency(floorAdj)}</div>
            )}
          </div>
        )
      },
    },
    {
      title: 'Thành tiền',
      dataIndex: 'calculatedAmount',
      key: 'calculatedAmount',
      width: 135,
      align: 'right',
      render: (amt: number) => (
        <strong style={{ color: 'var(--destructive)', fontVariantNumeric: 'tabular-nums' }}>
          {formatCurrency(amt)}
        </strong>
      ),
    },
  ]

  return (
    <Table
      columns={columns}
      dataSource={details}
      rowKey="id"
      size="small"
      pagination={false}
      bordered
    />
  )
}
