import { apiClient } from '@/shared/api/client'
import type { ApiResponse } from '@/shared/api/types'
import type {
  CancelPolicyVersionBody,
  CreatePolicyDraftBody,
  PolicyVersionSummaryDto,
  PublicPolicyResponseDto,
  UpdatePolicyVersionBody,
} from './types'

export const policyApi = {
  getPublicPolicy: async (): Promise<PublicPolicyResponseDto> => {
    const res = await apiClient.get<ApiResponse<PublicPolicyResponseDto>>('/api/policy/public')
    if (!res.data.data) {
      throw new Error(res.data.error || 'Không thể tải quy định thư viện')
    }
    return res.data.data
  },

  getVersions: async (): Promise<PolicyVersionSummaryDto[]> => {
    const res = await apiClient.get<ApiResponse<PolicyVersionSummaryDto[]>>('/api/policy/versions')
    return res.data.data || []
  },

  getVersionById: async (id: number): Promise<PolicyVersionSummaryDto> => {
    const res = await apiClient.get<ApiResponse<PolicyVersionSummaryDto>>(`/api/policy/versions/${id}`)
    if (!res.data.data) {
      throw new Error(res.data.error || 'Không tìm thấy phiên bản quy định')
    }
    return res.data.data
  },

  createDraft: async (body: CreatePolicyDraftBody): Promise<number> => {
    const res = await apiClient.post<ApiResponse<number>>('/api/policy/versions', body)
    return Number(res.data.data)
  },

  updateVersion: async (id: number, body: UpdatePolicyVersionBody): Promise<boolean> => {
    const res = await apiClient.put<ApiResponse<boolean>>(`/api/policy/versions/${id}`, body)
    return Boolean(res.data.data)
  },

  deleteDraft: async (id: number): Promise<boolean> => {
    const res = await apiClient.delete<ApiResponse<boolean>>(`/api/policy/versions/${id}`)
    return Boolean(res.data.data)
  },

  publishVersion: async (id: number): Promise<boolean> => {
    const res = await apiClient.post<ApiResponse<boolean>>(`/api/policy/versions/${id}/publish`)
    return Boolean(res.data.data)
  },

  cancelVersion: async (id: number, body: CancelPolicyVersionBody): Promise<boolean> => {
    const res = await apiClient.post<ApiResponse<boolean>>(`/api/policy/versions/${id}/cancel`, body)
    return Boolean(res.data.data)
  },
}

