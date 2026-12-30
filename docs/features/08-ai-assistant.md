<!-- Role: Integration guide for the AI assistant. -->
# 8. AI assistant

**What it does:** staff ask questions in the ERP ("how many bangles are in stock in Dubai?") and get answers taken only from ERP data. It can only read. If the data does not support an answer, it refuses. The API also has a separate assistant for the public website, limited to published items and approved documents. The website has no chat screen for it yet.

## Files

| Part | Files |
| --- | --- |
| ERP chat panel | `frontend/src/app/features/chat/` |
| API | `backend/NbJewel.Api/Controllers/AiConversationsController.cs`, `backend/NbJewel.Api/Controllers/ChatController.cs` |
| Questions the AI can ask of the data | `backend/NbJewel.Api/Chat/ChatTools.cs`, `backend/NbJewel.Api/Chat/IChatDataReader.cs` |
| Gemini connection | `backend/NbJewel.Api/Chat/GeminiLlmClient.cs` (behind `backend/NbJewel.Api/Chat/ILlmClient.cs`) |
| Answer checks | `backend/NbJewel.Api/Chat/Guards.cs` |
| Conversations, limits and history | `backend/NbJewel.Api/Platform/` |
| Approved documents | `backend/NbJewel.Api/Knowledge/KnowledgeService.cs` |
| Tables | `docs/platform-schema.sql` |

## Endpoints

`{assistant}` is `erp` (needs `chat.read`) or `website` (public).

| Endpoint | Purpose |
| --- | --- |
| `POST /api/ai/{assistant}/conversations` | Start a conversation |
| `GET`, `POST /api/ai/{assistant}/conversations/{id}/messages` | Read or send messages |
| `DELETE /api/ai/{assistant}/conversations/{id}` | Delete it |
| `GET`, `POST /api/ai/knowledge/documents`, `PUT /api/ai/knowledge/documents/{id}` | Manage documents (`knowledge.manage`) |
| `POST /api/ai/knowledge/documents/{id}/publish`, `/revoke` | Approve or withdraw a document (`knowledge.manage`) |
| `POST /api/chat` | Older single-question endpoint (`chat.read`) |

## Add it

1. Create the tables in `docs/platform-schema.sql`. The assistant needs SQL Server and does not work in sample mode without it.
2. Copy the `Chat`, `Platform` and `Knowledge` folders and their registrations in `Program.cs`.
3. Copy the chat panel into your ERP layout, as `frontend/src/app/core/layout/shell.component.ts` does.
4. Set the Gemini key on the server only.
5. Complete the [data privacy checklist](../data-privacy-checklist.md) before using real data.

**Settings:** `GEMINI_API_KEY` (or `GEMINI_CHATBOT_API_KEY`), `GEMINI_MODEL`, `GEMINI_THINKING_LEVEL`, `AI_PLATFORM_CONNECTION`, `AI_DATA_PROTECTION_SECRET`. Limits are in the [AI gateway guide](../ai-gateway.md).
