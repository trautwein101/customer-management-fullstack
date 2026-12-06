# Contract: Assistant HTTP API

## `POST /api/assistant/ask`

**Auth**: `Authorization: Bearer <JWT>` and the `Admin` role. Rate limit: 10 per minute per user.

**Request** (`application/json`):

```json
{ "question": "How many active customers do we have?" }
```

**Responses**:

| Status | When | Body |
|---|---|---|
| 200 | The question was handled, including declines and the model's safety refusals | `{ "answer": "There are 12 active customers.", "outcome": "Answered" }` (outcome is `Answered` / `NoMatch` / `Declined` / `Unsupported`). A safety refusal is returned as `Declined` with a fixed polite message. An ungrounded answer is returned as `Unsupported` with fallback text. |
| 400 | The question is missing, whitespace-only or longer than 500 characters | ValidationProblemDetails |
| 401 | No token, or the token has expired | empty (JwtBearer) |
| 403 | Signed in but not `Admin` | empty |
| 429 | More than 10 per minute | ProblemDetails `title: "Too many questions"` |
| 503 | AI provider timeout or error (with the simulated provider: the `#simulate-error` or `#simulate-timeout` trigger) | ProblemDetails `title: "Assistant temporarily unavailable"`, with no internal details |

**401/403 bodies**: these are empty because the JwtBearer and authorization middleware answer them
directly. Constitution Principle II allows this, and it matches the existing customer endpoints.
Accepted as is.

Cancellation: the request token is forwarded. If the client goes away, the AI call is aborted.

**Provider independence**: this contract is the same for every provider. The simulated provider
(default) and the optional Anthropic provider produce the same statuses and body shapes. Only the
answer wording differs.
