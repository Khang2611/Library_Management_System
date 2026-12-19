import React, { useEffect, useState } from 'react'
import { Card, Table, Tag, Image, Space, Button } from 'antd'
import type { ColumnsType } from 'antd/es/table'
import { ExclamationCircleOutlined, ReadOutlined } from '@ant-design/icons'
import { useNavigate } from 'react-router-dom'
import { appMessage as message } from '@/shared/utils/appFeedback'
import { circulationApi } from '../api'
import type { MyIncidentReportDto } from '../types'
import { PageHeader } from '@/shared/components/PageHeader'
import { SpineTag } from '@/shared/components/SpineTag'
import { LoadingState } from '@/shared/components/LoadingState'
import { cardStyle, outlineButtonStyle } from '@/shared/styles/ui'
import { formatDate, formatDateTime, getErrorMessage } from '@/shared/utils/format'

export const MyIncidentReportsPage: React.FC = () => {
  const navigate = useNavigate()
  const [incidentReports, setIncidentReports] = useState<MyIncidentReportDto[]>([])
  const [loading, setLoading] = useState(true)

  useEffect(() => {
    const loadReports = async () => {
      try {
        setLoading(true)
        const data = await circulationApi.getMyIncidentReports()
        setIncidentReports(data)
      } catch (err: unknown) {
        message.error(getErrorMessage(err, 'Không thể tải danh sách báo cáo sự cố'))
      } finally {
        setLoading(false)
      }
    }

    loadReports()
  }, [])

  const columns: ColumnsType<MyIncidentReportDto> = [
    {
      title: 'Tài liệu',
      key: 'book',
      render: (_, r) => (
        <div>
          <strong>{r.bookTitle || `Bản sao #${r.bookCopyId}`}</strong>
          {r.barcode && <div style={{ fontSize: 12, color: 'var(--muted-foreground)' }}>{r.barcode}</div>}
          <div style={{ fontSize: 11, color: 'var(--muted-foreground)', marginTop: 2 }}>
            Gửi lúc: {formatDateTime(r.createdAt)}
          </div>
        </div>
      ),
    },
    {
      title: 'Loại & Mô tả',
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
      width: 160,
      render: (urls: string[]) =>
        urls && urls.length > 0 ? (
          <Image.PreviewGroup>
            <Space size={4} wrap>
              {urls.map((url, idx) => (
                <Image
                  key={idx}
                  src={url}
                  width={40}
                  height={40}
                  style={{ objectFit: 'cover', borderRadius: 4, border: '1px solid var(--border)' }}
                />
              ))}
            </Space>
          </Image.PreviewGroup>
        ) : (
          <span style={{ color: 'var(--muted-foreground)', fontSize: 12 }}>—</span>
        ),
    },
    {
      title: 'Trạng thái',
      dataIndex: 'status',
      key: 'status',
      width: 150,
      render: (status: string) => {
        if (status === 'Pending') return <SpineTag variant="warning">Chờ xác nhận</SpineTag>
        if (status === 'Approved') return <SpineTag variant="primary">Đã xác nhận</SpineTag>
        return <SpineTag variant="danger">Bị từ chối</SpineTag>
      },
    },
  ]

  if (loading) return <LoadingState tip="Đang tải danh sách báo cáo sự cố..." />

  return (
    <div>
      <PageHeader
        title="Báo Cáo Sự Cố Của Tôi"
        subtitle="Theo dõi trạng thái xử lý các báo cáo mất hoặc hỏng sách bạn đã gửi cho thủ thư"
        breadcrumbs={[
          { title: 'Trang chủ', href: '/' },
          { title: 'Báo cáo sự cố của tôi' },
        ]}
        extra={
          <Button
            icon={<ReadOutlined />}
            onClick={() => navigate('/my-loans')}
            style={outlineButtonStyle}
          >
            Xem sách đang mượn
          </Button>
        }
      />

      <Card className="catalog-card" style={cardStyle}>
        <div style={{ display: 'flex', alignItems: 'center', gap: 'var(--sp-2)', marginBottom: 'var(--sp-4)' }}>
          <ExclamationCircleOutlined style={{ fontSize: 20, color: 'var(--accent)' }} />
          <h3
            style={{
              fontFamily: 'var(--font-serif)',
              fontSize: 20,
              color: 'var(--foreground)',
              margin: 0,
            }}
          >
            Lịch Sử Báo Cáo ({incidentReports.length})
          </h3>
        </div>

        <Table
          columns={columns}
          dataSource={incidentReports}
          rowKey="id"
          pagination={{ pageSize: 10, hideOnSinglePage: true }}
          bordered
          scroll={{ x: 750 }}
          locale={{ emptyText: 'Bạn chưa gửi báo cáo mất/hỏng sách nào.' }}
        />
      </Card>
    </div>
  )
}

