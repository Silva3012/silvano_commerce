# Silvano Commerce

## Software Requirements Specification (SRS)

**Document Version:** 0.1  
**Document Status:** Draft — POC  
**Product:** Silvano Commerce  
**Prepared by:** Silvano Solutions  
**Architecture:** Full-stack web application  
**Primary Use Case:** AI-powered hair-product e-commerce

---

# 1. Introduction

## 1.1 Purpose

This Software Requirements Specification defines the technical requirements and architecture for the Silvano Commerce Proof of Concept (POC).

The SRS translates the product requirements defined in the PRD into an implementable software design.

The POC will demonstrate a full-stack e-commerce application consisting of:

- Customer storefront
    
- Administration portal
    
- REST API
    
- Relational database
    
- AI integration layer
    
- AI-powered product search
    
- AI-assisted recommendations
    
- AI-powered administration assistant
    

The architecture must support future evolution into a production e-commerce platform.

---

# 2. System Overview

Silvano Commerce will be implemented as a web application using a frontend/backend architecture.

```text
┌───────────────────────────────────────────┐
│              Next.js Frontend             │
│                                           │
│  Customer Storefront    Admin Portal      │
└───────────────────┬───────────────────────┘
                    │
                 HTTPS
                    │
                    ▼
┌───────────────────────────────────────────┐
│            ASP.NET Core API               │
│                                           │
│  Products │ Cart │ Orders │ Inventory     │
│  Auth     │ AI   │ Admin                  │
└───────────────┬─────────────────┬─────────┘
                │                 │
                ▼                 ▼
        ┌──────────────┐   ┌───────────────┐
        │ PostgreSQL   │   │ AI Provider   │
        │              │   │               │
        │ Commerce DB  │   │ LLM           │
        └──────────────┘   └───────────────┘
```

The POC will use a **modular monolith** rather than microservices.

This provides clear separation of responsibilities while minimizing operational complexity.

---

# 3. Architectural Principles

The following principles govern the implementation.

## 3.1 Keep the POC Simple

The system should use the simplest architecture capable of demonstrating the required functionality.

Microservices should not be introduced unless a clear requirement emerges.

## 3.2 Separation of Responsibilities

Frontend, API, business logic, persistence and AI integration should have clearly defined responsibilities.

## 3.3 Backend as the Business Authority

Business rules must be enforced by the backend.

The frontend must not be treated as a trusted source.

## 3.4 Database as Source of Truth

Product, inventory and order information must originate from the database.

AI must not invent or override business data.

## 3.5 AI as an Application Capability

AI should perform tasks such as:

- Natural-language interpretation
    
- Recommendations
    
- Natural-language responses
    
- Tool selection
    

AI should not independently control business operations.

## 3.6 Controlled AI Tool Access

AI access to business functionality must occur through explicitly defined application tools.

The AI must not have unrestricted database access.

---

# 4. Technology Stack

## 4.1 Frontend

|Technology|Purpose|
|---|---|
|Next.js|Web application framework|
|React|UI|
|TypeScript|Type safety|
|Tailwind CSS|Styling|
|Fetch/API client|Backend communication|

## 4.2 Backend

|Technology|Purpose|
|---|---|
|C#|Primary language|
|ASP.NET Core|REST API|
|Entity Framework Core|ORM|
|FluentValidation or equivalent|Request validation|
|JWT/session-based authentication|Admin authentication|

## 4.3 Database

**PostgreSQL**

Used for:

- Products
    
- Product variations
    
- Categories
    
- Inventory
    
- Customers
    
- Orders
    
- Order items
    
- Users
    

## 4.4 AI

The application will integrate with an external LLM provider.

The provider must support:

- Structured output
    
- Tool/function calling
    
- System prompts
    
- Application-controlled requests
    

The specific provider/model will be configured through environment variables.

---

# 5. Solution Structure

The repository should initially follow this structure:

