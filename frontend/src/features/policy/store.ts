import { useEffect, useState } from 'react'
import { policyApi } from './api'
import {
  DEFAULT_LIBRARY_POLICY,
  type LibraryPolicyDto,
  type PublicPolicyResponseDto,
  type UpcomingPolicyDto,
} from './types'

const CACHE_TTL_MS = 30_000

interface PolicyStoreState {
  policy: LibraryPolicyDto
  upcoming: UpcomingPolicyDto | null
  loaded: boolean
  loading: boolean
  lastFetchedAt: number
}

let state: PolicyStoreState = {
  policy: DEFAULT_LIBRARY_POLICY,
  upcoming: null,
  loaded: false,
  loading: false,
  lastFetchedAt: 0,
}

let inflightPromise: Promise<PublicPolicyResponseDto> | null = null
const listeners = new Set<(s: PolicyStoreState) => void>()

const notify = () => {
  for (const listener of listeners) {
    listener(state)
  }
}

export async function fetchPublicPolicy(force = false): Promise<PublicPolicyResponseDto> {
  const now = Date.now()
  if (!force && state.loaded && now - state.lastFetchedAt < CACHE_TTL_MS) {
    return { current: state.policy, upcoming: state.upcoming }
  }

  if (inflightPromise && !force) {
    return inflightPromise
  }

  state = { ...state, loading: true }
  notify()

  const request = policyApi
    .getPublicPolicy()
    .then((data) => {
      state = {
        policy: data.current || DEFAULT_LIBRARY_POLICY,
        upcoming: data.upcoming ?? null,
        loaded: true,
        loading: false,
        lastFetchedAt: Date.now(),
      }
      notify()
      return data
    })
    .catch(() => {
      // Fail-safe: giữ nguyên giá trị đã biết gần nhất hoặc mặc định
      state = {
        ...state,
        loaded: true,
        loading: false,
      }
      notify()
      return { current: state.policy, upcoming: state.upcoming }
    })
    .finally(() => {
      inflightPromise = null
    })

  inflightPromise = request
  return request
}

export function invalidatePublicPolicyCache(): void {
  state = { ...state, lastFetchedAt: 0 }
  void fetchPublicPolicy(true)
}

export interface LegacyLibraryRules {
  standardBorrowDays: number
  maxRenewTimes: number
  renewalExtensionDays: number
  finePerDayVND: number
  maxConcurrentLoans: number
  maxConcurrentReservations: number
  reservationHoldHours: number
  reservationHandoverHoldHours: number
  fineCapMultiplier: number
  finePaymentDueDays: number
  fineGraceDays: number
  dueSoonRemindDays: number
}

export function toLegacyLibraryRules(policy: LibraryPolicyDto): LegacyLibraryRules {
  return {
    standardBorrowDays: policy.standardLoanDays,
    maxRenewTimes: policy.maxRenewals,
    renewalExtensionDays: policy.renewalExtensionDays,
    finePerDayVND: policy.fineDailyRate,
    maxConcurrentLoans: policy.maxActiveLoans,
    maxConcurrentReservations: policy.maxActiveReservations,
    reservationHoldHours: policy.reservationHoldHours,
    reservationHandoverHoldHours: policy.reservationHandoverHoldHours,
    fineCapMultiplier: policy.fineCapMultiplier,
    finePaymentDueDays: policy.finePaymentDueDays,
    fineGraceDays: policy.fineGraceDays,
    dueSoonRemindDays: policy.dueSoonRemindDays,
  }
}

export function usePublicPolicy() {
  const [snapshot, setSnapshot] = useState<PolicyStoreState>(state)

  useEffect(() => {
    const listener = (next: PolicyStoreState) => setSnapshot(next)
    listeners.add(listener)

    if (!state.loaded || Date.now() - state.lastFetchedAt >= CACHE_TTL_MS) {
      void fetchPublicPolicy()
    }

    return () => {
      listeners.delete(listener)
    }
  }, [])

  return {
    policy: snapshot.policy,
    upcoming: snapshot.upcoming,
    rules: toLegacyLibraryRules(snapshot.policy),
    loaded: snapshot.loaded,
    loading: snapshot.loading,
    refresh: () => fetchPublicPolicy(true),
  }
}

