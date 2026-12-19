import React from 'react'
import { Card } from 'antd'
import { PageHeader } from '@/shared/components/PageHeader'
import { cardStyle } from '@/shared/styles/ui'
import { LibraryPolicyContent } from '../components/LibraryPolicyContent'

export const LibraryPolicyPage: React.FC = () => {
  return (
    <div>
      <PageHeader
        title="Nội Quy Mượn Trả & Biểu Phí Phạt"
        subtitle="Quy định chính thức về mượn, trả, gia hạn, đặt mượn và biểu phí bồi hoàn của Thư viện Domus Libri"
        breadcrumbs={[
          { title: 'Trang chủ', href: '/' },
          { title: 'Nội quy thư viện' },
        ]}
      />

      <Card className="catalog-card" style={cardStyle}>
        <LibraryPolicyContent />
      </Card>
    </div>
  )
}