```text
silvano-commerce/
│
├── frontend/
│   ├── app/
│   ├── components/
│   ├── features/
│   ├── lib/
│   ├── types/
│   └── public/
│
├── backend/
│   ├── SilvanoCommerce.Api/
│   ├── SilvanoCommerce.Application/
│   ├── SilvanoCommerce.Domain/
│   └── SilvanoCommerce.Infrastructure/
│
├── docs/
│   ├── PRD.md
│   ├── SRS.md
│   ├── architecture.md
│   └── decisions/
│
├── docker-compose.yml
├── README.md
└── .env.example
```

The project should use logical separation rather than unnecessary abstraction.

---

# 6. Backend Architecture

The backend will use four logical layers.

```text
API
 │
 ▼
Application
 │
 ▼
Domain
 │
 ▲
 │
Infrastructure
```

## 6.1 API Layer

Responsibilities:

- HTTP endpoints
    
- Request/response models
    
- Authentication middleware
    
- Authorization
    
- HTTP status codes
    
- API-level validation
    

The API layer must not contain complex business logic.

## 6.2 Application Layer

Responsibilities:

- Use cases
    
- Application services
    
- Business workflows
    
- DTO mapping
    
- AI orchestration
    
- Tool execution
    

Examples:

```text
ProductService
CartService
OrderService
InventoryService
AiSearchService
AiRecommendationService
AiAdminAssistantService
```

## 6.3 Domain Layer

Contains core business entities and rules.

Examples:

```text
Product
ProductVariant
Category
InventoryItem
Customer
Order
OrderItem
User
```

## 6.4 Infrastructure Layer

Responsible for:

- PostgreSQL
    
- Entity Framework Core
    
- External AI provider
    
- External services
    
- Persistence implementations
    

---

# 7. Domain Model

## 7.1 Product

```text
Product
──────────────
Id
Name
Description
CategoryId
BasePrice
IsActive
CreatedAt
UpdatedAt
```

## 7.2 Category

```text
Category
──────────────
Id
Name
Description
IsActive
```

## 7.3 Product Variant

A product may contain multiple variations.

```text
ProductVariant
────────────────
Id
ProductId
SKU
Length
Colour
Texture
Price
IsActive
```

The exact variation attributes may evolve based on the actual products.

## 7.4 Inventory

```text
Inventory
──────────────
Id
ProductVariantId
Quantity
UpdatedAt
```

Inventory quantity must be maintained by the backend.

## 7.5 Customer

```text
Customer
──────────────
Id
Name
Email
CreatedAt
```

Full customer account functionality is not required for the initial POC.

## 7.6 User

Represents an administrative user.

```text
User
──────────────
Id
Email
PasswordHash
Role
CreatedAt
```

The POC will initially support an administrator role.

## 7.7 Order

```text
Order
──────────────
Id
CustomerId
Status
TotalAmount
CreatedAt
UpdatedAt
```

## 7.8 Order Item

```text
OrderItem
──────────────
Id
OrderId
ProductVariantId
Quantity
UnitPrice
Subtotal
```

---

# 8. Entity Relationships

The primary relationships are:

```text
Category
   │
   └── 1:N ── Product
                  │
                  └── 1:N ── ProductVariant
                                  │
                                  └── 1:1 ── Inventory

Customer
   │
   └── 1:N ── Order
                 │
                 └── 1:N ── OrderItem
                                │
                                └── N:1 ── ProductVariant
```

---

# 9. API Design

The backend will expose RESTful HTTP endpoints.

## 9.1 Products

```text
GET    /api/products
GET    /api/products/{id}
POST   /api/products
PUT    /api/products/{id}
DELETE /api/products/{id}
```

Public read operations:

```text
GET /api/products
GET /api/products/{id}
```

Administrative mutations require authentication.

## 9.2 Categories

```text
GET    /api/categories
POST   /api/categories
PUT    /api/categories/{id}
DELETE /api/categories/{id}
```

## 9.3 Cart

The initial POC may maintain cart state on the client.

The backend should be designed so that persistent carts can be introduced later.

Potential future endpoints:

```text
GET    /api/cart
POST   /api/cart/items
PUT    /api/cart/items/{id}
DELETE /api/cart/items/{id}
```

