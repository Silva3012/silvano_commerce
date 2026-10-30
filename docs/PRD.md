# Silvano Commerce

## Product Requirements Document (PRD)

**Document Version:** 0.1  
**Document Status:** Draft — POC  
**Product:** Silvano Commerce  
**Prepared by:** Silvano Solutions  
**Product Type:** AI-powered e-commerce platform  
**Initial Use Case:** Hair product retail  
**Target Market:** South Africa

---

# 1. Product Overview

Silvano Commerce is an AI-enabled e-commerce platform designed to support businesses selling physical products online.

The initial proof of concept (POC) will use a hair-product retailer as the reference business. The POC will demonstrate the core architecture required for a modern e-commerce application while exploring practical applications of artificial intelligence within the customer shopping experience and business administration.

The platform will provide two primary experiences:

1. **Customer Storefront** — allowing customers to browse products, search, view product variations and manage a shopping cart.
    
2. **Administration Portal** — allowing administrators to manage products, inventory and orders, while interacting with business data through an AI assistant.
    

The POC is intended to establish a technical foundation that can later be extended into a production-ready e-commerce platform.

---

# 2. Problem Statement

Small and growing businesses often need an online sales platform that allows customers to discover and purchase products while giving the business owner effective tools to manage products, stock and orders.

Traditional e-commerce platforms can provide these capabilities, but businesses may have limited flexibility when they require custom workflows or AI-powered experiences.

Silvano Commerce aims to explore how a custom-built e-commerce platform can combine conventional commerce functionality with practical AI capabilities.

The POC will specifically investigate how AI can assist customers and administrators without becoming the source of truth for business data.

---

# 3. Product Vision

To create a reusable, AI-enabled commerce platform that combines a straightforward e-commerce experience with intelligent customer and business interactions.

The long-term vision is for Silvano Commerce to become a reusable software asset that can support different businesses and product categories rather than being limited to a single retailer.

The hair-commerce implementation will serve as the first practical use case.

---

# 4. Objectives

## 4.1 POC Objectives

The POC must demonstrate that:

- A customer can browse a product catalogue.
    
- Products can contain configurable variations.
    
- Customers can add products to a cart.
    
- Customers can search for products using natural language.
    
- AI can translate natural-language requests into structured search criteria.
    
- AI can provide product recommendations using catalogue data.
    
- Administrators can manage basic product, inventory and order information.
    
- Administrators can interact with business data using an AI assistant.
    
- AI can use controlled application tools to retrieve business information.
    
- The frontend, backend, database and AI components can operate as one integrated system.
    
- The application can be run locally and deployed.
    

## 4.2 Portfolio Objectives

The POC should also demonstrate practical software engineering capabilities across:

- Full-stack application development
    
- Frontend engineering
    
- Backend/API development
    
- Database design
    
- Authentication and authorization
    
- AI integration
    
- AI tool calling
    
- Application architecture
    
- API design
    
- Testing
    
- Docker
    
- CI/CD
    
- Cloud deployment
    
- Technical documentation
    

---

# 5. Target Users

## 5.1 Customer

A person looking to purchase hair products online.

The customer should be able to:

- Browse available products.
    
- Search for products.
    
- Filter products.
    
- View product details.
    
- Select product variations.
    
- Add products to a cart.
    
- Review their cart.
    
- Receive AI-assisted product recommendations.
    

## 5.2 Administrator

A business owner or authorized employee responsible for managing the online store.

The administrator should be able to:

- Manage products.
    
- Manage product variations.
    
- Monitor inventory.
    
- View orders.
    
- Manage basic order information.
    
- Query business information through the AI assistant.
    

---

# 6. POC Scope

## 6.1 Customer Storefront

The storefront will provide:

### Homepage

- Product highlights
    
- Basic navigation
    
- Access to product catalogue
    
- AI shopping/search functionality
    

### Product Catalogue

Customers can:

- View available products.
    
- Browse by category.
    
