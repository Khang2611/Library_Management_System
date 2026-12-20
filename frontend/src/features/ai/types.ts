export interface ChatMessageDto {
  role: 'user' | 'model'
  text: string
}

export interface ChatResponse {
  reply: string
  toolsUsed: string[]
}

export interface ChatUiMessage extends ChatMessageDto {
  id: string
  isError?: boolean
}