## 9.4 Orders

```text
GET  /api/orders
GET  /api/orders/{id}
POST /api/orders
PUT  /api/orders/{id}/status
```

Administrative access will be required for order management.

---

# 10. Authentication and Authorization

The administration portal must require authentication.

The POC will implement:

```text
User
 ↓
Login
 ↓
Authentication
 ↓
Access Token / Session
 ↓
Protected API
```

Administrative endpoints must verify authorization.

Example:

```text
GET /api/admin/orders
```

must not be accessible to an unauthenticated user.

The exact authentication mechanism will be finalized during implementation based on the selected authentication approach.

Passwords must never be stored in plain text.

---

# 11. Product Search

The application will support two search mechanisms.

## 11.1 Traditional Search

Customers can search using structured filters.

Example:

```text
GET /api/products?
category=wig&
colour=black&
texture=straight&
minLength=16&
maxLength=20
```

## 11.2 AI Search

Customers can provide natural language.

Example:

```text
POST /api/ai/product-search
```

Request:

```json
{
  "query": "I want affordable straight black hair around 18 inches"
}
```

The AI layer should return structured criteria:

```json
{
  "texture": "straight",
  "colour": "black",
  "minLength": 16,
  "maxLength": 20,
  "maxPrice": 2000
}
```

The backend then executes the search against PostgreSQL.

---

# 12. AI Integration Architecture

The AI integration must be isolated behind an application abstraction.

Example:

```text
IAiProvider
    │
    ├── GenerateStructuredOutput()
    ├── GenerateText()
    └── ExecuteToolCall()
```

This prevents the application from being tightly coupled to one AI provider.

Example:

```text
IAiProvider
      │
      ▼
OpenAI / Other LLM Provider
```

The provider implementation should be replaceable.

---

# 13. AI Product Search Flow

```text
Customer
   │
   │ Natural-language query
   ▼
Next.js
   │
   ▼
POST /api/ai/product-search
   │
   ▼
AiSearchService
   │
   ▼
LLM
   │
   │ Structured criteria
   ▼
ProductSearchService
   │
   ▼
PostgreSQL
   │
   ▼
Matching Products
   │
   ▼
Next.js
```

The LLM should not perform the actual product query.

---

# 14. AI Recommendation Flow

```text
Customer
   │
   ▼
Product Details
   │
   ▼
Recommendation API
   │
   ▼
Candidate Products
   │
   ▼
AI Recommendation Service
   │
   ▼
Recommended Products
   │
   ▼
Frontend
```

The recommendation system should only recommend products that exist in the catalogue.

---

# 15. AI Administration Assistant

The administrator assistant will use tool/function calling.

Potential tools:

```text
get_products
get_product
get_low_stock_products
get_inventory
get_orders
get_order
get_sales_summary
```

Example flow:

```text
Admin
 │
 │ "Which products are low in stock?"
 ▼
AI Assistant
 │
 ▼
LLM
 │
 │ Tool request:
 │ get_low_stock_products()
 ▼
Application Tool
 │
 ▼
Inventory Service
 │
 ▼
PostgreSQL
 │
 ▼
Inventory Result
 │
 ▼
LLM
 │
 ▼
Natural-language response
```

---

# 16. AI Tool Security

AI tools must follow normal application authorization rules.

The LLM must not be considered trusted.

For example:

```text
LLM requests:
delete_all_products()
```

If that tool does not exist, it cannot be executed.

Likewise, read-only tools should remain read-only.

The initial POC should favour **read-only AI tools**.

Destructive or transactional AI actions should not be implemented in the POC.

---

# 17. Prompt Management

Prompts should not be scattered throughout controllers.

The application should centralize AI prompts.

Example:

```text
Prompts/
├── ProductSearchPrompt
├── RecommendationPrompt
└── AdminAssistantPrompt
```

Prompts should clearly define:

- Role
    
- Task
    
- Expected output
    
- Data constraints
    
- Behaviour when information is unavailable
    

---

# 18. AI Output Validation

