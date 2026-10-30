# ADR-009: One Shared PostgreSQL Server Across Staging and Production

**Status:** Accepted

## Context

Slice 13 needed a PostgreSQL database for both the Staging and Production environments.

## Decision

One shared Azure Database for PostgreSQL Flexible Server (Burstable B1ms, the smallest
production-capable tier), provisioned once in its own resource group (`rg-silvano-commerce-shared`)
separate from either environment's Container Apps resource group. Two separate databases on that
one server: `silvano_commerce_staging` and `silvano_commerce_production`.

## Consequences

- Roughly halves the database cost line compared to running two full Flexible Server instances.
- Explicit tradeoff accepted: weaker isolation between environments. A staging connection storm
  or runaway query could theoretically affect production's database performance, since they share
  the same server's underlying compute and memory.
- Living in its own resource group, separate from either environment's Container Apps, means a
  staging or production *application* teardown never risks the shared database.
- Acceptable specifically because both environments are genuinely low-traffic POC environments
  right now, not because the isolation concern isn't real.

## Alternatives Considered

- **Two separate Flexible Servers** (one per environment) — the stronger-isolation choice, and the
  obvious first thing to split out if this project ever took on real production load or
  compliance requirements around environment separation. Rejected for now purely on cost grounds
  at this POC's actual traffic.
