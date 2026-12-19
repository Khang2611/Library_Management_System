import React, { useCallback, useEffect, useState } from 'react'
import { Alert, Button, Card, Form, Image, Input, Modal, Select, Space, Table, Tag } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { CheckCircleOutlined, CloseCircleOutlined, ExclamationCircleOutlined } from '@ant-design/icons'
import { appMessage as message } from '@/shared/utils/appFeedback'
import { circulationApi } from '../api'
import type { AdminIncidentReportDto, IncidentSeverity } from '../types'
import { PageHeader } from '@/shared/components/PageHeader'
import { SpineTag } from '@/shared/components/SpineTag'
import { NumericInput } from '@/shared/components/NumericInput'
import { cardStyle, modalTitleStyle, primaryButtonStyle } from '@/shared/styles/ui'
import { formatDate, formatDateTime, getErrorMessage } from '@/shared/utils/format'

const SEVERITY_OPTIONS = [
  { label: 'Hư hỏng nhẹ (Bồi thường 30% giá sách)', value: 'Minor' },
  { label: 'Hư hỏng nặng (Bồi thường 100% giá sách)', value: 'Major' },
  { label: 'Mất sách / Hư hỏng hoàn toàn (Bồi thường 150% giá sách)', value: 'TotalLoss' },
]

const suggestCompensation = (bookValue: number | null | undefined, type: string, severity: IncidentSeverity): number => {
  const base = bookValue && bookValue > 0 ? bookValue : 100000
  if (type === 'Lost' || severity === 'TotalLoss') return Math.round(base * 1.5)
  if (severity === 'Major') return Math.round(base)
  return Math.round(base * 0.3)
}

