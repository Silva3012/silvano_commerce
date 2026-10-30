# ADR-008: GitHub Container Registry, Not Azure Container Registry

**Status:** Accepted

## Context

Slice 13 needed somewhere to store built Docker images for Azure Container Apps to pull from.
Azure Container Registry (ACR) is the "default" choice on Azure, but Container Apps can pull from
any OCI-compliant registry.

## Decision

GitHub Container Registry (GHCR). Images are built and pushed by the same GitHub Actions
workflows that build the code (`deploy-staging.yml`/`deploy-production.yml`), tagged with the
real commit SHA.

## Consequences

- Free, with no per-GB/month storage cost line that ACR would add.
- Images live next to the CI that builds them — one less external resource to provision and
  manage.
- Real friction encountered and documented: `GITHUB_TOKEN` is ephemeral, scoped to the lifetime of
  the workflow run that issued it. It worked as a Container App's registry-pull credential
  immediately after a deploy, then failed with `ImagePullBackOff` the next time that Container App
  scaled up from zero, once the issuing run's token had expired. Fixed with a separate long-lived
  classic PAT (`GHCR_PAT`, `read:packages` scope only), stored as a Container App secret, used only
  for the persistent pull credential — `GITHUB_TOKEN` still handles the push during each CI run.
- Packages pushed manually (outside a GitHub Actions run, e.g. during the initial two-pass
  bootstrap) don't automatically grant the repository's `GITHUB_TOKEN` write access to that
  package — required a one-time manual "Manage Actions access" grant per package via the GitHub
  web UI.

## Alternatives Considered

- **Azure Container Registry** — rejected. Adds a cost line (even its cheapest tier isn't free)
  with no functional capability this project actually needed over GHCR.
- **Docker Hub** — rejected. GHCR integrates more directly with the GitHub Actions workflows
  already building the images, with no separate account/credential setup needed for CI pushes.
