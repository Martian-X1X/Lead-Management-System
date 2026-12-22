# Lead Management System

A small lead management app built against the provided assessment brief. It supports lead CRUD + status management, a real third-party enrichment integration, and an AI integration that categorizes leads (Hot/Warm/Cold) with a structured JSON result. Runs with one Docker command.

## Stack
- **Backend:** .NET 9 (ASP.NET Core Web API), Clean Architecture (Domain / Application / Infrastructure / Api)
- **Database:** PostgreSQL 16 (EF Core + Npgsql)
- **Frontend:** React (Vite, JavaScript) + plain CSS
- **Infra:** Docker / Docker Compose
- **Tests:** xUnit + Moq

## Features mapped to the brief
- **Lead management:** create, view, update, delete leads; fields: name, email, phone, company, message; status: `New / Contacted / Qualified / Closed`.
- **Third-party integration:** AbstractAPI Company Enrichment (domain lookup) with server-side auth, input validation, and safe error handling.
- **AI integration:** analyzes incoming lead info, categorizes as **Hot/Warm/Cold**, generates a short summary + recommended next action, and returns/stores a **structured JSON** result. Runs automatically on lead creation (best-effort) and on-demand via endpoint/button.
- **Technical:** relational DB schema, REST APIs, simple usable UI, input validation, rate limiting, CORS, and safe secret handling.
- **Docs:** setup/run instructions, env vars, architecture, and AI-tool disclosure.

## Quick start (one command)
**Prerequisite:** Docker Desktop (or Docker Engine + Compose).

1. Create your env file:
   ```powershell
   Copy-Item .env.example .env
   ```
   (macOS/Linux: `cp .env.example .env`)
2. (Optional) edit `.env`:
   - `COMPANY_ENRICHMENT_API_KEY` — AbstractAPI key (enables real enrichment)
   - `OPENAI_API_KEY` — OpenAI key (enables real AI; without it a safe local fallback still categorizes leads)
   - change `POSTGRES_PASSWORD`
3. Run:
   ```bash
   docker compose up --build
   ```
4. Open:
   - App: http://localhost:3000
   - API / Swagger: http://localhost:8080/swagger
   - Health: http://localhost:8080/health

Stop: `docker compose down` (add `-v` to also remove the DB volume).

## Environment variables
See `.env.example`. Key ones:
- `POSTGRES_DB`, `POSTGRES_USER`, `POSTGRES_PASSWORD`
- `COMPANY_ENRICHMENT_API_KEY` (AbstractAPI Company Enrichment)
- `OPENAI_API_KEY`, `OPENAI_MODEL` (default `gpt-4o-mini`)

Secrets are read from env vars / `.env` only. `.env` is gitignored; keep `.env.example` blank so no keys are committed.

## API (main endpoints)
- `GET /api/leads?search=&status=&page=&pageSize=` — list (paged, search/filter)
- `GET /api/leads/stats` — status + AI category counts
- `GET /api/leads/{id}` — lead details
- `POST /api/leads` — create lead (triggers AI analysis)
- `PUT /api/leads/{id}` — update lead
- `DELETE /api/leads/{id}` — delete lead
- `GET /api/leads/{id}/activities` — activity timeline
- `POST /api/leads/{id}/ai-insight` — (re)run AI analysis; returns structured JSON
- `GET /api/enrichment/company?domain=example.com` — third-party enrichment

Example AI response (structured JSON):
```json
{
  "summary": "Referral lead from Acme asking for pricing and a demo.",
  "recommendedNextAction": "Contact within 24 hours and book a discovery call.",
  "category": "Hot",
  "score": 84,
  "provider": "openai"
}
```

## Third-party integration (AbstractAPI Company Enrichment)
- **What:** looks up company data by domain (name, industry, location, employee count) to enrich a lead.
- **Where:** `backend/src/LeadManagement.Infrastructure/Services/CompanyEnrichmentService.cs`, exposed via `GET /api/enrichment/company`.
- **Auth:** API key passed server-side; never exposed to the browser.
- **Error/edge handling:** domain is normalized/validated (rejects bad input), missing key -> clear config error, unknown domain -> 404, upstream failure -> safe 502 (no secrets/stack traces leaked). Frontend shows the message.

## AI integration
- **What:** analyzes lead name/company/message/status/source/value and returns `category` (Hot/Warm/Cold), `summary`, `recommendedNextAction`, `score` (0-100) as strict JSON.
- **Where:** `backend/src/LeadManagement.Infrastructure/Services/OpenAiInsightsService.cs`; invoked by `LeadService` on create and by `POST /api/leads/{id}/ai-insight`.
- **Provider:** OpenAI Chat Completions (`gpt-4o-mini` by default), JSON response format requested; parsed defensively.
- **Fallback & safety:** if no API key or the provider fails, a deterministic local heuristic produces the same structured result (so the feature and tests work offline). Provider is reported (`openai` or `local-fallback`). Keys stay server-side; errors logged without leaking secrets.
- **Manual re-run:** "Run AI analysis" button / POST endpoint.

## Architecture & decisions
- **Clean Architecture:** Domain (entities/enums/interfaces) -> Application (DTOs, use-cases, validation) -> Infrastructure (EF Core/Postgres, integrations) -> Api (controllers, middleware). Business rules don't depend on frameworks.
- **Repository + service layers:** controllers stay thin; `LeadService` owns validation/orchestration.
- **DB:** PostgreSQL with two tables: `leads` (unique email index, status/category fields, AI result columns) and `lead_activities` (FK cascade, timeline). Schema auto-created via `EnsureCreated()` for one-command demo. **Trade-off:** use EF migrations for real schema evolution.
- **Security:** server-side validation + DB constraints, EF parameterized queries, CORS allowlist, fixed-window rate limiting, centralized exception middleware (no stack traces to clients), secrets via env vars only.
- **UI:** intentionally simple/functional (per brief).

## Project structure
```text
backend/src/
  LeadManagement.Domain/         # Entities, enums, interfaces
  LeadManagement.Application/    # DTOs, services, validation
  LeadManagement.Infrastructure/ # EF Core, repos, OpenAI + enrichment services
  LeadManagement.Api/            # Controllers, middleware, Program.cs
backend/tests/LeadManagement.UnitTests/
frontend/src/                    # React UI (api client, App, styles)
docker-compose.yml  .env.example  README.md
```

## Running tests
With .NET 9 SDK installed:
```bash
dotnet test LeadManagement.sln
```
Covers: lead creation validation/duplicate-email/status-change, AI auto-analysis on create, AI fallback categorization, enrichment input/config/error handling.

## AI tools used (disclosure)
- **Tool:** OpenCode (GPT-5.2/Codex-style coding agent) to scaffold and refactor code.
- **How:** used to generate an initial Clean Architecture skeleton and boilerplate, then I reviewed/adjusted to match the assessment brief (Hot/Warm/Cold categorization, message field, required statuses, structured JSON, auto-analysis on create, safe fallback, secret handling). All code was reviewed for correctness and security; secrets are env-based. I can explain any part of the implementation.

## Known limitations / next steps
- `EnsureCreated` instead of migrations (fine for demo; switch for production).
- No auth/multi-user (out of scope for the brief).
- AI fallback is heuristic (deterministic, offline-safe); real model used when `OPENAI_API_KEY` is set.
- Basic pagination (page/size) but no cursor pagination.
