import React, { useState } from 'react'
import { Card, Form, Input, Button, Alert, Row, Col } from 'antd'
import { appMessage as message } from '@/shared/utils/appFeedback'
import { LockOutlined, SafetyCertificateOutlined } from '@ant-design/icons'
import { identityApi } from '../api'
import { PageHeader } from '@/shared/components/PageHeader'
import type { ChangePasswordRequest } from '../types'
import { cardStyle, mutedText13Style, mutedTextStyle, primaryButtonStyle, radiusStyle } from '@/shared/styles/ui'
import { getErrorMessage } from '@/shared/utils/format'

export const ChangePasswordPage: React.FC = () => {
  const [form] = Form.useForm()
  const [loading, setLoading] = useState(false)
  const [error, setError] = useState<string | null>(null)

  const handleSubmit = async (values: ChangePasswordRequest) => {
    try {
      setLoading(true)
      setError(null)
      await identityApi.changePassword(values)
      message.success('Đổi mật khẩu thành công! Mật khẩu mới có hiệu lực ngay.')
      form.resetFields()
    } catch (err: unknown) {
      setError(getErrorMessage(err, 'Đổi mật khẩu thất bại'))
    } finally {
      setLoading(false)
    }
  }

  return (
    <div className="form-page-shell">
      <PageHeader
        title="Đổi Mật Khẩu"
        subtitle="Cập nhật mật khẩu bảo mật định kỳ để bảo vệ tài khoản thẻ thư viện"
        breadcrumbs={[
          { title: 'Trang chủ', href: '/' },
          { title: 'Hồ sơ', href: '/profile' },
          { title: 'Đổi mật khẩu' },
        ]}
      />

      <Row gutter={[24, 24]} align="stretch">
        <Col xs={24} lg={14}>
          <Card className="catalog-card form-page-card" style={{ ...cardStyle, height: '100%' }}>
            {error && (
              <Alert
                title={error}
                type="error"
                showIcon
                style={{ marginBottom: 'var(--sp-4)', borderRadius: 'var(--radius)' }}
              />
            )}

            <Form form={form} layout="vertical" onFinish={handleSubmit}>
              <Form.Item
                label="Mật khẩu hiện tại"
                name="currentPassword"
                rules={[{ required: true, message: 'Vui lòng nhập mật khẩu hiện tại' }]}
              >
                <Input.Password
                  prefix={<LockOutlined style={mutedTextStyle} />}
                  autoComplete="current-password"
                  style={radiusStyle}
                />
              </Form.Item>

              <Form.Item
                label="Mật khẩu mới"
                name="newPassword"
                rules={[
                  { required: true, message: 'Vui lòng nhập mật khẩu mới' },
                  { min: 6, message: 'Mật khẩu phải từ 6 ký tự' },
                ]}
              >
                <Input.Password
                  prefix={<LockOutlined style={mutedTextStyle} />}
                  autoComplete="new-password"
                  style={radiusStyle}
                />
              </Form.Item>

              <Form.Item
                label="Xác nhận mật khẩu mới"
                name="confirmPassword"
                dependencies={['newPassword']}
                rules={[
                  { required: true, message: 'Vui lòng xác nhận mật khẩu mới' },
                  ({ getFieldValue }) => ({
                    validator(_, value) {
                      if (!value || getFieldValue('newPassword') === value) {
                        return Promise.resolve()
                      }
                      return Promise.reject(new Error('Mật khẩu xác nhận không khớp'))
                    },
                  }),
                ]}
              >
                <Input.Password
                  prefix={<LockOutlined style={mutedTextStyle} />}
                  autoComplete="new-password"
                  style={radiusStyle}
                />
              </Form.Item>

              <div className="form-page-actions form-page-actions-start">
                <Button
                  type="primary"
                  htmlType="submit"
                  loading={loading}
                  style={primaryButtonStyle}
                >
                  Cập nhật mật khẩu
                </Button>
              </div>
            </Form>
          </Card>
        </Col>

        <Col xs={24} lg={10}>
          <Card className="catalog-card form-page-card" style={{ ...cardStyle, height: '100%' }}>
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, marginBottom: 'var(--sp-3)' }}>
              <SafetyCertificateOutlined style={{ fontSize: 20, color: 'var(--primary)' }} />
              <h4 style={{ fontFamily: 'var(--font-serif)', fontSize: 18, color: 'var(--foreground)', margin: 0 }}>
                Khuyến nghị bảo mật tài khoản
              </h4>
            </div>
            <div style={{ ...mutedText13Style, lineHeight: 1.75 }}>
              <p style={{ marginBottom: 10 }}>
                Để bảo vệ thông tin thẻ thư viện, lịch sử mượn trả và nghĩa vụ tài chính:
              </p>
              <ul style={{ paddingLeft: 18, margin: 0 }}>
                <li style={{ marginBottom: 6 }}>Sử dụng mật khẩu có độ dài tối thiểu 6 ký tự, kết hợp chữ hoa, chữ thường, số và ký tự đặc biệt.</li>
                <li style={{ marginBottom: 6 }}>Không dùng lại mật khẩu trùng với email hoặc các dịch vụ khác.</li>
                <li>Thay đổi mật khẩu định kỳ và không chia sẻ thông tin đăng nhập cho người khác.</li>
              </ul>
            </div>
          </Card>
        </Col>
      </Row>
    </div>
  )
}