- Search products.
    
- Filter products.
    
- View product availability.
    

### Product Details

Each product may contain:

- Product name
    
- Description
    
- Images
    
- Category
    
- Price
    
- Available variations
    
- Stock availability
    

### Product Variations

The system must support product attributes such as:

- Length
    
- Colour
    
- Texture
    
- Other configurable attributes where required
    

A product variation may have its own:

- SKU
    
- Price
    
- Inventory quantity
    
- Availability
    

---

# 7. Shopping Cart

The POC will provide a basic shopping cart.

Customers can:

- Add products.
    
- Select product variations.
    
- Change quantities.
    
- Remove items.
    
- View subtotal.
    
- View cart contents.
    

A full production checkout and payment implementation is outside the initial POC scope.

---

# 8. Administration Portal

The administration portal will provide basic business management functionality.

## Product Management

Administrators can:

- Create products.
    
- Edit products.
    
- Deactivate products.
    
- Manage product variations.
    
- Set prices.
    
- Manage product images.
    

## Inventory

Administrators can:

- View stock quantities.
    
- Update stock.
    
- Identify products with low stock.
    

## Orders

The POC will provide basic order management capability.

Administrators can:

- View orders.
    
- View order items.
    
- View order status.
    
- Update order status where applicable.
    

---

# 9. AI Capabilities

AI is a core component of the POC.

However, AI will not replace the application's business logic or data layer.

The system will follow the principle:

> **The database is the source of truth. The backend enforces business rules. AI provides interpretation, recommendations and natural-language interaction.**

---

## AI-001 — Natural-Language Product Search

Customers can describe the products they want using natural language.

Example:

> "I'm looking for affordable straight black hair around 18 inches."

The AI should interpret the request and produce structured search criteria.

Example:

```json
{
  "texture": "straight",
  "colour": "black",
  "minLength": 16,
  "maxLength": 20,
  "maxPrice": 2000
}
```

The backend will use these criteria to query the actual product catalogue.

### Requirement

The AI must not invent products, prices, stock quantities or product attributes.

---

# 10. AI-002 — Product Recommendations

The system should provide AI-assisted product recommendations based on available catalogue information.

A recommendation may consider:

- Product category
    
- Product type
    
- Texture
    
- Colour
    
- Length
    
- Price
    
- Product attributes
    

Example:

> A customer views an 18-inch Body Wave product.

The system may recommend other products with similar characteristics.

The POC will initially use structured catalogue data rather than implementing a dedicated vector database or advanced recommendation model.

---

# 11. AI-003 — Administrator AI Assistant

Administrators can ask natural-language questions about business information.

Example queries:

> "Which products are low in stock?"

> "What products do we currently sell?"

> "How many orders do we have?"

> "Show me products with fewer than five units in stock."

The AI assistant will use controlled application tools to retrieve information.

Example tools:

```text
getProducts()
getProduct()
getLowStockProducts()
getOrders()
getOrder()
getInventory()
```

The AI will not receive unrestricted access to the database.

---

# 12. AI Architecture Principle

The AI layer must interact with the application through controlled interfaces.

The intended flow is:

```text
User
 ↓
AI Interface
 ↓
LLM
 ↓
Application Tool
 ↓
Business Logic
 ↓
Database
 ↓
Result
 ↓
LLM
 ↓
User
```

This allows the application to retain control over:

- Data access
    
- Validation
    
- Business rules
    
- Authorization
    
- Security
    

---

# 13. Functional Requirements

## Customer

**FR-001** — The system shall allow customers to view available products.

**FR-002** — The system shall allow customers to search products.

**FR-003** — The system shall allow customers to filter products.

**FR-004** — The system shall allow customers to view product details.

**FR-005** — The system shall support product variations.

**FR-006** — The system shall allow customers to add products to a cart.

**FR-007** — The system shall allow customers to modify cart quantities.

**FR-008** — The system shall allow customers to remove cart items.

