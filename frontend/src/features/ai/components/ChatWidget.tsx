import React, { useEffect, useRef, useState } from 'react'
import { Button, Input, Spin, Tooltip } from 'antd'
import {
  CloseOutlined,
  MessageOutlined,
  ReloadOutlined,
  RobotOutlined,
  SendOutlined,
} from '@ant-design/icons'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '@/features/identity'
import { getErrorMessage } from '@/shared/utils/format'
import { aiApi } from '../api'
import type { ChatUiMessage } from '../types'

const CHAT_TTL_MS = 30 * 60 * 1000 // Tự động reset sau 30 phút không tương tác
const MAX_STORED_MESSAGES = 30

interface StoredChatSession {
  messages: ChatUiMessage[]
  expiresAt: number
}

const WELCOME_MESSAGE: ChatUiMessage = {
  id: 'welcome',
  role: 'model',
  text: 'Xin chào! Mình là **Libri AI**. Mình có thể giúp bạn tìm sách, giải đáp nội quy thư viện hoặc kiểm tra phiếu mượn, đặt mượn và tiền phạt của bạn.',
}

function getStorageKey(userId?: number): string {
  return `libri_ai_chat_${userId ?? 'guest'}`
}

function loadStoredMessages(storageKey: string): ChatUiMessage[] {
  try {
    const raw = localStorage.getItem(storageKey)
    if (!raw) return [WELCOME_MESSAGE]
    const parsed = JSON.parse(raw) as StoredChatSession
    if (!parsed?.expiresAt || Date.now() > parsed.expiresAt || !Array.isArray(parsed.messages) || parsed.messages.length === 0) {
      localStorage.removeItem(storageKey)
      return [WELCOME_MESSAGE]
    }
    return parsed.messages
  } catch {
    localStorage.removeItem(storageKey)
    return [WELCOME_MESSAGE]
  }
}

function saveStoredMessages(storageKey: string, messages: ChatUiMessage[]) {
  try {
    const nonWelcome = messages.filter((m) => m.id !== 'welcome')
    if (nonWelcome.length === 0) {
      localStorage.removeItem(storageKey)
      return
    }
    const trimmed = [WELCOME_MESSAGE, ...nonWelcome.slice(-MAX_STORED_MESSAGES)]
    const payload: StoredChatSession = {
      messages: trimmed,
      expiresAt: Date.now() + CHAT_TTL_MS,
    }
    localStorage.setItem(storageKey, JSON.stringify(payload))
  } catch {
    // Bỏ qua nếu trình duyệt chặn localStorage
  }
}

function renderInlineMarkdown(text: string, onNavigate: (path: string) => void): React.ReactNode[] {
  const tokenRegex = /(\[[^\]]+\]\([^)]+\)|\*\*[^*]+\*\*)/g
  const parts = text.split(tokenRegex)

  return parts.map((part, idx) => {
    const linkMatch = part.match(/^\[([^\]]+)\]\(([^)]+)\)$/)
    if (linkMatch) {
      const [, label, href] = linkMatch
      const isInternal = href.startsWith('/')
      return (
        <a
          key={idx}
          href={href}
          onClick={(e) => {
            if (isInternal) {
              e.preventDefault()
              onNavigate(href)
            }
          }}
          target={isInternal ? undefined : '_blank'}
          rel={isInternal ? undefined : 'noopener noreferrer'}
          style={{
            color: 'var(--primary)',
            fontWeight: 600,
            textDecoration: 'underline',
            textUnderlineOffset: 2,
          }}
        >
          {label}
        </a>
      )
    }

    const boldMatch = part.match(/^\*\*([^*]+)\*\*$/)
    if (boldMatch) {
      return <strong key={idx}>{boldMatch[1]}</strong>
    }

    return <React.Fragment key={idx}>{part}</React.Fragment>
  })
}

function renderFormattedText(text: string, onNavigate: (path: string) => void): React.ReactNode {
  const lines = text.split('\n')
  return lines.map((line, i) => (
    <div key={i} style={{ marginBottom: i < lines.length - 1 ? 4 : 0 }}>
      {line.trim() === '' ? '\u00A0' : renderInlineMarkdown(line, onNavigate)}
    </div>
  ))
}

