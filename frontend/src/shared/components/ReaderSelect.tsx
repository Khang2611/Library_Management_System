import React, { useState, useEffect, useRef, useCallback } from 'react'
import { Select, Spin, Tag } from 'antd'
import { UserOutlined } from '@ant-design/icons'
import { apiClient } from '@/shared/api/client'
import type { ApiResponse } from '@/shared/api/types'

export interface ReaderSelectUser {
  id: string
  username?: string
  fullName: string
  email: string
  phone?: string
  phoneNumber?: string
  role: 'Reader' | 'Librarian' | 'Admin'
  roleId?: number
  status?: 'Active' | 'Locked' | 'Inactive' | string
  isActive: boolean
  createdAt: string
}

interface RawUserSummary {
  id: number | string
  username?: string
  fullName: string
  email: string
  phoneNumber?: string | null
  role: 'Reader' | 'Librarian' | 'Admin'
  status?: string
  createdAt?: string
}

const ROLE_ID_MAP: Record<string, number> = { Reader: 0, Librarian: 1, Admin: 2 }

interface ReaderSelectProps {
  value?: string | number
  onChange?: (value: string) => void
  onSelectUser?: (user: ReaderSelectUser | null) => void
  onClear?: () => void
  disabled?: boolean
  placeholder?: string
  style?: React.CSSProperties
  roleFilter?: string | number
}

export const ReaderSelect: React.FC<ReaderSelectProps> = ({
  value,
  onChange,
  onSelectUser,
  onClear,
  disabled = false,
  placeholder = 'Tìm bạn đọc theo Tên, Username, SĐT, Email hoặc ID thẻ...',
  style,
  roleFilter,
}) => {
  const [loading, setLoading] = useState(false)
  const [users, setUsers] = useState<ReaderSelectUser[]>([])
  const searchTimeoutRef = useRef<ReturnType<typeof setTimeout> | null>(null)
  const reqCounterRef = useRef(0)

  const searchUsers = useCallback(
    async (kw: string) => {
      const curReq = ++reqCounterRef.current
      try {
        setLoading(true)
        const queryParams: Record<string, unknown> = { page: 1, pageSize: 20 }
        if (kw.trim()) queryParams.keyword = kw.trim()
        if (roleFilter !== undefined && roleFilter !== null && roleFilter !== '' && roleFilter !== 'ALL') {
          if (typeof roleFilter === 'string' && roleFilter in ROLE_ID_MAP) {
            queryParams.role = roleFilter
          } else {
            const roleNum = typeof roleFilter === 'number'
              ? roleFilter
              : (isNaN(Number(roleFilter)) ? undefined : Number(roleFilter))
            if (roleNum !== undefined && [0, 1, 2].includes(roleNum)) {
              queryParams.role = roleNum
            }
          }
        }
        const res = await apiClient.get<ApiResponse<{ items: RawUserSummary[] }>>('/api/identity/users', { params: queryParams })
        const items: ReaderSelectUser[] = (res.data.data?.items || []).map((u) => ({
          id: String(u.id),
          username: u.username,
          fullName: u.fullName,
          email: u.email,
          phone: u.phoneNumber || '',
          phoneNumber: u.phoneNumber || undefined,
          role: u.role,
          roleId: ROLE_ID_MAP[u.role],
          status: u.status,
          isActive: u.status === 'Active',
          createdAt: u.createdAt || '',
        }))
        if (curReq === reqCounterRef.current) {
          setUsers(items)
        }
      } catch {
        if (curReq === reqCounterRef.current) {
          setUsers([])
        }
      } finally {
        if (curReq === reqCounterRef.current) {
          setLoading(false)
        }
      }
    },
    [roleFilter]
  )

  // Tải danh sách bạn đọc ban đầu khi mở component
  useEffect(() => {
    searchUsers('')
    return () => {
      if (searchTimeoutRef.current) clearTimeout(searchTimeoutRef.current)
    }
  }, [searchUsers])

  const handleSearch = (text: string) => {
    if (searchTimeoutRef.current) clearTimeout(searchTimeoutRef.current)
    searchTimeoutRef.current = setTimeout(() => {
      searchUsers(text)
    }, 300)
  }

  const handleChange = (selectedId: string) => {
    if (!selectedId) {
      if (onChange) onChange('')
      if (onSelectUser) onSelectUser(null)
      if (onClear) onClear()
      return
    }

    if (onChange) onChange(selectedId)
    const selected = users.find((u) => u.id === String(selectedId)) || null
    if (onSelectUser) onSelectUser(selected)
  }

  return (
    <div style={{ position: 'relative', width: '100%' }}>
      <Select
        showSearch
        allowClear
        popupMatchSelectWidth
        placement="bottomLeft"
        getPopupContainer={(trigger) => trigger.parentElement ?? document.body}
        styles={{ popup: { root: { maxWidth: '100%' } } }}
        disabled={disabled}
        value={value ? String(value) : undefined}
        placeholder={placeholder}
        filterOption={false}
        onSearch={handleSearch}
        onChange={handleChange}
        onClear={() => {
          if (onChange) onChange('')
          if (onSelectUser) onSelectUser(null)
          if (onClear) onClear()
          searchUsers('')
        }}
        loading={loading}
        notFoundContent={loading ? <Spin size="small" /> : 'Không tìm thấy bạn đọc phù hợp'}
        style={{ width: '100%', ...style }}
        suffixIcon={<UserOutlined style={{ color: 'var(--muted-foreground)' }} />}
        options={users.map((u) => ({
          value: u.id,
          label: (
            <div
              style={{
                display: 'flex',
                justifyContent: 'space-between',
                alignItems: 'center',
                flexWrap: 'wrap',
                gap: 6,
                padding: '2px 0',
                minWidth: 0,
              }}
            >
              <div style={{ minWidth: 0 }}>
                <strong style={{ color: 'var(--foreground)' }}>{u.fullName}</strong>
                <span style={{ color: 'var(--muted-foreground)', marginLeft: 6, fontSize: 12 }}>
                  (@{u.username})
                </span>
              </div>
              <div style={{ display: 'flex', alignItems: 'center', gap: 6, fontSize: 12, flexWrap: 'wrap' }}>
                <span style={{ color: 'var(--muted-foreground)' }}>
                  {u.phone ? `📞 ${u.phone}` : u.email}
                </span>
                <Tag
                  variant="filled"
                  style={{
                    background: 'var(--muted)',
                    color: 'var(--primary)',
                    fontWeight: 600,
                    fontSize: 11,
                    marginRight: 0,
                  }}
                >
                  ID: {u.id}
                </Tag>
                {u.status === 'Locked' && (
                  <Tag color="error" style={{ fontSize: 11, marginRight: 0 }}>
                    Bị khóa
                  </Tag>
                )}
              </div>
            </div>
          ),
        }))}
      />
    </div>
  )
}

