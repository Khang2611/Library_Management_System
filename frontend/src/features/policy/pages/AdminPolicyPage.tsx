import React, { useCallback, useEffect, useMemo, useState } from 'react'
import {
  Alert,
  Button,
  Card,
  Col,
  DatePicker,
  Descriptions,
  Divider,
  Input,
  InputNumber,
  Modal,
  Popconfirm,
  Row,
  Space,
  Table,
  Tabs,
  Tag,
  Typography,
} from 'antd'
import type { ColumnsType } from 'antd/es/table'
import {
  CheckCircleOutlined,
  CloseCircleOutlined,
  CopyOutlined,
  DeleteOutlined,
  EditOutlined,
  HistoryOutlined,
  PlusOutlined,
  ReloadOutlined,
  SendOutlined,
  SettingOutlined,
  UndoOutlined,
} from '@ant-design/icons'
import dayjs from 'dayjs'
import { useAuth } from '@/features/identity'
import { PageHeader } from '@/shared/components/PageHeader'
import { LoadingState } from '@/shared/components/LoadingState'
import { appMessage as message } from '@/shared/utils/appFeedback'
import { formatCurrency, formatDate, formatDateTime, getErrorMessage, getVnTodayKey } from '@/shared/utils/format'
import { cardStyle, mutedText12Style, primaryButtonStyle, radiusStyle, strongTextStyle } from '@/shared/styles/ui'
import { policyApi } from '../api'
import { invalidatePublicPolicyCache, usePublicPolicy } from '../store'
import {
  DEFAULT_LIBRARY_POLICY,
  MIN_NOTICE_DAYS,
  POLICY_PARAMETERS,
  POLICY_PARAMETER_GROUPS,
  extractPolicyValues,
  validatePolicyValues,
  type PolicyParameterGroup,
  type PolicyParameterMeta,
  type PolicyParameterValues,
  type PolicyVersionSummaryDto,
} from '../types'

const { Text } = Typography

type EditorMode =
  | { kind: 'new-draft' }
  | { kind: 'edit-draft'; version: PolicyVersionSummaryDto }
  | { kind: 'edit-scheduled'; version: PolicyVersionSummaryDto }

const DISPLAY_STATUS_COLOR: Record<string, string> = {
  'Đang áp dụng': 'green',
  'Đã lên lịch': 'blue',
  'Chưa phát hành': 'gold',
  'Đã thay thế': 'default',
  'Đã hủy': 'red',
}

function formatParamValue(key: PolicyParameterMeta['key'], value: number, unit: string): string {
  if (key === 'fineDailyRate') return formatCurrency(value)
  if (key === 'fineCapMultiplier') return `${Number(value).toLocaleString('vi-VN')} lần`
  return `${value} ${unit}`
}

function simulateFine(
  bookValue: number,
  overdueDays: number,
  dailyRate: number,
  capMultiplier: number
): { raw: number; final: number; capped: boolean; capAmount: number | null } {
  const days = Math.max(0, Math.floor(overdueDays))
  const raw = days * dailyRate
  if (bookValue > 0) {
    const capAmount = Math.round(bookValue * capMultiplier)
    const capped = raw > capAmount
    return { raw, final: Math.min(raw, capAmount), capped, capAmount }
  }
  return { raw, final: raw, capped: false, capAmount: null }
}