**FR-009** — The system shall provide natural-language product search.

**FR-010** — The system shall provide AI-assisted product recommendations.

## Administration

**FR-011** — The system shall provide an authenticated administration area.

**FR-012** — Administrators shall be able to manage products.

**FR-013** — Administrators shall be able to manage product variations.

**FR-014** — Administrators shall be able to manage inventory.

**FR-015** — Administrators shall be able to view orders.

**FR-016** — Administrators shall be able to update applicable order information.

**FR-017** — Administrators shall be able to interact with the AI assistant.

## AI

**FR-018** — The AI search system shall convert natural-language requests into structured search criteria.

**FR-019** — Product search results shall be retrieved from the application's product data.

**FR-020** — The AI recommendation system shall use available catalogue information.

**FR-021** — The administrator AI assistant shall access business information through controlled tools.

**FR-022** — The AI system shall not directly access the production database.

---

# 14. Non-Functional Requirements

## Performance

The application should provide responsive interactions under normal POC workloads.

AI requests may take longer than standard API requests and should provide appropriate loading states.

## Security

The application should implement:

- Secure authentication for administrators.
    
- Authorization for protected functionality.
    
- Input validation.
    
- API-level validation.
    
- Secure handling of secrets.
    
- Environment-based configuration.
    
- Protection against unauthorized access to administrative functionality.
    

## Maintainability

The codebase should:

- Use clear separation of responsibilities.
    
- Follow established coding conventions.
    
- Avoid unnecessary complexity.
    
- Keep AI functionality isolated from core business logic.
    
- Be documented sufficiently for future development.
    

## Scalability

The architecture should allow future expansion into:

- Additional product categories.
    
- Multiple businesses.
    
- Payment processing.
    
- Shipping integrations.
    
- Customer accounts.
    
- Reviews.
    
- Advanced analytics.
    
- More sophisticated AI capabilities.
    

---

# 15. Technology Direction

The initial technology direction is:

### Frontend

- Next.js
    
- React
    
- TypeScript
    
- Tailwind CSS
    

### Backend

- C#
    
- ASP.NET Core
    
- Entity Framework Core
    

### Database

- PostgreSQL
    

### Infrastructure

- Docker
    
- GitHub
    
- CI/CD
    
- Cloud deployment
    

### AI

An external large language model accessed through an application-controlled AI integration layer.

The specific provider and model will be finalized during the technical design/SRS phase.

---

# 16. Out of Scope for the POC

The following features are intentionally excluded from the initial POC:

- Production payment gateway integration
    
- Full shipping integration
    
- Email/SMS notification system
    
- Customer account system
    
- Loyalty programme
    
- Gift cards
    
- Reviews
    
- Advanced promotions
    
- Abandoned-cart recovery
    
- Advanced analytics
    
- International sales
    
- Mobile application
    
- Multi-vendor marketplace functionality
    
- Vector database
    
- Advanced RAG infrastructure
    
- AI image generation
    
- AI demand forecasting
    
- Microservice architecture
    

These may be considered for future versions.

---

# 17. POC Success Criteria

The POC will be considered successful when the following end-to-end scenario works:

### Customer Flow

```text
Customer
   ↓
Browse products
   ↓
View product
   ↓
Select variation
   ↓
Add to cart
   ↓
Perform natural-language search
   ↓
Receive relevant products
   ↓
Receive AI recommendations
```

### Administrator Flow

```text
Administrator
   ↓
Authenticate
   ↓
View products
   ↓
View inventory
   ↓
View orders
   ↓
Ask AI assistant a business question
   ↓
AI retrieves information through application tools
   ↓
Administrator receives answer
```

### Technical Flow

```text
Next.js
   ↓
ASP.NET Core API
   ↓
Business Logic
   ↓
PostgreSQL

AI Request
   ↓
AI Integration Layer
   ↓
LLM
   ↓
Controlled Application Tools
   ↓
Business Logic
   ↓
PostgreSQL
```

