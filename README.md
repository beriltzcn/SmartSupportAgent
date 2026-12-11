# SmartSupportAgent

A .NET 10 customer support AI agent built with ASP.NET Core Minimal API, `Microsoft.Extensions.AI`, and the Google Gemini API (`Google.GenAI`), featuring a browser-based UI, multi-turn conversation memory, model retry/fallback, JSON persistence, and human-in-the-loop approval flows.

## Features

- **Web UI & API (`wwwroot/index.html`, `Program.cs`):** Browser-based support dashboard showing chat history, live tool execution badges, and approval cards.
- **Multi-Turn Memory & Resilience:** Retains conversation context across turns (`AddMessages`), supports resetting sessions, and automatically retries/falls back from `gemini-3.5-flash-lite` to `gemini-3.8-flash` on transient `ServerError` / `HttpRequestException` failures.
- **Persistent Orders (`orders.json`):** Loads orders from `orders.json` (auto-creating sample orders `ORD-101`, `ORD-102`, `ORD-103` on first run) and persists status updates on cancellation.
- **5 AI Tools (`SupportTools.cs`):**
  - `GetOrderById`: Retrieves customer, product, shipping status, and order date.
  - `CheckReturnEligibility`: Validates delivery status and the 14-day return window using deterministic C# rules.
  - `PrepareDraftReply`: Prepares a reply draft in the customer's language (Turkish or English) for user approval (`Approve` saves to `drafts/`).
  - `PrepareOrderCancel`: Prepares a cancellation request for undelivered orders for user approval (`Approve` updates `orders.json`).
  - `EscalateToHuman`: Creates an escalation ticket in `escalations/` for requests outside the agent's authority (e.g., address changes, damaged items, billing issues).

## Tech Stack

- .NET 10 (`Microsoft.NET.Sdk.Web`)
- [`Google.GenAI`](https://www.nuget.org/packages/Google.GenAI) (`gemini-3.5-flash-lite` primary, `gemini-3.8-flash` fallback)
- [`Microsoft.Extensions.AI`](https://www.nuget.org/packages/Microsoft.Extensions.AI)
- Vanilla HTML/CSS/JavaScript frontend (`wwwroot/index.html`)

## Getting Started

1. Get a free `GEMINI_API_KEY` from [Google AI Studio](https://aistudio.google.com).
2. Set the API key as an environment variable:
   ```powershell
   setx GEMINI_API_KEY "your-api-key"
   ```
   *(Open a new terminal window after setting the variable.)*
3. Run the application:
   ```powershell
   dotnet run
   ```
4. Open the `http://localhost:<port>` URL printed in the terminal.
5. Example test prompts *(the system prompt and tool responses are configured in Turkish, and replies adapt to Turkish or English)*:
   - `Merhaba, ORD-101 numaralı siparişimi vazgeçtiğim için iptal etmek istiyorum.`
   - `Merhaba, ORD-102 numaralı siparişimi iade etmek istiyorum.`
   - `ORD-103 numaralı akıllı saatimi iade edebilir miyim?`
   - `ORD-102 ürünüm kırık geldi ve teslimat adresimi değiştirmek istiyorum.`
   - `Hi, I want to return order ORD-102.`