export const AdminIncidentReportsPage: React.FC = () => {
  const [items, setItems] = useState<AdminIncidentReportDto[]>([])
  const [totalCount, setTotalCount] = useState(0)
  const [loading, setLoading] = useState(true)
  const [statusFilter, setStatusFilter] = useState<string>('Pending')
  const [page, setPage] = useState(1)
  const [pageSize, setPageSize] = useState(15)

  const [approveTarget, setApproveTarget] = useState<AdminIncidentReportDto | null>(null)
  const [rejectTarget, setRejectTarget] = useState<AdminIncidentReportDto | null>(null)
  const [submitting, setSubmitting] = useState(false)

  const [approveForm] = Form.useForm()
  const [rejectForm] = Form.useForm()

  const fetchReports = useCallback(async () => {
    try {
      setLoading(true)
      const res = await circulationApi.getAllIncidentReports({
        status: statusFilter,
        page,
        pageSize,
      })
      setItems(res.items)
      setTotalCount(res.totalCount)
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể tải danh sách báo cáo sự cố'))
    } finally {
      setLoading(false)
    }
  }, [statusFilter, page, pageSize])

  useEffect(() => {
    fetchReports()
  }, [fetchReports])

  const openApproveModal = (record: AdminIncidentReportDto) => {
    setApproveTarget(record)
    const defaultSeverity: IncidentSeverity = record.incidentType === 'Lost' ? 'TotalLoss' : 'Minor'
    const suggested = suggestCompensation(record.bookValue, record.incidentType, defaultSeverity)
    approveForm.setFieldsValue({
      severity: defaultSeverity,
      compensationAmount: suggested,
    })
  }

  const handleSeverityChange = (sev: IncidentSeverity) => {
    if (!approveTarget) return
    const suggested = suggestCompensation(approveTarget.bookValue, approveTarget.incidentType, sev)
    approveForm.setFieldValue('compensationAmount', suggested)
  }

  const handleApproveSubmit = async () => {
    if (!approveTarget) return
    try {
      const values = await approveForm.validateFields()
      setSubmitting(true)
      await circulationApi.reviewIncidentReport(approveTarget.id, {
        approved: true,
        severity: values.severity,
        compensationAmount: Number(values.compensationAmount),
      })
      message.success('Đã duyệt báo cáo, lập biên bản sự cố và tạo phiếu phạt bồi thường.')
      setApproveTarget(null)
      approveForm.resetFields()
      await fetchReports()
    } catch (err: unknown) {
      if (err && typeof err === 'object' && 'errorFields' in err) return
      message.error(getErrorMessage(err, 'Không thể duyệt báo cáo sự cố'))
    } finally {
      setSubmitting(false)
    }
  }

  const openRejectModal = (record: AdminIncidentReportDto) => {
    setRejectTarget(record)
    rejectForm.resetFields()
  }

  const handleRejectSubmit = async () => {
    if (!rejectTarget) return
    try {
      const values = await rejectForm.validateFields()
      setSubmitting(true)
      await circulationApi.reviewIncidentReport(rejectTarget.id, {
        approved: false,
        rejectReason: String(values.rejectReason).trim(),
      })
      message.success('Đã từ chối báo cáo. Sách đã được khôi phục về trạng thái đang mượn.')
      setRejectTarget(null)
      rejectForm.resetFields()
      await fetchReports()
    } catch (err: unknown) {
      if (err && typeof err === 'object' && 'errorFields' in err) return
      message.error(getErrorMessage(err, 'Không thể từ chối báo cáo'))
    } finally {
      setSubmitting(false)
    }
  }

  const columns: ColumnsType<AdminIncidentReportDto> = [
    {
      title: 'Bạn đọc',
      key: 'reader',
      width: 170,
      render: (_, r) => (
        <div>
          <strong>{r.readerName || `Tài khoản #${r.reporterAccountId}`}</strong>
          <div style={{ fontSize: 12, color: 'var(--muted-foreground)' }}>
            Phiếu #{r.loanSlipId} · Gửi {formatDateTime(r.createdAt)}
          </div>
        </div>
      ),
    },
    {
      title: 'Tài liệu & Mã vạch',
      key: 'book',
      width: 220,
      render: (_, r) => (
        <div>
          <div style={{ fontWeight: 600 }}>{r.bookTitle || `Bản sao #${r.bookCopyId}`}</div>
          <Space size={6} style={{ marginTop: 4 }}>
            {r.barcode && <SpineTag variant="primary">{r.barcode}</SpineTag>}
            {r.bookValue ? (
              <span style={{ fontSize: 12, color: 'var(--muted-foreground)' }}>
                Giá bìa: {r.bookValue.toLocaleString('vi-VN')}đ
              </span>
            ) : null}
          </Space>
        </div>
      ),
    },
    {
      title: 'Loại & Mô tả sự cố',
      key: 'detail',
      render: (_, r) => (
        <div>
          <Space size={8} style={{ marginBottom: 4 }}>
            <Tag color={r.incidentType === 'Lost' ? 'red' : 'orange'}>
              {r.incidentType === 'Lost' ? 'Mất sách' : 'Hỏng sách'}
            </Tag>
            <span style={{ fontSize: 12, color: 'var(--muted-foreground)' }}>
              Xảy ra: {formatDate(r.occurredOn)}
            </span>
          </Space>
          <div style={{ fontSize: 13 }}>{r.description}</div>
          {r.rejectReason && (
            <div style={{ fontSize: 12, color: 'var(--destructive)', marginTop: 4 }}>
              Lý do từ chối: {r.rejectReason}
            </div>
          )}
        </div>
      ),
    },
    {
      title: 'Ảnh minh chứng',
      dataIndex: 'evidenceUrls',
      key: 'evidenceUrls',
      width: 170,
      render: (urls: string[]) =>
        urls && urls.length > 0 ? (
          <Image.PreviewGroup>
            <Space size={4} wrap>
              {urls.map((url, idx) => (
                <Image
                  key={idx}
                  src={url}
                  width={44}
                  height={44}
                  style={{ objectFit: 'cover', borderRadius: 4, border: '1px solid var(--border)' }}
                />
              ))}
            </Space>
          </Image.PreviewGroup>
        ) : (
          <span style={{ color: 'var(--muted-foreground)', fontSize: 12 }}>Không đính kèm</span>
        ),
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      width: 140,
      render: (status: string) => {
        if (status === 'Pending') return <SpineTag variant="warning">Chờ xác nhận</SpineTag>
        if (status === 'Approved') return <SpineTag variant="primary">Đã duyệt</SpineTag>
        return <SpineTag variant="danger">Bị từ chối</SpineTag>
      },
    },
    {
      title: 'Thao tác',
      key: 'actions',
      width: 170,
      render: (_, r) =>
        r.status === 'Pending' ? (
          <Space>
            <Button
              type="primary"
              size="small"
              icon={<CheckCircleOutlined />}
              onClick={() => openApproveModal(r)}
              style={primaryButtonStyle}
            >
              Duyệt
            </Button>
            <Button
              danger
              size="small"
              icon={<CloseCircleOutlined />}
              onClick={() => openRejectModal(r)}
            >
              Từ chối
            </Button>
          </Space>
        ) : (
          <span style={{ color: 'var(--muted-foreground)', fontSize: 12 }}>
            {r.reviewedAt ? `Xử lý ${formatDate(r.reviewedAt)}` : 'Đã xử lý'}
          </span>
        ),
    },
  ]

  return (
    <div>
      <PageHeader
        title="Báo Cáo Sự Cố Chờ Duyệt"
        subtitle="Xem xét ảnh minh chứng, duyệt lập biên bản đền bù hoặc từ chối báo cáo mất/hỏng sách từ bạn đọc"
        breadcrumbs={[
          { title: 'Bàn làm việc', href: '/admin/desk' },
          { title: 'Báo cáo sự cố' },
        ]}
      />

      <Card className="catalog-card" style={cardStyle}>
        <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 16, flexWrap: 'wrap', gap: 12 }}>
          <Space>
            <span style={{ fontWeight: 500 }}>Lọc trạng thái:</span>
            <Select
              value={statusFilter}
              onChange={(val) => {
                setStatusFilter(val)
                setPage(1)
              }}
              style={{ width: 200 }}
              options={[
                { label: 'Chờ xác nhận (Pending)', value: 'Pending' },
                { label: 'Đã duyệt (Approved)', value: 'Approved' },
                { label: 'Đã từ chối (Rejected)', value: 'Rejected' },
                { label: 'Tất cả trạng thái', value: 'ALL' },
              ]}
            />
          </Space>
          <span style={{ color: 'var(--muted-foreground)', fontSize: 13 }}>
            Tổng cộng: <strong>{totalCount}</strong> báo cáo
          </span>
        </div>

        <Table
          columns={columns}
          dataSource={items}
          rowKey="id"
          loading={loading}
          scroll={{ x: 960 }}
          pagination={{
            current: page,
            pageSize,
            total: totalCount,
            showSizeChanger: true,
            onChange: (p, ps) => {
              setPage(p)
              setPageSize(ps)
            },
          }}
          bordered
        />
      </Card>

      {/* Modal Duyệt báo cáo */}
      <Modal
        title={<span style={modalTitleStyle}>Duyệt Báo Cáo & Lập Biên Bản Sự Cố</span>}
        open={Boolean(approveTarget)}
        onOk={handleApproveSubmit}
        onCancel={() => setApproveTarget(null)}
        confirmLoading={submitting}
        okText="Xác nhận duyệt & lập phạt"
        cancelText="Hủy"
        destroyOnClose
      >
        {approveTarget && (
          <Alert
            type="info"
            showIcon
            icon={<ExclamationCircleOutlined />}
            style={{ marginBottom: 16 }}
            message={`${approveTarget.bookTitle || 'Sách'} (${approveTarget.barcode || ''})`}
            description={`Bạn đọc: ${approveTarget.readerName || '#' + approveTarget.reporterAccountId} · Giá trị sách: ${
              approveTarget.bookValue ? approveTarget.bookValue.toLocaleString('vi-VN') + 'đ' : 'Chưa rõ (mặc định 100.000đ)'
            }`}
          />
        )}

        <Form form={approveForm} layout="vertical">
          <Form.Item
            label="Mức độ nghiêm trọng"
            name="severity"
            rules={[{ required: true, message: 'Chọn mức độ nghiêm trọng' }]}
          >
            <Select options={SEVERITY_OPTIONS} onChange={handleSeverityChange} />
          </Form.Item>

          <Form.Item
            label="Số tiền bồi thường quy định (VNĐ)"
            name="compensationAmount"
            rules={[{ required: true, message: 'Vui lòng nhập số tiền bồi thường' }]}
          >
            <NumericInput
              formatCurrency
              suffix="VNĐ"
              style={{ width: '100%', fontSize: 16, fontWeight: 700 }}
              placeholder="VD: 150.000"
            />
          </Form.Item>
        </Form>
      </Modal>

      {/* Modal Từ chối báo cáo */}
      <Modal
        title={<span style={modalTitleStyle}>Từ Chối Báo Cáo Sự Cố</span>}
        open={Boolean(rejectTarget)}
        onOk={handleRejectSubmit}
        onCancel={() => setRejectTarget(null)}
        confirmLoading={submitting}
        okText="Xác nhận từ chối"
        okButtonProps={{ danger: true }}
        cancelText="Hủy"
        destroyOnClose
      >
        <Alert
          type="warning"
          showIcon
          style={{ marginBottom: 16 }}
          message="Khi từ chối, dòng mượn sách sẽ quay về trạng thái Đang mượn và tiếp tục tính hạn trả / quá hạn như bình thường."
        />
        <Form form={rejectForm} layout="vertical">
          <Form.Item
            label="Lý do từ chối"
            name="rejectReason"
            rules={[
              { required: true, message: 'Vui lòng nhập lý do từ chối' },
              { max: 500, message: 'Tối đa 500 ký tự' },
            ]}
          >
            <Input.TextArea rows={3} placeholder="VD: Ảnh minh chứng chưa rõ mã vạch, vui lòng mang sách đến quầy để kiểm tra trực tiếp..." />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  )
}

