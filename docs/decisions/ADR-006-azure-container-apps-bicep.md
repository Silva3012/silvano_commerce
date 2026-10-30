# ADR-006: Azure Container Apps + Bicep for Deployment

**Status:** Accepted

## Context

Slice 13 needed real Staging and Production cloud environments without taking on infrastructure
complexity disproportionate to a POC's actual traffic (near-zero most of the time, bursty at best).

## Decision

**Compute:** Azure Container Apps, Consumption plan, `minReplicas: 0` everywhere for true
scale-to-zero between requests.

**IaC:** Bicep (`infra/environment.bicep` per environment, `infra/shared.bicep` for the one shared
Postgres server).

## Consequences

- Container Apps' free monthly grant (roughly 180,000 vCPU-seconds, 360,000 GiB-seconds, 2 million
  requests) is an ongoing allowance, not a 12-month trial — a meaningful fit for a side-project
  POC's traffic pattern.
- True scale-to-zero means near-zero cost during idle periods, which is most of the time for a
  portfolio POC.
- Bicep needs no external state backend (unlike Terraform) and is Azure-native — one fewer moving
  part for an Azure-only project.
- Real friction encountered and documented: Container Apps decides whether to create a new
  revision by hashing the effective template, not the image *content* — updating to a new image
  under the same tag string silently no-ops without an explicit `--revision-suffix`.
- Real friction encountered and documented: the frontend's API base URL is baked in at Docker
  build time, but the API Container App's URL doesn't exist until Azure creates it — required a
  one-time two-pass bootstrap per environment (deploy API with a placeholder frontend image → read
  the real FQDN → rebuild frontend with it baked in → deploy for real). Documented step-by-step in
  `infra/README.md`.
- GitHub Actions authenticates via OIDC federated credentials, not a stored Azure
  client secret/password — further friction here too: GitHub's actual OIDC subject claim included
  immutable owner/repo IDs, not just the simple `repo:owner/repo` format initially assumed,
  requiring the federated credentials to be re-registered with the exact ID-suffixed subject.

## Alternatives Considered

- **Azure App Service** — rejected. Its free tier doesn't support custom containers at all, which
  this project needs (both a .NET API and a Next.js frontend as containers).
- **Kubernetes / AKS** — rejected. Far more operational complexity (cluster management, networking,
  ingress controllers) than a five-entity POC with two environments justifies.
- **Terraform** — rejected as the IaC tool. No functional requirement favored it over Bicep for an
  Azure-only project, and it would add an external state-backend dependency Bicep doesn't need.
