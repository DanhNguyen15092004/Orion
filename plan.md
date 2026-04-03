# Browser-Centric AI Agent - Implementation Plan

## Project Overview
A Windows Background Service AI Agent built with C# / .NET 10 that automates web tasks across multiple platforms (Facebook, Google, X/Twitter, etc.) using real browser control via Playwright. The agent reads the Accessibility Object Model (AOM) to understand the UI (no screenshots), executes tasks via AI-driven ReAct loops, and reports results to Telegram.

---

## Technical Stack

| Component | Technology |
|-----------|-----------|
| **Language** | C# / .NET 10 (no Python) |
| **Browser Automation** | Playwright for .NET (`LaunchPersistentContextAsync`) |
| **LLM** | Qwen via Alibaba Cloud DashScope API (vision-capable model preferred) |
| **Notification** | Telegram Bot API (private chat) |
| **Architecture** | Windows Background Service |
| **Concurrency** | Sequential execution (Phase 1), Parallel execution (Phase 2) |

---

## Architecture Modules

### Module 1: PlaywrightManager
**Responsibilities:**
- Launch browser with `LaunchPersistentContextAsync` using per-account profiles
- Profile storage: `C:\AI_Agent_Profiles\{platform}\{accountName}\`
- Anti-bot detection flags:
  - `--disable-blink-features=AutomationControlled`
  - `--no-sandbox`
  - `--disable-infobars`
- Session persistence: After first manual login, reuse session completely (bypass 2FA)
- Multi-account support: Each account has an independent profile directory

**Key Considerations:**
- Profile directory creation and management
- Browser lifecycle management (start, stop, restart)
- Error handling for browser crashes

---

### Module 2: AomExtractor
**Responsibilities:**
- Inject JavaScript into the page to extract AOM
- Filter only interactive elements: `button`, `input`, `link`, `textarea`, `role=*`
- Return clean JSON with structure:
  ```json
  {
    "elementId": "unique-id",
    "role": "button",
    "name": "Submit",
    "placeholder": "",
    "boundingBox": { "x": 0, "y": 0, "width": 0, "height": 0 },
    "isVisible": true
  }
  ```
- **NO raw HTML** — only structured data

**Key Considerations:**
- JavaScript injection reliability
- Handling dynamic content / SPAs
- Performance optimization for large pages

---

### Module 3: ActionController
**Responsibilities:**
Execute commands from AI Brain:

| Method | Description |
|--------|-------------|
| `ClickElement(elementId)` | Click an interactive element |
| `TypeText(elementId, text)` | Type text into an input field |
| `NavigateTo(url)` | Navigate to a URL |
| `ScrollPage(direction, amount)` | Scroll the page |
| `WaitForElement(selector, timeoutMs)` | Wait for an element to appear |

**Key Considerations:**
- Error handling for missing/unreachable elements
- Retry mechanisms
- Execution logging for debugging

---

### Module 4: AiBrain (ReAct Loop)
**Responsibilities:**
- **ReAct Loop:** Observe → Think → Act → Verify
  1. **Observe:** Extract AOM via `AomExtractor`
  2. **Think:** Send AOM + task + history to Qwen, get next action
  3. **Act:** Execute action via `ActionController`
  4. **Verify:** Extract new AOM, check if action succeeded

- **Qwen Integration:**
  - Send: System Prompt + Current Task + AOM JSON + Step History
  - Receive: Structured JSON action or `{"status": "done"}`

- **Loop Exit Mechanisms:**
  - Maximum N steps (configurable)
  - Qwen returns `{"status": "done"}`
  - Error/failure detection

- **Step History:** Store all executed steps to prevent infinite loops

**Key Considerations:**
- Token limit management
- Prompt engineering for accuracy
- Rate limiting for DashScope API
- Timeout handling

---

### Module 5: TelegramNotifier
**Responsibilities:**
- Send notification to private chat on task completion or failure
- Message format:
  ```
  Task: {task name}
  Result: {success/failed}
  Steps executed: {count}
  Duration: {time}
  Details: {success message or failure step}
  ```

**Key Considerations:**
- Telegram Bot API integration
- Message formatting (Markdown/HTML)
- Error handling for network issues

---

## First Test Task

**Facebook Post Automation:**
1. Login to Facebook (using persistent profile)
2. Create a new post with predefined content
3. Verify the post was published
4. Send Telegram notification:
   - Success: `"Đã đăng bài thành công: {content}"`
   - Failure: `"Thất bại ở bước: {step}"`

---

## Implementation Roadmap

> **Note:** Each step must be reviewed and approved before proceeding to the next.

### Bước 1: Solution Setup & PlaywrightManager
- [ ] Initialize .NET 10 solution
- [ ] Install Playwright NuGet package
- [ ] Implement `PlaywrightManager.cs`:
  - `LaunchPersistentContextAsync` with per-account profiles
  - Anti-bot detection flags
  - Profile directory structure: `C:\AI_Agent_Profiles\{platform}\{accountName}\`
- [ ] Create multi-account profile directory management
- [ ] Basic browser lifecycle testing

**Deliverables:** Working browser launch with persistent session support

---

### Bước 2: AomExtractor
- [ ] Implement `AomExtractor.cs`
- [ ] JavaScript injection for AOM extraction
- [ ] Filter interactive elements only
- [ ] Return clean JSON structure (elementId, role, name, placeholder, boundingBox, isVisible)
- [ ] Test extraction on sample pages (Facebook, Google)

**Deliverables:** Accurate AOM extraction returning structured JSON

---

### Bước 3: ActionController
- [ ] Implement `ActionController.cs`
- [ ] `ClickElement(elementId)`
- [ ] `TypeText(elementId, text)`
- [ ] `NavigateTo(url)`
- [ ] `ScrollPage(direction, amount)`
- [ ] `WaitForElement(selector, timeoutMs)`
- [ ] Error handling and retry logic
- [ ] Test each action individually

**Deliverables:** Reliable browser action execution

---

### Bước 4: AiBrain (ReAct Loop)
- [ ] Implement `AiBrain.cs`
- [ ] DashScope API integration (Qwen)
- [ ] ReAct loop: Observe → Think → Act → Verify
- [ ] Structured JSON action parsing
- [ ] Loop exit mechanisms (max steps, done signal, errors)
- [ ] Step history management
- [ ] Test loop with simple tasks

**Deliverables:** Working AI-driven automation loop

---

### Bước 5: System Prompt Engineering
- [ ] Design system prompt for Qwen
- [ ] Instructions for reading AOM JSON
- [ ] Action command format based on elementId
- [ ] Task completion detection logic
- [ ] Edge case handling (missing elements, errors, loops)
- [ ] Test prompt effectiveness

**Deliverables:** Optimized system prompt for accurate AI decisions

---

### Bước 6: TelegramNotifier & Full Pipeline Integration
- [ ] Implement `TelegramNotifier.cs`
- [ ] Telegram Bot API integration
- [ ] Message formatting (success/failure)
- [ ] Connect all modules into complete pipeline
- [ ] End-to-end test with Facebook post task:
  - Login → Create post → Verify → Notify
- [ ] Debug and fix any integration issues

**Deliverables:** Complete working AI agent with Telegram reporting

---

## Project Structure (Proposed)

```
BrowserCentricAiAgent/
├── src/
│   ├── Managers/
│   │   └── PlaywrightManager.cs
│   ├── Extractors/
│   │   └── AomExtractor.cs
│   ├── Controllers/
│   │   └── ActionController.cs
│   ├── AI/
│   │   └── AiBrain.cs
│   ├── Notifiers/
│   │   └── TelegramNotifier.cs
│   ├── Models/
│   │   ├── AomElement.cs
│   │   ├── ActionCommand.cs
│   │   └── TaskResult.cs
│   ├── Services/
│   │   └── AgentWorker.cs (Background Service)
│   └── Program.cs
├── tests/
│   ├── PlaywrightManagerTests.cs
│   ├── AomExtractorTests.cs
│   ├── ActionControllerTests.cs
│   └── AiBrainTests.cs
├── config/
│   └── appsettings.json
└── BrowserCentricAiAgent.sln
```

---

## Configuration (appsettings.json)

```json
{
  "Playwright": {
    "ProfileBasePath": "C:\\AI_Agent_Profiles",
    "Headless": false,
    "SlowMo": 100
  },
  "DashScope": {
    "ApiKey": "your-api-key",
    "Model": "qwen-vl-max",
    "MaxTokens": 2000,
    "Temperature": 0.1
  },
  "Telegram": {
    "BotToken": "your-bot-token",
    "ChatId": "your-chat-id"
  },
  "AiBrain": {
    "MaxStepsPerTask": 20,
    "StepTimeoutMs": 30000
  }
}
```

---

## Risk Mitigation

| Risk | Mitigation |
|------|-----------|
| **Bot Detection** | Anti-bot flags, persistent profiles, human-like delays |
| **AOM Extraction Failures** | Fallback selectors, retry logic, logging |
| **LLM Hallucination** | Structured JSON output, validation, max steps |
| **Session Expiry** | Detection + manual login fallback notification |
| **Rate Limits (DashScope)** | Throttling, queuing, exponential backoff |
| **Platform UI Changes** | Modular AOM extraction, easy prompt updates |

---

## Future Enhancements (Phase 2)

- [ ] Parallel execution for multiple accounts
- [ ] Vision mode (screenshots for complex UI elements)
- [ ] Web dashboard for task management
- [ ] Task queue with priority scheduling
- [ ] Support for more platforms (LinkedIn, Instagram, etc.)
- [ ] Self-learning from user corrections

---

## Success Criteria

1. ✅ Agent can log into Facebook using persistent profile
2. ✅ Agent can create and publish a Facebook post autonomously
3. ✅ Agent verifies post was published successfully
4. ✅ Telegram notification sent with task result
5. ✅ No infinite loops or crashes
6. ✅ Multi-account support working correctly

---

## Notes

- All implementation in **C# / .NET 10 only** (no Python)
- **No screenshot-based** UI understanding — AOM only
- Each implementation step requires **review and approval** before proceeding
- Code quality: Follow C# conventions, add logging, handle errors gracefully
