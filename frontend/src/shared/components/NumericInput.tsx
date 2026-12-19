import React, { useEffect, useLayoutEffect, useRef, useState } from 'react'
import { Input } from 'antd'
import type { InputRef } from 'antd'

const formatVndDots = (digits: string): string => {
  if (!digits) return ''
  const normalized = digits.replace(/^0+(?=\d)/, '')
  return normalized.replace(/\B(?=(\d{3})+(?!\d))/g, '.')
}

interface BaseNumericInputProps {
  rawDigits: string
  onDigitsChange: (digits: string) => void
  formatCurrency?: boolean
  prefix?: React.ReactNode
  suffix?: React.ReactNode
  placeholder?: string
  style?: React.CSSProperties
  className?: string
  size?: 'small' | 'middle' | 'large'
  disabled?: boolean
  maxLength?: number
  id?: string
  'aria-label'?: string
  onBlur?: React.FocusEventHandler<HTMLInputElement>
  onPressEnter?: React.KeyboardEventHandler<HTMLInputElement>
}

const BaseNumericInput: React.FC<BaseNumericInputProps> = ({
  rawDigits,
  onDigitsChange,
  formatCurrency = false,
  prefix,
  suffix,
  placeholder,
  style,
  className,
  size,
  disabled,
  maxLength,
  id,
  'aria-label': ariaLabel,
  onBlur,
  onPressEnter,
}) => {
  const inputRef = useRef<InputRef>(null)
  const [invalidError, setInvalidError] = useState(false)
  const [isShaking, setIsShaking] = useState(false)
  const errorTimerRef = useRef<number | null>(null)
  const shakeTimerRef = useRef<number | null>(null)
  const pendingDigitsBeforeCursorRef = useRef<number | null>(null)

  const displayValue = formatCurrency ? formatVndDots(rawDigits) : rawDigits

  useEffect(() => {
    return () => {
      if (errorTimerRef.current !== null) window.clearTimeout(errorTimerRef.current)
      if (shakeTimerRef.current !== null) window.clearTimeout(shakeTimerRef.current)
    }
  }, [])

  useLayoutEffect(() => {
    if (!formatCurrency || pendingDigitsBeforeCursorRef.current === null) return
    const inputEl = inputRef.current?.input
    if (!inputEl || document.activeElement !== inputEl) {
      pendingDigitsBeforeCursorRef.current = null
      return
    }

    const targetDigits = pendingDigitsBeforeCursorRef.current
    pendingDigitsBeforeCursorRef.current = null

    let seenDigits = 0
    let caretPos = displayValue.length
    for (let i = 0; i < displayValue.length; i++) {
      if (/\d/.test(displayValue[i])) {
        seenDigits++
      }
      if (seenDigits >= targetDigits) {
        caretPos = targetDigits === 0 ? 0 : i + 1
        break
      }
    }
    if (targetDigits === 0) caretPos = 0

    try {
      inputEl.setSelectionRange(caretPos, caretPos)
    } catch {
      // Bỏ qua nếu trình duyệt không hỗ trợ setSelectionRange
    }
  }, [displayValue, formatCurrency])

  const triggerInvalidFeedback = () => {
    setInvalidError(true)
    if (errorTimerRef.current !== null) window.clearTimeout(errorTimerRef.current)
    errorTimerRef.current = window.setTimeout(() => {
      setInvalidError(false)
    }, 2500)

    if (shakeTimerRef.current !== null) window.clearTimeout(shakeTimerRef.current)
    setIsShaking(false)
    window.requestAnimationFrame(() => {
      setIsShaking(true)
      shakeTimerRef.current = window.setTimeout(() => {
        setIsShaking(false)
      }, 360)
    })
  }

  const clearInvalidFeedback = () => {
    if (!invalidError) return
    setInvalidError(false)
    if (errorTimerRef.current !== null) {
      window.clearTimeout(errorTimerRef.current)
      errorTimerRef.current = null
    }
  }

  const handleKeyDown: React.KeyboardEventHandler<HTMLInputElement> = (e) => {
    if (e.ctrlKey || e.metaKey || e.altKey) return
    if (e.key.length === 1) {
      if (!/^[0-9]$/.test(e.key)) {
        e.preventDefault()
        triggerInvalidFeedback()
      } else {
        clearInvalidFeedback()
      }
    }
  }

  const handlePaste: React.ClipboardEventHandler<HTMLInputElement> = (e) => {
    const pasted = e.clipboardData.getData('text')
    if (!pasted) return

    if (/\D/.test(pasted)) {
      e.preventDefault()
      triggerInvalidFeedback()

      const digitsOnly = pasted.replace(/\D/g, '')
      if (!digitsOnly) return

      const inputEl = e.currentTarget
      const start = inputEl.selectionStart ?? displayValue.length
      const end = inputEl.selectionEnd ?? displayValue.length
      const nextRaw = displayValue.slice(0, start) + digitsOnly + displayValue.slice(end)
      const digitsBefore = (displayValue.slice(0, start) + digitsOnly).replace(/\D/g, '').length

      let nextDigits = nextRaw.replace(/\D/g, '')
      if (maxLength && !formatCurrency) {
        nextDigits = nextDigits.slice(0, maxLength)
      }
      pendingDigitsBeforeCursorRef.current = digitsBefore
      onDigitsChange(nextDigits)
    } else {
      clearInvalidFeedback()
    }
  }

  const handleChange: React.ChangeEventHandler<HTMLInputElement> = (e) => {
    const raw = e.target.value
    const hasInvalid = formatCurrency ? /[^0-9.]/.test(raw) : /\D/.test(raw)

    if (hasInvalid) {
      triggerInvalidFeedback()
    } else {
      clearInvalidFeedback()
    }

    const selectionStart = e.target.selectionStart ?? raw.length
    const digitsBefore = raw.slice(0, selectionStart).replace(/\D/g, '').length
    let nextDigits = raw.replace(/\D/g, '')
    if (maxLength && !formatCurrency) {
      nextDigits = nextDigits.slice(0, maxLength)
    }

    pendingDigitsBeforeCursorRef.current = digitsBefore
    onDigitsChange(nextDigits)
  }

  const wrapperClassName = [
    invalidError ? 'libri-input-invalid' : '',
    isShaking ? 'libri-input-invalid-shake' : '',
    className ?? '',
  ]
    .filter(Boolean)
    .join(' ')

  return (
    <div style={{ width: '100%' }}>
      <Input
        ref={inputRef}
        id={id}
        aria-label={ariaLabel}
        inputMode="numeric"
        value={displayValue}
        onKeyDown={handleKeyDown}
        onPaste={handlePaste}
        onChange={handleChange}
        onBlur={onBlur}
        onPressEnter={onPressEnter}
        prefix={prefix}
        suffix={suffix}
        placeholder={placeholder}
        size={size}
        disabled={disabled}
        maxLength={formatCurrency ? undefined : maxLength}
        className={wrapperClassName}
        style={style}
      />
      {invalidError && (
        <div className="libri-numeric-error-text" role="alert">
          Chỉ được nhập số
        </div>
      )}
    </div>
  )
}

