import type { NotificationItem } from '../types'

export interface NotificationTarget {
  path: string
  label: string
}

/**
 * Xác định đường dẫn điều hướng tương ứng khi người dùng bấm vào một thông báo.
 * Trả về null nếu là thông báo hệ thống chung không gắn với màn hình cụ thể.
 */
export function getNotificationTarget(
  item: Pick<NotificationItem, 'type' | 'title' | 'message' | 'content'>,
  isStaff: boolean
): NotificationTarget | null {
  const type = (item.type || '').toLowerCase()
  const text = `${item.title || ''} ${item.content || item.message || ''}`.toLowerCase()

  if (isStaff) {
    if (type === 'policy') return { path: '/admin/policy', label: 'Xem quy định thư viện' }
    if (type === 'reserve') return { path: '/admin/reservations', label: 'Quản lý đặt mượn' }
    if (type === 'fine') return { path: '/admin/fines', label: 'Quản lý phiếu phạt' }
    if (type === 'borrow' || type === 'return') return { path: '/admin/loans', label: 'Quản lý mượn trả' }

    if (text.includes('báo cáo sự cố') || text.includes('sự cố')) {
      return { path: '/admin/incident-reports', label: 'Quản lý báo cáo sự cố' }
    }
    if (text.includes('gia hạn')) return { path: '/admin/renewals', label: 'Quản lý gia hạn' }
    if (text.includes('đặt mượn') || text.includes('đặt trước') || text.includes('giữ chỗ')) return { path: '/admin/reservations', label: 'Quản lý đặt mượn' }
    if (text.includes('phạt') || text.includes('bồi hoàn')) return { path: '/admin/fines', label: 'Quản lý phiếu phạt' }
    if (text.includes('mượn') || text.includes('trả') || text.includes('quá hạn')) {
      return { path: '/admin/loans', label: 'Quản lý mượn trả' }
    }
    return null
  }

  // Luồng dành cho Độc giả (Reader)
  if (
    type === 'policy' ||
    text.includes('nội quy') ||
    text.includes('quy định') ||
    text.includes('chính sách')
  ) {
    return { path: '/policy', label: 'Xem quy định thư viện' }
  }
  if (text.includes('báo cáo sự cố') || text.includes('báo cáo mất sách') || text.includes('báo cáo hỏng sách')) {
    return { path: '/my-incident-reports', label: 'Xem báo cáo sự cố' }
  }
  if (text.includes('sự kiện đặt trước') || text.includes('đặt trước sách mới')) {
    return { path: '/events', label: 'Xem sự kiện đặt trước' }
  }
  if (type === 'reserve') return { path: '/my-loans', label: 'Xem đặt mượn & mượn sách' }
  if (type === 'fine') return { path: '/my-fines', label: 'Xem phiếu phạt' }
  if (type === 'borrow' || type === 'return') return { path: '/my-loans', label: 'Xem sách đang mượn' }

  if (text.includes('phạt') || text.includes('bồi hoàn') || text.includes('thanh toán')) {
    return { path: '/my-fines', label: 'Xem phiếu phạt' }
  }
  if (
    text.includes('đặt mượn') ||
    text.includes('đặt trước') ||
    text.includes('giữ chỗ') ||
    text.includes('mượn') ||
    text.includes('trả') ||
    text.includes('gia hạn') ||
    text.includes('quá hạn')
  ) {
    return { path: '/my-loans', label: 'Xem sách đang mượn' }
  }
  if (text.includes('tài khoản') || text.includes('mật khẩu') || text.includes('hồ sơ')) {
    return { path: '/profile', label: 'Xem hồ sơ' }
  }

  return null
}

