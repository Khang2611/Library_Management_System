import React, { useEffect, useMemo, useState } from 'react'
import { Alert, Checkbox, Modal, Select, Space, Tag, Typography } from 'antd'
import { appMessage as message } from '@/shared/utils/appFeedback'
import { catalogApi } from '../api'
import type { BookDto, LocationDto } from '../types'
import { getErrorMessage } from '@/shared/utils/format'
import { modalTitleStyle, primaryButtonStyle } from '@/shared/styles/ui'

interface BulkAssignLocationModalProps {
  open: boolean
  selectedBooks: BookDto[]
  onClose: () => void
  onSuccess: () => void
}

/** Modal xếp hàng loạt bản sao của nhiều đầu sách lên cùng một vị trí kệ. */
export const BulkAssignLocationModal: React.FC<BulkAssignLocationModalProps> = ({
  open,
  selectedBooks,
  onClose,
  onSuccess,
}) => {
  const [locations, setLocations] = useState<LocationDto[]>([])
  const [loadingLocations, setLoadingLocations] = useState(false)
  const [submitting, setSubmitting] = useState(false)
  const [selectedLocationId, setSelectedLocationId] = useState<number | null>(null)
  const [onlyUnassigned, setOnlyUnassigned] = useState(true)

  useEffect(() => {
    if (!open) return
    setSelectedLocationId(null)
    setOnlyUnassigned(true)

    let active = true
    const load = async () => {
      try {
        setLoadingLocations(true)
        const list = await catalogApi.getLocations(true)
        if (active) setLocations(list)
      } catch (err: unknown) {
        if (active) message.error(getErrorMessage(err, 'Không thể tải danh sách vị trí kệ'))
      } finally {
        if (active) setLoadingLocations(false)
      }
    }
    load()
    return () => {
      active = false
    }
  }, [open])

  const locationOptions = useMemo(
    () =>
      locations.map((loc) => {
        const count = loc.currentCount ?? 0
        const isFull = loc.maxCapacity != null && count >= loc.maxCapacity
        const capText = loc.maxCapacity != null ? `${count}/${loc.maxCapacity}` : `${count}`
        return {
          value: loc.id,
          disabled: isFull,
          label: `${loc.aisle} - ${loc.shelf} - Tầng ${loc.rowLevel} (${capText}${isFull ? ' - Đầy' : ''})`,
        }
      }),
    [locations]
  )

  const selectedLocation = useMemo(
    () => locations.find((l) => l.id === selectedLocationId) ?? null,
    [locations, selectedLocationId]
  )

  const remainingCapacity =
    selectedLocation?.maxCapacity != null
      ? Math.max(0, selectedLocation.maxCapacity - (selectedLocation.currentCount ?? 0))
      : null

  const handleOk = async () => {
    if (selectedBooks.length === 0) return
    if (selectedLocationId === null) {
      message.warning('Vui lòng chọn vị trí kệ muốn xếp sách.')
      return
    }

    try {
      setSubmitting(true)
      const result = await catalogApi.bulkAssignBooksLocation({
        bookIds: selectedBooks.map((b) => Number(b.id)),
        locationId: selectedLocationId,
        onlyUnassigned,
      })

      if (result.updatedCopiesCount === 0) {
        message.info(
          onlyUnassigned
            ? 'Không có bản sao nào chưa xếp kệ để cập nhật. Bạn có thể bỏ chọn "Chỉ xếp bản sao chưa có kệ" nếu muốn chuyển kệ.'
            : 'Không có bản sao hợp lệ nào được cập nhật.'
        )
      } else {
        message.success(
          `Đã xếp ${result.updatedCopiesCount} bản sao của ${result.bookCount} đầu sách lên kệ` +
            (result.skippedCopiesCount > 0 ? ` (bỏ qua ${result.skippedCopiesCount} bản sao).` : '.')
        )
      }
      onSuccess()
      onClose()
    } catch (err: unknown) {
      message.error(getErrorMessage(err, 'Không thể xếp sách lên kệ hàng loạt'))
    } finally {
      setSubmitting(false)
    }
  }

  return (
    <Modal
      open={open}
      onCancel={onClose}
      onOk={handleOk}
      confirmLoading={submitting}
      okText="Xác nhận xếp kệ"
      cancelText="Hủy"
      okButtonProps={{ style: primaryButtonStyle, disabled: selectedLocationId === null }}
      title={<span style={modalTitleStyle}>Xếp sách lên kệ hàng loạt ({selectedBooks.length} đầu sách)</span>}
      width={560}
      destroyOnClose
    >
      <Space direction="vertical" size="middle" style={{ width: '100%', marginTop: 8 }}>
        <div>
          <Typography.Text strong style={{ display: 'block', marginBottom: 6 }}>
            Đầu sách đã chọn:
          </Typography.Text>
          <div
            style={{
              maxHeight: 120,
              overflowY: 'auto',
              padding: 8,
              border: '1px solid var(--border)',
              borderRadius: 'var(--radius)',
              background: 'var(--background)',
            }}
          >
            <Space size={[6, 6]} wrap>
              {selectedBooks.map((b) => (
                <Tag key={b.id} style={{ margin: 0 }}>
                  #{b.id} {b.title}
                </Tag>
              ))}
            </Space>
          </div>
        </div>

        <div>
          <Typography.Text strong style={{ display: 'block', marginBottom: 6 }}>
            Chọn vị trí kệ đích:
          </Typography.Text>
          <Select
            showSearch
            optionFilterProp="label"
            loading={loadingLocations}
            placeholder="Chọn Khu - Kệ - Tầng (gõ để tìm nhanh)..."
            style={{ width: '100%' }}
            value={selectedLocationId}
            onChange={(val) => setSelectedLocationId(val)}
            options={locationOptions}
          />
          {remainingCapacity !== null && (
            <Typography.Text type="secondary" style={{ fontSize: 12, display: 'block', marginTop: 4 }}>
              Sức chứa còn trống trên kệ này: <strong>{remainingCapacity}</strong> bản sao.
            </Typography.Text>
          )}
        </div>

        <Checkbox
          checked={onlyUnassigned}
          onChange={(e) => setOnlyUnassigned(e.target.checked)}
        >
          Chỉ xếp các bản sao <strong>chưa có kệ</strong> (giữ nguyên vị trí của các bản sao đã xếp trước đó)
        </Checkbox>

        <Alert
          type="info"
          showIcon
          message="Các bản sao đang ở trạng thái Mất (Lost) hoặc Ngừng lưu hành (Inactive) sẽ tự động được bỏ qua."
        />
      </Space>
    </Modal>
  )
}