export interface NumericInputProps {
  value?: number | null
  onChange?: (value: number | null) => void
  formatCurrency?: boolean
  prefix?: React.ReactNode
  suffix?: React.ReactNode
  placeholder?: string
  style?: React.CSSProperties
  className?: string
  size?: 'small' | 'middle' | 'large'
  disabled?: boolean
  maxLength?: number
  id?: string
  'aria-label'?: string
  onBlur?: React.FocusEventHandler<HTMLInputElement>
  onPressEnter?: React.KeyboardEventHandler<HTMLInputElement>
}

/**
 * Ô nhập số nguyên / tiền tệ VNĐ dùng cho Ant Design Form.
 * - Chặn gõ/dán ký tự không phải số, rung nhẹ + viền đỏ + hiện "Chỉ được nhập số".
 * - Khi formatCurrency=true: hiển thị kiểu 1.234.567 nhưng giá trị Form vẫn là number (1234567).
 */
export const NumericInput: React.FC<NumericInputProps> = ({
  value,
  onChange,
  ...rest
}) => {
  const rawDigits =
    value !== undefined && value !== null && !Number.isNaN(Number(value))
      ? String(Math.max(0, Math.trunc(Number(value))))
      : ''

  const handleDigitsChange = (digits: string) => {
    if (!digits) {
      onChange?.(null)
      return
    }
    onChange?.(Number(digits))
  }

  return (
    <BaseNumericInput
      rawDigits={rawDigits}
      onDigitsChange={handleDigitsChange}
      {...rest}
    />
  )
}

export interface DigitInputProps {
  value?: string | null
  onChange?: (value: string) => void
  prefix?: React.ReactNode
  suffix?: React.ReactNode
  placeholder?: string
  style?: React.CSSProperties
  className?: string
  size?: 'small' | 'middle' | 'large'
  disabled?: boolean
  maxLength?: number
  id?: string
  'aria-label'?: string
  onBlur?: React.FocusEventHandler<HTMLInputElement>
  onPressEnter?: React.KeyboardEventHandler<HTMLInputElement>
}

/**
 * Ô nhập chuỗi chỉ gồm chữ số (giữ nguyên số 0 ở đầu, phù hợp cho Số điện thoại).
 */
export const DigitInput: React.FC<DigitInputProps> = ({
  value,
  onChange,
  ...rest
}) => {
  const rawDigits = value ? String(value).replace(/\D/g, '') : ''

  return (
    <BaseNumericInput
      rawDigits={rawDigits}
      onDigitsChange={(digits) => onChange?.(digits)}
      {...rest}
    />
  )
}

