// One deployment of this file = one environment (staging or production), each into its own
// resource group:
//   az deployment group create -g rg-silvano-commerce-staging -f infra/environment.bicep \
//     -p environmentName=staging postgresServerFqdn=<from shared.bicep output> ...

@allowed(['staging', 'production'])
param environmentName string

param location string = resourceGroup().location

@description('FQDN of the shared Postgres Flexible Server (shared.bicep output).')
param postgresServerFqdn string

param postgresAdminLogin string

@secure()
param postgresAdminPassword string

@description('This environment\'s own database on the shared server, e.g. silvano_commerce_staging.')
param postgresDatabaseName string

@description('Full image reference, e.g. ghcr.io/owner/silvano-commerce-api:sha-abc123.')
param apiImage string

@description('Full image reference, e.g. ghcr.io/owner/silvano-commerce-frontend:sha-abc123. Deploy the API first and pass a prior/placeholder tag here on the very first bootstrap - see infra/README.md.')
param frontendImage string

param ghcrUsername string

@secure()
param ghcrPat string

@secure()
param jwtSecret string

@secure()
param anthropicApiKey string

param anthropicModel string = 'claude-opus-5-5'

@description('Store the platform landing page links to as "See a demo store". If no store has this address, the link is hidden.')
param demoStoreSlug string = 'marula-lane'

@description('Beta feedback form link (e.g. a Google Form), shown in the beta banner and tester guide. Anything that is not an https link (such as none, passed when the FEEDBACK_URL GitHub variable is unset) hides the feedback buttons.')
param feedbackUrl string = ''

@description('Shared by the frontend and API so the API can trust the shopper IP the frontend forwards. A fresh random value each deployment is fine: both apps get the same one.')
@secure()
param frontendProxyKey string = newGuid()

@description('Where Azure Communication Services stores email data at rest. Must be the same for the email service and the communication service.')
param emailDataLocation string = 'Africa'

var namePrefix = 'silvano-${environmentName}'

resource logAnalytics 'Microsoft.OperationalInsights/workspaces@2023-09-01' = {
  name: 'log-${namePrefix}'
  location: location
  properties: {
    sku: { name: 'PerGB2018' }
    retentionInDays: 30
  }
}

// Holds uploaded product images. Per-environment (unlike the shared Postgres server) since
// storage accounts are cheap and this keeps staging uploads from ever mixing with production's.
resource storageAccount 'Microsoft.Storage/storageAccounts@2023-01-01' = {
  name: 'stsilvano${environmentName}'
  location: location
  sku: { name: 'Standard_LRS' }
  kind: 'StorageV2'
  properties: {
    allowBlobPublicAccess: true
  }
}

// Product photos are served directly to shoppers' browsers, same trust level as the rest of
// the public catalogue API - public blob read access, no proxying through the backend.
resource productImagesContainer 'Microsoft.Storage/storageAccounts/blobServices/containers@2023-01-01' = {
  name: '${storageAccount.name}/default/product-images'
  properties: {
    publicAccess: 'Blob'
  }
}

var storageConnectionString = 'DefaultEndpointsProtocol=https;AccountName=${storageAccount.name};AccountKey=${storageAccount.listKeys().keys[0].value};EndpointSuffix=core.windows.net'

// Transactional email (verification, password reset, invites). An Azure-managed sending domain
// (DoNotReply@<guid>.azurecomm.net) needs no DNS setup; a custom domain can replace it later.
resource emailService 'Microsoft.Communication/emailServices@2023-04-01' = {
  name: 'email-${namePrefix}'
  location: 'global'
  properties: {
    dataLocation: emailDataLocation
  }
}

resource emailDomain 'Microsoft.Communication/emailServices/domains@2023-04-01' = {
  parent: emailService
  name: 'AzureManagedDomain'
  location: 'global'
  properties: {
    domainManagement: 'AzureManaged'
    userEngagementTracking: 'Disabled'
  }
}

resource communicationService 'Microsoft.Communication/communicationServices@2023-04-01' = {
  name: 'acs-${namePrefix}'
  location: 'global'
  properties: {
    dataLocation: emailDataLocation
    linkedDomains: [emailDomain.id]
  }
}

