# Deploying Silvano Commerce to Azure

Two cloud environments: **Staging** (deploys automatically on every push to `develop`) and
**Production** (deploys automatically on every push to `main`). "Dev" stays local via the root
`docker-compose.yaml` - it is never deployed to Azure.

Everything below except step 1 (creating the subscription) is written out as exact commands.
Run them yourself from a terminal with the [Azure CLI](https://learn.microsoft.com/cli/azure/install-azure-cli)
and [GitHub CLI](https://cli.github.com/) installed and logged in (`az login`, `gh auth login`).
Nothing here runs automatically - review each command before running it, since real Azure
resources (and real cost, even if small) get created.

## 1. Azure subscription

Create one at [azure.microsoft.com/free](https://azure.microsoft.com/free/) if you don't have
one. New accounts get a one-time $200/30-day credit on top of Azure Container Apps' standing
free monthly grant (roughly 180,000 vCPU-seconds, 360,000 GiB-seconds, 2 million requests - not
a 12-month trial, an ongoing allowance).

```bash
az login
az account show --query id -o tsv   # note this - it's AZURE_SUBSCRIPTION_ID below
```

Transactional email uses Azure Communication Services, whose resource provider isn't registered
on a subscription by default. Register it once (it takes a minute or two), otherwise the next
deployment fails on the `Microsoft.Communication/*` resources:

```bash
az provider register --namespace Microsoft.Communication
az provider show -n Microsoft.Communication --query registrationState -o tsv   # wait for "Registered"
```

Email costs are per message (fractions of a cent) with no standing charge. The Azure-managed
sending domain (`DoNotReply@<guid>.azurecomm.net`) needs no DNS setup but has low sending limits,
which is fine for verification and reset emails. Switch to a custom domain before real volume.

Monitoring alerts (action group, log query and metric alert rules) use the `Microsoft.Insights`
provider. It's usually registered already, but check, since the deployment fails without it:

```bash
az provider show -n Microsoft.Insights --query registrationState -o tsv   # expect "Registered"
az provider register --namespace Microsoft.Insights                       # only if it isn't
```

In the portal: Subscriptions → your subscription → Resource providers → search `Microsoft.Insights`.

## 2. Resource groups

```bash
az group create -n rg-silvano-commerce-shared -l southafricanorth
az group create -n rg-silvano-commerce-staging -l southafricanorth
az group create -n rg-silvano-commerce-production -l southafricanorth
```

(`southafricanorth` is the closest region to South Africa with Container Apps support at the
time of writing - swap for whichever region you prefer; `az account list-locations -o table`
lists them all.)

## 3. Shared Postgres server

Pick a real admin password now - you'll need it again in step 6.

```bash
az deployment group create \
  -g rg-silvano-commerce-shared \
  -f infra/shared.bicep \
  -p administratorLoginPassword='<choose-a-strong-password>'
```

Note the `serverFqdn` output - you'll need it in step 6 too.

## 4. GitHub OIDC federated credential (no stored Azure password)

```bash
# Create an Azure AD app registration + service principal for GitHub Actions to log in as.
az ad app create --display-name "silvano-commerce-github-actions" --query appId -o tsv
# -> note this as AZURE_CLIENT_ID

az ad sp create --id <appId-from-above>

az role assignment create \
  --assignee <appId-from-above> \
  --role Contributor \
  --scope /subscriptions/<AZURE_SUBSCRIPTION_ID>

# One federated credential per branch that deploys.
az ad app federated-credential create --id <appId-from-above> --parameters '{
  "name": "github-develop",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:Silva3012/silvano_commerce:ref:refs/heads/develop",
  "audiences": ["api://AzureADTokenExchange"]
}'

az ad app federated-credential create --id <appId-from-above> --parameters '{
  "name": "github-main",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:Silva3012/silvano_commerce:ref:refs/heads/main",
  "audiences": ["api://AzureADTokenExchange"]
}'

az ad app federated-credential create --id <appId-from-above> --parameters '{
  "name": "github-environment-staging",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:Silva3012/silvano_commerce:environment:staging",
  "audiences": ["api://AzureADTokenExchange"]
}'

az ad app federated-credential create --id <appId-from-above> --parameters '{
  "name": "github-environment-production",
  "issuer": "https://token.actions.githubusercontent.com",
  "subject": "repo:Silva3012/silvano_commerce:environment:production",
  "audiences": ["api://AzureADTokenExchange"]
}'
```

## 5. GitHub Environments

In the repo's Settings -> Environments, create two environments named exactly `staging` and
`production`. On `production`, turn on "Required reviewers" and add yourself - every production
deploy then waits for your manual approval click in the Actions tab before it runs.

## 6. GitHub secrets and variables

Repository-level (used by both environments):

```bash
gh secret set AZURE_CLIENT_ID --body '<appId from step 4>'
gh secret set AZURE_TENANT_ID --body "$(az account show --query tenantId -o tsv)"
gh secret set AZURE_SUBSCRIPTION_ID --body "$(az account show --query id -o tsv)"
gh secret set JWT_SECRET --body '<a random 32+ byte string - e.g. openssl rand -base64 48>'
gh secret set ANTHROPIC_API_KEY --body '<your real Anthropic API key>'
gh secret set POSTGRES_ADMIN_PASSWORD --body '<the password you chose in step 3>'

gh variable set POSTGRES_SERVER_FQDN --body '<serverFqdn output from step 3>'
gh variable set POSTGRES_ADMIN_LOGIN --body 'silvanoadmin'

# Optional. Leaving either unset just turns that feature off.
gh variable set FEEDBACK_URL --body '<beta feedback form link>'      # feedback buttons (docs/beta/feedback-form.md)
gh variable set ALERT_EMAIL --body '<address for monitoring alerts>'  # see "Monitoring" below
```

Per-environment (`API_BASE_URL` can't be known until the API Container App exists once -
see step 7):

```bash
gh secret set AZURE_CLIENT_ID --env staging --body '<appId from step 4>'
gh secret set AZURE_TENANT_ID --env staging --body "$(az account show --query tenantId -o tsv)"
gh secret set AZURE_SUBSCRIPTION_ID --env staging --body "$(az account show --query id -o tsv)"
# ...repeat the same pattern for --env production
```

## 7. First bootstrap deploy (manual, once per environment)

The frontend image needs the API's real URL baked in at build time, but that URL doesn't exist
until the API Container App has been created at least once. So the very first deploy per
environment is a short two-pass dance; every deploy after this is fully automatic via the
GitHub Actions workflows.

```bash
# Pass 1: build + push the API image, deploy it (frontendImage can be any placeholder tag
# the first time - it gets overwritten in pass 2).
docker build -f backend/SilvanoCommerce.Api/Dockerfile -t ghcr.io/silva3012/silvano-commerce-api:staging-bootstrap backend
docker push ghcr.io/silva3012/silvano-commerce-api:staging-bootstrap

az deployment group create -g rg-silvano-commerce-staging -f infra/environment.bicep -p \
  environmentName=staging \
  postgresServerFqdn='<from step 3>' postgresAdminLogin=silvanoadmin \
  postgresAdminPassword='<from step 3>' postgresDatabaseName=silvano_commerce_staging \
  apiImage=ghcr.io/silva3012/silvano-commerce-api:staging-bootstrap \
  frontendImage=ghcr.io/silva3012/silvano-commerce-api:staging-bootstrap \
  ghcrUsername='<your GitHub username>' ghcrPat='<a GitHub PAT with read:packages>' \
  jwtSecret='<from step 6>' \
  anthropicApiKey='<from step 6>'

az containerapp show -g rg-silvano-commerce-staging -n ca-silvano-staging-api \
  --query properties.configuration.ingress.fqdn -o tsv
# -> note this; set it as the API_BASE_URL variable:
gh variable set API_BASE_URL --env staging --body 'https://<fqdn-from-above>'

# Pass 2: build the frontend image with the real API URL baked in, push, deploy for real.
docker build -f frontend/Dockerfile --build-arg NEXT_PUBLIC_API_BASE_URL='https://<fqdn-from-above>' \
  -t ghcr.io/silva3012/silvano-commerce-frontend:staging-bootstrap frontend
docker push ghcr.io/silva3012/silvano-commerce-frontend:staging-bootstrap

az containerapp update -g rg-silvano-commerce-staging -n ca-silvano-staging-frontend \
  --image ghcr.io/silva3012/silvano-commerce-frontend:staging-bootstrap \
  --revision-suffix real1
```

`--revision-suffix` matters here: Container Apps decides whether to create a new revision by
hashing the effective template, and the image *string* (`...staging-bootstrap`) hasn't changed
even though its content has - without a suffix, this command silently does nothing and the old,
broken revision keeps serving traffic. Pick any new suffix each time you reuse a fixed bootstrap
tag like this (the GitHub Actions workflows don't have this problem - they tag every build with
the real commit SHA, so the image reference is always genuinely new).

Repeat the whole of step 7 once for `production` (swap `staging` for `production` everywhere,
use the `production` GitHub Environment's secrets).

From here on, just `git push` to `develop` or `main` - the GitHub Actions workflows handle
every subsequent deploy automatically.

## Monitoring

Each environment's Container Apps are probed through health endpoints:

| App | Startup | Liveness (restart) | Readiness (take out of rotation) |
|---|---|---|---|
| API | `/health/live`, up to 5 min (migrations run on start) | `/health/live`, fails after ~90s | `/health/ready` (database reachable) |
| Frontend | `/healthz`, up to 2 min | `/healthz`, fails after ~90s | none |

A database outage fails the API's readiness, not its liveness. Replicas stop receiving traffic
instead of restarting in a loop.

When the `ALERT_EMAIL` GitHub variable is set, the deployment creates an action group emailing that
address, and three alert rules (severity 2):

- **API errors:** any `fail:`/`crit:` line in the API's console logs in a 15-minute window (a Log
  Analytics query over `ContainerAppConsoleLogs_CL`).
- **Server errors:** more than five 5xx responses in 15 minutes, on the API and on the frontend
  (Container Apps `Requests` metric).

Azure emails the address once to say it was added to the action group. Alerts come from
`azure-noreply@microsoft.com`. The rules cost roughly US$1–2 a month in total. Unset the variable
(or set it to `none`) and redeploy to stop creating them; rules created by earlier deployments
stay until deleted in the portal (Monitor → Alerts → Alert rules).

## Marketing email

Store owners can email customers who agreed to news and offers (ADR-018). A background worker in the API sends
gradually, so nothing needs setting up for the beta. All settings are optional environment variables on the API:

| Setting | Default | What it does |
|---|---|---|
| `Marketing__TickSeconds` | 30 | Seconds between sending rounds |
| `Marketing__SendsPerTick` | 5 | Copies per store per round (about 10 a minute) |
| `Marketing__MaxRecipientsPerStorePerDay` | 200 | People one store can email in any 24 hours |

The defaults suit the **Azure-managed sending domain**, which has Azure's lowest limits. Before a store sends real
volume:

1. Add a custom domain to the Email Communication Service, verify it (SPF, DKIM, DMARC) and switch
   `Email__FromAddress` to it.
2. Request a sending quota increase (Azure support ticket, quota type "Azure Communication Services Email: Sending
   Limits"). Increase volume gradually over a few weeks, as Microsoft recommends for new senders.
3. Raise `Marketing__SendsPerTick` and `Marketing__MaxRecipientsPerStorePerDay` to match the new limits.

Over-limit sends are refused by Azure and retried by the worker (after 1, 5, 15 and 60 minutes), so a low limit slows
emails down rather than losing them.

## Payments (beta: PayFast sandbox)

Each store connects its own free PayFast sandbox account (sandbox.payfast.co.za: merchant ID, key and a Salt
Passphrase) in its admin, under Payments. PayFast's shared test merchant (`10000100`) is refused: PayFast's sandbox no
longer accepts payments signed for it. Nothing needs setting up in Azure or GitHub:

- `Api__PublicBaseUrl` (where PayFast posts its payment confirmations) is set by `environment.bicep` from the API
  app's own address.
- Gateway credentials are encrypted with ASP.NET Core Data Protection. Its keys are stored in each environment's
  database (`DataProtectionKeys` table), so every replica and every restart can read them.
- The API only talks to `https://sandbox.payfast.co.za`, and refuses to start if `Payments__PayFast__BaseUrl` is set to
  anything else. Live payments need the steps in ADR-016 ("Before live payments") first.

Locally, PayFast can't reach `localhost`. To pay a sandbox order end to end on your machine, open a tunnel to port
5172 and start the stack with `API_PUBLIC_BASE_URL=https://<tunnel address> docker compose up`. Without a tunnel,
everything works except the order turning Paid. The automated tests don't need PayFast.
