# API Navigator

**API Navigator is an API discovery and AI-assisted recommendation platform that helps developers find public APIs and assess which services may fit a project.**

The project is an actively developed, backend-focused portfolio application built with C# and ASP.NET Core Web API. It combines a curated API catalogue with external API discovery through APIs.guru and an optional AI recommendation endpoint.

The backend is organized into API, Application, and Infrastructure projects. A React and TypeScript frontend, deeper OpenAPI processing, and controlled API request testing remain future work.

## What the application currently does

- Searches a curated catalogue of five public APIs.
- Retrieves a catalogue entry by its stable ID.
- Searches the external APIs.guru directory and normalizes matching results.
- Uses an AI recommendation service to analyse candidates returned by the external directory.
- Exposes a health-check endpoint.
- Uses dependency injection, asynchronous HTTP calls, cancellation tokens, and in-memory caching.
- Includes unit and integration test projects.
- Uses GitHub Actions for automated .NET build and test workflow execution.

## Current API endpoints

| Method | Endpoint | Purpose |
|---|---|---|
| GET | `/health` | Returns the API host health status. |
| GET | `/api/catalogue` | Lists/searches curated API catalogue entries. |
| GET | `/api/catalogue/{id}` | Retrieves one curated catalogue entry. |
| GET | `/api/discovery?search=weather` | Searches APIs.guru for external API listings. |
| POST | `/api/assistant/recommendations` | Finds external candidates and asks the configured AI provider to assess them. |

### Catalogue search examples

```http
GET /api/catalogue
GET /api/catalogue?search=weather
GET /api/catalogue?category=Books
GET /api/catalogue?search=weather&category=Weather
```

The curated catalogue currently includes:

- **JSONPlaceholder** — mock REST data for prototyping.
- **Open-Meteo** — weather forecasts and historical weather data.
- **REST Countries** — country and geography information.
- **Dog CEO** — dog images and breed information.
- **Open Library** — book and author search data.

Catalogue search operates on curated metadata. It does not check the live availability or behaviour of the listed APIs.

### External API discovery

The discovery endpoint queries APIs.guru through its public directory endpoint, selects preferred API versions, filters results by search term and optional category, and returns normalized metadata with source and documentation links.

Example: `GET /api/discovery?search=weather`

APIs.guru is a community-maintained directory, not a complete inventory of all public APIs. Returned metadata and documentation links should be checked against the API provider's official documentation before use.

### AI-assisted recommendations

The recommendation endpoint accepts a project description and a directory search term. It searches the external directory, supplies a bounded set of candidate metadata to the configured AI model, and returns the model's analysis alongside the real directory candidates.

Example request:

```http
POST /api/assistant/recommendations
Content-Type: application/json
```

```json
{
  "projectDescription": "A weather dashboard for South Africa",
  "searchTerm": "weather",
  "category": "Weather"
}
```

**Current provider implementation:** Meta Model API, using the `muse-spark-1.3` model by default. The provider adapter is implemented in `MetaApiRecommendationService`.

The server reads its credential from the `MODEL_API_KEY` environment variable, with `MetaModelApi:ApiKey` as a configuration fallback. The optional model setting is `MetaModelApi:Model`. Never place provider credentials in source control or frontend code.

AI recommendations are advisory. The model receives directory metadata, which may be incomplete or inaccurate. Verify API capabilities, authentication, pricing, availability, and terms in the official documentation. The AI integration is not yet provider-independent: Gemini-primary and Groq-fallback support are not currently implemented.

## Architecture

The backend solution has three main projects:

- **ApiNavigator.Api** — ASP.NET Core minimal API endpoints, HTTP validation, dependency-injection registration, and host configuration.
- **ApiNavigator.Application** — application contracts, use cases, and service abstractions for catalogue, discovery, and AI recommendations.
- **ApiNavigator.Infrastructure** — implementations for the in-memory catalogue, APIs.guru discovery adapter, and Meta Model API recommendation adapter.

The intended dependency direction keeps application logic independent of provider-specific infrastructure. Infrastructure implements application-owned interfaces, while the API project wires the implementations together.

See [System Architecture](docs/architecture.md) for component responsibilities, dependencies, security considerations, and implementation status.

## Tests and continuous integration

The repository contains:

- **ApiNavigator.UnitTests** — tests for application and infrastructure behaviour, including APIs.guru discovery scenarios.
- **ApiNavigator.IntegrationTests** — tests that exercise HTTP endpoint behaviour through the ASP.NET Core test host.

The GitHub Actions workflow is located at [`.github/workflows/dotnet.yml`](.github/workflows/dotnet.yml). It automates .NET restore, build, and test steps.

Run the solution tests locally with the .NET SDK installed:

```bash
dotnet test
```

## Technology

| Area | Technology |
|---|---|
| Backend language | C# |
| Backend framework | ASP.NET Core Web API |
| Target framework | .NET 10 |
| Architecture | Layered API / Application / Infrastructure |
| External API directory | APIs.guru |
| AI recommendation provider | Meta Model API (Muse Spark) |
| HTTP integration | HttpClient and IHttpClientFactory |
| Caching | Microsoft.Extensions.Caching.Memory |
| Testing | xUnit, ASP.NET Core WebApplicationFactory |
| CI | GitHub Actions |
| Frontend | React and TypeScript — planned, not yet implemented |
| Cloud hosting | Microsoft Azure — future consideration |

## Current limitations and scope

This repository is a working backend prototype, not a finished production platform.

- The catalogue is in-memory; persistent storage and user-managed collections are not implemented.
- External discovery currently uses APIs.guru as its directory source.
- AI recommendations depend on the configured Meta Model API credential and provider availability.
- Gemini and Groq adapters, automatic provider fallback, and a provider-independent AI implementation are not currently present.
- AI recommendations do not replace verification against official API documentation.
- A React/TypeScript user interface has not yet been built.
- OpenAPI specification retrieval and parsing are not yet implemented as an application feature.
- Generated integration code and controlled execution/testing of third-party API requests are future capabilities.
- Production authentication, authorization, deployment, monitoring, and production-grade rate limiting remain future work.

## Roadmap

- [x] Establish the .NET solution and layered project structure.
- [x] Implement the curated API catalogue and HTTP endpoints.
- [x] Add unit and integration test projects.
- [x] Add external API discovery through APIs.guru.
- [x] Add an AI-assisted recommendation endpoint using Meta Model API.
- [x] Configure a GitHub Actions .NET workflow.
- [ ] Add automated tests for AI recommendation behaviour.
- [ ] Introduce AI provider abstraction and evaluate Gemini-primary / Groq-fallback support.
- [ ] Add rate limiting and further protections for public AI-backed endpoints.
- [ ] Retrieve and process supported OpenAPI specifications safely.
- [ ] Add documentation-grounded integration examples.
- [ ] Implement controlled API request validation and testing.
- [ ] Build the React and TypeScript frontend.
- [ ] Prepare and document a cloud deployment.

## Vision

Make API discovery and integration easier to navigate by bringing useful directory results, practical recommendations, and developer-focused workflows together in one platform.