AI-generated structured output must be validated before being used by the application.

Example:

```text
LLM
 ↓
JSON
 ↓
Schema validation
 ↓
Application validation
 ↓
Database query
```

Invalid output must result in a controlled error or fallback behaviour.

The application must never assume that an LLM response is valid simply because it is syntactically correct JSON.

---

# 19. Error Handling

The API should return consistent errors.

Example:

```json
{
  "error": {
    "code": "PRODUCT_NOT_FOUND",
    "message": "The requested product could not be found."
  }
}
```

Expected categories include:

- Validation errors
    
- Authentication errors
    
- Authorization errors
    
- Not found
    
- Database failures
    
- External service failures
    
- AI provider failures
    

AI failures should not crash the commerce application.

For example:

```text
AI unavailable
      ↓
Normal product search remains available
```

---

# 20. Frontend Requirements

The Next.js application should use feature-oriented organization.

Example:

```text
features/
├── products/
├── cart/
├── orders/
├── admin/
└── ai/
```

Shared components should be placed separately:

```text
components/
├── ui/
├── layout/
└── common/
```

---

# 21. Frontend Pages

The POC should contain approximately:

```text
/
├── Homepage
│
├── /products
│   └── Product catalogue
│
├── /products/[id]
│   └── Product details
│
├── /cart
│   └── Shopping cart
│
├── /admin
│   └── Dashboard
│
├── /admin/products
│   └── Product management
│
├── /admin/inventory
│   └── Inventory
│
├── /admin/orders
│   └── Orders
│
└── /admin/ai
    └── AI assistant
```

---

# 22. Cart Requirements

For the POC, cart state may be maintained client-side.

Cart items must contain:

```text
ProductVariantId
ProductName
SelectedVariation
UnitPrice
Quantity
Subtotal
```

The frontend must not be trusted for final pricing in a production checkout.

Before production payment processing is introduced, the backend must recalculate prices and validate inventory.

---

# 23. Database Requirements

PostgreSQL will be used as the primary persistence layer.

The database must support:

- Referential integrity
    
- Unique product SKUs
    
- Required fields
    
- Foreign keys
    
- Appropriate indexes
    
- Migration-based schema management
    

Entity Framework Core migrations will manage schema changes.

---

# 24. Seed Data

The POC should contain realistic seed data.

Target:

- 3–5 categories
    
- 10–20 products
    
- Multiple variations per product
    
- Inventory quantities
    
- Several sample orders
    
- At least one low-stock product
    

This allows the AI features to demonstrate useful results without requiring manual data entry.

---

# 25. Testing Requirements

Testing will be implemented at multiple levels.

## Unit Tests

Test:

- Business rules
    
- Product logic
    
- Inventory logic
    
- Search criteria handling
    
- AI output validation
    

## Integration Tests

Test:

- API → database
    
- Product retrieval
    
- Product search
    
- Order creation
    
- AI tool execution
    

## Frontend Testing

The POC should include basic testing for critical user interactions.

Priority should be given to:

- Product browsing
    
- Cart behaviour
    
- AI search
    
- Admin functionality
    

---

# 26. AI Testing

AI functionality requires additional testing.

Tests should verify that:

- Natural-language requests produce valid structured criteria.
    
- Invalid AI output is rejected.
    
- AI search only returns actual catalogue products.
    
- Recommendations only reference existing products.
    
- AI assistant tools return actual application data.
    
- AI cannot invoke undefined tools.
    
- AI failures are handled gracefully.
    

AI responses should not be tested solely by exact text matching.

Testing should focus on:

- Structure
    
- Validity
    
- Grounding
    
- Tool usage
    
- Business constraints
    

---

# 27. Observability

The POC should implement basic application logging.

Important events include:

- API requests
    
- Errors
    
- Authentication failures
    
- AI requests
    
- AI tool calls
    
- AI failures
    

Sensitive information such as passwords, tokens and payment information must not be logged.

---

# 28. Configuration

Configuration must be environment-based.

Example:

