import React, { useState, useRef } from 'react'
import {
  Card,
  Button,
  DatePicker,
  Space,
  Alert,
  Typography,
  Divider,
  Tag,
  Table,
  Empty,
  Input,
  Spin,
  Row,
  Col,
  Statistic,
} from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { appMessage as message } from '@/shared/utils/appFeedback'
import {
  CheckCircleOutlined,
  ClockCircleOutlined,
  ExclamationCircleOutlined,
} from '@ant-design/icons'
import { useNavigate } from 'react-router-dom'
import dayjs from 'dayjs'
import { billingApi } from '../api'
import type {
  ReaderLoanFineCandidateDto,
  ReaderOverdueCandidatesResult,
} from '../types'
import { PageHeader } from '@/shared/components/PageHeader'
import { ReaderSelect, type ReaderSelectUser } from '@/shared/components/ReaderSelect'
import { formatCurrency, formatDate, getErrorMessage } from '@/shared/utils/format'
import {
  cardStyle,
  mutedText12Style,
  mutedText13Style,
  primaryButtonStyle,
  radiusStyle,
  strongTextStyle,
} from '@/shared/styles/ui'

const { Text } = Typography

const renderAccountStatusTag = (status?: string) => {
  if (status === 'Active') return <Tag color="green">Đang hoạt động</Tag>
  if (status === 'Locked') return <Tag color="red">Tạm khóa</Tag>
  if (status === 'Inactive') return <Tag color="default">Ngừng hoạt động</Tag>
  return <Tag>{status || 'Không rõ'}</Tag>
}

