import React, { useEffect, useState } from 'react'
import { Tabs, Table, Card, Button, Popconfirm, Tag } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { appMessage as message } from '@/shared/utils/appFeedback'
import { ReadOutlined, CalendarOutlined, ClockCircleOutlined, CloseCircleOutlined } from '@ant-design/icons'
import { circulationApi } from '../api'
import { usePublicPolicy } from '@/features/policy'
import type { LoanSlipDto, LoanDetailDto, ReservationDto, MyPreOrderDto } from '../types'
import { RenewModal } from '../components/RenewModal'
import { SubmitIncidentReportModal } from '../components/SubmitIncidentReportModal'
import { buildActiveLoanColumns, historyLoanColumns, buildReservationColumns } from '../components/myLoansColumns'
import { isLoanDetailInActiveTab } from '../utils/loanStatus'
import { PageHeader } from '@/shared/components/PageHeader'
import { SpineTag } from '@/shared/components/SpineTag'
import { LoadingState } from '@/shared/components/LoadingState'
import { cardStyle } from '@/shared/styles/ui'
import { formatDate, getErrorMessage } from '@/shared/utils/format'

export const MyLoansPage: React.FC = () => {
  const { rules } = usePublicPolicy()
  const [loans, setLoans] = useState<LoanSlipDto[]>([])
  const [reservations, setReservations] = useState<ReservationDto[]>([])
  const [preOrders, setPreOrders] = useState<MyPreOrderDto[]>([])
  const [loading, setLoading] = useState(true)

  // Modal gia hạn
  const [renewModalOpen, setRenewModalOpen] = useState(false)
  const [selectedDetail, setSelectedDetail] = useState<LoanDetailDto | null>(null)

  // Modal tự báo mất/hỏng sách
  const [reportModalOpen, setReportModalOpen] = useState(false)
  const [reportDetail, setReportDetail] = useState<LoanDetailDto | null>(null)

  const fetchData = async () => {
    try {
      setLoading(true)
      const [loanData, resData, preOrderData] = await Promise.all([
        circulationApi.getMyLoans(),
        circulationApi.getMyReservations(),
        circulationApi.getMyPreOrders().catch(() => []),
      ])
      setLoans(loanData)
      setReservations(resData)
      setPreOrders(preOrderData)
    } catch {
      message.error('Không thể tải thông tin lưu thông của bạn đọc')
    } finally {
      setLoading(false)
    }
  }

  useEffect(() => {
    fetchData()
  }, [])

  // Phân tách sách đang mượn và lịch sử đã trả
  const activeDetails: LoanDetailDto[] = []
  const historyDetails: LoanDetailDto[] = []

  loans.forEach((slip) => {
    slip.details.forEach((dtl) => {
      if (isLoanDetailInActiveTab(dtl.status)) {
        activeDetails.push(dtl)
      } else {
        historyDetails.push(dtl)
      }
    })
  })

  // Hủy đặt mượn và reload để đồng bộ trạng thái Cancelled từ DB
  const handleCancelReservation = async (id: string) => {
    try {
      await circulationApi.cancelReservation(id)
      message.success('Đã hủy yêu cầu đặt mượn thành công')
      await fetchData()
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Lỗi khi hủy đặt mượn'))
    }
  }

  const handleCancelPreOrder = async (id: number) => {
    try {
      await circulationApi.cancelPreOrder(id)
      message.success('Đã hủy đăng ký đặt trước sách mới thành công')
      await fetchData()
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Lỗi khi hủy đặt trước'))
    }
  }

  const preOrderColumns: ColumnsType<MyPreOrderDto> = [
    {
      title: 'Tài liệu đặt trước',
      dataIndex: 'bookTitle',
      key: 'bookTitle',
      render: (title: string, r) => (
        <div>
          <strong>{title}</strong>
          <div style={{ fontSize: 12, color: 'var(--muted-foreground)' }}>{r.eventTitle}</div>
        </div>
      ),
    },
    {
      title: 'Thứ tự FIFO',
      dataIndex: 'queuePosition',
      key: 'queuePosition',
      width: 110,
      render: (pos?: number | null) => (pos ? <Tag color="gold">#{pos}</Tag> : '—'),
    },
    {
      title: 'Dự kiến có sách',
      dataIndex: 'expectedReleaseDate',
      key: 'expectedReleaseDate',
      width: 140,
      render: (d?: string | null) => (d ? formatDate(d) : '—'),
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      width: 150,
      render: (status: string) => {
        if (status === 'Waiting') return <SpineTag variant="primary">Đang chờ sách về</SpineTag>
        if (status === 'Converted') return <SpineTag variant="primary">Đã chuyển đặt mượn</SpineTag>
        if (status === 'Cancelled') return <Tag>Đã hủy</Tag>
        return <Tag>{status}</Tag>
      },
    },
    {
      title: 'Thao tác',
      key: 'action',
      width: 120,
      render: (_, r) =>
        r.status === 'Waiting' ? (
          <Popconfirm
            title="Hủy đăng ký đặt trước sách này?"
            onConfirm={() => handleCancelPreOrder(r.id)}
            okText="Xác nhận"
            cancelText="Đóng"
          >
            <Button size="small" danger icon={<CloseCircleOutlined />}>
              Hủy
            </Button>
          </Popconfirm>
        ) : null,
    },
  ]

  const handleOpenRenew = (dtl: LoanDetailDto) => {
    setSelectedDetail(dtl)
    setRenewModalOpen(true)
  }

  const handleOpenReportIncident = (dtl: LoanDetailDto) => {
    setReportDetail(dtl)
    setReportModalOpen(true)
  }

  const activeColumns = buildActiveLoanColumns(handleOpenRenew, rules.maxRenewTimes, handleOpenReportIncident)
  const reservationColumns = buildReservationColumns(handleCancelReservation)

  if (loading) return <LoadingState tip="Đang tải dữ liệu mượn trả của bạn đọc..." />

  return (
    <div>
      <PageHeader
        title="Sách Mượn & Đặt Trước Của Tôi"
        subtitle="Theo dõi thời hạn các tài liệu đang giữ, yêu cầu gia hạn và hủy giữ chỗ sách"
        breadcrumbs={[
          { title: 'Trang chủ', href: '/' },
          { title: 'Sách mượn của tôi' },
        ]}
      />

      {/* Tabs Đang mượn / Lịch sử mượn trả */}
      <Card className="catalog-card" style={{ ...cardStyle, marginBottom: 'var(--sp-6)' }}>
        <Tabs
          defaultActiveKey="active"
          items={[
            {
              key: 'active',
              label: (
                <span style={{ fontWeight: 600 }}>
                  <ReadOutlined style={{ marginRight: 6 }} />
                  Đang Mượn ({activeDetails.length})
                </span>
              ),
              children: (
                <Table
                  columns={activeColumns}
                  dataSource={activeDetails}
                  rowKey="id"
                  pagination={false}
                  bordered
                  scroll={{ x: 750 }}
                  locale={{ emptyText: 'Hiện tại bạn không mượn cuốn sách nào.' }}
                />
              ),
            },
            {
              key: 'history',
              label: (
                <span style={{ fontWeight: 600 }}>
                  <CalendarOutlined style={{ marginRight: 6 }} />
                  Lịch Sử Mượn Trả ({historyDetails.length})
                </span>
              ),
              children: (
                <Table
                  columns={historyLoanColumns}
                  dataSource={historyDetails}
                  rowKey="id"
                  pagination={{ pageSize: 5 }}
                  bordered
                  scroll={{ x: 700 }}
                  locale={{ emptyText: 'Chưa có lịch sử mượn trả sách nào.' }}
                />
              ),
            },
          ]}
        />
      </Card>

      {/* Khu vực Đặt trước của tôi */}
      <Card className="catalog-card" style={cardStyle}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 'var(--sp-2)', marginBottom: 'var(--sp-4)' }}>
          <ClockCircleOutlined style={{ fontSize: 20, color: 'var(--accent)' }} />
          <h3
            style={{
              fontFamily: "var(--font-serif)",
              fontSize: 20,
              color: 'var(--foreground)',
              margin: 0,
            }}
          >
            Danh Sách Đặt Mượn Của Tôi ({reservations.length})
          </h3>
        </div>

        <Table
          columns={reservationColumns}
          dataSource={reservations}
          rowKey="id"
          pagination={false}
          bordered
          scroll={{ x: 750 }}
          locale={{ emptyText: 'Bạn không có yêu cầu đặt mượn sách nào đang chờ.' }}
        />
      </Card>

      {/* Khu vực Đặt trước sách mới (FIFO) của tôi */}
      <Card className="catalog-card" style={{ ...cardStyle, marginTop: 'var(--sp-6)' }}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 'var(--sp-2)', marginBottom: 'var(--sp-4)' }}>
          <CalendarOutlined style={{ fontSize: 20, color: 'var(--accent)' }} />
          <h3
            style={{
              fontFamily: "var(--font-serif)",
              fontSize: 20,
              color: 'var(--foreground)',
              margin: 0,
            }}
          >
            Danh Sách Đặt Trước Sách Mới ({preOrders.length})
          </h3>
        </div>

        <Table
          columns={preOrderColumns}
          dataSource={preOrders}
          rowKey="id"
          pagination={false}
          bordered
          scroll={{ x: 750 }}
          locale={{ emptyText: 'Bạn chưa đăng ký đặt trước sách mới nào.' }}
        />
      </Card>

      {/* Modal gia hạn */}
      <RenewModal
        open={renewModalOpen}
        loanDetail={selectedDetail}
        onClose={() => setRenewModalOpen(false)}
        onSuccess={fetchData}
      />

      {/* Modal bạn đọc tự báo mất/hỏng sách */}
      <SubmitIncidentReportModal
        open={reportModalOpen}
        loanDetail={reportDetail}
        onClose={() => setReportModalOpen(false)}
        onSuccess={fetchData}
      />
    </div>
  )
}
