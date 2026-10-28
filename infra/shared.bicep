// Deploy into its own resource group (e.g. rg-silvano-commerce-shared), separate from either
// environment's resource group, so a staging/production teardown can never take this with it:
//   az deployment group create -g rg-silvano-commerce-shared -f infra/shared.bicep \
//     -p administratorLoginPassword=<secret>

@description('Administrator login name for the Postgres server.')
param administratorLogin string = 'silvanoadmin'

@secure()
@description('Administrator login password for the Postgres server.')
param administratorLoginPassword string

@description('Azure region for the shared resources.')
param location string = resourceGroup().location

// Smallest Burstable SKU - shared across staging and production via separate databases
// below, trading isolation for roughly half the cost of two full servers. Revisit if either
// environment's load ever makes that tradeoff feel wrong.
resource postgres 'Microsoft.DBforPostgreSQL/flexibleServers@2022-12-01' = {
  name: 'psql-silvano-commerce'
  location: location
  sku: {
    name: 'Standard_B1ms'
    tier: 'Burstable'
  }
  properties: {
    version: '16'
    administratorLogin: administratorLogin
    administratorLoginPassword: administratorLoginPassword
    storage: {
      storageSizeGB: 32
    }
    backup: {
      backupRetentionDays: 7
      geoRedundantBackup: 'Disabled'
    }
    highAvailability: {
      mode: 'Disabled'
    }
  }
}

resource stagingDb 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2022-12-01' = {
  parent: postgres
  name: 'silvano_commerce_staging'
}

resource productionDb 'Microsoft.DBforPostgreSQL/flexibleServers/databases@2022-12-01' = {
  parent: postgres
  name: 'silvano_commerce_production'
}

// Container Apps' outbound IPs aren't static/predictable per environment, so this POC allows
// all Azure services through rather than maintaining a brittle, incomplete IP allowlist.
// Revisit with VNet integration if this ever needs tighter network isolation.
resource allowAzureServices 'Microsoft.DBforPostgreSQL/flexibleServers/firewallRules@2022-12-01' = {
  parent: postgres
  name: 'AllowAllAzureServices'
  properties: {
    startIpAddress: '0.0.0.0'
    endIpAddress: '0.0.0.0'
  }
}

output serverFqdn string = postgres.properties.fullyQualifiedDomainName