resource containerAppsEnvironment 'Microsoft.App/managedEnvironments@2024-03-01' = {
  name: 'cae-${namePrefix}'
  location: location
  properties: {
    appLogsConfiguration: {
      destination: 'log-analytics'
      logAnalyticsConfiguration: {
        customerId: logAnalytics.properties.customerId
        sharedKey: logAnalytics.listKeys().primarySharedKey
      }
    }
  }
}

resource frontendApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'ca-${namePrefix}-frontend'
  location: location
  properties: {
    managedEnvironmentId: containerAppsEnvironment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
      }
      registries: [
        {
          server: 'ghcr.io'
          username: ghcrUsername
          passwordSecretRef: 'ghcr-pat'
        }
      ]
      secrets: [
        { name: 'ghcr-pat', value: ghcrPat }
        { name: 'frontend-proxy-key', value: frontendProxyKey }
      ]
    }
    template: {
      containers: [
        {
          name: 'frontend'
          image: frontendImage
          resources: {
            cpu: json('0.25')
            memory: '0.5Gi'
          }
          env: [
            // Server-side API calls forward the shopper's IP with this key (see lib/api-client.ts).
            { name: 'FRONTEND_PROXY_KEY', secretRef: 'frontend-proxy-key' }
            { name: 'DEMO_STORE_SLUG', value: demoStoreSlug }
            { name: 'FEEDBACK_URL', value: feedbackUrl }
          ]
        }
      ]
      scale: {
        minReplicas: 0
        maxReplicas: 2
      }
    }
  }
}

resource apiApp 'Microsoft.App/containerApps@2024-03-01' = {
  name: 'ca-${namePrefix}-api'
  location: location
  properties: {
    managedEnvironmentId: containerAppsEnvironment.id
    configuration: {
      ingress: {
        external: true
        targetPort: 8080
      }
      registries: [
        {
          server: 'ghcr.io'
          username: ghcrUsername
          passwordSecretRef: 'ghcr-pat'
        }
      ]
      secrets: [
        { name: 'ghcr-pat', value: ghcrPat }
        { name: 'db-connection-string', value: 'Host=${postgresServerFqdn};Port=5432;Database=${postgresDatabaseName};Username=${postgresAdminLogin};Password=${postgresAdminPassword};Ssl Mode=Require' }
        { name: 'jwt-secret', value: jwtSecret }
        { name: 'anthropic-api-key', value: anthropicApiKey }
        { name: 'storage-connection-string', value: storageConnectionString }
        { name: 'email-connection-string', value: communicationService.listKeys().primaryConnectionString }
        { name: 'frontend-proxy-key', value: frontendProxyKey }
      ]
    }
    template: {
      containers: [
        {
          name: 'api'
          image: apiImage
          resources: {
            cpu: json('0.5')
            memory: '1Gi'
          }
          env: [
            { name: 'ASPNETCORE_ENVIRONMENT', value: 'Production' }
            { name: 'ConnectionStrings__Default', secretRef: 'db-connection-string' }
            { name: 'Jwt__Secret', secretRef: 'jwt-secret' }
            // Emailed links (store verification, staff invites, password resets) open the frontend.
            { name: 'Frontend__BaseUrl', value: 'https://${frontendApp.properties.configuration.ingress.fqdn}' }
            { name: 'Frontend__ProxyKey', secretRef: 'frontend-proxy-key' }
            { name: 'Ai__Provider', value: 'Anthropic' }
            { name: 'Ai__Model', value: anthropicModel }
            { name: 'Ai__ApiKey', secretRef: 'anthropic-api-key' }
            { name: 'Storage__ConnectionString', secretRef: 'storage-connection-string' }
            { name: 'Storage__ContainerName', value: 'product-images' }
            { name: 'Email__Provider', value: 'AzureCommunicationServices' }
            { name: 'Email__AzureCommunicationServices__ConnectionString', secretRef: 'email-connection-string' }
            { name: 'Email__FromAddress', value: 'DoNotReply@${emailDomain.properties.mailFromSenderDomain}' }
            // Resolved from the frontend app declared above - Bicep orders this deployment
            // so the frontend app's FQDN is known before the API app is created/updated.
            { name: 'Cors__AllowedOrigins__0', value: 'https://${frontendApp.properties.configuration.ingress.fqdn}' }
          ]
        }
      ]
      scale: {
        minReplicas: 0
        maxReplicas: 3
      }
    }
  }
}

output apiFqdn string = apiApp.properties.configuration.ingress.fqdn
output frontendFqdn string = frontendApp.properties.configuration.ingress.fqdn
