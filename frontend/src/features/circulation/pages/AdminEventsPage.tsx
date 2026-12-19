import React, { useCallback, useEffect, useState } from 'react'
import {
  Button,
  DatePicker,
  Drawer,
  Form,
  Input,
  Modal,
  Popconfirm,
  Select,
  Space,
  Switch,
  Table,
  Tag,
  message,
} from 'antd'
import { NumericInput } from '@/shared/components/NumericInput'
import type { ColumnsType } from 'antd/es/table'
import {
  CalendarOutlined,
  CheckCircleOutlined,
  DeleteOutlined,
  OrderedListOutlined,
  PlusOutlined,
  SendOutlined,
  StopOutlined,
  EditOutlined,
} from '@ant-design/icons'
import { useSearchParams } from 'react-router-dom'
import dayjs from 'dayjs'
import { catalogApi, type BookDto } from '@/features/catalog'
import { PageHeader } from '@/shared/components/PageHeader'
import { SpineTag } from '@/shared/components/SpineTag'
import { primaryButtonStyle, radiusStyle } from '@/shared/styles/ui'
import { formatDate, getErrorMessage } from '@/shared/utils/format'
import { circulationApi } from '../api'
import type { BookLaunchEventDto, EventPreOrderDto } from '../types'

interface EventBookRowInput {
  bookId: number
  maxPreOrders: number
}

