import { apiClient } from '@/shared/api/client'
import type { ApiResponse } from '@/shared/api/types'
import type { ChatMessageDto, ChatResponse } from './types'

export const aiApi = {
  chat: async (message: string, history: ChatMessageDto[]): Promise<ChatResponse> => {
    const res = await apiClient.post<ApiResponse<ChatResponse>>(
      '/api/ai/chat',
      {
        message,
        history: history.slice(-8),
      },
      { timeout: 30000 }
    )
    if (!res.data.success || !res.data.data) {
      throw new Error(res.data.error || 'Không nhận được phản hồi từ trợ lý AI.')
    }
    return res.data.data
  },
}

