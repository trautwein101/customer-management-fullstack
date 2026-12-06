// Mirrors the HTTP contract (specs/001-ai-customer-assistant/contracts/assistant-api.md).

/** data-model.md AskAssistantRequestDto.Question: 1–500 characters, not whitespace-only. */
export interface AskAssistantRequest {
  question: string;
}

/** The outcomes that can appear in a 200 response (data-model.md AskAssistantResponseDto.Outcome). */
export type AssistantOutcome = 'Answered' | 'NoMatch' | 'Declined' | 'Unsupported';

/** data-model.md AskAssistantResponseDto.Answer and AskAssistantResponseDto.Outcome. */
export interface AskAssistantResponse {
  answer: string;
  outcome: AssistantOutcome;
}

/** One question and answer shown on the page. Display only: never sent back (FR-005). */
export interface AssistantExchange {
  question: string;
  answer: string;
  outcome: AssistantOutcome;
}