---

# 18. Future Product Direction

Following successful completion of the POC, Silvano Commerce may evolve into a production-ready e-commerce platform.

Potential future capabilities include:

- Online payments
    
- Customer accounts
    
- Order tracking
    
- Notifications
    
- Discounts and promotions
    
- Advanced inventory management
    
- Customer reviews
    
- AI customer support
    
- AI product description generation
    
- AI sales insights
    
- AI inventory insights
    
- Semantic product search
    
- RAG-based business knowledge
    
- Advanced recommendations
    
- Multi-tenant support
    
- Multiple business implementations
    

The initial hair-commerce implementation can serve as the first production deployment of the platform.

---

# 19. Product Strategy

Silvano Commerce is intended to demonstrate a reusable software platform rather than a one-off website.

The relationship between the platform and its first implementation is:

```text
Silvano Solutions
        │
        ▼
Silvano Commerce
        │
        ├── POC
        │
        └── Hair Commerce Implementation
                │
                └── First Production Customer
```

This allows the underlying software architecture to evolve independently from the branding, products and business rules of any individual retailer.

---

# 20. Definition of Done

The POC is complete when:

- The application runs locally.
    
- Frontend communicates with the backend.
    
- Backend communicates with PostgreSQL.
    
- Products and variations can be stored and retrieved.
    
- Customers can browse products.
    
- Customers can add products to a cart.
    
- Administrators can manage core product data.
    
- Administrators can view inventory and orders.
    
- Natural-language product search works.
    
- AI-assisted recommendations work.
    
- Administrator AI tool calling works.
    
- AI responses are grounded in application data where applicable.
    
- Authentication protects the administration area.
    
- Basic automated testing is implemented.
    
- The application can be containerized.
    
- The application can be deployed.
    
- The repository contains sufficient documentation to explain the architecture and AI implementation.
    

---

# 21. As Built — Amendments from the Real Build

This PRD was written before any code existed. The POC described above is now complete
(14/14 roadmap slices); this section notes where the real build deviated from this document, so
both the original intent and the real outcome stay visible. Full slice-by-slice detail lives in
the repo's `CLAUDE.md`; this is the summary.

- **Scope additions beyond this PRD, both shipped and merged:** a full storefront visual redesign
  (clean/minimal look, real store navigation) and product image upload/storage (this document
  never specified an image field or storage mechanism — a deliberate open question, resolved with
  Azure Blob Storage; see [ADR-010](./decisions/ADR-010-azure-blob-storage-images.md)).
- **Colour/texture/length search filters** (§9, AI-001's worked example) are fully supported by
  the backend API but have no dedicated frontend UI control beyond category — a deliberate
  sequencing choice, not an oversight, since the AI search feature (§9) was always going to be the
  natural-language entry point for those attributes.
- **A known, tracked gap, not yet fixed:** some reasonable AI-interpreted searches return zero
  results today, from two compounding pre-existing issues (incomplete seed data on some variants'
  colour/texture fields, and traditional search's exact-match rather than substring matching) —
  see [docs/AI_ARCHITECTURE.md](./AI_ARCHITECTURE.md) for detail.
- **Product images** ended up scoped to one per product, not per-variant or a multi-image gallery
  — the simplest version of §6.1's "Product Variations" requirement that still supports a real
  photo, with room to grow if a real need for more images per product shows up.
- Every AI requirement in §9–12 was built per the Core Principle as originally stated here — no
  AI feature invents products, prices, or stock, and none bypasses the backend. See
  [docs/AI_ARCHITECTURE.md](./AI_ARCHITECTURE.md) for how each feature actually enforces that.

---

# 22. Document Status

**Version:** 0.1  
**Status:** Draft  
**Next Document:** Software Requirements Specification (SRS)

The SRS will translate the requirements defined in this PRD into technical specifications, including system architecture, application components, database design, API contracts, AI interfaces, security requirements, testing strategy and deployment architecture.