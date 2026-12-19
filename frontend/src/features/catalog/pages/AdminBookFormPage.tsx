import React, { useEffect, useState } from 'react'
import { Card, Form, Input, InputNumber, Button, Select, Row, Col, Space, Upload } from 'antd'
import { UploadOutlined, LoadingOutlined, DeleteOutlined } from '@ant-design/icons'
import { appMessage as message } from '@/shared/utils/appFeedback'
import { useParams, useNavigate } from 'react-router-dom'
import { catalogApi } from '../api'
import type { AuthorDto, CategoryDto, CreateBookRequest, LocationDto, UpdateBookRequest } from '../types'
import { PageHeader } from '@/shared/components/PageHeader'
import { LoadingState } from '@/shared/components/LoadingState'
import { cardStyle, primaryButtonStyle, radiusStyle } from '@/shared/styles/ui'
import { getErrorMessage } from '@/shared/utils/format'
import { API_BASE_URL } from '@/shared/api/client'

export const AdminBookFormPage: React.FC = () => {
  const { id } = useParams<{ id: string }>()
  const navigate = useNavigate()
  const isEdit = Boolean(id)

  const [form] = Form.useForm()
  const [authors, setAuthors] = useState<AuthorDto[]>([])
  const [categories, setCategories] = useState<CategoryDto[]>([])
  const [locations, setLocations] = useState<LocationDto[]>([])
  const [loading, setLoading] = useState(false)
  const [initialLoading, setInitialLoading] = useState(true)
  const [initialFormValues, setInitialFormValues] = useState<Record<string, unknown> | null>(null)
  const [uploadingCover, setUploadingCover] = useState(false)

  const handleCoverUpload = async (file: File) => {
    const isValidType = ['image/jpeg', 'image/png', 'image/webp'].includes(file.type)
    if (!isValidType) {
      message.error('Chỉ hỗ trợ file ảnh định dạng JPG, PNG hoặc WebP!')
      return false
    }
    if (file.size > 5 * 1024 * 1024) {
      message.error('Dung lượng ảnh không được vượt quá 5MB!')
      return false
    }

    setUploadingCover(true)
    try {
      const url = await catalogApi.uploadCoverImage(file)
      form.setFieldsValue({ coverImageUrl: url })
      message.success('Tải ảnh bìa lên thành công!')
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Lỗi khi tải ảnh bìa lên'))
    } finally {
      setUploadingCover(false)
    }
    return false
  }

  useEffect(() => {
    const loadRefData = Promise.all([
      catalogApi.getAuthors(),
      catalogApi.getCategories(),
      !isEdit ? catalogApi.getLocations(true).catch(() => []) : Promise.resolve([]),
    ])

    loadRefData
      .then(async ([aList, cList, lList]) => {
        setAuthors(aList)
        setCategories(cList)
        setLocations(lList)

        if (isEdit && id) {
          try {
            const b = await catalogApi.getBookById(id)
            const authorIds =
              b.authorIds && b.authorIds.length > 0
                ? b.authorIds
                : aList.filter((a) => b.authors?.includes(a.name)).map((a) => Number(a.id))
            const categoryIds =
              b.categoryIds && b.categoryIds.length > 0
                ? b.categoryIds
                : cList.filter((c) => b.categories?.includes(c.name)).map((c) => Number(c.id))

            setInitialFormValues({
              title: b.title,
              isbn: b.isbn,
              authorIds,
              categoryIds,
              publisher: b.publisher,
              publishedYear: b.publishedYear,
              description: b.description,
              language: b.language || 'vi',
              pageCount: b.pageCount,
              bookValue: b.bookValue,
              coverImageUrl: b.coverImageUrl || b.coverImage,
            })
          } catch {
            message.error('Không thể tải thông tin sách')
          }
        }
      })
      .catch(() => {
        message.error('Không thể tải danh mục tác giả/thể loại')
      })
      .finally(() => setInitialLoading(false))
  }, [id, isEdit])

  useEffect(() => {
    if (!initialLoading && initialFormValues) {
      form.setFieldsValue(initialFormValues)
    }
  }, [initialLoading, initialFormValues, form])

  const handleSubmit = async (values: CreateBookRequest & UpdateBookRequest) => {
    try {
      setLoading(true)
      if (isEdit && id) {
        await catalogApi.updateBook(id, values)
        message.success('Cập nhật tài liệu thành công!')
      } else {
        const res = await catalogApi.createBook(values)
        if (res.initialCopyErrors && res.initialCopyErrors.length > 0) {
          message.warning(
            `Đã tạo đầu sách mới, nhưng có ${res.initialCopyErrors.length} bản sao ban đầu chưa tạo được: ${res.initialCopyErrors[0]}`
          )
        } else {
          message.success('Nhập tài liệu mới vào mục lục thành công!')
        }
      }
      navigate('/admin/books')
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Lỗi khi lưu tài liệu'))
    } finally {
      setLoading(false)
    }
  }

  const handleAddForEvent = async () => {
    try {
      const values = (await form.validateFields()) as CreateBookRequest
      setLoading(true)
      const res = await catalogApi.createBook({
        ...values,
        initialCopies: 0,
        initialLocationId: null,
        initialStatus: 'Inactive',
      })
      message.success('Đã tạo đầu sách ở trạng thái chưa lưu hành và chuyển sang trang Sự kiện!')
      navigate(`/admin/events?addBookId=${res.bookId || res.id}`)
    } catch (err: unknown) {
      if (err && typeof err === 'object' && 'errorFields' in err) return
      message.error(getErrorMessage(err, 'Lỗi khi thêm sách cho sự kiện'))
    } finally {
      setLoading(false)
    }
  }

  if (initialLoading) {
    return <LoadingState tip="Đang tải dữ liệu biểu mẫu sách..." />
  }

  const locationOptions = locations.map((loc) => {
    const count = loc.currentCount ?? 0
    const isFull = loc.maxCapacity != null && count >= loc.maxCapacity
    const capText = loc.maxCapacity != null ? `${count}/${loc.maxCapacity} cuốn` : `${count} cuốn`
    return {
      value: loc.id,
      disabled: isFull,
      label: `${loc.aisle} - ${loc.shelf} - Tầng ${loc.rowLevel} (${capText}${isFull ? ' - Đã đầy' : ''})`,
    }
  })

  return (
    <div className="form-page-shell">
      <PageHeader
        title={isEdit ? 'Chỉnh Sửa Thông Tin Sách' : 'Nhập Sách Mới Vào Mục Lục'}
        subtitle="Khai báo thông tin thư mục, mã ISBN, tác giả và thể loại tài liệu"
        breadcrumbs={[
          { title: 'Quản trị', href: '/admin/dashboard' },
          { title: 'Danh mục sách', href: '/admin/books' },
          { title: isEdit ? 'Chỉnh sửa' : 'Nhập mới' },
        ]}
      />

      <Card className="catalog-card form-page-card" style={cardStyle}>
        <Form form={form} layout="vertical" onFinish={handleSubmit}>
          <Row gutter={[24, 0]}>
            <Col xs={24} lg={15}>
              <Form.Item
                label="Tên tài liệu / Sách"
                name="title"
                rules={[{ required: true, message: 'Vui lòng nhập tên sách' }]}
              >
                <Input placeholder="VD: Clean Code" style={radiusStyle} />
              </Form.Item>

              <Row gutter={16}>
                <Col xs={24} md={12}>
                  <Form.Item
                    label="Tác giả"
                    name="authorIds"
                    rules={[{ required: true, message: 'Vui lòng chọn ít nhất một tác giả' }]}
                  >
                    <Select
                      mode="multiple"
                      allowClear
                      optionFilterProp="label"
                      placeholder="Chọn một hoặc nhiều tác giả"
                      options={authors.map((a) => ({ label: a.name, value: Number(a.id) }))}
                    />
                  </Form.Item>
                </Col>

                <Col xs={24} md={12}>
                  <Form.Item
                    label="Thể loại / Chuyên ngành"
                    name="categoryIds"
                    rules={[{ required: true, message: 'Vui lòng chọn ít nhất một thể loại' }]}
                  >
                    <Select
                      mode="multiple"
                      allowClear
                      optionFilterProp="label"
                      placeholder="Chọn một hoặc nhiều thể loại"
                      options={categories.map((c) => ({ label: c.name, value: Number(c.id) }))}
                    />
                  </Form.Item>
                </Col>
              </Row>

              <Row gutter={16}>
                <Col xs={24} sm={12} md={8}>
                  <Form.Item
                    label="Mã chuẩn ISBN"
                    name="isbn"
                    rules={[{ required: true, message: 'Vui lòng nhập mã ISBN' }]}
                  >
                    <Input placeholder="978-0132350884" style={radiusStyle} />
                  </Form.Item>
                </Col>

                <Col xs={24} sm={12} md={8}>
                  <Form.Item label="Nhà xuất bản" name="publisher">
                    <Input placeholder="VD: Prentice Hall" style={radiusStyle} />
                  </Form.Item>
                </Col>

                <Col xs={24} sm={12} md={8}>
                  <Form.Item
                    label="Năm xuất bản"
                    name="publishedYear"
                    rules={[
                      {
                        validator: async (_, value) => {
                          if (value === null || value === undefined || value === '') {
                            return Promise.resolve()
                          }
                          const num = Number(value)
                          if (!Number.isInteger(num) || num < 1000 || num > 2100) {
                            return Promise.reject(new Error('Năm xuất bản phải là số nguyên từ 1000 đến 2100'))
                          }
                          return Promise.resolve()
                        },
                      },
                    ]}
                  >
                    <InputNumber min={1000} max={2100} style={{ width: '100%', borderRadius: 'var(--radius)' }} placeholder="VD: 2024" />
                  </Form.Item>
                </Col>
              </Row>

              <Row gutter={16}>
                <Col xs={24} sm={12} md={8}>
                  <Form.Item label="Ngôn ngữ" name="language" initialValue="vi">
                    <Input placeholder="VD: vi, en" style={radiusStyle} />
                  </Form.Item>
                </Col>

                <Col xs={24} sm={12} md={8}>
                  <Form.Item
                    label="Số trang"
                    name="pageCount"
                    rules={[{ type: 'number', min: 1, message: 'Số trang phải lớn hơn 0' }]}
                  >
                    <InputNumber min={1} style={{ width: '100%', borderRadius: 'var(--radius)' }} placeholder="VD: 350" />
                  </Form.Item>
                </Col>

                <Col xs={24} sm={12} md={8}>
                  <Form.Item label="Định giá (VNĐ)" name="bookValue">
                    <InputNumber<number>
                      min={0}
                      addonAfter="VNĐ"
                      formatter={(value) => `${value}`.replace(/\B(?=(\d{3})+(?!\d))/g, '.')}
                      parser={(value) => (value ? Number(value.replace(/\./g, '')) : 0)}
                      style={{ width: '100%', borderRadius: 'var(--radius)' }}
                      placeholder="VD: 150.000"
                    />
                  </Form.Item>
                </Col>
              </Row>

              <Form.Item label="Tóm tắt nội dung tài liệu" name="description">
                <Input.TextArea rows={5} placeholder="Nhập tóm lược nội dung..." style={radiusStyle} />
              </Form.Item>
            </Col>

            <Col xs={24} lg={9}>
              <div
                style={{
                  background: 'var(--muted)',
                  padding: 'var(--sp-4)',
                  borderRadius: 'var(--radius)',
                  border: '1px solid var(--border)',
                  marginBottom: 'var(--sp-4)',
                }}
              >
                <label
                  htmlFor="book-cover-url-input"
                  style={{ display: 'block', marginBottom: 8, fontWeight: 600, color: 'var(--foreground)' }}
                >
                  Ảnh bìa sách (Cover Image)
                </label>
                <Space orientation="vertical" size={10} style={{ width: '100%' }}>
                  <Form.Item name="coverImageUrl" noStyle>
                    <Input
                      id="book-cover-url-input"
                      placeholder="https://images.libri.id.vn/... hoặc dán link ảnh"
                      style={radiusStyle}
                    />
                  </Form.Item>
                  <Upload
                    accept=".jpg,.jpeg,.png,.webp"
                    showUploadList={false}
                    beforeUpload={(file) => {
                      handleCoverUpload(file as File)
                      return false
                    }}
                    disabled={uploadingCover}
                  >
                    <Button
                      icon={uploadingCover ? <LoadingOutlined /> : <UploadOutlined />}
                      loading={uploadingCover}
                      style={{ ...radiusStyle, width: '100%' }}
                    >
                      {uploadingCover ? 'Đang tải lên...' : 'Tải ảnh từ máy'}
                    </Button>
                  </Upload>
                  <div style={{ fontSize: 12, color: 'var(--muted-foreground)' }}>
                    Hỗ trợ dán đường dẫn trực tiếp hoặc tải ảnh từ máy tính (tối đa 5MB: JPG, PNG, WebP).
                  </div>
                </Space>

                <Form.Item shouldUpdate={(prev, curr) => prev.coverImageUrl !== curr.coverImageUrl} noStyle>
                  {({ getFieldValue }) => {
                    const rawUrl = getFieldValue('coverImageUrl') as string | undefined
                    const url = rawUrl ? (rawUrl.startsWith('http') ? rawUrl : `${API_BASE_URL}${rawUrl.startsWith('/') ? '' : '/'}${rawUrl}`) : ''
                    return url ? (
                      <div style={{ marginTop: 14, display: 'flex', alignItems: 'center', gap: 12 }}>
                        <img
                          src={url}
                          alt="Preview bìa sách"
                          style={{
                            maxHeight: 140,
                            maxWidth: 160,
                            objectFit: 'contain',
                            borderRadius: 4,
                            border: '1px solid var(--border)',
                            background: 'var(--card)',
                          }}
                          onError={(e) => {
                            ;(e.target as HTMLImageElement).style.display = 'none'
                          }}
                        />
                        <Button
                          size="small"
                          danger
                          icon={<DeleteOutlined />}
                          onClick={() => form.setFieldsValue({ coverImageUrl: '' })}
                        >
                          Xóa ảnh
                        </Button>
                      </div>
                    ) : null
                  }}
                </Form.Item>
              </div>

              {!isEdit && (
                <div
                  style={{
                    background: 'var(--muted)',
                    padding: 'var(--sp-4)',
                    borderRadius: 'var(--radius)',
                    border: '1px solid var(--border)',
                    marginBottom: 'var(--sp-4)',
                  }}
                >
                  <Form.Item
                    label="Số lượng bản sao nhập đợt đầu"
                    name="initialCopies"
                    initialValue={1}
                    rules={[{ required: true, message: 'Nhập số lượng bản sao' }]}
                  >
                    <InputNumber min={0} style={{ width: '100%', borderRadius: 'var(--radius)' }} />
                  </Form.Item>
                  <Form.Item
                    label="Vị trí kệ xếp sách ban đầu"
                    name="initialLocationId"
                    extra="Để trống nếu chưa xếp kệ ngay."
                    style={{ marginBottom: 0 }}
                  >
                    <Select
                      allowClear
                      showSearch
                      optionFilterProp="label"
                      placeholder="Chọn vị trí kệ từ hệ thống..."
                      options={locationOptions}
                    />
                  </Form.Item>
                </div>
              )}
            </Col>
          </Row>

          <div className="form-page-actions form-page-actions-start" style={{ borderTop: '1px dashed var(--border)', paddingTop: 'var(--sp-4)' }}>
            <Button type="primary" htmlType="submit" loading={loading} style={primaryButtonStyle}>
              {isEdit ? 'Lưu thay đổi' : 'Nhập sách vào kho'}
            </Button>
            {!isEdit && (
              <Button loading={loading} onClick={handleAddForEvent} style={radiusStyle}>
                Thêm sách cho event
              </Button>
            )}
            <Button onClick={() => navigate('/admin/books')} style={radiusStyle}>Hủy bỏ</Button>
          </div>
        </Form>
      </Card>
    </div>
  )
}
