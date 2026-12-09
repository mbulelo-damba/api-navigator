# API Navigator — System Architecture

## 1. Purpose and current scope

API Navigator is a backend-focused API discovery and AI-assisted recommendation prototype. It helps developers search a curated API catalogue, discover additional API listings through an external directory, and receive an AI-generated assessment of candidate APIs for a described project.

The current backend is implemented with C# and ASP.NET Core on .NET 10. Its solution is divided into API, Application, and Infrastructure projects. The current implementation includes:

- An in-memory curated API catalogue.
- HTTP endpoints for health, catalogue search, and individual catalogue retrieval.
- An external discovery adapter for APIs.guru.
- An AI recommendation adapter for Meta Model API.
- Unit and integration test projects.
- A GitHub Actions workflow for .NET restore, build, and test.

The React and TypeScript frontend, OpenAPI specification processing, documentation-grounded code generation, and controlled third-party API request testing are not yet implemented. This document distinguishes the working backend from planned capabilities.

## 2. Architectural goals

- Separate HTTP concerns, application rules, and technical integrations.
- Keep application contracts independent of external provider formats.
- Make the catalogue and discovery capabilities testable.
- Preserve source attribution and documentation links for discovered APIs.
- Keep AI assistance optional to the core catalogue and discovery workflows.
- Treat external directory metadata and AI output as untrusted information.
- Apply bounded inputs, cancellation, timeouts, and safe handling of external calls.
- Maintain a practical path to a future frontend and cloud deployment.

## 3. High-level component view

The implemented backend has three main layers:

1. **API** — ASP.NET Core minimal API endpoints and host configuration.
2. **Application** — use-case services, domain-facing records, and interfaces.
3. **Infrastructure** — implementations for in-memory catalogue storage and external HTTP integrations.

External systems currently include APIs.guru and Meta Model API.

The planned frontend will communicate with the backend over HTTPS using JSON. It is not part of the current repository implementation.

## 4. Implemented components

### 4.1 API host — ApiNavigator.Api

**Technology:** ASP.NET Core minimal APIs on .NET 10.

The API project registers application interfaces and their infrastructure implementations through dependency injection. It configures typed HTTP clients for external discovery and AI recommendations.

Current routes:

| Method | Route | Responsibility |
|---|---|---|
| GET | `/health` | Returns a simple healthy status response. |
| GET | `/api/catalogue` | Searches curated catalogue entries using optional search and category filters. |
| GET | `/api/catalogue/{id}` | Retrieves a catalogue entry by ID or returns not found. |
| GET | `/api/discovery` | Validates search input and queries the configured external discovery source. |
| POST | `/api/assistant/recommendations` | Validates a recommendation request and invokes the AI recommendation service. |

The discovery endpoint rejects missing/blank search terms and search terms longer than 100 characters. The recommendation endpoint validates the project description and search term lengths before calling the service. External request timeouts and HTTP/JSON failures are translated into appropriate problem responses.

The API host currently has no production authentication or authorization configuration. Public deployment therefore requires additional security controls before it should be treated as a production service.

### 4.2 Application layer — ApiNavigator.Application

The Application project contains the contracts and service abstractions used by the API host and infrastructure adapters.

Current capability areas include:

- **Catalogue:** catalogue service and repository abstractions.
- **Discovery:** a discovery query, normalized discovery result, and `IApiDiscoverySource` contract.
- **AI recommendations:** `ApiRecommendationRequest`, `ApiRecommendationResponse`, and `IApiRecommendationService`.

The discovery contract accepts a search query and cancellation token and returns normalized results. This prevents API-layer use cases from depending directly on the APIs.guru response format.

The recommendation response combines the provider's analysis with the actual directory candidates used as input. This makes the returned suggestions traceable to discovered records rather than presenting the model response alone.

### 4.3 Curated API catalogue

The initial catalogue is held in memory through `InMemoryApiCatalogueRepository` and accessed through the catalogue service abstraction.

It currently contains five curated API entries:

- JSONPlaceholder.
- Open-Meteo.
- REST Countries.
- Dog CEO.
- Open Library.

The catalogue supports search and category filtering, plus retrieval by ID. It stores curated metadata; it does not make live calls to those five APIs or confirm their current availability. Persistent storage is not implemented.

### 4.4 External API discovery — APIs.guru

**Implementation:** `ApisGuruDiscoverySource` in the Infrastructure project.

The adapter uses the public APIs.guru directory endpoint `/v2/list.json`. It selects the preferred version for a listed API, normalizes relevant metadata, filters results using the requested search term and optional category, and preserves documentation/specification links and source attribution.

The implementation uses an injected `HttpClient`, cancellation support, and memory caching for the directory catalogue. The API host configures a 15-second HTTP client timeout.

The adapter returns directory metadata; it does not currently download, parse, or execute the linked OpenAPI specifications. APIs.guru is community-maintained and is not a complete inventory of all public APIs. Discovered information must be verified against the API provider's official documentation.

### 4.5 AI-assisted API recommendations — Meta Model API

**Implementation:** `MetaApiRecommendationService` in the Infrastructure project.

The service:

1. Receives an `ApiRecommendationRequest` containing a project description, search term, and optional category.
2. Uses the external discovery source to obtain candidate APIs.
3. Limits the candidate set supplied to the model to eight records and truncates candidate descriptions.
4. Sends the project requirements and candidate metadata to the Meta Model API chat-completions endpoint.
5. Returns the model analysis, provider/model identifiers, and the directory candidates used.