export const ChatWidget: React.FC = () => {
  const navigate = useNavigate()
  const { isAuthenticated, user } = useAuth()
  const storageKey = getStorageKey(user?.id)
  const [open, setOpen] = useState(false)
  const [input, setInput] = useState('')
  const [sending, setSending] = useState(false)
  const [messages, setMessages] = useState<ChatUiMessage[]>(() => loadStoredMessages(storageKey))
  const listEndRef = useRef<HTMLDivElement | null>(null)

  // Nạp lại lịch sử tương ứng khi đổi tài khoản hoặc đăng xuất
  useEffect(() => {
    setMessages(loadStoredMessages(storageKey))
  }, [storageKey])

  // Kiểm tra hết hạn mỗi khi mở khung chat
  useEffect(() => {
    if (open) {
      const fresh = loadStoredMessages(storageKey)
      if (fresh.length === 1 && messages.length > 1) {
        setMessages(fresh)
      }
      listEndRef.current?.scrollIntoView({ behavior: 'smooth' })
    }
  }, [open, storageKey]) // eslint-disable-line react-hooks/exhaustive-deps

  useEffect(() => {
    if (open) {
      listEndRef.current?.scrollIntoView({ behavior: 'smooth' })
    }
  }, [messages, open, sending])

  const quickPrompts = isAuthenticated
    ? [
        'Tôi đang mượn những sách gì?',
        'Tôi có phiếu phạt nào không?',
        'Quy định phạt quá hạn?',
        'Tìm sách lập trình',
      ]
    : [
        'Quy định mượn sách thế nào?',
        'Phạt quá hạn bao nhiêu tiền?',
        'Tìm sách Clean Code',
      ]

  const sendMessage = async (rawText: string) => {
    const text = rawText.trim()
    if (!text || sending) return

    const currentMessages = loadStoredMessages(storageKey)
    const userMsg: ChatUiMessage = {
      id: `u-${Date.now()}`,
      role: 'user',
      text,
    }

    const historyForApi = currentMessages
      .filter((m) => m.id !== 'welcome' && !m.isError)
      .map((m) => ({ role: m.role, text: m.text }))

    const nextWithUser = [...currentMessages, userMsg]
    setMessages(nextWithUser)
    saveStoredMessages(storageKey, nextWithUser)
    setInput('')
    setSending(true)

    try {
      const res = await aiApi.chat(text, historyForApi)
      const nextWithReply: ChatUiMessage[] = [
        ...nextWithUser,
        {
          id: `m-${Date.now()}`,
          role: 'model',
          text: res.reply,
        },
      ]
      setMessages(nextWithReply)
      saveStoredMessages(storageKey, nextWithReply)
    } catch (err: unknown) {
      const nextWithError: ChatUiMessage[] = [
        ...nextWithUser,
        {
          id: `e-${Date.now()}`,
          role: 'model',
          text: getErrorMessage(err, 'Không thể kết nối tới trợ lý AI. Vui lòng thử lại.'),
          isError: true,
        },
      ]
      setMessages(nextWithError)
      saveStoredMessages(storageKey, nextWithError)
    } finally {
      setSending(false)
    }
  }

  const handleReset = () => {
    localStorage.removeItem(storageKey)
    setMessages([WELCOME_MESSAGE])
    setInput('')
  }

  return (
    <div
      style={{
        position: 'fixed',
        right: 20,
        bottom: 20,
        zIndex: 1050,
        display: 'flex',
        flexDirection: 'column',
        alignItems: 'flex-end',
        gap: 12,
      }}
    >
      {open && (
        <div
          role="dialog"
          aria-label="Trợ lý thư viện Libri AI"
          style={{
            width: 'min(370px, calc(100vw - 32px))',
            height: 'min(520px, calc(100vh - 104px))',
            background: 'var(--card)',
            border: '1px solid var(--border-strong, var(--border))',
            borderRadius: 'var(--radius, 12px)',
            boxShadow: '0 18px 48px rgba(15, 23, 42, 0.18)',
            display: 'flex',
            flexDirection: 'column',
            overflow: 'hidden',
          }}
        >
          {/* Header */}
          <div
            style={{
              background: 'var(--primary)',
              color: '#FBF7EC',
              padding: '12px 14px',
              display: 'flex',
              alignItems: 'center',
              justifyContent: 'space-between',
              gap: 8,
            }}
          >
            <div style={{ display: 'flex', alignItems: 'center', gap: 10, minWidth: 0 }}>
              <div
                style={{
                  width: 34,
                  height: 34,
                  borderRadius: '50%',
                  background: 'rgba(176, 141, 60, 0.24)',
                  border: '1px solid rgba(176, 141, 60, 0.65)',
                  display: 'flex',
                  alignItems: 'center',
                  justifyContent: 'center',
                  flexShrink: 0,
                }}
              >
                <RobotOutlined style={{ color: '#F3D27A', fontSize: 17 }} />
              </div>
              <div style={{ minWidth: 0 }}>
                <div style={{ fontWeight: 700, fontSize: 14, lineHeight: 1.2 }}>Trợ lý Libri AI</div>
                <div style={{ fontSize: 11.5, color: 'rgba(251, 247, 236, 0.78)', whiteSpace: 'nowrap', overflow: 'hidden', textOverflow: 'ellipsis' }}>
                  Tra cứu sách, nội quy &amp; phiếu của bạn
                </div>
              </div>
            </div>

            <div style={{ display: 'flex', alignItems: 'center', gap: 4 }}>
              <Tooltip title="Cuộc trò chuyện mới">
                <Button
                  type="text"
                  size="small"
                  icon={<ReloadOutlined />}
                  onClick={handleReset}
                  style={{ color: '#FBF7EC' }}
                  aria-label="Làm mới cuộc trò chuyện"
                />
              </Tooltip>
              <Button
                type="text"
                size="small"
                icon={<CloseOutlined />}
                onClick={() => setOpen(false)}
                style={{ color: '#FBF7EC' }}
                aria-label="Đóng khung chat"
              />
            </div>
          </div>

          {/* Messages */}
          <div
            style={{
              flex: 1,
              overflowY: 'auto',
              padding: '12px 12px 8px',
              background: 'var(--background)',
              display: 'flex',
              flexDirection: 'column',
              gap: 10,
            }}
          >
            {messages.map((msg) => {
              const isUser = msg.role === 'user'
              return (
                <div
                  key={msg.id}
                  style={{
                    display: 'flex',
                    justifyContent: isUser ? 'flex-end' : 'flex-start',
                  }}
                >
                  <div
                    style={{
                      maxWidth: '85%',
                      padding: '9px 12px',
                      borderRadius: isUser ? '14px 14px 4px 14px' : '14px 14px 14px 4px',
                      background: isUser
                        ? 'var(--primary)'
                        : msg.isError
                          ? '#fef2f2'
                          : 'var(--card)',
                      color: isUser
                        ? '#FBF7EC'
                        : msg.isError
                          ? '#991b1b'
                          : 'var(--foreground)',
                      border: isUser
                        ? 'none'
                        : msg.isError
                          ? '1px solid #fecaca'
                          : '1px solid var(--border)',
                      fontSize: 13,
                      lineHeight: 1.55,
                      wordBreak: 'break-word',
                    }}
                  >
                    {isUser
                      ? msg.text
                      : renderFormattedText(msg.text, (path) => navigate(path))}
                  </div>
                </div>
              )
            })}

            {messages.length === 1 && !sending && (
              <div style={{ display: 'flex', flexWrap: 'wrap', gap: 6, marginTop: 2 }}>
                {quickPrompts.map((q) => (
                  <button
                    key={q}
                    type="button"
                    onClick={() => sendMessage(q)}
                    style={{
                      background: 'var(--card)',
                      border: '1px solid var(--border)',
                      borderRadius: 999,
                      padding: '5px 10px',
                      fontSize: 12,
                      color: 'var(--primary)',
                      cursor: 'pointer',
                      textAlign: 'left',
                    }}
                  >
                    {q}
                  </button>
                ))}
              </div>
            )}

            {sending && (
              <div style={{ display: 'flex', justifyContent: 'flex-start' }}>
                <div
                  style={{
                    padding: '8px 12px',
                    borderRadius: '14px 14px 14px 4px',
                    background: 'var(--card)',
                    border: '1px solid var(--border)',
                    display: 'inline-flex',
                    alignItems: 'center',
                    gap: 8,
                    fontSize: 12.5,
                    color: 'var(--muted-foreground)',
                  }}
                >
                  <Spin size="small" />
                  <span>Đang tra cứu...</span>
                </div>
              </div>
            )}

            <div ref={listEndRef} />
          </div>

          {/* Input */}
          <div
            style={{
              padding: '10px 12px',
              background: 'var(--card)',
              borderTop: '1px solid var(--border)',
              display: 'flex',
              alignItems: 'flex-end',
              gap: 8,
            }}
          >
            <Input.TextArea
              value={input}
              onChange={(e) => setInput(e.target.value)}
              onKeyDown={(e) => {
                if (e.key === 'Enter' && !e.shiftKey) {
                  e.preventDefault()
                  sendMessage(input)
                }
              }}
              placeholder="Nhập câu hỏi về sách, nội quy, phiếu mượn..."
              autoSize={{ minRows: 1, maxRows: 3 }}
              maxLength={1000}
              disabled={sending}
              style={{ borderRadius: 'var(--radius-sm, 8px)', fontSize: 13 }}
            />
            <Button
              type="primary"
              icon={<SendOutlined />}
              onClick={() => sendMessage(input)}
              loading={sending}
              disabled={!input.trim()}
              aria-label="Gửi tin nhắn"
              style={{
                background: 'var(--primary)',
                borderColor: 'var(--primary)',
                height: 34,
                flexShrink: 0,
              }}
            />
          </div>
        </div>
      )}

      {/* Floating Toggle Button */}
      <Tooltip title={open ? 'Thu gọn trợ lý' : 'Hỏi trợ lý Libri AI'} placement="left">
        <button
          type="button"
          onClick={() => setOpen((prev) => !prev)}
          aria-label="Mở trợ lý AI"
          style={{
            width: 54,
            height: 54,
            borderRadius: '50%',
            background: 'var(--primary)',
            color: '#FBF7EC',
            border: '2px solid #B08D3C',
            boxShadow: '0 8px 24px rgba(31, 58, 46, 0.32)',
            display: 'flex',
            alignItems: 'center',
            justifyContent: 'center',
            cursor: 'pointer',
            fontSize: 22,
            transition: 'transform 0.15s ease',
          }}
        >
          {open ? <CloseOutlined /> : <MessageOutlined />}
        </button>
      </Tooltip>
    </div>
  )
}

