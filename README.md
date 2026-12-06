# SmartSupportAgent

A .NET 10 customer support AI agent built with `Microsoft.Extensions.AI` and the Google Gemini API (`Google.GenAI`), featuring function/tool calling and a human-in-the-loop approval flow.

## Features

- **Order Lookup (`GetOrderById`):** Detects order IDs from incoming customer messages and retrieves order and shipping details.
- **Return Eligibility Check (`CheckReturnEligibility`):** Validates delivery status and the 14-day return window using deterministic C# business logic.
- **Human-in-the-Loop Draft Approval (`SaveDraftReply`):** Presents the generated reply draft for user confirmation (`e/h`) before saving it to the `drafts/` directory.

## Tech Stack

- .NET 10 Console App
- [`Google.GenAI`](https://www.nuget.org/packages/Google.GenAI) (`gemini-3.5-flash-lite`)
- [`Microsoft.Extensions.AI`](https://www.nuget.org/packages/Microsoft.Extensions.AI)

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
4. Example test prompts *(note: the system prompt and tool responses are currently configured in Turkish)*:
   - `Merhaba, ORD-101 numaralı siparişim nerede kaldı?`
   - `Merhaba, ORD-102 numaralı siparişimi iade etmek istiyorum.`
   - `ORD-103 numaralı akıllı saatimi iade edebilir miyim?`