The current default model is `muse-spark-1.3`. The API key is read from the server-side `MODEL_API_KEY` environment variable, with `MetaModelApi:ApiKey` as a configuration fallback. The model can be overridden with `MetaModelApi:Model`.

The API host configures a 30-second timeout for the typed recommendation client. Missing provider configuration is reported as a service-unavailable response; external HTTP failures and timeouts are handled by the API endpoint.

**Provider status:** Meta Model API is the currently implemented provider. A provider-independent AI abstraction with Gemini as primary and Groq as fallback has been considered, but that arrangement is not implemented. There is currently no automatic provider fallback.

The prompt instructs the model to assess only supplied candidates and not invent API capabilities, authentication methods, pricing, or uptime. Nevertheless, model output is untrusted and may be incorrect. Developers must verify all recommendations against official provider documentation. The AI endpoint should not be exposed publicly without appropriate rate limiting, abuse controls, and monitoring.

## 5. Dependency direction and project structure

The intended dependency direction is:

- `ApiNavigator.Api` references `ApiNavigator.Application` and `ApiNavigator.Infrastructure` to compose the application.
- `ApiNavigator.Infrastructure` references `ApiNavigator.Application` to implement application-owned interfaces.
- `ApiNavigator.Application` does not depend on the API host or infrastructure implementations.

The current repository is organized around:

```text
src/
  ApiNavigator.Api/
  ApiNavigator.Application/
  ApiNavigator.Infrastructure/

tests/
  ApiNavigator.UnitTests/
  ApiNavigator.IntegrationTests/

docs/
  architecture.md
  decisions/
```

The solution also contains the GitHub Actions workflow under `.github/workflows/`.

## 6. Testing and continuous integration

The repository contains two test projects:

- **ApiNavigator.UnitTests** — includes tests for discovery behaviour such as preferred-version selection, category filtering, caching, HTTP failures, malformed JSON, oversized responses, and cancellation.
- **ApiNavigator.IntegrationTests** — uses `WebApplicationFactory<Program>` to exercise API endpoint validation, including missing/blank discovery searches and overlong search terms.

The GitHub Actions .NET workflow automates restore, build, and test. AI recommendation behaviour does not yet have a corresponding dedicated automated test suite. Test coverage should be expanded as provider abstractions and additional endpoints are introduced.

## 7. Planned components — not yet implemented

### 7.1 React and TypeScript frontend

A future frontend may provide catalogue search, external discovery, API detail views, recommendation requests, and presentation of source documentation links. It must not contain server-side API credentials.

### 7.2 OpenAPI specification processing

A future component may retrieve and interpret supported OpenAPI documents to extract paths, methods, parameters, authentication schemes, and request/response structures.

Remote specification retrieval will require URL validation, redirect restrictions, timeouts, response-size limits, and SSRF protections. Specification content must be treated as untrusted input.

### 7.3 Documentation-grounded integration examples

A future assistant capability may generate language-specific examples based on retrieved official documentation. Generated code must be presented for developer review and must not be executed automatically.

### 7.4 Controlled API request testing

A future request-testing capability may let users prepare and send approved requests to third-party APIs. It will require destination allow/deny controls, protection against internal network access and unsafe redirects, credential handling, request/response limits, and explicit confirmation for requests that may modify remote data.

### 7.5 Persistence and user accounts

The catalogue is currently in memory. A database, saved API collections, user accounts, authentication, and authorization may be introduced when justified by product requirements.

## 8. Security and operational considerations

Current and planned controls include:

- Keep provider credentials on the server and out of source control and frontend bundles.
- Use environment-based or managed secret configuration for deployed environments.
- Validate request fields and impose sensible length limits.
- Use HTTP client timeouts and propagate cancellation tokens.
- Bound the amount of external metadata included in AI prompts.
- Treat directory metadata, remote documentation, and AI output as untrusted.
- Verify API capabilities and terms against official provider documentation.
- Add rate limiting, monitoring, and abuse protection before exposing AI-backed endpoints publicly.
- Add URL and network destination protections before implementing remote specification retrieval or arbitrary API request testing.
- Avoid logging credentials or unnecessary sensitive information.

The current API host does not yet implement production authentication, authorization, or rate limiting. These are known gaps, not completed security features.

## 9. Development and deployment

GitHub is used for source control. GitHub Actions provides the .NET continuous-integration workflow.

Microsoft Azure is a possible future hosting platform, but deployment is not part of the current implemented application. Cloud hosting, API gateway integration, managed secrets, observability, and production configuration will be evaluated after the backend and its security controls are more complete.

## 10. Implementation status and next steps

Completed:

1. Created the .NET solution and layered project structure.
2. Implemented the in-memory curated API catalogue and HTTP endpoints.
3. Added unit and integration test projects.
4. Implemented external API discovery through APIs.guru.
5. Added AI-assisted recommendations through Meta Model API.
6. Added a GitHub Actions workflow for .NET restore, build, and test.

Next:

1. Add automated tests for the AI recommendation service, including provider errors and response parsing.
2. Introduce a provider-independent AI contract/adapter design and evaluate Gemini-primary / Groq-fallback support.
3. Add rate limiting and abuse protection for the AI endpoint.
4. Implement safe OpenAPI retrieval and processing.
5. Build documentation-grounded integration examples.
6. Implement controlled API request validation and testing.
7. Build the React and TypeScript frontend.
8. Prepare a secure cloud deployment and operational monitoring.

The implementation sequence may change as the prototype is tested and requirements become clearer. Completed features should be distinguished from planned work in both code and project documentation.
