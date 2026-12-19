import React, { useCallback, useEffect, useState } from 'react'
import { Alert, Button, Card, Col, Empty, Popconfirm, Row, Space, Tag, message } from 'antd'
import { CalendarOutlined, CheckCircleOutlined, ClockCircleOutlined, BookOutlined } from '@ant-design/icons'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '@/features/identity'
import { LoadingState } from '@/shared/components/LoadingState'
import { PageHeader } from '@/shared/components/PageHeader'
import { SpineTag } from '@/shared/components/SpineTag'
import { primaryButtonStyle, radiusStyle } from '@/shared/styles/ui'
import { formatDate, getErrorMessage } from '@/shared/utils/format'
import { circulationApi } from '../api'
import { CirculationRestrictionBanner } from '../components/CirculationRestrictionBanner'
import type { BookLaunchEventDto, EventBookItemDto } from '../types'

export const EventsPage: React.FC = () => {
  const navigate = useNavigate()
  const { isAuthenticated, user } = useAuth()
  const [events, setEvents] = useState<BookLaunchEventDto[]>([])
  const [loading, setLoading] = useState(true)
  const [busyBookKey, setBusyBookKey] = useState<string | null>(null)
  const [errorBanner, setErrorBanner] = useState<string | null>(null)

  const loadEvents = useCallback(async () => {
    try {
      setLoading(true)
      const data = await circulationApi.getEvents(false)
      setEvents(data)
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể tải danh sách sự kiện sách mới'))
    } finally {
      setLoading(false)
    }
  }, [])

  useEffect(() => {
    loadEvents()
  }, [loadEvents])

  const handlePreOrder = async (eventId: number, book: EventBookItemDto) => {
    if (!isAuthenticated) {
      message.info('Vui lòng đăng nhập để đăng ký đặt trước sách mới.')
      navigate('/login')
      return
    }

    const key = `${eventId}-${book.bookId}`
    try {
      setBusyBookKey(key)
      setErrorBanner(null)
      await circulationApi.createPreOrder(eventId, book.bookId)
      message.success(`Đã đăng ký đặt trước cuốn "${book.bookTitle}" thành công!`)
      await loadEvents()
    } catch (err: unknown) {
      const msg = getErrorMessage(err, 'Không thể đăng ký đặt trước')
      setErrorBanner(msg)
      message.error(msg)
    } finally {
      setBusyBookKey(null)
    }
  }

  const handleCancelPreOrder = async (preOrderId: number) => {
    try {
      setBusyBookKey(`cancel-${preOrderId}`)
      await circulationApi.cancelPreOrder(preOrderId)
      message.success('Đã hủy lượt đặt trước thành công.')
      await loadEvents()
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể hủy lượt đặt trước'))
    } finally {
      setBusyBookKey(null)
    }
  }

  if (loading) return <LoadingState tip="Đang tải các sự kiện sách mới..." />

  return (
    <div>
      <PageHeader
        title="Sự Kiện Đặt Trước Sách Mới"
        subtitle="Đăng ký đặt trước theo thứ tự FIFO cho các đầu sách sắp về thư viện (tối đa 1 bản sao/đầu sách và 3 cuốn cùng lúc)"
        breadcrumbs={[
          { title: 'Trang chủ', href: '/' },
          { title: 'Sự kiện sách mới' },
        ]}
      />

      {user?.role === 'Reader' && <CirculationRestrictionBanner />}

      {errorBanner && (
        <Alert
          type="error"
          showIcon
          closable
          onClose={() => setErrorBanner(null)}
          message="Không thể đăng ký đặt trước"
          description={errorBanner}
          style={{ marginBottom: 16, borderRadius: 'var(--radius)' }}
        />
      )}

      {events.length === 0 ? (
        <Card style={{ borderRadius: 'var(--radius)', border: '1px solid var(--border)' }}>
          <Empty description="Hiện chưa có sự kiện đặt trước sách mới nào đang mở." />
        </Card>
      ) : (
        <Space direction="vertical" size="large" style={{ width: '100%' }}>
          {events.map((ev) => {
            const isOpen = ev.status === 'Published'
            return (
              <Card
                key={ev.id}
                style={{
                  background: 'var(--card)',
                  border: '1px solid var(--border)',
                  borderRadius: 'var(--radius)',
                }}
              >
                <div style={{ display: 'flex', justifyContent: 'space-between', alignItems: 'flex-start', flexWrap: 'wrap', gap: 12, marginBottom: 16 }}>
                  <div>
                    <Space align="center" style={{ marginBottom: 6 }}>
                      <h2 style={{ margin: 0, fontFamily: 'var(--font-serif)', color: 'var(--primary)' }}>
                        {ev.title}
                      </h2>
                      <SpineTag variant={isOpen ? 'warning' : 'neutral'}>
                        {isOpen ? 'Đang mở đặt trước' : 'Đã đóng'}
                      </SpineTag>
                    </Space>
                    {ev.description && (
                      <p style={{ margin: '4px 0 8px', color: 'var(--muted-foreground)' }}>{ev.description}</p>
                    )}
                    <Space size="middle" wrap style={{ fontSize: 13, color: 'var(--muted-foreground)' }}>
                      {ev.expectedReleaseDate && (
                        <span>
                          <CalendarOutlined /> Dự kiến có sách: <strong>{formatDate(ev.expectedReleaseDate)}</strong>
                        </span>
                      )}
                      {ev.endAt && (
                        <span>
                          <ClockCircleOutlined /> Hạn đăng ký: <strong>{formatDate(ev.endAt)}</strong>
                        </span>
                      )}
                    </Space>
                  </div>
                </div>

                <Row gutter={[16, 16]}>
                  {ev.books.map((book) => {
                    const isMineWaiting = book.myPreOrderStatus === 'Waiting'
                    const isMineConverted = book.myPreOrderStatus === 'Converted'
                    const isFull = book.remainingSlots <= 0
                    const key = `${ev.id}-${book.bookId}`

                    return (
                      <Col xs={24} md={12} lg={8} key={book.id}>
                        <Card
                          size="small"
                          style={{
                            height: '100%',
                            background: 'var(--background)',
                            border: '1px solid var(--border)',
                            borderRadius: 'var(--radius-sm)',
                          }}
                        >
                          <div style={{ display: 'flex', flexDirection: 'column', justifyContent: 'space-between', height: '100%', gap: 12 }}>
                            <div>
                              <div
                                style={{ fontWeight: 600, fontSize: 15, color: 'var(--foreground)', cursor: 'pointer' }}
                                onClick={() => navigate(`/books/${book.bookId}`)}
                              >
                                <BookOutlined style={{ marginRight: 6, color: 'var(--accent)' }} />
                                {book.bookTitle}
                              </div>
                              <div style={{ fontSize: 12, color: 'var(--muted-foreground)', marginTop: 4 }}>
                                {book.authors}
                                {book.publishedYear ? ` · ${book.publishedYear}` : ''}
                              </div>
                              <div style={{ marginTop: 10 }}>
                                <Tag color={isFull ? 'default' : 'blue'}>
                                  Còn {book.remainingSlots}/{book.maxPreOrders} suất
                                </Tag>
                              </div>
                            </div>

                            <div>
                              {isMineWaiting && book.myPreOrderId ? (
                                <Space style={{ width: '100%', justifyContent: 'space-between' }}>
                                  <Tag color="gold">
                                    <CheckCircleOutlined /> Đã đặt trước (FIFO)
                                  </Tag>
                                  <Popconfirm
                                    title="Hủy đặt trước cuốn sách này?"
                                    onConfirm={() => handleCancelPreOrder(book.myPreOrderId!)}
                                    okText="Đồng ý"
                                    cancelText="Không"
                                    okButtonProps={{ danger: true }}
                                  >
                                    <Button
                                      size="small"
                                      danger
                                      loading={busyBookKey === `cancel-${book.myPreOrderId}`}
                                      style={radiusStyle}
                                    >
                                      Hủy
                                    </Button>
                                  </Popconfirm>
                                </Space>
                              ) : isMineConverted ? (
                                <Button
                                  size="small"
                                  type="primary"
                                  block
                                  onClick={() => navigate('/my-loans')}
                                  style={primaryButtonStyle}
                                >
                                  Sách đã về quầy — Xem Đặt mượn
                                </Button>
                              ) : (
                                <Button
                                  type="primary"
                                  block
                                  disabled={!isOpen || isFull}
                                  loading={busyBookKey === key}
                                  onClick={() => handlePreOrder(ev.id, book)}
                                  style={primaryButtonStyle}
                                >
                                  {!isOpen ? 'Sự kiện đã đóng' : isFull ? 'Đã hết suất đặt trước' : 'Đặt trước'}
                                </Button>
                              )}
                            </div>
                          </div>
                        </Card>
                      </Col>
                    )
                  })}
                </Row>
              </Card>
            )
          })}
        </Space>
      )}
    </div>
  )
}