export const AdminEventsPage: React.FC = () => {
  const [searchParams, setSearchParams] = useSearchParams()
  const [events, setEvents] = useState<BookLaunchEventDto[]>([])
  const [loading, setLoading] = useState(true)
  const [createOpen, setCreateOpen] = useState(false)
  const [submitting, setSubmitting] = useState(false)
  const [actionLoadingId, setActionLoadingId] = useState<number | null>(null)

  const [scheduleEvent, setScheduleEvent] = useState<BookLaunchEventDto | null>(null)
  const [scheduleSubmitting, setScheduleSubmitting] = useState(false)

  const [booksCatalog, setBooksCatalog] = useState<BookDto[]>([])
  const [selectedBooks, setSelectedBooks] = useState<EventBookRowInput[]>([])

  const [drawerEvent, setDrawerEvent] = useState<BookLaunchEventDto | null>(null)
  const [preOrders, setPreOrders] = useState<EventPreOrderDto[]>([])
  const [preOrdersLoading, setPreOrdersLoading] = useState(false)

  const [form] = Form.useForm()
  const [scheduleForm] = Form.useForm()

  const loadEvents = useCallback(async () => {
    try {
      setLoading(true)
      const data = await circulationApi.getEvents(true)
      setEvents(data)
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể tải danh sách sự kiện đặt trước'))
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    loadEvents()
  }, [loadEvents])

  const openCreateModal = useCallback(async (preselectBookId?: number) => {
    form.resetFields()
    form.setFieldsValue({ publishNow: true })
    setSelectedBooks(preselectBookId ? [{ bookId: preselectBookId, maxPreOrders: 5 }] : [])
    setCreateOpen(true)
    try {
      const res = await catalogApi.getBooks({ page: 1, pageSize: 100, includeInactive: true })
      setBooksCatalog(res.items)
    } catch {
      // ignore if catalog preload fails
    }
  }, [form])

  useEffect(() => {
    const rawId = searchParams.get('addBookId')
    if (rawId) {
      const parsed = Number(rawId)
      if (!isNaN(parsed) && parsed > 0) {
        openCreateModal(parsed)
      }
      setSearchParams({}, { replace: true })
    }
  }, [searchParams, setSearchParams, openCreateModal])

  const openScheduleModal = (ev: BookLaunchEventDto) => {
    setScheduleEvent(ev)
    scheduleForm.setFieldsValue({
      timeRange: ev.startAt && ev.endAt ? [dayjs(ev.startAt), dayjs(ev.endAt)] : undefined,
      expectedReleaseDate: ev.expectedReleaseDate ? dayjs(ev.expectedReleaseDate) : undefined,
      note: '',
    })
  }

  const handleScheduleSubmit = async () => {
    if (!scheduleEvent) return
    try {
      const values = await scheduleForm.validateFields()
      const range = values.timeRange as [dayjs.Dayjs, dayjs.Dayjs] | undefined
      setScheduleSubmitting(true)
      await circulationApi.updateEventSchedule(scheduleEvent.id, {
        startAt: range?.[0] ? range[0].toISOString() : null,
        endAt: range?.[1] ? range[1].toISOString() : null,
        expectedReleaseDate: values.expectedReleaseDate
          ? (values.expectedReleaseDate as dayjs.Dayjs).format('YYYY-MM-DD')
          : null,
        note: values.note || null,
      })
      message.success(
        scheduleEvent.status === 'Published'
          ? 'Đã cập nhật lịch sự kiện và gửi thông báo tới các bạn đọc đã đặt trước!'
          : 'Đã cập nhật lịch sự kiện.',
      )
      setScheduleEvent(null)
      await loadEvents()
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể cập nhật lịch sự kiện'))
    } finally {
      setScheduleSubmitting(false)
    }
  }

  const handleAddBookRow = (bookId: number) => {
    if (selectedBooks.some((b) => b.bookId === bookId)) {
      message.warning('Đầu sách này đã có trong danh sách sự kiện.')
      return
    }
    setSelectedBooks((prev) => [...prev, { bookId, maxPreOrders: 5 }])
  }

  const handleUpdateMaxPreOrders = (bookId: number, value: number | null) => {
    setSelectedBooks((prev) =>
      prev.map((b) => (b.bookId === bookId ? { ...b, maxPreOrders: Math.max(1, value || 1) } : b)),
    )
  }

  const handleRemoveBookRow = (bookId: number) => {
    setSelectedBooks((prev) => prev.filter((b) => b.bookId !== bookId))
  }

  const handleCreateSubmit = async () => {
    try {
      const values = await form.validateFields()
      if (selectedBooks.length === 0) {
        message.warning('Vui lòng chọn ít nhất 1 đầu sách cho sự kiện.')
        return
      }

      const range = values.timeRange as [dayjs.Dayjs, dayjs.Dayjs] | undefined
      setSubmitting(true)
      await circulationApi.createEvent({
        title: values.title,
        description: values.description,
        startAt: range?.[0] ? range[0].toISOString() : null,
        endAt: range?.[1] ? range[1].toISOString() : null,
        expectedReleaseDate: values.expectedReleaseDate
          ? (values.expectedReleaseDate as dayjs.Dayjs).format('YYYY-MM-DD')
          : null,
        publishNow: Boolean(values.publishNow),
        books: selectedBooks,
      })

      message.success(
        values.publishNow
          ? 'Đã tạo & công bố sự kiện! Thông báo đã được gửi đến toàn bộ bạn đọc đang hoạt động.'
          : 'Đã lưu sự kiện ở trạng thái Nháp.',
      )
      setCreateOpen(false)
      await loadEvents()
    } catch (err: unknown) {
      if (err && typeof err === 'object' && 'errorFields' in err) return
      message.error(getErrorMessage(err, 'Không thể tạo sự kiện đặt trước'))
    } finally {
      setSubmitting(false)
    }
  }

  const handlePublish = async (id: number) => {
    try {
      setActionLoadingId(id)
      await circulationApi.publishEvent(id)
      message.success('Đã công bố sự kiện và gửi thông báo tới tất cả bạn đọc!')
      await loadEvents()
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể công bố sự kiện'))
    } finally {
      setActionLoadingId(null)
    }
  }

  const handleClose = async (id: number) => {
    try {
      setActionLoadingId(id)
      await circulationApi.closeEvent(id)
      message.success('Đã đóng sự kiện đặt trước.')
      await loadEvents()
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể đóng sự kiện'))
    } finally {
      setActionLoadingId(null)
    }
  }

  const handleOpenQueue = async (ev: BookLaunchEventDto) => {
    setDrawerEvent(ev)
    setPreOrders([])
    try {
      setPreOrdersLoading(true)
      const list = await circulationApi.getEventPreOrders(ev.id)
      setPreOrders(list)
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể tải danh sách FIFO'))
    } finally {
      setPreOrdersLoading(false)
    }
  }

  const columns: ColumnsType<BookLaunchEventDto> = [
    {
      title: 'Sự kiện đặt trước',
      key: 'title',
      render: (_, r) => (
        <div>
          <div style={{ fontWeight: 600, color: 'var(--foreground)' }}>{r.title}</div>
          {r.description && (
            <div style={{ fontSize: 12, color: 'var(--muted-foreground)', marginTop: 2 }}>{r.description}</div>
          )}
        </div>
      ),
    },
    {
      title: 'Sách & Suất đặt trước',
      key: 'books',
      render: (_, r) => (
        <Space direction="vertical" size={4}>
          {r.books.map((b) => (
            <div key={b.id} style={{ fontSize: 13 }}>
              <strong>{b.bookTitle}</strong>{' '}
              <Tag color={b.remainingSlots > 0 ? 'blue' : 'default'}>
                {b.currentPreOrders}/{b.maxPreOrders} suất
              </Tag>
            </div>
          ))}
        </Space>
      ),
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
      width: 140,
      render: (status: string) => {
        if (status === 'Published') return <SpineTag variant="warning">Đang mở</SpineTag>
        if (status === 'Draft') return <SpineTag variant="neutral">Nháp</SpineTag>
        if (status === 'Closed') return <SpineTag variant="primary">Đã đóng</SpineTag>
        return <SpineTag variant="danger">{status}</SpineTag>
      },
    },
    {
      title: 'Thao tác',
      key: 'actions',
      width: 260,
      render: (_, r) => {
        const busy = actionLoadingId === r.id
        return (
          <Space size="small" wrap>
            <Button
              size="small"
              icon={<OrderedListOutlined />}
              onClick={() => handleOpenQueue(r)}
              style={radiusStyle}
            >
              Hàng chờ FIFO
            </Button>
            {(r.status === 'Draft' || r.status === 'Published') && (
              <Button
                size="small"
                icon={<EditOutlined />}
                onClick={() => openScheduleModal(r)}
                style={radiusStyle}
              >
                Đổi lịch
              </Button>
            )}
            {r.status === 'Draft' && (
              <Popconfirm
                title="Công bố sự kiện này?"
                description="Hệ thống sẽ gửi thông báo đến toàn bộ tài khoản Reader đang hoạt động."
                onConfirm={() => handlePublish(r.id)}
                okText="Công bố"
                cancelText="Hủy"
              >
                <Button
                  type="primary"
                  size="small"
                  icon={<SendOutlined />}
                  loading={busy}
                  style={primaryButtonStyle}
                >
                  Công bố
                </Button>
              </Popconfirm>
            )}
            {r.status === 'Published' && (
              <Popconfirm
                title="Đóng sự kiện đặt trước?"
                description="Bạn đọc sẽ không thể đăng ký thêm trong sự kiện này."
                onConfirm={() => handleClose(r.id)}
                okText="Đóng"
                cancelText="Hủy"
                okButtonProps={{ danger: true }}
              >
                <Button danger size="small" icon={<StopOutlined />} loading={busy} style={radiusStyle}>
                  Đóng
                </Button>
              </Popconfirm>
            )}
          </Space>
        )
      },
    },
  ]

  const queueColumns: ColumnsType<EventPreOrderDto> = [
    {
      title: 'Đầu sách',
      dataIndex: 'bookTitle',
      key: 'bookTitle',
    },
    {
      title: 'Thứ tự FIFO',
      dataIndex: 'queuePosition',
      key: 'queuePosition',
      width: 110,
      render: (pos: number, record) =>
        record.status === 'Waiting' ? <Tag color="gold">#{pos}</Tag> : '—',
    },
    {
      title: 'Bạn đọc',
      dataIndex: 'readerName',
      key: 'readerName',
      render: (name: string) => <strong>{name}</strong>,
    },
    {
      title: 'Thời điểm đăng ký',
      dataIndex: 'createdAt',
      key: 'createdAt',
      width: 150,
      render: (d: string) => dayjs(d).format('DD/MM/YYYY HH:mm'),
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      width: 160,
      render: (status: string, r) => {
        if (status === 'Waiting') return <SpineTag variant="primary">Đang chờ sách</SpineTag>
        if (status === 'Converted') {
          return (
            <SpineTag variant="warning">
              <CheckCircleOutlined /> Đã chuyển đặt mượn #{r.reservationId}
            </SpineTag>
          )
        }
        if (status === 'Cancelled') return <SpineTag variant="neutral">Đã hủy</SpineTag>
        return <SpineTag variant="danger">{status}</SpineTag>
      },
    },
  ]

  return (
    <div>
      <PageHeader
        title="Sự Kiện Đặt Trước Sách Mới"
        subtitle="Tạo sự kiện sách mới, giới hạn số lượng đặt trước theo đầu sách và theo dõi hàng chờ FIFO"
        breadcrumbs={[
          { title: 'Quản trị', href: '/admin/dashboard' },
          { title: 'Sự kiện đặt trước' },
        ]}
        extra={
          <Button type="primary" icon={<PlusOutlined />} onClick={() => openCreateModal()} style={primaryButtonStyle}>
            Tạo sự kiện mới
          </Button>
        }
      />

      <Table
        columns={columns}
        dataSource={events}
        rowKey="id"
        loading={loading}
        bordered
        pagination={{ pageSize: 10 }}
        style={{
          background: 'var(--card)',
          borderRadius: 'var(--radius)',
          border: '1px solid var(--border)',
        }}
      />

      <Modal
        title="Tạo Sự Kiện Đặt Trước Sách Mới"
        open={createOpen}
        onOk={handleCreateSubmit}
        onCancel={() => setCreateOpen(false)}
        confirmLoading={submitting}
        okText="Tạo sự kiện"
        cancelText="Hủy"
        width={700}
      >
        <Form form={form} layout="vertical" style={{ marginTop: 12 }}>
          <Form.Item
            name="title"
            label="Tiêu đề sự kiện"
            rules={[{ required: true, message: 'Vui lòng nhập tiêu đề sự kiện' }]}
          >
            <Input placeholder="Ví dụ: Tuần lễ Sách Công Nghệ Mới Tháng 12" />
          </Form.Item>

          <Form.Item name="description" label="Mô tả chi tiết">
            <Input.TextArea rows={3} placeholder="Thông tin giới thiệu bộ sách mới và lưu ý cho bạn đọc..." />
          </Form.Item>

          <Space style={{ width: '100%' }} size="middle" wrap>
            <Form.Item name="timeRange" label="Thời gian mở đăng ký (tùy chọn)">
              <DatePicker.RangePicker showTime format="DD/MM/YYYY HH:mm" />
            </Form.Item>
            <Form.Item name="expectedReleaseDate" label="Ngày dự kiến sách về kho">
              <DatePicker format="DD/MM/YYYY" prefix={<CalendarOutlined />} />
            </Form.Item>
          </Space>

          <Form.Item label="Chọn đầu sách & giới hạn số suất đặt trước">
            <Select
              showSearch
              placeholder="Tìm và thêm đầu sách vào sự kiện..."
              optionFilterProp="label"
              value={null}
              onChange={(val: number) => handleAddBookRow(val)}
              options={booksCatalog.map((b) => ({
                value: Number(b.id),
                label: `${b.title} (${b.authors || 'Chưa rõ tác giả'})`,
              }))}
              style={{ width: '100%', marginBottom: 12 }}
            />

            {selectedBooks.length > 0 && (
              <div style={{ display: 'flex', flexDirection: 'column', gap: 8 }}>
                {selectedBooks.map((item) => {
                  const book = booksCatalog.find((b) => Number(b.id) === item.bookId)
                  return (
                    <div
                      key={item.bookId}
                      style={{
                        display: 'flex',
                        alignItems: 'center',
                        justifyContent: 'space-between',
                        gap: 12,
                        padding: '8px 12px',
                        border: '1px solid var(--border)',
                        borderRadius: 'var(--radius-sm)',
                        background: 'var(--muted)',
                      }}
                    >
                      <span style={{ fontWeight: 500, flex: 1 }}>
                        {book ? book.title : `Sách #${item.bookId}`}
                      </span>
                      <Space>
                        <span style={{ fontSize: 12, color: 'var(--muted-foreground)' }}>Giới hạn suất:</span>
                        <NumericInput
                          maxLength={3}
                          value={item.maxPreOrders}
                          onChange={(v) => handleUpdateMaxPreOrders(item.bookId, v)}
                          style={{ width: 90 }}
                        />
                        <Button
                          danger
                          size="small"
                          icon={<DeleteOutlined />}
                          onClick={() => handleRemoveBookRow(item.bookId)}
                        />
                      </Space>
                    </div>
                  )
                })}
              </div>
            )}
          </Form.Item>

          <Form.Item name="publishNow" label="Công bố ngay & gửi thông báo tới tất cả bạn đọc" valuePropName="checked">
            <Switch />
          </Form.Item>
        </Form>
      </Modal>

      <Drawer
        title={drawerEvent ? `Hàng chờ FIFO — ${drawerEvent.title}` : 'Hàng chờ FIFO'}
        open={Boolean(drawerEvent)}
        onClose={() => setDrawerEvent(null)}
        width={760}
      >
        <Table
          columns={queueColumns}
          dataSource={preOrders}
          rowKey="id"
          loading={preOrdersLoading}
          bordered
          pagination={{ pageSize: 10 }}
          locale={{ emptyText: 'Chưa có bạn đọc nào đăng ký đặt trước trong sự kiện này.' }}
        />
      </Drawer>

      <Modal
        title={scheduleEvent ? `Đổi lịch sự kiện — ${scheduleEvent.title}` : 'Đổi lịch sự kiện'}
        open={Boolean(scheduleEvent)}
        onOk={handleScheduleSubmit}
        onCancel={() => setScheduleEvent(null)}
        confirmLoading={scheduleSubmitting}
        okText="Lưu thay đổi & Thông báo"
        cancelText="Hủy"
      >
        <Form form={scheduleForm} layout="vertical" style={{ marginTop: 12 }}>
          <Form.Item name="timeRange" label="Thời gian mở đăng ký">
            <DatePicker.RangePicker showTime format="DD/MM/YYYY HH:mm" style={{ width: '100%' }} />
          </Form.Item>
          <Form.Item name="expectedReleaseDate" label="Ngày dự kiến sách về kho mới">
            <DatePicker format="DD/MM/YYYY" style={{ width: '100%' }} />
          </Form.Item>
          <Form.Item name="note" label="Lý do / Ghi chú gửi bạn đọc">
            <Input.TextArea rows={3} placeholder="Ví dụ: Sách về trễ hơn dự kiến 3 ngày do vận chuyển..." />
          </Form.Item>
        </Form>
      </Modal>
    </div>
  )
}

