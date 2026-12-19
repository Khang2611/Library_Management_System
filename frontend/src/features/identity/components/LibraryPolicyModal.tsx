import React from 'react'
import { Modal, Button } from 'antd'
import { ReadOutlined, CheckCircleOutlined } from '@ant-design/icons'
import { LibraryPolicyContent } from '@/features/policy'

interface LibraryPolicyModalProps {
  open: boolean
  onClose: () => void
  onAgree: () => void
}

export const LibraryPolicyModal: React.FC<LibraryPolicyModalProps> = ({
  open,
  onClose,
  onAgree,
}) => {
  return (
    <Modal
      title={
        <div style={{ display: 'flex', alignItems: 'center', gap: 8, fontSize: 17 }}>
          <ReadOutlined style={{ color: 'var(--primary)', fontSize: 20 }} />
          <span>Quy định & Điều khoản Sử dụng Thư viện Domus Libri</span>
        </div>
      }
      open={open}
      onCancel={onClose}
      width={760}
      centered
      footer={[
        <Button key="close" onClick={onClose} style={{ borderRadius: 'var(--radius)' }}>
          Đóng
        </Button>,
        <Button
          key="agree"
          type="primary"
          icon={<CheckCircleOutlined />}
          onClick={onAgree}
          style={{
            background: 'var(--primary)',
            borderColor: 'var(--primary)',
            borderRadius: 'var(--radius)',
            fontWeight: 600,
          }}
        >
          Tôi đã đọc và Đồng ý
        </Button>,
      ]}
    >
      <div style={{ maxHeight: 520, overflowY: 'auto', paddingRight: 12 }}>
        <LibraryPolicyContent />
      </div>
    </Modal>
  )
}