export const AdminPolicyPage: React.FC = () => {
  const { isAdmin } = useAuth()
  const { policy: activePolicy, upcoming, refresh: refreshPublic } = usePublicPolicy()

  const [versions, setVersions] = useState<PolicyVersionSummaryDto[]>([])
  const [loading, setLoading] = useState(true)
  const [submitting, setSubmitting] = useState(false)
  const [activeTab, setActiveTab] = useState('config')

  const [editorMode, setEditorMode] = useState<EditorMode>({ kind: 'new-draft' })
  const [values, setValues] = useState<PolicyParameterValues>(() => extractPolicyValues(activePolicy))
  const [effectiveFrom, setEffectiveFrom] = useState<string>(() =>
    dayjs(getVnTodayKey()).add(MIN_NOTICE_DAYS, 'day').format('YYYY-MM-DD')
  )
  const [reason, setReason] = useState('')

  // Xem trước tác động
  const [previewBookValue, setPreviewBookValue] = useState<number>(200000)
  const [previewDays, setPreviewDays] = useState<number>(10)

  // Modal hủy phiên bản
  const [cancelTarget, setCancelTarget] = useState<PolicyVersionSummaryDto | null>(null)
  const [cancelReason, setCancelReason] = useState('')
  const [cancelling, setCancelling] = useState(false)

  const todayVn = getVnTodayKey()
  const minPublishDate = dayjs(todayVn).add(MIN_NOTICE_DAYS, 'day').format('YYYY-MM-DD')

  const loadVersions = useCallback(async () => {
    try {
      setLoading(true)
      const list = await policyApi.getVersions()
      setVersions(list)
    } catch (err) {
      message.error(getErrorMessage(err, 'Không thể tải danh sách phiên bản quy định'))
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    void loadVersions()
  }, [loadVersions])

  // Đồng bộ giá trị ban đầu khi ở chế độ tạo mới và chưa sửa gì
  useEffect(() => {
    if (editorMode.kind === 'new-draft' && !reason.trim()) {
      setValues(extractPolicyValues(activePolicy))
    }
  }, [activePolicy, editorMode.kind, reason])

  const resetToNewDraft = (source?: PolicyParameterValues) => {
    setEditorMode({ kind: 'new-draft' })
    setValues(source ? { ...source } : extractPolicyValues(activePolicy))
    setEffectiveFrom(minPublishDate)
    setReason('')
  }

  const startEditVersion = (v: PolicyVersionSummaryDto) => {
    setValues(extractPolicyValues(v))
    setEffectiveFrom(v.effectiveFrom)
    setReason(v.reason)
    if (v.status === 'Draft') {
      setEditorMode({ kind: 'edit-draft', version: v })
    } else {
      setEditorMode({ kind: 'edit-scheduled', version: v })
    }
    setActiveTab('config')
  }

  const validationErrors = useMemo(() => validatePolicyValues(values), [values])

  const diffPreview = useMemo(() => {
    return POLICY_PARAMETERS.filter((p) => values[p.key] !== activePolicy[p.key]).map((p) => ({
      key: p.key,
      label: p.label,
      oldText: formatParamValue(p.key, activePolicy[p.key], p.unit),
      newText: formatParamValue(p.key, values[p.key], p.unit),
    }))
  }, [values, activePolicy])

  const canEditScheduled = (v: PolicyVersionSummaryDto) =>
    isAdmin && v.status === 'Scheduled' && v.effectiveFrom >= minPublishDate

  const canCancelScheduled = (v: PolicyVersionSummaryDto) =>
    isAdmin && v.status === 'Scheduled' && v.effectiveFrom > todayVn

  const handleSaveDraft = async () => {
    if (!reason.trim()) {
      message.warning('Vui lòng nhập lý do thay đổi.')
      return
    }
    if (validationErrors.length > 0) {
      message.error(validationErrors[0])
      return
    }

    try {
      setSubmitting(true)
      if (editorMode.kind === 'edit-draft') {
        await policyApi.updateVersion(editorMode.version.id, {
          ...values,
          effectiveFrom,
          reason: reason.trim(),
          rowVersion: editorMode.version.rowVersion,
        })
        message.success(`Đã cập nhật bản nháp v${editorMode.version.versionNumber}.`)
      } else {
        const id = await policyApi.createDraft({
          ...values,
          effectiveFrom,
          reason: reason.trim(),
        })
        message.success('Đã lưu bản nháp quy định mới.')
        const created = await policyApi.getVersionById(id)
        setEditorMode({ kind: 'edit-draft', version: created })
      }
      await loadVersions()
    } catch (err) {
      message.error(getErrorMessage(err, 'Không thể lưu bản nháp quy định'))
    } finally {
      setSubmitting(false)
    }
  }

  const handlePublishCurrentEditor = () => {
    if (!reason.trim()) {
      message.warning('Vui lòng nhập lý do thay đổi.')
      return
    }
    if (validationErrors.length > 0) {
      message.error(validationErrors[0])
      return
    }
    if (effectiveFrom < minPublishDate) {
      message.warning(`Ngày hiệu lực phải cách hôm nay ít nhất ${MIN_NOTICE_DAYS} ngày (từ ${formatDate(minPublishDate)}).`)
      return
    }

    const isScheduledUpdate = editorMode.kind === 'edit-scheduled'

    Modal.confirm({
      title: isScheduledUpdate ? 'Xác nhận cập nhật lịch thay đổi quy định?' : 'Xác nhận phát hành quy định mới?',
      width: 560,
      content: (
        <div style={{ display: 'flex', flexDirection: 'column', gap: 10, marginTop: 8 }}>
          <div>
            Ngày bắt đầu áp dụng: <strong>{formatDate(effectiveFrom)}</strong>
          </div>
          {diffPreview.length > 0 ? (
            <div style={{ background: 'var(--muted)', padding: '8px 12px', borderRadius: 6, fontSize: 13 }}>
              <div style={{ fontWeight: 600, marginBottom: 4 }}>Thay đổi so với quy định đang áp dụng:</div>
              {diffPreview.map((d) => (
                <div key={d.key}>
                  • {d.label}: <strong>{d.oldText}</strong> → <strong style={{ color: 'var(--primary)' }}>{d.newText}</strong>
                </div>
              ))}
            </div>
          ) : (
            <Alert type="info" showIcon title="Các giá trị trùng với quy định hiện hành (hoặc đang so sánh với phiên bản liền trước trên server)." />
          )}
          <Alert
            type="warning"
            showIcon
            title="Hệ thống sẽ gửi thông báo trong ứng dụng tới toàn bộ độc giả và nhân viên đang hoạt động."
          />
        </div>
      ),
      okText: isScheduledUpdate ? 'Cập nhật lịch' : 'Phát hành ngay',
      cancelText: 'Hủy',
      okButtonProps: { style: primaryButtonStyle },
      onOk: async () => {
        try {
          setSubmitting(true)
          if (editorMode.kind === 'edit-scheduled') {
            await policyApi.updateVersion(editorMode.version.id, {
              ...values,
              effectiveFrom,
              reason: reason.trim(),
              rowVersion: editorMode.version.rowVersion,
            })
            message.success(`Đã cập nhật lịch thay đổi v${editorMode.version.versionNumber}.`)
          } else {
            let targetId: number
            if (editorMode.kind === 'edit-draft') {
              await policyApi.updateVersion(editorMode.version.id, {
                ...values,
                effectiveFrom,
                reason: reason.trim(),
                rowVersion: editorMode.version.rowVersion,
              })
              targetId = editorMode.version.id
            } else {
              targetId = await policyApi.createDraft({
                ...values,
                effectiveFrom,
                reason: reason.trim(),
              })
            }
            await policyApi.publishVersion(targetId)
            message.success('Đã phát hành lịch thay đổi quy định và gửi thông báo!')
          }
          invalidatePublicPolicyCache()
          await Promise.all([loadVersions(), refreshPublic()])
          resetToNewDraft()
        } catch (err) {
          message.error(getErrorMessage(err, 'Không thể phát hành quy định'))
        } finally {
          setSubmitting(false)
        }
      },
    })
  }

  const handlePublishExistingDraft = (v: PolicyVersionSummaryDto) => {
    Modal.confirm({
      title: `Phát hành bản nháp v${v.versionNumber}?`,
      content: (
        <div>
          <p>
            Ngày hiệu lực: <strong>{formatDate(v.effectiveFrom)}</strong>
          </p>
          <p style={{ marginBottom: 0 }}>
            Sau khi phát hành, thông báo sẽ được gửi tới toàn bộ độc giả và nhân viên đang hoạt động.
          </p>
        </div>
      ),
      okText: 'Phát hành',
      cancelText: 'Đóng',
      okButtonProps: { style: primaryButtonStyle },
      onOk: async () => {
        try {
          await policyApi.publishVersion(v.id)
          message.success(`Đã phát hành phiên bản v${v.versionNumber}.`)
          invalidatePublicPolicyCache()
          await Promise.all([loadVersions(), refreshPublic()])
        } catch (err) {
          message.error(getErrorMessage(err, 'Không thể phát hành bản nháp'))
        }
      },
    })
  }

  const handleDeleteDraft = async (v: PolicyVersionSummaryDto) => {
    try {
      await policyApi.deleteDraft(v.id)
      message.success(`Đã xóa bản nháp v${v.versionNumber}.`)
      if (editorMode.kind === 'edit-draft' && editorMode.version.id === v.id) {
        resetToNewDraft()
      }
      await loadVersions()
    } catch (err) {
      message.error(getErrorMessage(err, 'Không thể xóa bản nháp'))
    }
  }

  const handleConfirmCancel = async () => {
    if (!cancelTarget) return
    if (!cancelReason.trim()) {
      message.warning('Vui lòng nhập lý do hủy lịch.')
      return
    }
    try {
      setCancelling(true)
      await policyApi.cancelVersion(cancelTarget.id, { cancelReason: cancelReason.trim() })
      message.success(`Đã hủy lịch thay đổi v${cancelTarget.versionNumber}.`)
      setCancelTarget(null)
      setCancelReason('')
      if (editorMode.kind === 'edit-scheduled' && editorMode.version.id === cancelTarget.id) {
        resetToNewDraft()
      }
      invalidatePublicPolicyCache()
      await Promise.all([loadVersions(), refreshPublic()])
    } catch (err) {
      message.error(getErrorMessage(err, 'Không thể hủy phiên bản'))
    } finally {
      setCancelling(false)
    }
  }

  const currentSim = useMemo(
    () => simulateFine(previewBookValue, previewDays, activePolicy.fineDailyRate, activePolicy.fineCapMultiplier),
    [previewBookValue, previewDays, activePolicy.fineDailyRate, activePolicy.fineCapMultiplier]
  )

  const draftSim = useMemo(
    () => simulateFine(previewBookValue, previewDays, values.fineDailyRate, values.fineCapMultiplier),
    [previewBookValue, previewDays, values.fineDailyRate, values.fineCapMultiplier]
  )

  const splitExampleSim = useMemo(() => {
    const oldDays = Math.floor(Math.max(0, previewDays) / 2)
    const newDays = Math.max(0, Math.floor(previewDays)) - oldDays
    const raw = oldDays * activePolicy.fineDailyRate + newDays * values.fineDailyRate
    const capAmount = previewBookValue > 0 ? Math.round(previewBookValue * values.fineCapMultiplier) : null
    const final = capAmount !== null ? Math.min(raw, capAmount) : raw
    return { oldDays, newDays, raw, final, capAmount }
  }, [previewBookValue, previewDays, activePolicy.fineDailyRate, values.fineDailyRate, values.fineCapMultiplier])

  const columns: ColumnsType<PolicyVersionSummaryDto> = [
    {
      title: 'Phiên bản',
      dataIndex: 'versionNumber',
      key: 'versionNumber',
      width: 95,
      render: (num: number) => <Tag color="geekblue">v{num}</Tag>,
    },
    {
      title: 'Ngày hiệu lực',
      dataIndex: 'effectiveFrom',
      key: 'effectiveFrom',
      width: 125,
      render: (d: string) => <strong>{formatDate(d)}</strong>,
    },
    {
      title: 'Trạng thái',
      dataIndex: 'displayStatus',
      key: 'displayStatus',
      width: 140,
      render: (status: string) => <Tag color={DISPLAY_STATUS_COLOR[status] || 'default'}>{status}</Tag>,
    },
    {
      title: 'Thay đổi so với trước',
      dataIndex: 'changes',
      key: 'changes',
      render: (changes: PolicyVersionSummaryDto['changes']) =>
        !changes || changes.length === 0 ? (
          <span style={mutedText12Style}>Không có thay đổi / Khởi tạo</span>
        ) : (
          <div style={{ display: 'flex', flexDirection: 'column', gap: 2, fontSize: 12.5 }}>
            {changes.map((c) => (
              <div key={c.key}>
                <span>{c.displayName}: </span>
                <Text type="secondary">{c.oldValue}</Text> → <Text strong>{c.newValue}</Text>
                {c.unit && c.key !== 'FineDailyRate' && c.key !== 'FineCapMultiplier' ? ` ${c.unit}` : ''}
              </div>
            ))}
          </div>
        ),
    },
    {
      title: 'Lý do & Thời gian',
      key: 'reason',
      render: (_, r) => (
        <div style={{ fontSize: 12.5 }}>
          <div>{r.reason}</div>
          {r.cancelReason && (
            <div style={{ color: 'var(--destructive)', marginTop: 2 }}>
              Lý do hủy: {r.cancelReason}
            </div>
          )}
          <div style={mutedText12Style}>Tạo lúc {formatDateTime(r.createdAt)}</div>
        </div>
      ),
    },
    ...(isAdmin
      ? [
          {
            title: 'Hành động',
            key: 'actions',
            width: 210,
            render: (_: unknown, r: PolicyVersionSummaryDto) => (
              <Space size={4} wrap>
                {(r.status === 'Draft' || canEditScheduled(r)) && (
                  <Button size="small" icon={<EditOutlined />} onClick={() => startEditVersion(r)} style={radiusStyle}>
                    Sửa
                  </Button>
                )}
                {r.status === 'Draft' && (
                  <>
                    <Button
                      size="small"
                      type="primary"
                      icon={<SendOutlined />}
                      onClick={() => handlePublishExistingDraft(r)}
                      style={primaryButtonStyle}
                    >
                      Phát hành
                    </Button>
                    <Popconfirm
                      title={`Xóa bản nháp v${r.versionNumber}?`}
                      onConfirm={() => handleDeleteDraft(r)}
                      okText="Xóa"
                      cancelText="Hủy"
                    >
                      <Button size="small" danger icon={<DeleteOutlined />} style={radiusStyle}>
                        Xóa
                      </Button>
                    </Popconfirm>
                  </>
                )}
                {canCancelScheduled(r) && (
                  <Button
                    size="small"
                    danger
                    icon={<CloseCircleOutlined />}
                    onClick={() => {
                      setCancelTarget(r)
                      setCancelReason('')
                    }}
                    style={radiusStyle}
                  >
                    Hủy lịch
                  </Button>
                )}
                {r.status !== 'Draft' && (
                  <Button
                    size="small"
                    icon={<CopyOutlined />}
                    onClick={() => {
                      resetToNewDraft(extractPolicyValues(r))
                      setReason(`Sao chép tham số từ phiên bản v${r.versionNumber}`)
                      setActiveTab('config')
                    }}
                    style={radiusStyle}
                  >
                    Sao chép
                  </Button>
                )}
              </Space>
            ),
          },
        ]
      : []),
  ]

  if (loading && versions.length === 0) {
    return <LoadingState tip="Đang tải cấu hình quy định thư viện..." />
  }

  const upcomingVersion = versions.find((v) => v.displayStatus === 'Đã lên lịch')

  return (
    <div>
      <PageHeader
        title="Quy Định & Tham Số Thư Viện"
        subtitle={
          isAdmin
            ? 'Cấu hình hạn mức mượn trả, đặt mượn, tính phạt theo ngày hiệu lực và theo dõi lịch sử thay đổi'
            : 'Xem các quy định đang áp dụng và lịch trình thay đổi quy định của thư viện (chế độ chỉ đọc)'
        }
        breadcrumbs={[{ title: 'Quản trị', href: '/admin/dashboard' }, { title: 'Quy định thư viện' }]}
        extra={
          <Space>
            <Button icon={<ReloadOutlined />} onClick={() => void loadVersions()} style={radiusStyle}>
              Làm mới
            </Button>
            {isAdmin && editorMode.kind !== 'new-draft' && (
              <Button icon={<PlusOutlined />} onClick={() => resetToNewDraft()} style={radiusStyle}>
                Tạo bản nháp mới
              </Button>
            )}
          </Space>
        }
      />

      {!isAdmin && (
        <Alert
          type="info"
          showIcon
          title="Chế độ chỉ xem dành cho Thủ thư"
          description="Bạn có thể xem quy định hiện hành, lịch thay đổi sắp áp dụng và lịch sử phiên bản. Chỉ Quản trị viên (Admin) mới có quyền tạo, sửa hoặc phát hành quy định."
          style={{ marginBottom: 'var(--sp-4)', borderRadius: 'var(--radius)' }}
        />
      )}

      {/* Tóm tắt quy định hiện hành & lịch sắp tới */}
      <Row gutter={[16, 16]} style={{ marginBottom: 'var(--sp-4)' }}>
        <Col xs={24} lg={upcoming ? 12 : 24}>
          <Card size="small" style={cardStyle}>
            <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
              <Space>
                <CheckCircleOutlined style={{ color: '#2b6a4b' }} />
                <span style={strongTextStyle}>Đang áp dụng (Phiên bản v{activePolicy.versionNumber})</span>
              </Space>
              <Tag color="green">Hiệu lực từ {formatDate(activePolicy.effectiveFrom)}</Tag>
            </div>
            <Descriptions size="small" column={{ xs: 1, sm: 2, md: 3 }}>
              <Descriptions.Item label="Mượn tối đa">{activePolicy.maxActiveLoans} cuốn</Descriptions.Item>
              <Descriptions.Item label="Hạn mượn chuẩn">{activePolicy.standardLoanDays} ngày</Descriptions.Item>
              <Descriptions.Item label="Gia hạn">
                {activePolicy.maxRenewals} lần (+{activePolicy.renewalExtensionDays} ngày)
              </Descriptions.Item>
              <Descriptions.Item label="Giữ đặt mượn">
                {activePolicy.reservationHoldHours}h / chuyển lượt {activePolicy.reservationHandoverHoldHours}h
              </Descriptions.Item>
              <Descriptions.Item label="Phạt quá hạn">
                {formatCurrency(activePolicy.fineDailyRate)}/ngày (trần {activePolicy.fineCapMultiplier}x)
              </Descriptions.Item>
              <Descriptions.Item label="Thanh toán / Ân hạn">
                {activePolicy.finePaymentDueDays} ngày / {activePolicy.fineGraceDays} ngày
              </Descriptions.Item>
            </Descriptions>
          </Card>
        </Col>

        {upcoming && (
          <Col xs={24} lg={12}>
            <Card size="small" style={{ ...cardStyle, borderColor: '#91caff', background: '#f0f7ff' }}>
              <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', marginBottom: 8 }}>
                <Space>
                  <HistoryOutlined style={{ color: '#1677ff' }} />
                  <span style={strongTextStyle}>Lịch thay đổi sắp áp dụng (v{upcoming.versionNumber})</span>
                </Space>
                <Space>
                  <Tag color="blue">Từ {formatDate(upcoming.effectiveFrom)}</Tag>
                  {upcomingVersion && canEditScheduled(upcomingVersion) && (
                    <Button size="small" onClick={() => startEditVersion(upcomingVersion)}>
                      Sửa lịch
                    </Button>
                  )}
                </Space>
              </div>
              <div style={{ fontSize: 13 }}>
                {upcoming.changes.map((c) => (
                  <div key={c.key}>
                    • {c.displayName}: <strong>{c.oldValue}</strong> → <strong>{c.newValue}</strong>
                    {c.unit && c.key !== 'FineDailyRate' && c.key !== 'FineCapMultiplier' ? ` ${c.unit}` : ''}
                  </div>
                ))}
              </div>
            </Card>
          </Col>
        )}
      </Row>

      <Tabs
        activeKey={activeTab}
        onChange={setActiveTab}
        items={[
          {
            key: 'config',
            label: (
              <span>
                <SettingOutlined /> {isAdmin ? 'Cấu hình & Lập lịch' : 'Chi tiết quy định'}
              </span>
            ),
            children: (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 'var(--sp-4)' }}>
                {isAdmin && (
                  <Card style={cardStyle}>
                    <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'center', flexWrap: 'wrap', gap: 12 }}>
                      <div>
                        <div style={strongTextStyle}>
                          {editorMode.kind === 'new-draft' && 'Soạn bản nháp quy định mới'}
                          {editorMode.kind === 'edit-draft' && `Đang chỉnh sửa Bản nháp v${editorMode.version.versionNumber}`}
                          {editorMode.kind === 'edit-scheduled' &&
                            `Đang chỉnh sửa Lịch thay đổi v${editorMode.version.versionNumber}`}
                        </div>
                        <div style={mutedText12Style}>
                          Bản nháp có thể lưu tự do chưa gửi thông báo. Khi phát hành, ngày hiệu lực phải từ{' '}
                          <strong>{formatDate(minPublishDate)}</strong> trở đi (cách hôm nay tối thiểu {MIN_NOTICE_DAYS} ngày).
                        </div>
                      </div>
                      <Button
                        icon={<UndoOutlined />}
                        onClick={() => setValues(extractPolicyValues(DEFAULT_LIBRARY_POLICY))}
                        style={radiusStyle}
                      >
                        Khôi phục mặc định
                      </Button>
                    </div>

                    <Divider style={{ margin: '12px 0' }} />

                    <Row gutter={[16, 12]}>
                      <Col xs={24} md={8}>
                        <div style={{ marginBottom: 4, fontWeight: 600, fontSize: 13 }}>Ngày bắt đầu hiệu lực</div>
                        <DatePicker
                          value={dayjs(effectiveFrom)}
                          format="DD/MM/YYYY"
                          allowClear={false}
                          style={{ width: '100%' }}
                          onChange={(d) => {
                            if (d) setEffectiveFrom(d.format('YYYY-MM-DD'))
                          }}
                        />
                      </Col>
                      <Col xs={24} md={16}>
                        <div style={{ marginBottom: 4, fontWeight: 600, fontSize: 13 }}>
                          Lý do thay đổi <span style={{ color: 'var(--destructive)' }}>*</span>
                        </div>
                        <Input
                          value={reason}
                          maxLength={500}
                          showCount
                          placeholder="Ví dụ: Điều chỉnh mức phạt quá hạn và thời hạn mượn học kỳ mới..."
                          onChange={(e) => setReason(e.target.value)}
                        />
                      </Col>
                    </Row>

                    {validationErrors.length > 0 && (
                      <Alert
                        type="error"
                        showIcon
                        style={{ marginTop: 12, borderRadius: 'var(--radius)' }}
                        title="Tham số chưa hợp lệ"
                        description={
                          <ul style={{ margin: 0, paddingLeft: 18 }}>
                            {validationErrors.map((err, idx) => (
                              <li key={idx}>{err}</li>
                            ))}
                          </ul>
                        }
                      />
                    )}
                  </Card>
                )}

                {(Object.keys(POLICY_PARAMETER_GROUPS) as PolicyParameterGroup[]).map((groupKey) => {
                  const groupMeta = POLICY_PARAMETER_GROUPS[groupKey]
                  const params = POLICY_PARAMETERS.filter((p) => p.group === groupKey)
                  return (
                    <Card key={groupKey} title={groupMeta.title} style={cardStyle}>
                      <div style={{ ...mutedText12Style, marginBottom: 14 }}>{groupMeta.subtitle}</div>
                      <Row gutter={[16, 16]}>
                        {params.map((p) => {
                          const currentVal = activePolicy[p.key]
                          const editVal = isAdmin ? values[p.key] : currentVal
                          const changed = isAdmin && editVal !== currentVal
                          return (
                            <Col xs={24} md={12} key={p.key}>
                              <div
                                style={{
                                  padding: 12,
                                  borderRadius: 'var(--radius)',
                                  border: changed ? '1px solid var(--primary)' : '1px solid var(--border)',
                                  background: changed ? 'rgba(31, 58, 46, 0.03)' : 'var(--card)',
                                  height: '100%',
                                  display: 'flex',
                                  flexDirection: 'column',
                                  justifyContent: 'space-between',
                                  gap: 8,
                                }}
                              >
                                <div style={{ display: 'flex', justifyContent: 'space-between', gap: 8, alignItems: 'flex-start' }}>
                                  <div>
                                    <div style={strongTextStyle}>{p.label}</div>
                                    <div style={mutedText12Style}>{p.description}</div>
                                  </div>
                                  {changed && <Tag color="blue">Đã sửa</Tag>}
                                </div>

                                <div style={{ display: 'flex', alignItems: 'center', gap: 8, flexWrap: 'wrap' }}>
                                  {isAdmin ? (
                                    <InputNumber
                                      value={editVal}
                                      min={p.min}
                                      max={p.max}
                                      step={p.step}
                                      style={{ width: 160 }}
                                      addonAfter={p.unit}
                                      onChange={(v) => {
                                        if (typeof v === 'number') {
                                          setValues((prev) => ({ ...prev, [p.key]: v }))
                                        }
                                      }}
                                    />
                                  ) : (
                                    <Tag color="green" style={{ fontSize: 14, padding: '4px 10px' }}>
                                      {formatParamValue(p.key, currentVal, p.unit)}
                                    </Tag>
                                  )}
                                  <span style={mutedText12Style}>
                                    Hiện hành: <strong>{formatParamValue(p.key, currentVal, p.unit)}</strong> • Mặc định:{' '}
                                    {formatParamValue(p.key, p.defaultValue, p.unit)} • Khoảng: {p.min}–{p.max}
                                  </span>
                                </div>

                                <div style={{ fontSize: 12, color: 'var(--primary)' }}>
                                  <strong>Cách áp dụng:</strong> {p.applyNote}
                                </div>
                              </div>
                            </Col>
                          )
                        })}
                      </Row>
                    </Card>
                  )
                })}

                {/* Xem trước tác động tính phạt */}
                <Card title="Xem trước tác động tính tiền phạt" style={cardStyle}>
                  <Row gutter={[16, 16]} align="middle">
                    <Col xs={24} sm={12} md={6}>
                      <div style={{ marginBottom: 4, fontSize: 13, fontWeight: 600 }}>Giá trị sách (đ)</div>
                      <InputNumber
                        value={previewBookValue}
                        min={0}
                        step={10000}
                        style={{ width: '100%' }}
                        onChange={(v) => setPreviewBookValue(Number(v ?? 0))}
                      />
                    </Col>
                    <Col xs={24} sm={12} md={6}>
                      <div style={{ marginBottom: 4, fontSize: 13, fontWeight: 600 }}>Số ngày quá hạn</div>
                      <InputNumber
                        value={previewDays}
                        min={1}
                        max={365}
                        style={{ width: '100%' }}
                        onChange={(v) => setPreviewDays(Number(v ?? 1))}
                      />
                    </Col>
                    <Col xs={24} md={12}>
                      <div style={{ display: 'flex', flexDirection: 'column', gap: 6, fontSize: 13 }}>
                        <div>
                          Theo quy định <strong>hiện hành</strong>: <strong>{formatCurrency(currentSim.final)}</strong>
                          {currentSim.capped && currentSim.capAmount !== null && (
                            <Tag color="red" style={{ marginLeft: 8 }}>
                              Chạm trần {formatCurrency(currentSim.capAmount)}
                            </Tag>
                          )}
                        </div>
                        {isAdmin && (
                          <>
                            <div>
                              Theo cấu hình <strong>đang soạn</strong>: <strong style={{ color: 'var(--primary)' }}>{formatCurrency(draftSim.final)}</strong>
                              {draftSim.capped && draftSim.capAmount !== null && (
                                <Tag color="red" style={{ marginLeft: 8 }}>
                                  Chạm trần {formatCurrency(draftSim.capAmount)}
                                </Tag>
                              )}
                            </div>
                            <div style={mutedText12Style}>
                              Nếu chuyển tiếp ({splitExampleSim.oldDays} ngày mức cũ + {splitExampleSim.newDays} ngày mức mới):{' '}
                              <strong>{formatCurrency(splitExampleSim.final)}</strong>
                            </div>
                          </>
                        )}
                      </div>
                    </Col>
                  </Row>
                </Card>

                {isAdmin && (
                  <Card style={cardStyle}>
                    <div style={{ display: 'flex', justifyContent: 'flex-end', gap: 12, flexWrap: 'wrap' }}>
                      {editorMode.kind !== 'edit-scheduled' && (
                        <Button
                          size="large"
                          loading={submitting}
                          disabled={validationErrors.length > 0}
                          onClick={() => void handleSaveDraft()}
                          style={radiusStyle}
                        >
                          {editorMode.kind === 'edit-draft' ? 'Cập nhật bản nháp' : 'Lưu bản nháp'}
                        </Button>
                      )}
                      <Button
                        type="primary"
                        size="large"
                        icon={<SendOutlined />}
                        loading={submitting}
                        disabled={validationErrors.length > 0}
                        onClick={handlePublishCurrentEditor}
                        style={primaryButtonStyle}
                      >
                        {editorMode.kind === 'edit-scheduled' ? 'Cập nhật lịch thay đổi' : 'Lưu & Phát hành'}
                      </Button>
                    </div>
                  </Card>
                )}
              </div>
            ),
          },
          {
            key: 'history',
            label: (
              <span>
                <HistoryOutlined /> Lịch sử phiên bản ({versions.length})
              </span>
            ),
            children: (
              <Card style={cardStyle}>
                <Table
                  columns={columns}
                  dataSource={versions}
                  rowKey="id"
                  loading={loading}
                  pagination={{ pageSize: 10 }}
                  scroll={{ x: 960 }}
                />
              </Card>
            ),
          },
        ]}
      />

      <Modal
        title={`Hủy lịch thay đổi phiên bản v${cancelTarget?.versionNumber ?? ''}`}
        open={cancelTarget !== null}
        onOk={() => void handleConfirmCancel()}
        confirmLoading={cancelling}
        onCancel={() => {
          setCancelTarget(null)
          setCancelReason('')
        }}
        okText="Xác nhận hủy lịch"
        cancelText="Đóng"
        okButtonProps={{ danger: true, style: radiusStyle }}
        cancelButtonProps={{ style: radiusStyle }}
      >
        <p>
          Phiên bản dự kiến áp dụng từ <strong>{formatDate(cancelTarget?.effectiveFrom)}</strong> sẽ bị hủy và thông báo tới người dùng.
        </p>
        <Input.TextArea
          rows={3}
          maxLength={500}
          showCount
          value={cancelReason}
          onChange={(e) => setCancelReason(e.target.value)}
          placeholder="Nhập lý do hủy lịch thay đổi..."
        />
      </Modal>
    </div>
  )
}

