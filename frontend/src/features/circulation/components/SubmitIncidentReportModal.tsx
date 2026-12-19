import React, { useState } from 'react'
import { Alert, DatePicker, Form, Input, Modal, Select, Upload } from 'antd'
import type { UploadFile } from 'antd'
import { UploadOutlined } from '@ant-design/icons'
import dayjs from 'dayjs'
import { appMessage as message } from '@/shared/utils/appFeedback'
import { circulationApi } from '../api'
import type { IncidentType, LoanDetailDto } from '../types'
import { modalTitleStyle } from '@/shared/styles/ui'
import { getErrorMessage } from '@/shared/utils/format'

interface SubmitIncidentReportModalProps {
  open: boolean
  loanDetail: LoanDetailDto | null
  onClose: () => void
  onSuccess: () => void
}

const INCIDENT_TYPE_OPTIONS = [
  { label: 'Sách bị hư hỏng (rách, ướt, bẩn...)', value: 'Damaged' },
  { label: 'Làm mất sách', value: 'Lost' },
]

export const SubmitIncidentReportModal: React.FC<SubmitIncidentReportModalProps> = ({
  open,
  loanDetail,
  onClose,
  onSuccess,
}) => {
  const [form] = Form.useForm()
  const [fileList, setFileList] = useState<UploadFile[]>([])
  const [submitting, setSubmitting] = useState(false)

  const handleClose = () => {
    form.resetFields()
    setFileList([])
    onClose()
  }

  const handleSubmit = async () => {
    if (!loanDetail) return
    try {
      const values = await form.validateFields()
      setSubmitting(true)

      let evidenceUrls: string[] = []
      const rawFiles = fileList
        .map((f) => f.originFileObj)
        .filter((f): f is NonNullable<typeof f> => Boolean(f))

      if (rawFiles.length > 0) {
        evidenceUrls = await circulationApi.uploadIncidentEvidence(rawFiles)
      }

      await circulationApi.submitIncidentReport({
        loanSlipDetailId: Number(loanDetail.detailId ?? loanDetail.id),
        incidentType: values.incidentType as IncidentType,
        description: String(values.description).trim(),
        occurredOn: values.occurredOn.format('YYYY-MM-DD'),
        evidenceUrls,
      })

      message.success('Đã gửi báo cáo sự cố. Dòng mượn này tạm dừng tính quá hạn trong lúc chờ thủ thư xác nhận.')
      handleClose()
      onSuccess()
    } catch (err: unknown) {
      if (err && typeof err === 'object' && 'errorFields' in err) return
      message.error(getErrorMessage(err, 'Không thể gửi báo cáo sự cố'))
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal
      title={<span style={modalTitleStyle}>Báo Mất / Hỏng Sách</span>}
      open={open}
      onOk={handleSubmit}
      onCancel={handleClose}
      confirmLoading={submitting}
      okText="Gửi báo cáo"
      cancelText="Hủy"
      destroyOnClose
      width={540}
    >
      {loanDetail && (
        <Alert
          type="info"
          showIcon
          style={{ marginBottom: 16, borderRadius: 'var(--radius)' }}
          message={
            <span>
              Tài liệu: <strong>{loanDetail.bookTitle}</strong> ({loanDetail.barcode})
            </span>
          }
          description="Trong lúc chờ thủ thư xác nhận, sách này sẽ tạm dừng tính quá hạn và tiền phạt phát sinh thêm."
        />
      )}

      <Form
        form={form}
        layout="vertical"
        initialValues={{
          incidentType: 'Damaged',
          occurredOn: dayjs(),
        }}
      >
        <Form.Item
          label="Loại sự cố"
          name="incidentType"
          rules={[{ required: true, message: 'Vui lòng chọn loại sự cố' }]}
        >
          <Select options={INCIDENT_TYPE_OPTIONS} />
        </Form.Item>

        <Form.Item
          label="Thời điểm xảy ra sự cố"
          name="occurredOn"
          rules={[{ required: true, message: 'Vui lòng chọn ngày xảy ra sự cố' }]}
        >
          <DatePicker
            format="DD/MM/YYYY"
            style={{ width: '100%' }}
            disabledDate={(current) => Boolean(current && current.isAfter(dayjs().endOf('day')))}
          />
        </Form.Item>

        <Form.Item
          label="Mô tả hoàn cảnh và tình trạng sách"
          name="description"
          rules={[
            { required: true, message: 'Vui lòng nhập mô tả hoàn cảnh và tình trạng sách' },
            { max: 1000, message: 'Mô tả không được vượt quá 1000 ký tự' },
          ]}
        >
          <Input.TextArea
            rows={3}
            placeholder="Mô tả rõ tình trạng hư hỏng hoặc hoàn cảnh làm mất sách..."
          />
        </Form.Item>

        <Form.Item
          label="Ảnh minh chứng (Tối đa 3 ảnh, mỗi ảnh ≤ 5MB)"
          extra="Chấp nhận .jpg, .jpeg, .png, .webp. Giúp thủ thư đánh giá mức độ nhanh hơn."
        >
          <Upload
            listType="picture-card"
            fileList={fileList}
            multiple
            maxCount={3}
            accept=".jpg,.jpeg,.png,.webp"
            beforeUpload={(file) => {
              const isLt5M = file.size / 1024 / 1024 <= 5
              if (!isLt5M) {
                message.error(`Ảnh "${file.name}" vượt quá giới hạn 5MB`)
                return Upload.LIST_IGNORE
              }
              return false
            }}
            onChange={({ fileList: next }) => setFileList(next.slice(0, 3))}
          >
            {fileList.length < 3 && (
              <div>
                <UploadOutlined />
                <div style={{ marginTop: 6, fontSize: 12 }}>Tải ảnh</div>
              </div>
            )}
          </Upload>
        </Form.Item>
      </Form>
    </Modal>
  )
}