export const AdminCreateFinePage: React.FC = () => {
  const navigate = useNavigate()

  // Reader lookup & candidates state
  const [selectedUser, setSelectedUser] = useState<ReaderSelectUser | null>(null)
  const [candidatesLoading, setCandidatesLoading] = useState(false)
  const [candidatesError, setCandidatesError] = useState<string | null>(null)
  const [candidatesResult, setCandidatesResult] = useState<ReaderOverdueCandidatesResult | null>(null)
  const candidatesReqCounter = useRef(0)

  // Consolidated fine selection state
  const [selectedDetailIds, setSelectedDetailIds] = useState<number[]>([])
  const [paymentDueDate, setPaymentDueDate] = useState<dayjs.Dayjs | null>(() => dayjs().add(7, 'day'))
  const [consolidatedNotes, setConsolidatedNotes] = useState('')
  const [submitting, setSubmitting] = useState(false)

  const loadReaderCandidates = async (readerId: string | number) => {
    const reqId = ++candidatesReqCounter.current
    try {
      setCandidatesLoading(true)
      setCandidatesError(null)
      const data = await billingApi.getReaderOverdueCandidates(readerId)
      if (reqId !== candidatesReqCounter.current) return
      setCandidatesResult(data)
      const selectableSet = new Set(
        data.items.filter((i) => i.selectable).map((i) => i.loanSlipDetailId)
      )
      setSelectedDetailIds((prev) => prev.filter((id) => selectableSet.has(id)))
    } catch (err: unknown) {
      if (reqId !== candidatesReqCounter.current) return
      setCandidatesResult(null)
      setSelectedDetailIds([])
      setCandidatesError(getErrorMessage(err, 'Không thể tải danh sách sách đang mượn của bạn đọc'))
    } finally {
      if (reqId === candidatesReqCounter.current) {
        setCandidatesLoading(false)
      }
    }
  }

  const handleSelectReader = (user: ReaderSelectUser | null) => {
    setSelectedUser(user)
    setSelectedDetailIds([])
    if (!user) {
      candidatesReqCounter.current++
      setCandidatesResult(null)
      setCandidatesError(null)
      return
    }
    loadReaderCandidates(user.id)
  }

  const overdueItems = candidatesResult?.items.filter((i) => i.isOverdue) ?? []
  const notOverdueItems = candidatesResult?.items.filter((i) => !i.isOverdue) ?? []
  const selectableOverdueItems = overdueItems.filter((i) => i.selectable)
  const selectedItems = selectableOverdueItems.filter((i) =>
    selectedDetailIds.includes(i.loanSlipDetailId)
  )
  const totalEstimatedFine = selectedItems.reduce((sum, i) => sum + i.estimatedFineAmount, 0)

  const handleSubmitConsolidated = async () => {
    if (!selectedUser) {
      message.warning('Vui lòng tìm và chọn bạn đọc trước.')
      return
    }
    if (selectedDetailIds.length === 0) {
      message.warning('Vui lòng chọn ít nhất một cuốn sách quá hạn đủ điều kiện.')
      return
    }

    try {
      setSubmitting(true)
      const fineId = await billingApi.createConsolidatedFine({
        accountId: Number(selectedUser.id),
        loanSlipDetailIds: selectedDetailIds,
        paymentDueDate: paymentDueDate ? paymentDueDate.format('YYYY-MM-DD') : undefined,
        notes: consolidatedNotes.trim() || undefined,
      })
      message.success(
        `Đã lập phiếu phạt tổng hợp FP-${fineId} cho ${selectedDetailIds.length} cuốn sách (${formatCurrency(totalEstimatedFine)})!`
      )
      navigate('/admin/fines')
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể lập phiếu phạt tổng hợp'))
      loadReaderCandidates(selectedUser.id)
    } finally {
      setSubmitting(false)
    }
  }

  const overdueColumns: ColumnsType<ReaderLoanFineCandidateDto> = [
    {
      title: 'Cuốn sách & Mã bản sao',
      key: 'book',
      render: (_, r) => (
        <div>
          <div style={strongTextStyle}>{r.bookTitle}</div>
          <div style={mutedText12Style}>
            Mã bản sao: <strong>{r.barcode}</strong> • Phiếu mượn #{r.loanSlipId} • Dòng #{r.loanSlipDetailId}
          </div>
        </div>
      ),
    },
    {
      title: 'Ngày mượn',
      dataIndex: 'borrowedAt',
      key: 'borrowedAt',
      width: 110,
      render: (d: string) => formatDate(d),
    },
    {
      title: 'Hạn trả',
      dataIndex: 'dueDate',
      key: 'dueDate',
      width: 110,
      render: (d: string) => formatDate(d),
    },
    {
      title: 'Quá hạn',
      dataIndex: 'overdueDays',
      key: 'overdueDays',
      width: 100,
      render: (days: number) => <Tag color="red">{days} ngày</Tag>,
    },
    {
      title: 'Giá sách',
      dataIndex: 'bookValue',
      key: 'bookValue',
      width: 130,
      render: (val?: number | null) =>
        val && val > 0 ? formatCurrency(val) : <span style={mutedText12Style}>Chưa có giá</span>,
    },
    {
      title: 'Tiền phạt dự kiến',
      key: 'estimatedFineAmount',
      width: 170,
      align: 'right',
      render: (_, r) => (
        <div>
          <strong style={{ color: 'var(--destructive)', fontVariantNumeric: 'tabular-nums' }}>
            {formatCurrency(r.estimatedFineAmount)}
          </strong>
          {r.isCapped && (
            <div style={{ fontSize: 11, color: '#9a6700' }}>
              Trần 150% ({formatCurrency(r.capAmount || 0)})
            </div>
          )}
        </div>
      ),
    },
    {
      title: 'Điều kiện lập phạt',
      key: 'eligibility',
      width: 195,
      render: (_, r) =>
        r.hasActiveOverdueFine ? (
          <Tag icon={<ExclamationCircleOutlined />} color="default">
            Đã có phiếu FP-{r.existingFineId} ({r.existingFineStatus})
          </Tag>
        ) : (
          <Tag icon={<CheckCircleOutlined />} color="success">
            Đủ điều kiện chọn
          </Tag>
        ),
    },
  ]

  const notOverdueColumns: ColumnsType<ReaderLoanFineCandidateDto> = [
    {
      title: 'Cuốn sách & Mã bản sao',
      key: 'book',
      render: (_, r) => (
        <div>
          <div style={strongTextStyle}>{r.bookTitle}</div>
          <div style={mutedText12Style}>
            Mã bản sao: <strong>{r.barcode}</strong> • Phiếu mượn #{r.loanSlipId}
          </div>
        </div>
      ),
    },
    {
      title: 'Ngày mượn',
      dataIndex: 'borrowedAt',
      key: 'borrowedAt',
      width: 115,
      render: (d: string) => formatDate(d),
    },
    {
      title: 'Hạn trả',
      dataIndex: 'dueDate',
      key: 'dueDate',
      width: 115,
      render: (d: string) => formatDate(d),
    },
    {
      title: 'Trạng thái',
      key: 'status',
      width: 210,
      render: () => (
        <Tag icon={<ClockCircleOutlined />} color="processing">
          Đang mượn (Chưa quá hạn)
        </Tag>
      ),
    },
    {
      title: 'Tiền phạt',
      key: 'amount',
      width: 130,
      align: 'right',
      render: () => <span style={mutedText13Style}>0 ₫</span>,
    },
  ]

  return (
    <div className="form-page-shell">
      <PageHeader
        title="Lập Phiếu Phạt Mới"
        subtitle="Tra cứu bạn đọc, kiểm tra sách đang mượn quá hạn và lập một phiếu phạt tổng hợp theo quy chế Domus Libri"
        breadcrumbs={[
          { title: 'Quản trị', href: '/admin/dashboard' },
          { title: 'Phiếu phạt', href: '/admin/fines' },
          { title: 'Lập phiếu mới' },
        ]}
      />

      <Space orientation="vertical" size={16} style={{ width: '100%' }}>
        <Alert
          type="info"
          showIcon
          title="Quy chế tính phạt quá hạn Domus Libri (Điều 7)"
          description="5.000 VNĐ / ngày trễ hạn; tối đa 150% giá trị cuốn sách (nếu sách có giá trị > 0). Phí làm hỏng/mất sách được xử lý trực tiếp tại màn hình Thu hồi / Trả sách."
          style={{ borderRadius: 'var(--radius)' }}
        />

        {/* BƯỚC 1: TÌM KIẾM BẠN ĐỌC */}
        <Card className="catalog-card form-page-card" style={cardStyle}>
          <div style={{ marginBottom: 12 }}>
            <Text strong style={{ fontSize: 15 }}>Bước 1: Tìm kiếm tài khoản bạn đọc</Text>
            <div style={mutedText12Style}>
              Tìm theo họ tên, email, username, số điện thoại hoặc mã tài khoản (#id). Chỉ lọc tài khoản vai trò Bạn đọc (Reader).
            </div>
          </div>

          <ReaderSelect
            roleFilter="Reader"
            value={selectedUser?.id}
            placeholder="Nhập tên, email hoặc mã tài khoản bạn đọc..."
            onSelectUser={handleSelectReader}
            onClear={() => handleSelectReader(null)}
          />

          {/* BƯỚC 2: KHUNG THÔNG TIN BẠN ĐỌC */}
          {selectedUser && (
            <div
              style={{
                background: 'var(--muted)',
                padding: 'var(--sp-3) var(--sp-4)',
                borderRadius: 'var(--radius)',
                border: '1px solid var(--border)',
                marginTop: 'var(--sp-4)',
                display: 'flex',
                alignItems: 'center',
                justifyContent: 'space-between',
                flexWrap: 'wrap',
                gap: 12,
              }}
            >
              <div style={{ display: 'flex', alignItems: 'center', gap: 12 }}>
                <div
                  style={{
                    width: 40,
                    height: 40,
                    borderRadius: '50%',
                    background: 'var(--primary)',
                    color: '#fff',
                    display: 'flex',
                    alignItems: 'center',
                    justifyContent: 'center',
                    fontWeight: 700,
                    fontSize: 16,
                  }}
                >
                  {selectedUser.fullName?.charAt(0)?.toUpperCase() || 'U'}
                </div>
                <div>
                  <div style={{ fontWeight: 600, fontSize: 15, color: 'var(--foreground)' }}>
                    {selectedUser.fullName || selectedUser.username}
                  </div>
                  <div style={mutedText12Style}>
                    @{selectedUser.username}
                    {selectedUser.phoneNumber ? ` • SĐT: ${selectedUser.phoneNumber}` : ''}
                    {' • '}Email: {selectedUser.email}
                  </div>
                </div>
              </div>
              <Space wrap>
                <Tag color="cyan">Mã tài khoản: #{selectedUser.id}</Tag>
                {renderAccountStatusTag(candidatesResult?.reader.status ?? selectedUser.status)}
              </Space>
            </div>
          )}

          {selectedUser && (candidatesResult?.reader.status ?? selectedUser.status) !== 'Active' && (
            <Alert
              type="warning"
              showIcon
              style={{ marginTop: 12, borderRadius: 'var(--radius)' }}
              message="Tài khoản bạn đọc hiện không ở trạng thái Active — thủ thư vẫn có thể kiểm tra và lập phiếu phạt cho các khoản mượn quá hạn tồn đọng."
            />
          )}
        </Card>

        {selectedUser && (
          <>
            <Card className="catalog-card form-page-card" style={cardStyle}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12, marginBottom: 16 }}>
                <div>
                  <Text strong style={{ fontSize: 15 }}>
                    Bước 2: Danh sách sách đang mượn & phân loại quá hạn
                  </Text>
                  <div style={mutedText12Style}>
                    Chỉ những cuốn quá hạn và chưa có phiếu phạt còn hiệu lực mới có thể chọn để đưa vào phiếu phạt tổng hợp.
                  </div>
                </div>
                <Button
                  size="small"
                  onClick={() => loadReaderCandidates(selectedUser.id)}
                  loading={candidatesLoading}
                  style={radiusStyle}
                >
                  Làm mới dữ liệu
                </Button>
              </div>

              {candidatesLoading && !candidatesResult ? (
                <div style={{ textAlign: 'center', padding: '32px 0' }}>
                  <Spin tip="Đang kiểm tra danh sách sách đang mượn..." />
                </div>
              ) : candidatesError ? (
                <Alert
                  type="error"
                  showIcon
                  message="Không thể tải khoản mượn của bạn đọc"
                  description={candidatesError}
                />
              ) : candidatesResult && candidatesResult.items.length === 0 ? (
                <Empty
                  description="Bạn đọc hiện không có cuốn sách nào đang mượn."
                  style={{ padding: '24px 0' }}
                />
              ) : candidatesResult ? (
                <Space orientation="vertical" size={20} style={{ width: '100%' }}>
                  <Row gutter={[12, 12]}>
                    <Col xs={24} sm={8}>
                      <Card size="small">
                        <Statistic title="Đang lưu hành" value={candidatesResult.activeLoansCount} suffix="cuốn" />
                      </Card>
                    </Col>
                    <Col xs={24} sm={8}>
                      <Card size="small">
                        <Statistic
                          title="Đang quá hạn"
                          value={candidatesResult.overdueCount}
                          suffix="cuốn"
                          styles={{ content: { color: candidatesResult.overdueCount > 0 ? 'var(--destructive)' : undefined } }}
                        />
                      </Card>
                    </Col>
                    <Col xs={24} sm={8}>
                      <Card size="small">
                        <Statistic
                          title="Đủ điều kiện lập phạt"
                          value={candidatesResult.eligibleCount}
                          suffix="cuốn"
                          styles={{ content: { color: 'var(--primary)' } }}
                        />
                      </Card>
                    </Col>
                  </Row>

                  <div>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8, flexWrap: 'wrap', gap: 8 }}>
                      <Text strong style={{ color: 'var(--destructive)' }}>
                        A. Sách quá hạn ({overdueItems.length} cuốn)
                      </Text>
                      {selectableOverdueItems.length > 0 && (
                        <Space>
                          <Button
                            size="small"
                            onClick={() =>
                              setSelectedDetailIds(selectableOverdueItems.map((i) => i.loanSlipDetailId))
                            }
                          >
                            Chọn tất cả đủ điều kiện ({selectableOverdueItems.length})
                          </Button>
                          {selectedDetailIds.length > 0 && (
                            <Button size="small" onClick={() => setSelectedDetailIds([])}>
                              Bỏ chọn hết
                            </Button>
                          )}
                        </Space>
                      )}
                    </div>

                    {overdueItems.length === 0 ? (
                      <Alert
                        type="success"
                        showIcon
                        message="Bạn đọc hiện không có cuốn sách nào bị quá hạn."
                      />
                    ) : (
                      <Table
                        columns={overdueColumns}
                        dataSource={overdueItems}
                        rowKey="loanSlipDetailId"
                        size="small"
                        bordered
                        pagination={false}
                        scroll={{ x: 900 }}
                        rowSelection={{
                          selectedRowKeys: selectedDetailIds,
                          onChange: (keys) => setSelectedDetailIds(keys.map(Number)),
                          getCheckboxProps: (record) => ({
                            disabled: !record.selectable,
                          }),
                        }}
                      />
                    )}
                  </div>

                  <div>
                    <Text strong style={{ display: 'block', marginBottom: 8 }}>
                      B. Sách đang mượn nhưng chưa quá hạn ({notOverdueItems.length} cuốn)
                    </Text>
                    {notOverdueItems.length === 0 ? (
                      <div style={mutedText12Style}>Không có cuốn sách nào khác đang trong hạn mượn.</div>
                    ) : (
                      <Table
                        columns={notOverdueColumns}
                        dataSource={notOverdueItems}
                        rowKey="loanSlipDetailId"
                        size="small"
                        bordered
                        pagination={false}
                        scroll={{ x: 700 }}
                      />
                    )}
                  </div>
                </Space>
              ) : null}
            </Card>

            {candidatesResult && selectableOverdueItems.length > 0 && (
              <Card className="catalog-card form-page-card" style={cardStyle}>
                <Text strong style={{ fontSize: 15, display: 'block', marginBottom: 12 }}>
                  Bước 3: Xác nhận phiếu phạt tổng hợp
                </Text>

                {selectedItems.length === 0 ? (
                  <Alert
                    type="info"
                    showIcon
                    message="Chưa chọn cuốn sách quá hạn nào."
                    description="Tick chọn một hoặc nhiều cuốn sách ở mục A phía trên để xem tổng tiền phạt dự kiến và lập phiếu."
                  />
                ) : (
                  <Space orientation="vertical" size={16} style={{ width: '100%' }}>
                    <Table
                      size="small"
                      bordered
                      pagination={false}
                      rowKey="loanSlipDetailId"
                      dataSource={selectedItems}
                      columns={[
                        {
                          title: 'Sách được chọn',
                          key: 'title',
                          render: (_, r) => (
                            <span>
                              <strong>{r.bookTitle}</strong>{' '}
                              <span style={mutedText12Style}>({r.barcode})</span>
                            </span>
                          ),
                        },
                        {
                          title: 'Số ngày quá hạn',
                          dataIndex: 'overdueDays',
                          width: 140,
                          render: (days: number) => `${days} ngày`,
                        },
                        {
                          title: 'Giá sách',
                          dataIndex: 'bookValue',
                          width: 140,
                          render: (val?: number | null) =>
                            val && val > 0 ? formatCurrency(val) : 'Không áp trần',
                        },
                        {
                          title: 'Tiền phạt',
                          dataIndex: 'estimatedFineAmount',
                          width: 150,
                          align: 'right',
                          render: (amt: number) => (
                            <strong style={{ color: 'var(--destructive)' }}>
                              {formatCurrency(amt)}
                            </strong>
                          ),
                        },
                      ]}
                      summary={() => (
                        <Table.Summary.Row>
                          <Table.Summary.Cell index={0} colSpan={3}>
                            <strong>Tổng cộng ({selectedItems.length} cuốn sách quá hạn)</strong>
                          </Table.Summary.Cell>
                          <Table.Summary.Cell index={1} align="right">
                            <strong style={{ fontSize: 16, color: 'var(--destructive)' }}>
                              {formatCurrency(totalEstimatedFine)}
                            </strong>
                          </Table.Summary.Cell>
                        </Table.Summary.Row>
                      )}
                    />

                    <Row gutter={[16, 16]}>
                      <Col xs={24} sm={10}>
                        <div style={{ fontWeight: 500, marginBottom: 6 }}>
                          Hạn thanh toán (Tùy chọn, mặc định +7 ngày)
                        </div>
                        <DatePicker
                          value={paymentDueDate}
                          onChange={(d) => setPaymentDueDate(d)}
                          format="DD/MM/YYYY"
                          placeholder="Chọn hạn thanh toán"
                          style={{ width: '100%', borderRadius: 'var(--radius)' }}
                        />
                      </Col>
                      <Col xs={24} sm={14}>
                        <div style={{ fontWeight: 500, marginBottom: 6 }}>Ghi chú (Tùy chọn)</div>
                        <Input
                          maxLength={500}
                          value={consolidatedNotes}
                          onChange={(e) => setConsolidatedNotes(e.target.value)}
                          placeholder="Ghi chú nội bộ cho phiếu phạt tổng hợp..."
                          style={radiusStyle}
                        />
                      </Col>
                    </Row>
                  </Space>
                )}

                <Divider style={{ margin: '16px 0' }} />

                <div className="form-page-actions form-page-actions-start" style={{ marginTop: 0 }}>
                  <Button
                    type="primary"
                    loading={submitting}
                    disabled={selectedItems.length === 0}
                    onClick={handleSubmitConsolidated}
                    style={primaryButtonStyle}
                  >
                    Xác nhận lập phiếu phạt tổng hợp
                  </Button>
                  <Button onClick={() => navigate('/admin/fines')} style={radiusStyle}>
                    Hủy bỏ
                  </Button>
                </div>
              </Card>
            )}
          </>
        )}
      </Space>
    </div>
  )
}