```text
DATABASE_CONNECTION_STRING
AI_PROVIDER
AI_API_KEY
AI_MODEL
AUTH_SECRET
```

Secrets must not be committed to GitHub.

The repository should contain:

```text
.env.example
```

but not the actual `.env` file.

---

# 29. Docker

The application should be runnable through Docker.

Initial development environment:

```text
┌───────────────┐
│ Next.js       │
└───────┬───────┘
        │
┌───────▼───────┐
│ ASP.NET Core  │
└───────┬───────┘
        │
┌───────▼───────┐
│ PostgreSQL    │
└───────────────┘
```

Docker Compose may be used for local development.

The AI provider remains an external service.

---

# 30. CI/CD

The repository should eventually use GitHub Actions.

Initial pipeline:

```text
Git Push
   ↓
Build
   ↓
Lint / Format
   ↓
Unit Tests
   ↓
Integration Tests
   ↓
Build Docker Image
   ↓
Deploy
```

For the POC, the deployment pipeline can remain intentionally simple.

---

# 31. Deployment

The POC should be deployable to a cloud environment.

The deployment architecture should support:

```text
Internet
   │
   ▼
Frontend
   │
   ▼
Backend API
   │
   ├── PostgreSQL
   │
   └── AI Provider
```

The exact cloud provider will be selected during implementation.

---

# 32. Security Requirements

The application must:

- Use HTTPS in deployed environments.
    
- Hash passwords.
    
- Protect administrative routes.
    
- Validate API input.
    
- Validate AI output.
    
- Keep secrets outside source control.
    
- Implement authorization checks.
    
- Avoid exposing internal errors to clients.
    
- Avoid logging sensitive information.
    
- Restrict AI tools to explicitly defined capabilities.
    

---

# 33. Performance Requirements

The POC should provide reasonable performance under small development workloads.

Normal catalogue requests should not depend on an AI request unless explicitly required.

AI functionality should be treated as potentially slower than normal API operations.

The frontend should display appropriate loading and error states during AI requests.

---

# 34. Extensibility

The architecture should allow future capabilities without major restructuring.

Potential extensions include:

```text
Payment Gateway
Shipping Provider
Email Service
Customer Accounts
Reviews
Discounts
Analytics
Vector Search
RAG
AI Customer Support
Multi-Tenant Architecture
```

These should be added as separate capabilities rather than tightly coupling them to existing functionality.

---

# 35. Architecture Decision Records

Important technical decisions should be documented as ADRs.

Initial ADRs:

### ADR-001 — Modular Monolith

Use a modular monolith for the POC instead of microservices.

### ADR-002 — PostgreSQL

Use PostgreSQL as the primary relational database.

### ADR-003 — AI Provider Abstraction

Abstract the AI provider behind an application interface.

### ADR-004 — AI Tool Calling

Use controlled application tools rather than direct database access for the administrator AI assistant.

### ADR-005 — AI Does Not Own Business Data

The database and backend remain the source of truth.

---

# 36. POC Development Priorities

Development should follow this order:

## Priority 1 — Foundation

- Repository
    
- Next.js
    
- ASP.NET Core
    
- PostgreSQL
    
- Docker
    
- Database migrations
    

## Priority 2 — Commerce

- Products
    
- Categories
    
- Variations
    
- Inventory
    
- Product API
    
- Product UI
    
- Cart
    

## Priority 3 — Administration

- Authentication
    
- Product management
    
- Inventory
    
- Orders
    

## Priority 4 — AI

- AI provider integration
    
- Structured product search
    
- Product recommendations
    
- Admin AI assistant
    
- Tool calling
    

## Priority 5 — Quality

- Tests
    
- Error handling
    
- Logging
    
- Documentation
    
- Deployment
    

---

# 37. Definition of Technical Completion

The POC is technically complete when:

1. The frontend successfully communicates with the ASP.NET Core API.
    
2. The API successfully communicates with PostgreSQL.
    
3. Products and variations can be persisted and retrieved.
    
4. Customers can browse products.
    
5. Customers can manage a shopping cart.
    
6. Administrators can authenticate.
    
7. Administrators can manage core catalogue information.
    
8. Administrators can view inventory and orders.
    
9. Natural-language product search produces valid structured criteria.
    
10. Structured criteria produce real database results.
    
11. AI recommendations reference actual catalogue products.
    
12. The administrator AI assistant can call controlled application tools.
    
13. AI cannot directly access the database.
    
14. Basic tests pass.
    
15. The application can run using Docker.
    
16. The project can be deployed.
    
17. The repository contains the PRD, SRS, architecture documentation and setup instructions.
    

---

# 38. Future Production Considerations

The POC is not considered production-ready.

Before using Silvano Commerce for real transactions, the following areas require additional engineering:

- Production authentication
    
- Customer accounts
    
- Payment processing
    
- Payment verification
    
- Order lifecycle management
    
- Stock concurrency handling
    
- Transaction management
    
- Shipping
    
- Email notifications
    
- Refunds
    
- Security hardening
    
- Rate limiting
    
- Monitoring
    
- Backups
    
- Disaster recovery
    
- Privacy compliance
    
- POPIA considerations
    
- Production-grade CI/CD
    
- Infrastructure configuration
    
- AI cost controls
    
- AI abuse protection
    
- Comprehensive automated testing
    

These requirements should be addressed during the production SRS rather than being forced into the POC.

---

# 39. As Built — Amendments from the Real Build

This SRS was written before any code existed. All 14 roadmap slices are now complete; this
section notes the real technical deviations, so this document stays trustworthy as a reference
rather than quietly wrong. Full slice-by-slice detail lives in the repo's `CLAUDE.md`.

- **§35's five ADR stubs are now real documents** in [`docs/decisions/`](./decisions/), each with
  actual context/consequences/alternatives — plus five more (ADR-006 through ADR-010) covering
  decisions this document couldn't have anticipated (Azure Container Apps + Bicep, the
  hand-written AI tool-calling loop vs. the SDK's beta runner, GHCR over ACR, the shared Postgres
  server, Azure Blob Storage for images).
- **§11.1's traditional search** filters colour/texture/length client-side after materializing
  active variants, not via a single translatable SQL query — EF Core/Npgsql can't translate the
  free-text `Length` string's parsing to SQL. Documented in code as a known scaling caveat, fine
  at this POC's catalogue size.
- **§15's AI Administration Assistant** ended up with 7 tools, not an open-ended set:
  `get_products`, `get_product`, `get_low_stock_products`, `get_inventory`, `get_orders`,
  `get_order`, `get_sales_summary` — each mapping 1:1 to an existing, already-tested Application
  service method. See [docs/AI_ARCHITECTURE.md](./AI_ARCHITECTURE.md).
- **§25's testing requirements** are satisfied with 96 backend unit tests + 8 integration tests
  (the integration suite uses `Testcontainers.PostgreSql`, not a persistent dev database) + a
  Playwright e2e suite for the frontend's critical journeys — see
  [docs/TESTING.md](./TESTING.md) for exactly what runs where and why certain things (live AI
  calls, image-upload e2e) are deliberately not automated.
- **§9's API design** gained endpoints this document doesn't enumerate: product image
  upload/delete (`POST`/`DELETE /api/products/{id}/image`) and the three `/api/ai/*` endpoints —
  see [docs/API.md](./API.md) for the complete, current endpoint list.
- **Deployment (§23's database requirements extend into real cloud infrastructure)**: Staging and
  Production run on Azure Container Apps via Bicep, with one shared Postgres server across both
  environments (cost vs. isolation tradeoff — [ADR-009](./decisions/ADR-009-shared-postgres-server.md))
  and a per-environment Storage Account for product images
  ([ADR-010](./decisions/ADR-010-azure-blob-storage-images.md)). None of this existed as a
  concept in the original SRS, which stopped at the database/API layer.

---

# 40. Document Status

**Version:** 0.1  
**Status:** Draft — POC

**Related Document:**  
Silvano Commerce — Product Requirements Document v0.1

**Next Phase:**  
Technical implementation and POC development.